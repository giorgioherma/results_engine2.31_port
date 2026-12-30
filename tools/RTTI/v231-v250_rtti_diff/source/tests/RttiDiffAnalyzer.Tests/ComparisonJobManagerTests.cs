using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Mcp;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ComparisonJobManagerTests
{
    [TestMethod]
    public async Task EnforcesOneActiveJobAndExplicitCancellation()
    {
        using var fixture = await JobFixture.CreateAsync();
        var workflow = new BlockingWorkflow();
        using var manager = fixture.CreateManager(workflow);

        var first = manager.StartComparison(new(fixture.OldId, fixture.NewId) { OutputName = "first" }, CancellationToken.None);
        var second = manager.StartComparison(new(fixture.OldId, fixture.NewId) { OutputName = "second" }, CancellationToken.None);

        Assert.IsNull(first.Error);
        Assert.AreEqual(McpErrorCodes.JobAlreadyRunning, second.Error!.Code);
        var cancelling = manager.CancelJob(first.Data!.JobId);
        Assert.IsTrue(cancelling.Data!.CancellationRequested);
        var terminal = await WaitForTerminalAsync(manager, first.Data.JobId);
        Assert.AreEqual(JobState.Cancelled, terminal.State);
        CollectionAssert.Contains(terminal.ProgressStages.ToArray(), ComparisonStage.LoadingOld.ToString());
    }

    [TestMethod]
    public async Task ClientCancellationCancelsBeforePublication()
    {
        using var fixture = await JobFixture.CreateAsync();
        var workflow = new BlockingWorkflow();
        using var manager = fixture.CreateManager(workflow);
        using var client = new CancellationTokenSource();

        var accepted = manager.StartComparison(new(fixture.OldId, fixture.NewId) { OutputName = "cancelled" }, client.Token);
        client.Cancel();
        var terminal = await WaitForTerminalAsync(manager, accepted.Data!.JobId);

        Assert.AreEqual(JobState.Cancelled, terminal.State);
        Assert.IsFalse(Directory.Exists(Path.Combine(fixture.Paths.Reports, "cancelled")));
    }

    [TestMethod]
    public async Task SuccessfulWorkflowRegistersPublishedReportAndProgress()
    {
        using var fixture = await JobFixture.CreateAsync();
        using var manager = fixture.CreateManager(new ComparisonWorkflow());

        var accepted = manager.StartComparison(new(fixture.OldId, fixture.NewId)
        {
            OutputName = "successful",
            Formats = ["Json"],
        }, CancellationToken.None);
        var terminal = await WaitForTerminalAsync(manager, accepted.Data!.JobId);

        Assert.AreEqual(JobState.Succeeded, terminal.State);
        Assert.IsNotNull(terminal.ReportId);
        Assert.IsTrue(fixture.Registry.TryResolveReport(terminal.ReportId, out var reportPath));
        Assert.AreEqual(Path.Combine(fixture.Paths.Reports, "successful"), reportPath);
        CollectionAssert.AreEqual(new[] { "LoadingOld", "LoadingNew", "Comparing", "Publishing", "Completed" },
            terminal.ProgressStages.ToArray());
        Assert.AreEqual(7, terminal.TotalChanges);
    }

    [TestMethod]
    public async Task RejectsUnsafeOutputNamesAndPreservesUnrecognizedOutputOnOverwrite()
    {
        using var fixture = await JobFixture.CreateAsync();
        using var manager = fixture.CreateManager(new ComparisonWorkflow());
        foreach (var unsafeName in new[] { "..\\escape", "CON", "trailing." })
        {
            var unsafeRequest = manager.StartComparison(new(fixture.OldId, fixture.NewId) { OutputName = unsafeName }, CancellationToken.None);
            Assert.AreEqual(McpErrorCodes.InvalidRequest, unsafeRequest.Error!.Code);
        }
        var existing = Path.Combine(fixture.Paths.Reports, "existing");
        Directory.CreateDirectory(existing);
        var marker = Path.Combine(existing, "keep.txt");
        await File.WriteAllTextAsync(marker, "preserve");

        var accepted = manager.StartComparison(new(fixture.OldId, fixture.NewId)
        {
            OutputName = "existing",
            Overwrite = true,
        }, CancellationToken.None);
        var terminal = await WaitForTerminalAsync(manager, accepted.Data!.JobId);

        Assert.AreEqual(JobState.Failed, terminal.State);
        Assert.AreEqual("preserve", await File.ReadAllTextAsync(marker));
        Assert.IsFalse(terminal.ErrorMessage!.Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<McpJobStatus> WaitForTerminalAsync(ComparisonJobManager manager, string jobId)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var status = manager.GetJobStatus(jobId).Data!;
            if (status.State is JobState.Succeeded or JobState.Failed or JobState.Cancelled) return status;
            await Task.Delay(10);
        }
        Assert.Fail("Comparison job did not reach a terminal state.");
        throw new InvalidOperationException();
    }

    private sealed class BlockingWorkflow : IComparisonWorkflow
    {
        public async Task<ComparisonWorkflowResult> RunAsync(ComparisonWorkflowRequest request,
            IProgress<ComparisonStage>? progress, CancellationToken cancellationToken)
        {
            progress?.Report(ComparisonStage.LoadingOld);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Unreachable");
        }
    }

    private sealed class JobFixture : IDisposable
    {
        private JobFixture(string root, ApplicationPaths paths, McpRegistryService registry, string oldId, string newId)
        {
            Root = root; Paths = paths; Registry = registry; OldId = oldId; NewId = newId;
        }

        public string Root { get; }
        public ApplicationPaths Paths { get; }
        public McpRegistryService Registry { get; }
        public string OldId { get; }
        public string NewId { get; }

        public static async Task<JobFixture> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-jobs-{Guid.NewGuid():N}");
            var dumps = Path.Combine(root, "Dumps");
            var reports = Path.Combine(root, "Reports");
            Directory.CreateDirectory(dumps);
            Directory.CreateDirectory(reports);
            var paths = new ApplicationPaths(root, dumps, reports, Path.Combine(root, "settings.json"), Path.Combine(root, "Logs"));
            var fixtureRoot = Path.Combine(AppContext.BaseDirectory, "Fixtures");
            var settings = new GuiSettings { AdditionalAllowedRoots = [fixtureRoot] };
            var registry = new McpRegistryService(AllowedRootRegistry.Create(paths, settings));
            var validation = new SourceValidationService();
            var oldPath = Path.Combine(fixtureRoot, "minimal-old");
            var newPath = Path.Combine(fixtureRoot, "minimal-new");
            var oldResult = await validation.ValidateAsync(oldPath, "old", CancellationToken.None);
            var newResult = await validation.ValidateAsync(newPath, "new", CancellationToken.None);
            var oldId = registry.RegisterDump(Dump(oldPath), oldResult.Identity!.ContentHash);
            var newId = registry.RegisterDump(Dump(newPath), newResult.Identity!.ContentHash);
            return new(root, paths, registry, oldId, newId);
        }

        public ComparisonJobManager CreateManager(IComparisonWorkflow workflow) =>
            new(workflow, Registry, Paths.Reports, CancellationToken.None);

        private static DumpCandidate Dump(string path) => new(path, Path.GetFileName(path), DumpSourceKind.Directory,
            0, DumpCandidateState.Valid, null);

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
