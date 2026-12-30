using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;
using System.Text.Json;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class CliApplicationTests
{
    [TestMethod]
    public async Task HelpExposesExplorerPublicIdentity()
    {
        var console = TestConsole();
        var runner = new FakeRunner(ResultWithoutBreaking());
        var app = new CliApplication(console.Context, runner, new FakeLauncher());

        var exit = await app.RunAsync(["--help"], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Success, exit);
        StringAssert.Contains(console.Out.ToString(), "RTTI Diff Explorer");
        StringAssert.Contains(console.Out.ToString(), "RTTIDiffExplorer.Cli.exe compare");
        Assert.AreEqual(string.Empty, console.Error.ToString());
        Assert.IsNull(runner.Options);
    }

    [TestMethod]
    public void ParsesCompleteCompareCommandAndDefaultsToAllFormats()
    {
        var parsed = CliOptionsParser.Parse([
            "compare", "--old", @"C:\Old Dumps\2.31", "--new", @"C:\New Dumps\2.5.zip",
            "--old-label", "Cyberpunk 2077 2.31", "--new-label", "Cyberpunk 2077 2.5",
            "--output", @"C:\Reports\2.31 to 2.5", "--open", "--fail-on-breaking", "--overwrite",
        ]);

        Assert.IsTrue(parsed.IsSuccess, parsed.Error);
        var options = parsed.Options!;
        Assert.AreEqual(@"C:\Old Dumps\2.31", options.OldPath);
        Assert.AreEqual(@"C:\New Dumps\2.5.zip", options.NewPath);
        Assert.AreEqual("Cyberpunk 2077 2.31", options.OldLabel);
        Assert.AreEqual("Cyberpunk 2077 2.5", options.NewLabel);
        Assert.AreEqual(@"C:\Reports\2.31 to 2.5", options.OutputDirectory);
        Assert.AreEqual(CliReportFormat.All, options.Format);
        Assert.IsTrue(options.OpenHtml);
        Assert.IsTrue(options.FailOnBreaking);
        Assert.IsTrue(options.Overwrite);
    }

    [TestMethod]
    public void ParsesContextCommandWithoutChangingCompareOptions()
    {
        var parsed = CliOptionsParser.Parse([
            "context", "--report", @"C:\Reports\2.31-to-2.5", "--change", "change-123", "--output", @"C:\Context\change-123.json",
        ]);

        Assert.IsTrue(parsed.IsSuccess, parsed.Error);
        Assert.IsNull(parsed.Options);
        Assert.AreEqual(@"C:\Reports\2.31-to-2.5", parsed.ContextOptions!.ReportDirectory);
        Assert.AreEqual("change-123", parsed.ContextOptions.ChangeId);
        Assert.AreEqual(@"C:\Context\change-123.json", parsed.ContextOptions.OutputFile);
    }

    [DataTestMethod]
    [DataRow("context --report report --change id", "Missing required option '--output'.")]
    [DataRow("context --report report --change id --output out --overwrite", "Unknown option '--overwrite'.")]
    [DataRow("context --report report --change id --change other --output out", "Option '--change' was specified more than once.")]
    public void ReportsExactContextUsageErrors(string commandLine, string expectedError)
    {
        var parsed = CliOptionsParser.Parse(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.IsFalse(parsed.IsSuccess);
        Assert.AreEqual(expectedError, parsed.Error);
    }

    [TestMethod]
    public void ParsesHelpVersionAndEachFormatWithoutFilesystemAccess()
    {
        Assert.IsTrue(CliOptionsParser.Parse(["--help"]).Options!.ShowHelp);
        Assert.IsTrue(CliOptionsParser.Parse(["--version"]).Options!.ShowVersion);
        Assert.IsTrue(CliOptionsParser.Parse(["--guided"]).Options!.ShowGuided);
        foreach (var pair in new[]
        {
            ("all", CliReportFormat.All), ("json", CliReportFormat.Json),
            ("markdown", CliReportFormat.Markdown), ("html", CliReportFormat.Html),
        })
        {
            var parsed = CliOptionsParser.Parse(["compare", "--old", "missing-old", "--new", "missing-new", "--output", "missing-output", "--format", pair.Item1]);
            Assert.IsTrue(parsed.IsSuccess, parsed.Error);
            Assert.AreEqual(pair.Item2, parsed.Options!.Format);
        }
    }

    [DataTestMethod]
    [DataRow("--guided --help")]
    [DataRow("--guided compare")]
    [DataRow("compare --guided --old a --new b --output out")]
    public void GuidedModeCannotBeCombinedWithOtherArguments(string commandLine)
    {
        var parsed = CliOptionsParser.Parse(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.IsFalse(parsed.IsSuccess);
        Assert.AreEqual("Option '--guided' cannot be combined with other arguments.", parsed.Error);
    }

    [DataTestMethod]
    [DataRow("compare --old a --output out", "Missing required option '--new'.")]
    [DataRow("compare --old a --new b --output out --old c", "Option '--old' was specified more than once.")]
    [DataRow("compare --old a --new b --output out --wat", "Unknown option '--wat'.")]
    [DataRow("compare --old a --new b --output out --format xml", "Invalid value for '--format': 'xml'. Expected all, json, markdown, or html.")]
    [DataRow("wrong --old a --new b --output out", "Unknown command 'wrong'. Expected 'compare' or 'context'.")]
    [DataRow("compare --old", "Option '--old' requires a value.")]
    public void ReportsExactUsageErrors(string commandLine, string expectedError)
    {
        var parsed = CliOptionsParser.Parse(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.IsFalse(parsed.IsSuccess);
        Assert.AreEqual(expectedError, parsed.Error);
    }

    [DataTestMethod]
    [DataRow("--old")]
    [DataRow("--new")]
    [DataRow("--output")]
    public void RejectsBlankRequiredPathValues(string blankOption)
    {
        var args = new[] { "compare", "--old", "old", "--new", "new", "--output", "out" };
        args[Array.IndexOf(args, blankOption) + 1] = "   ";

        var parsed = CliOptionsParser.Parse(args);

        Assert.IsFalse(parsed.IsSuccess);
        Assert.AreEqual($"Option '{blankOption}' requires a non-empty value.", parsed.Error);
    }

    [TestMethod]
    public async Task MapsPolicyErrorsOpenAndMachineSummary()
    {
        var runner = new FakeRunner(ResultWithBreaking());
        var launcher = new FakeLauncher();
        var console = TestConsole();
        var app = new CliApplication(console.Context, runner, launcher);

        var exit = await app.RunAsync([
            "compare", "--old", "old", "--new", "new", "--output", "out",
            "--format", "html", "--open", "--fail-on-breaking",
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.BreakingChangesDetected, exit);
        Assert.AreEqual("out", runner.Options!.OutputDirectory);
        Assert.AreEqual(Path.Combine("out", "rtti-diff-report.html"), launcher.OpenedPath);
        StringAssert.Contains(console.Out.ToString(), "\"breaking\":1");
        StringAssert.Contains(console.Out.ToString(), "\"exitCode\":10");
        StringAssert.Contains(console.Error.ToString(), "Comparison complete");
    }

    [DataTestMethod]
    [DataRow(typeof(CliInputException), ExitCodes.InputError)]
    [DataRow(typeof(CliOutputException), ExitCodes.OutputError)]
    [DataRow(typeof(InvalidOperationException), ExitCodes.InternalError)]
    public async Task MapsOperationalFailures(Type exceptionType, int expectedExit)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType, "synthetic failure")!;
        var console = TestConsole();
        var app = new CliApplication(console.Context, new FakeRunner(exception), new FakeLauncher());

        var exit = await app.RunAsync(["compare", "--old", "old", "--new", "new", "--output", "out"], CancellationToken.None);

        Assert.AreEqual(expectedExit, exit);
        StringAssert.Contains(console.Error.ToString(), "synthetic failure");
        Assert.AreEqual(string.Empty, console.Out.ToString());
    }

    [TestMethod]
    public async Task ReturnsConventionalCancellationExitCode()
    {
        var console = TestConsole();
        var app = new CliApplication(console.Context, new FakeRunner(new OperationCanceledException()), new FakeLauncher());

        var exit = await app.RunAsync(
            ["compare", "--old", "old", "--new", "new", "--output", "out"], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Cancelled, exit);
        StringAssert.Contains(console.Error.ToString(), "Comparison cancelled");
    }

    [TestMethod]
    public async Task GuidedModeCollectsPathsAndConfirmation()
    {
        var input = new StringReader("old path\nnew path\noutput path\ny\n");
        var console = TestConsole(input, false, false);
        var runner = new FakeRunner(ResultWithoutBreaking());
        var app = new CliApplication(console.Context, runner, new FakeLauncher());

        var exit = await app.RunAsync([], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Success, exit);
        Assert.AreEqual("old path", runner.Options!.OldPath);
        Assert.AreEqual("new path", runner.Options.NewPath);
        Assert.AreEqual("output path", runner.Options.OutputDirectory);
        Assert.AreEqual(CliReportFormat.All, runner.Options.Format);
        StringAssert.Contains(console.Out.ToString(), "Proceed? [y/N]");
    }

    [TestMethod]
    public async Task GuidedModeUserDeclineIsASuccessfulCancellation()
    {
        var input = new StringReader("old path\nnew path\noutput path\nn\n");
        var console = TestConsole(input, false, false);
        var runner = new FakeRunner(ResultWithoutBreaking());
        var app = new CliApplication(console.Context, runner, new FakeLauncher());

        var exit = await app.RunAsync([], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Success, exit);
        Assert.IsNull(runner.Options);
        StringAssert.Contains(console.Error.ToString(), "Comparison cancelled");
    }

    [TestMethod]
    public async Task NoArgumentsWithRedirectedConsolePrintsUsageWithoutReadingInput()
    {
        var console = TestConsole(new ThrowingReader(), true, true);
        var runner = new FakeRunner(ResultWithoutBreaking());
        var app = new CliApplication(console.Context, runner, new FakeLauncher());

        var exit = await app.RunAsync([], CancellationToken.None);

        Assert.AreEqual(ExitCodes.UsageError, exit);
        StringAssert.Contains(console.Error.ToString(), "Usage:");
        Assert.IsNull(runner.Options);
    }

    [TestMethod]
    public async Task DefaultPipelinePublishesSelectedReportAndManifestAndHonorsOverwrite()
    {
        using var output = new TemporaryDirectory();
        var destination = Path.Combine(output.Path, "report");
        var oldPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old");
        var newPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-new");
        var console = TestConsole();
        var app = new CliApplication(console.Context, new DefaultCliComparisonRunner(), new FakeLauncher());
        var command = new[] { "compare", "--old", oldPath, "--new", newPath, "--output", destination, "--format", "json" };

        Assert.AreEqual(ExitCodes.Success, await app.RunAsync(command, CancellationToken.None));
        CollectionAssert.AreEquivalent(
            new[] { "rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.json" },
            Directory.GetFiles(destination).Select(Path.GetFileName).ToArray());
        using (var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(destination, "rtti-diff-manifest.json"))))
        {
            Assert.AreEqual("RTTI Diff Explorer", manifest.RootElement.GetProperty("tool").GetProperty("name").GetString());
        }
        Assert.AreEqual(ExitCodes.OutputError, await app.RunAsync(command, CancellationToken.None));
        Assert.AreEqual(ExitCodes.Success, await app.RunAsync([.. command, "--overwrite"], CancellationToken.None));

        var manifestPath = Path.Combine(destination, "rtti-diff-manifest.json");
        var legacyManifest = File.ReadAllText(manifestPath).Replace("RTTI Diff Explorer", "RTTI Diff Analyzer", StringComparison.Ordinal);
        File.WriteAllText(manifestPath, legacyManifest);
        Assert.AreEqual(ExitCodes.Success, await app.RunAsync([.. command, "--overwrite"], CancellationToken.None));
    }

    [TestMethod]
    public async Task ContextCommandReadsAReportAndPublishesOneSelectedChange()
    {
        using var fixture = new ReportFixture();
        using var output = new TemporaryDirectory();
        var report = await fixture.CreateAsync("report");
        var destination = Path.Combine(output.Path, "context.json");
        var console = TestConsole();
        var runner = new FakeRunner(ResultWithoutBreaking());
        var app = new CliApplication(console.Context, runner, new FakeLauncher());

        var exit = await app.RunAsync([
            "context", "--report", report, "--change", "change-test", "--output", destination,
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Success, exit);
        Assert.IsNull(runner.Options);
        Assert.IsTrue(File.Exists(destination));
        using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(destination));
        Assert.AreEqual("change-test", document.RootElement.GetProperty("changes")[0].GetProperty("id").GetString());
        StringAssert.Contains(console.Out.ToString(), "\"changeCount\":1");
        StringAssert.Contains(console.Error.ToString(), "Context pack complete");
    }

    [TestMethod]
    public async Task ContextCommandMapsInvalidReportOrChangeToInputAndUnsafeOutputToOutputError()
    {
        using var fixture = new ReportFixture();
        using var output = new TemporaryDirectory();
        var report = await fixture.CreateAsync("report");
        var app = new CliApplication(TestConsole().Context, new FakeRunner(ResultWithoutBreaking()), new FakeLauncher());
        var outside = Path.Combine(output.Path, "context.json");

        var missingChange = await app.RunAsync([
            "context", "--report", report, "--change", "missing", "--output", outside,
        ], CancellationToken.None);
        var insideReport = await app.RunAsync([
            "context", "--report", report, "--change", "change-test", "--output", Path.Combine(report, "context.json"),
        ], CancellationToken.None);
        await File.WriteAllTextAsync(outside, "preserve");
        var existing = await app.RunAsync([
            "context", "--report", report, "--change", "change-test", "--output", outside,
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.InputError, missingChange);
        Assert.AreEqual(ExitCodes.OutputError, insideReport);
        Assert.AreEqual(ExitCodes.OutputError, existing);
        Assert.AreEqual("preserve", await File.ReadAllTextAsync(outside));
    }

    [TestMethod]
    public async Task DefaultPipelinePublishesExactFilesForEveryFormat()
    {
        using var output = new TemporaryDirectory();
        var oldPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old");
        var newPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-new");
        var cases = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["json"] = ["rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.json"],
            ["markdown"] = ["rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.md"],
            ["html"] = ["rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.html"],
            ["all"] = ["rtti-diff-manifest.json", "rtti-diff-navigation.json", "rtti-diff-report.html", "rtti-diff-report.json", "rtti-diff-report.md"],
        };

        foreach (var item in cases)
        {
            var destination = Path.Combine(output.Path, item.Key);
            var app = new CliApplication(TestConsole().Context, new DefaultCliComparisonRunner(), new FakeLauncher());
            var exit = await app.RunAsync([
                "compare", "--old", oldPath, "--new", newPath, "--output", destination, "--format", item.Key,
            ], CancellationToken.None);

            Assert.AreEqual(ExitCodes.Success, exit, item.Key);
            CollectionAssert.AreEquivalent(item.Value, Directory.GetFiles(destination).Select(Path.GetFileName).ToArray(), item.Key);
        }
    }

    [TestMethod]
    public async Task OverwriteRefusesInputIntersectionAndUnrecognizedExistingDirectory()
    {
        using var temp = new TemporaryDirectory();
        var oldPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old");
        var newPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-new");
        var app = new CliApplication(TestConsole().Context, new DefaultCliComparisonRunner(), new FakeLauncher());
        var marker = Path.Combine(oldPath, "json", "globals.json");
        var markerHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(marker)));

        var intersectingExit = await app.RunAsync([
            "compare", "--old", oldPath, "--new", newPath, "--output", oldPath, "--overwrite",
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.OutputError, intersectingExit);
        Assert.AreEqual(markerHash, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(marker))));

        var arbitrary = Path.Combine(temp.Path, "arbitrary");
        Directory.CreateDirectory(arbitrary);
        var sentinel = Path.Combine(arbitrary, "keep.txt");
        File.WriteAllText(sentinel, "preserve me");
        var arbitraryExit = await app.RunAsync([
            "compare", "--old", oldPath, "--new", newPath, "--output", arbitrary, "--overwrite",
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.OutputError, arbitraryExit);
        Assert.AreEqual("preserve me", File.ReadAllText(sentinel));
    }

    [TestMethod]
    public async Task OpenFailureWarnsButPreservesPublishedComparisonResult()
    {
        var console = TestConsole();
        var app = new CliApplication(console.Context, new FakeRunner(ResultWithoutBreaking()), new ThrowingLauncher());

        var exit = await app.RunAsync([
            "compare", "--old", "old", "--new", "new", "--output", "out", "--format", "html", "--open",
        ], CancellationToken.None);

        Assert.AreEqual(ExitCodes.Success, exit);
        StringAssert.Contains(console.Error.ToString(), "Warning: unable to open HTML report");
        StringAssert.Contains(console.Out.ToString(), "\"exitCode\":0");
    }

    [DataTestMethod]
    [DataRow("input", ExitCodes.InputError)]
    [DataRow("output", ExitCodes.OutputError)]
    [DataRow("cancelled", ExitCodes.Cancelled)]
    [DataRow("internal", ExitCodes.InternalError)]
    public async Task CompatibilityRunnerMapsWorkflowFailuresToExistingExitCodes(string kind, int expectedExit)
    {
        Exception failure = kind switch
        {
            "input" => new ComparisonInputException("workflow input"),
            "output" => new ComparisonOutputException("workflow output"),
            "cancelled" => new OperationCanceledException(),
            _ => new InvalidOperationException("workflow internal"),
        };
        var console = TestConsole();
        var app = new CliApplication(console.Context, new DefaultCliComparisonRunner(new FailingWorkflow(failure)), new FakeLauncher());

        var exit = await app.RunAsync(["compare", "--old", "old", "--new", "new", "--output", "out"], CancellationToken.None);

        Assert.AreEqual(expectedExit, exit);
        Assert.AreEqual(string.Empty, console.Out.ToString());
        if (kind != "cancelled") StringAssert.Contains(console.Error.ToString(), failure.Message);
    }

    [TestMethod]
    public async Task MissingInputRetainsExistingInternalErrorExitCode()
    {
        using var temp = new TemporaryDirectory();
        var console = TestConsole();
        var app = new CliApplication(console.Context, new DefaultCliComparisonRunner(), new FakeLauncher());

        var exit = await app.RunAsync(["compare", "--old", Path.Combine(temp.Path, "missing"),
            "--new", "new", "--output", Path.Combine(temp.Path, "report")], CancellationToken.None);

        Assert.AreEqual(ExitCodes.InternalError, exit);
        StringAssert.Contains(console.Error.ToString(), "Internal error: Input is neither a directory nor a ZIP archive");
        Assert.AreEqual(0, Directory.GetFileSystemEntries(temp.Path).Length);
    }

    private sealed class FailingWorkflow(Exception failure) : IComparisonWorkflow
    {
        public Task<ComparisonWorkflowResult> RunAsync(ComparisonWorkflowRequest request,
            IProgress<ComparisonStage>? progress, CancellationToken cancellationToken) => throw failure;
    }

    private static CliRunResult ResultWithBreaking() => Result(ChangeSeverity.Breaking);

    private static CliRunResult ResultWithoutBreaking() => Result(ChangeSeverity.Compatible);

    private static CliRunResult Result(ChangeSeverity severity)
    {
        var change = new ClassifiedChange("id", "class:Example", RttiEntityKind.Class, ChangeKind.Modified,
            severity, ChangeConfidence.High, "RULE", "Reason", [], []);
        return new(DiffSummary.Create([change]), "out", Path.Combine("out", "rtti-diff-report.html"));
    }

    private static TestConsoleState TestConsole(TextReader? input = null, bool inputRedirected = false, bool outputRedirected = false)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        return new(new(input ?? new StringReader(string.Empty), output, error, inputRedirected, outputRedirected), output, error);
    }

    private sealed record TestConsoleState(ConsoleContext Context, StringWriter Out, StringWriter Error);

    private sealed class FakeRunner : ICliComparisonRunner
    {
        private readonly CliRunResult? _result;
        private readonly Exception? _exception;

        public FakeRunner(CliRunResult result) => _result = result;

        public FakeRunner(Exception exception) => _exception = exception;

        public CliOptions? Options { get; private set; }

        public Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken)
        {
            Options = options;
            if (_exception is not null) throw _exception;
            return Task.FromResult(_result!);
        }
    }

    private sealed class FakeLauncher : IHtmlReportLauncher
    {
        public string? OpenedPath { get; private set; }

        public void Open(string path) => OpenedPath = path;
    }

    private sealed class ThrowingLauncher : IHtmlReportLauncher
    {
        public void Open(string path) => throw new InvalidOperationException("no browser association");
    }

    private sealed class ThrowingReader : TextReader
    {
        public override string? ReadLine() => throw new AssertFailedException("Redirected no-argument mode read stdin.");
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-diff-cli-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, true);
    }
}
