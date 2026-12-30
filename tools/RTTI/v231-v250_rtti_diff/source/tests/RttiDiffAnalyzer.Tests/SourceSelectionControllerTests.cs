using System.IO.Compression;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class SourceSelectionControllerTests
{
    [TestMethod]
    public async Task RealValidationReturnsIdentityAndCountsForDirectoryAndZip()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old");
        var service = new SourceValidationService();
        var directory = await service.ValidateAsync(fixture, "2.31", CancellationToken.None);
        using var temp = new SelectionTemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "minimal.zip");
        ZipFile.CreateFromDirectory(fixture, zipPath);
        var zip = await service.ValidateAsync(zipPath, "2.5", CancellationToken.None);

        Assert.IsTrue(directory.IsValid);
        Assert.IsTrue(zip.IsValid);
        Assert.AreEqual(DumpSourceKind.Directory, directory.Identity!.SourceKind);
        Assert.AreEqual(DumpSourceKind.Zip, zip.Identity!.SourceKind);
        Assert.AreEqual(1, directory.Counts!.Classes);
        Assert.AreEqual(1, directory.Counts.Enums);
        Assert.AreEqual(1, directory.Counts.Bitfields);
        Assert.AreEqual(1, directory.Counts.GlobalFunctions);
        Assert.AreEqual("2.31", directory.Identity.DeclaredLabel);
        Assert.IsFalse(directory.Identity.LabelVerified);
    }

    [TestMethod]
    public async Task SelectionPublishesCheckingThenValidImmutableStates()
    {
        var validation = Valid("A", "hash-a");
        var service = new ControlledValidationService(validation);
        using var controller = new SourceSelectionController(service);
        var statuses = new List<SourceValidationStatus>();
        controller.StateChanged += (_, state) => statuses.Add(state.Status);

        await controller.SelectAsync("A", "baseline", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { SourceValidationStatus.Checking, SourceValidationStatus.Valid }, statuses);
        Assert.AreEqual(SourceValidationStatus.Valid, controller.State.Status);
        Assert.AreEqual("baseline", controller.State.DeclaredLabel);
        Assert.AreSame(validation.Identity, controller.State.Identity);
    }

    [TestMethod]
    public async Task ValidationFailureBecomesCopyableInvalidState()
    {
        var service = new ControlledValidationService(SourceValidationResult.Invalid("json/classes/A.json: malformed"));
        using var controller = new SourceSelectionController(service);

        await controller.SelectAsync("bad", null, CancellationToken.None);

        Assert.AreEqual(SourceValidationStatus.Invalid, controller.State.Status);
        StringAssert.Contains(controller.State.Diagnostic!, "json/classes/A.json");
    }

    [TestMethod]
    public async Task ClearDuringValidationSuppressesStaleCompletion()
    {
        var service = new ControlledValidationService();
        using var controller = new SourceSelectionController(service);
        var pending = controller.SelectAsync("slow", null, CancellationToken.None);
        controller.Clear();
        service.Complete(Valid("slow", "hash-slow"));
        await pending;

        Assert.AreEqual(SourceValidationStatus.NotChecked, controller.State.Status);
        Assert.IsNull(controller.State.Path);
    }

    [TestMethod]
    public async Task NewSelectionWinsEvenWhenOlderValidationIgnoresCancellation()
    {
        var service = new PerPathValidationService();
        using var controller = new SourceSelectionController(service);
        var oldSelection = controller.SelectAsync("old", null, CancellationToken.None);
        var newSelection = controller.SelectAsync("new", "target", CancellationToken.None);
        service.Complete(Path.GetFullPath("new"), Valid("new", "hash-new"));
        await newSelection;
        service.Complete(Path.GetFullPath("old"), Valid("old", "hash-old"));
        await oldSelection;

        Assert.AreEqual(Path.GetFullPath("new"), controller.State.Path);
        Assert.AreEqual("hash-new", controller.State.Identity!.ContentHash);
    }

    [TestMethod]
    public async Task SwapExchangesCompleteValidatedStatesWithoutRereading()
    {
        var service = new PerPathValidationService(
            (Path.GetFullPath("old"), Valid("old", "hash-old")),
            (Path.GetFullPath("new"), Valid("new", "hash-new")));
        using var oldController = new SourceSelectionController(service);
        using var newController = new SourceSelectionController(service);
        await oldController.SelectAsync("old", "2.31", CancellationToken.None);
        await newController.SelectAsync("new", "2.5", CancellationToken.None);
        var calls = service.CallCount;

        oldController.Swap(newController);

        Assert.AreEqual(Path.GetFullPath("new"), oldController.State.Path);
        Assert.AreEqual("2.5", oldController.State.DeclaredLabel);
        Assert.AreEqual(Path.GetFullPath("old"), newController.State.Path);
        Assert.AreEqual(calls, service.CallCount);
    }

    [TestMethod]
    public async Task CancelAndDisposeSuppressLateCallbacks()
    {
        var service = new ControlledValidationService();
        var controller = new SourceSelectionController(service);
        var notifications = 0;
        controller.StateChanged += (_, _) => notifications++;
        var pending = controller.SelectAsync("slow", null, CancellationToken.None);
        controller.Cancel();
        controller.Dispose();
        var beforeCompletion = notifications;
        service.Complete(Valid("slow", "hash"));
        await pending;

        Assert.AreEqual(beforeCompletion, notifications);
    }

    [TestMethod]
    public void SameSourceUsesContentIdentityAndFallsBackToNormalizedPath()
    {
        var first = SourceCardState.Valid(1, "A", null, Valid("A", "same"));
        var second = SourceCardState.Valid(2, "B", null, Valid("B", "same"));
        var pathOnlyA = SourceCardState.Checking(1, Path.GetFullPath("source"), null);
        var pathOnlyB = SourceCardState.Checking(2, Path.GetFullPath("source"), "label");

        Assert.IsTrue(SourceSelectionController.RepresentsSameSource(first, second));
        Assert.IsTrue(SourceSelectionController.RepresentsSameSource(pathOnlyA, pathOnlyB));
    }

    private static SourceValidationResult Valid(string name, string hash) => SourceValidationResult.Valid(
        new(name, null, false, DumpSourceKind.Directory, null, hash, "red4-rttidumper-json-v1"),
        new(1, 1, 1, 1));

    private sealed class ControlledValidationService(SourceValidationResult? immediate = null) : ISourceValidationService
    {
        private readonly TaskCompletionSource<SourceValidationResult> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<SourceValidationResult> ValidateAsync(string path, string? declaredLabel, CancellationToken cancellationToken) =>
            immediate is null ? _completion.Task : Task.FromResult(immediate);

        public void Complete(SourceValidationResult result) => _completion.TrySetResult(result);
    }

    private sealed class PerPathValidationService : ISourceValidationService
    {
        private readonly Dictionary<string, TaskCompletionSource<SourceValidationResult>> _pending = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SourceValidationResult> _immediate = new(StringComparer.OrdinalIgnoreCase);

        public PerPathValidationService(params (string Path, SourceValidationResult Result)[] immediate)
        {
            foreach (var (path, result) in immediate) _immediate[path] = result;
        }

        public int CallCount { get; private set; }

        public Task<SourceValidationResult> ValidateAsync(string path, string? declaredLabel, CancellationToken cancellationToken)
        {
            CallCount++;
            if (_immediate.TryGetValue(path, out var result)) return Task.FromResult(result);
            var completion = new TaskCompletionSource<SourceValidationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[path] = completion;
            return completion.Task;
        }

        public void Complete(string path, SourceValidationResult result) => _pending[path].TrySetResult(result);
    }

    private sealed class SelectionTemporaryDirectory : IDisposable
    {
        public SelectionTemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-selection-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
