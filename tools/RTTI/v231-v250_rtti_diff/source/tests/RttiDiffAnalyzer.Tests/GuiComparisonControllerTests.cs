using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class GuiComparisonControllerTests
{
    [DataTestMethod]
    [DataRow(CliReportFormat.All)]
    [DataRow(CliReportFormat.Json)]
    [DataRow(CliReportFormat.Markdown)]
    [DataRow(CliReportFormat.Html)]
    public async Task BuildsExactCliOptionsForEveryFormat(CliReportFormat format)
    {
        var runner = new RecordingRunner(Result(ChangeSeverity.Breaking));
        var launcher = new RecordingLauncher();
        var controller = new GuiComparisonController(runner, launcher);

        var result = await controller.RunAsync(Request(format, openHtml: true), null, CancellationToken.None);

        Assert.IsTrue(result.Success);
        Assert.AreEqual(format, runner.Options!.Format);
        Assert.AreEqual(Path.GetFullPath("old"), runner.Options.OldPath);
        Assert.AreEqual(Path.GetFullPath("new"), runner.Options.NewPath);
        Assert.AreEqual("2.31", runner.Options.OldLabel);
        Assert.AreEqual("2.5", runner.Options.NewLabel);
        Assert.IsFalse(runner.Options.OpenHtml);
        Assert.IsFalse(runner.Options.FailOnBreaking);
        Assert.IsFalse(runner.Options.Overwrite);
        Assert.AreEqual(1, result.Summary!.BySeverity[ChangeSeverity.Breaking]);
        Assert.AreEqual(result.HtmlReportPath, launcher.OpenedPath);
    }

    [TestMethod]
    public async Task ReportsAllPipelineProgressStages()
    {
        var runner = new ProgressRunner(Result(ChangeSeverity.Compatible));
        var stages = new List<GuiProgressStage>();
        var controller = new GuiComparisonController(runner, new RecordingLauncher());

        await controller.RunAsync(Request(), new InlineProgress<GuiProgress>(value => stages.Add(value.Stage)), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { GuiProgressStage.LoadingOld, GuiProgressStage.LoadingNew,
            GuiProgressStage.Comparing, GuiProgressStage.Publishing, GuiProgressStage.Completed }, stages);
    }

    [TestMethod]
    public async Task RefusesInvalidOrIdenticalSourcesBeforeCallingRunner()
    {
        var runner = new RecordingRunner(Result(ChangeSeverity.Compatible));
        var controller = new GuiComparisonController(runner, new RecordingLauncher());
        var invalid = SourceCardState.Invalid(1, "bad", null, "schema rejected");

        var invalidResult = await controller.RunAsync(Request() with { OldSource = invalid }, null, CancellationToken.None);
        var sameResult = await controller.RunAsync(Request() with { NewSource = State("new", "2.5", "old") }, null, CancellationToken.None);

        Assert.IsFalse(invalidResult.Success);
        StringAssert.Contains(invalidResult.Diagnostic!, "valid");
        Assert.IsFalse(sameResult.Success);
        StringAssert.Contains(sameResult.Diagnostic!, "distinct");
        Assert.AreEqual(0, runner.CallCount);
    }

    [TestMethod]
    public async Task ExistingOutputIsReplannedWithoutOverwrite()
    {
        using var temp = new ComparisonTemporaryDirectory();
        var requested = Path.Combine(temp.Path, "report");
        Directory.CreateDirectory(requested);
        var runner = new RecordingRunner(Result(ChangeSeverity.Compatible));

        await new GuiComparisonController(runner, new RecordingLauncher()).RunAsync(
            Request() with { OutputPath = requested }, null, CancellationToken.None);

        Assert.AreEqual(requested + "-2", runner.Options!.OutputDirectory);
        Assert.IsFalse(runner.Options.Overwrite);
    }

    [TestMethod]
    public async Task RejectsSecondActiveRunAndCancellationReturnsCancelled()
    {
        var runner = new BlockingRunner();
        var controller = new GuiComparisonController(runner, new RecordingLauncher());
        using var cancellation = new CancellationTokenSource();
        var first = controller.RunAsync(Request(), null, cancellation.Token);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            controller.RunAsync(Request(), null, CancellationToken.None));
        cancellation.Cancel();
        var result = await first;

        Assert.IsTrue(result.Cancelled);
        Assert.IsFalse(result.Success);
    }

    [DataTestMethod]
    [DataRow("input")]
    [DataRow("output")]
    [DataRow("internal")]
    public async Task RunnerFailuresBecomeCopyableDiagnostics(string kind)
    {
        Exception exception = kind switch
        {
            "input" => new CliInputException("bad input"),
            "output" => new CliOutputException("bad output"),
            _ => new NotSupportedException("unexpected"),
        };
        var result = await new GuiComparisonController(new RecordingRunner(exception), new RecordingLauncher())
            .RunAsync(Request(), null, CancellationToken.None);

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Diagnostic!, exception.Message);
    }

    [TestMethod]
    public async Task HtmlLaunchFailureIsWarningOnlyAndNoOpenPreferenceSkipsLauncher()
    {
        var throwing = new RecordingLauncher { Exception = new InvalidOperationException("association missing") };
        var controller = new GuiComparisonController(new RecordingRunner(Result(ChangeSeverity.Compatible)), throwing);
        var result = await controller.RunAsync(Request(openHtml: true), null, CancellationToken.None);
        var skipped = new RecordingLauncher();
        var second = await new GuiComparisonController(new RecordingRunner(Result(ChangeSeverity.Compatible)), skipped)
            .RunAsync(Request(openHtml: false), null, CancellationToken.None);

        Assert.IsTrue(result.Success);
        StringAssert.Contains(result.Warning!, "association missing");
        Assert.IsTrue(second.Success);
        Assert.IsNull(skipped.OpenedPath);
    }

    [TestMethod]
    public async Task DirectWorkflowPublishesSelectedFormatAndGuiProgress()
    {
        using var temp = new ComparisonTemporaryDirectory();
        var oldPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old");
        var newPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-new");
        var stages = new List<GuiProgressStage>();
        var request = new GuiComparisonRequest(State(oldPath, "2.31", "old"), State(newPath, "2.5", "new"),
            Path.Combine(temp.Path, "report"), CliReportFormat.Html, false);

        var result = await new GuiComparisonController(new ComparisonWorkflow(), new RecordingLauncher())
            .RunAsync(request, new InlineProgress<GuiProgress>(value => stages.Add(value.Stage)), CancellationToken.None);

        Assert.IsTrue(result.Success, result.Diagnostic);
        Assert.AreEqual(7, result.Summary!.Total);
        Assert.AreEqual(Path.Combine(request.OutputPath, "rtti-diff-report.html"), result.HtmlReportPath);
        CollectionAssert.AreEquivalent(new[] { "rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.html" },
            Directory.GetFiles(result.OutputDirectory!).Select(Path.GetFileName).ToArray());
        CollectionAssert.AreEqual(new[] { GuiProgressStage.LoadingOld, GuiProgressStage.LoadingNew,
            GuiProgressStage.Comparing, GuiProgressStage.Publishing, GuiProgressStage.Completed }, stages);
    }

    private static GuiComparisonRequest Request(CliReportFormat format = CliReportFormat.All, bool openHtml = false) =>
        new(State("old", "2.31", "old"), State("new", "2.5", "new"), Path.GetFullPath("report"), format, openHtml);

    private static SourceCardState State(string path, string label, string hash)
    {
        var identity = new InputIdentity(path, label, false, DumpSourceKind.Directory, null, hash, "red4-rttidumper-json-v1");
        return SourceCardState.Valid(1, Path.GetFullPath(path), label, SourceValidationResult.Valid(identity, new(1, 1, 1, 1)));
    }

    private static CliRunResult Result(ChangeSeverity severity)
    {
        var change = new ClassifiedChange("id", "class:A", RttiEntityKind.Class, ChangeKind.Modified,
            severity, ChangeConfidence.High, "RULE", "reason", [], []);
        return new(DiffSummary.Create([change]), Path.GetFullPath("report"), Path.GetFullPath("report/report.html"));
    }

    private sealed class RecordingRunner : ICliComparisonRunner
    {
        private readonly CliRunResult? _result; private readonly Exception? _exception;
        public RecordingRunner(CliRunResult result) => _result = result;
        public RecordingRunner(Exception exception) => _exception = exception;
        public int CallCount { get; private set; } public CliOptions? Options { get; private set; }
        public Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken)
        { CallCount++; Options = options; if (_exception is not null) throw _exception; return Task.FromResult(_result!); }
    }

    private sealed class ProgressRunner(CliRunResult result) : ICliComparisonRunner, IProgressReportingCliComparisonRunner
    {
        public Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken) => Task.FromResult(result);
        public Task<CliRunResult> RunAsync(CliOptions options, IProgress<CliPipelineStage>? progress, CancellationToken cancellationToken)
        {
            foreach (var stage in Enum.GetValues<CliPipelineStage>()) progress?.Report(stage);
            return Task.FromResult(result);
        }
    }

    private sealed class BlockingRunner : ICliComparisonRunner
    {
        public async Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken)
        { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); throw new AssertFailedException(); }
    }

    private sealed class RecordingLauncher : IHtmlReportLauncher
    {
        public string? OpenedPath { get; private set; } public Exception? Exception { get; init; }
        public void Open(string path) { OpenedPath = path; if (Exception is not null) throw Exception; }
    }

    private sealed class InlineProgress<T>(Action<T> action) : IProgress<T> { public void Report(T value) => action(value); }
    private sealed class ComparisonTemporaryDirectory : IDisposable
    {
        public ComparisonTemporaryDirectory() { Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-gui-run-{Guid.NewGuid():N}"); Directory.CreateDirectory(Path); }
        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, true);
    }
}
