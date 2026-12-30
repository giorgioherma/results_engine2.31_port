using System.Security.Cryptography;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ComparisonWorkflowTests
{
    [TestMethod]
    public async Task CanonicalJsonMatchesPreExtractionRunnerAndCompatibilityAdapter()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "core"));
        IComparisonWorkflow workflow = new ComparisonWorkflow();
        var result = await workflow.RunAsync(request, null, CancellationToken.None);
        var options = new CliOptions(request.OldPath, request.NewPath, request.OldLabel, request.NewLabel,
            Path.Combine(temp.Path, "cli"), CliReportFormat.Json, false, false, false, false, false, false);
        var cli = await new DefaultCliComparisonRunner().RunAsync(options, CancellationToken.None);
        var actual = File.ReadAllBytes(Path.Combine(result.OutputDirectory, "rtti-diff-report.json"));

        // Captured from the pre-extraction runner, using these exact synthetic inputs and labels.
        Assert.AreEqual("F187F549C64CB11C16F52653AD62E4D984C0D02DB067D7E89F61C08F67A11896",
            Convert.ToHexString(SHA256.HashData(actual)));
        CollectionAssert.AreEqual(actual, File.ReadAllBytes(Path.Combine(cli.OutputDirectory, "rtti-diff-report.json")));
        Assert.AreEqual(7, result.Summary.Total);
        Assert.IsNull(result.HtmlReportPath);
    }

    [TestMethod]
    public async Task ReportsProgressInExistingOrder()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var stages = new List<ComparisonStage>();
        await new ComparisonWorkflow().RunAsync(Request(Path.Combine(temp.Path, "report")),
            new InlineProgress<ComparisonStage>(stages.Add), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { ComparisonStage.LoadingOld, ComparisonStage.LoadingNew,
            ComparisonStage.Comparing, ComparisonStage.Publishing, ComparisonStage.Completed }, stages);
    }

    [DataTestMethod]
    [DataRow(ReportFormat.Json, "rtti-diff-report.json")]
    [DataRow(ReportFormat.Markdown, "rtti-diff-report.md")]
    [DataRow(ReportFormat.Html, "rtti-diff-report.html")]
    public async Task PublishesSelectedFormatWithNavigationAndManifest(ReportFormat format, string fileName)
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "report")) with { Formats = new HashSet<ReportFormat> { format } };
        var result = await new ComparisonWorkflow().RunAsync(request, null, CancellationToken.None);

        CollectionAssert.AreEquivalent(new[] { "rtti-diff-manifest.json", "rtti-diff-navigation.json", fileName },
            Directory.GetFiles(result.OutputDirectory).Select(Path.GetFileName).ToArray());
        Assert.AreEqual(format == ReportFormat.Html ? Path.Combine(result.OutputDirectory, fileName) : null, result.HtmlReportPath);
    }

    [TestMethod]
    public async Task PreCancellationDoesNotPublish()
    {
        using var temp = new WorkflowTemporaryDirectory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var request = Request(Path.Combine(temp.Path, "report"));

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            new ComparisonWorkflow().RunAsync(request, null, cancellation.Token));
        Assert.AreEqual(0, Directory.GetFileSystemEntries(temp.Path).Length);
    }

    [TestMethod]
    public async Task CancellationAtPublicationPreservesPreviousReportAndRemovesStaging()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var workflow = new ComparisonWorkflow();
        var request = Request(Path.Combine(temp.Path, "report"));
        await workflow.RunAsync(request, null, CancellationToken.None);
        var manifest = File.ReadAllBytes(Path.Combine(request.OutputDirectory, "rtti-diff-manifest.json"));
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => workflow.RunAsync(request with { Overwrite = true },
            new InlineProgress<ComparisonStage>(stage => { if (stage == ComparisonStage.Publishing) cancellation.Cancel(); }), cancellation.Token));

        CollectionAssert.AreEqual(manifest, File.ReadAllBytes(Path.Combine(request.OutputDirectory, "rtti-diff-manifest.json")));
        CollectionAssert.AreEquivalent(new[] { request.OutputDirectory }, Directory.GetFileSystemEntries(temp.Path));
    }

    [TestMethod]
    public async Task PublicationFailureDoesNotLeavePartialReports()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var destination = Path.Combine(temp.Path, "report");
        File.WriteAllText(destination, "preserve file");

        await Assert.ThrowsExceptionAsync<ComparisonOutputException>(() =>
            new ComparisonWorkflow().RunAsync(Request(destination), null, CancellationToken.None));

        Assert.AreEqual("preserve file", File.ReadAllText(destination));
        CollectionAssert.AreEqual(new[] { destination }, Directory.GetFileSystemEntries(temp.Path));
    }

    [TestMethod]
    public async Task MissingInputPreservesExistingInvalidDataFailureWithoutOutput()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "report")) with { OldPath = Path.Combine(temp.Path, "missing") };
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            new ComparisonWorkflow().RunAsync(request, null, CancellationToken.None));
        Assert.AreEqual(0, Directory.GetFileSystemEntries(temp.Path).Length);
    }

    [TestMethod]
    public async Task InputIoFailureIsWrappedWithoutPublishing()
    {
        using var temp = new WorkflowTemporaryDirectory();
        var oldPath = Path.Combine(temp.Path, "old");
        Directory.CreateDirectory(Path.Combine(oldPath, "json"));
        var document = Path.Combine(oldPath, "json", "globals.json");
        File.WriteAllText(document, "{}");
        using var locked = new FileStream(document, FileMode.Open, FileAccess.Read, FileShare.None);
        var request = Request(Path.Combine(temp.Path, "report")) with { OldPath = oldPath };

        var failure = await Assert.ThrowsExceptionAsync<ComparisonInputException>(() =>
            new ComparisonWorkflow().RunAsync(request, null, CancellationToken.None));

        Assert.IsInstanceOfType<IOException>(failure.InnerException);
        Assert.IsFalse(Directory.Exists(request.OutputDirectory));
    }

    [DataTestMethod]
    [DataRow("old")]
    [DataRow("new")]
    [DataRow("ancestor")]
    [DataRow("descendant")]
    public async Task RefusesOutputIntersectingInputs(string location)
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "report"));
        var output = location switch
        {
            "old" => request.OldPath,
            "new" => request.NewPath,
            "ancestor" => Path.GetDirectoryName(request.OldPath)!,
            _ => Path.Combine(request.OldPath, "report"),
        };
        var marker = Path.Combine(request.OldPath, "json", "globals.json");
        var original = File.ReadAllBytes(marker);

        await Assert.ThrowsExceptionAsync<ComparisonOutputException>(() =>
            new ComparisonWorkflow().RunAsync(request with { OutputDirectory = output, Overwrite = true }, null, CancellationToken.None));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(marker));
    }

    [DataTestMethod]
    [DataRow("RTTI Diff Explorer")]
    [DataRow("RTTI Diff Analyzer")]
    public async Task RecognizesBothManifestIdentitiesForOverwrite(string name)
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "report"));
        var workflow = new ComparisonWorkflow();
        await workflow.RunAsync(request, null, CancellationToken.None);
        var manifest = Path.Combine(request.OutputDirectory, "rtti-diff-manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("RTTI Diff Explorer", name, StringComparison.Ordinal));
        var sentinel = Path.Combine(request.OutputDirectory, "obsolete.txt");
        File.WriteAllText(sentinel, "old report");

        await workflow.RunAsync(request with { Overwrite = true }, null, CancellationToken.None);

        Assert.IsFalse(File.Exists(sentinel));
        StringAssert.Contains(File.ReadAllText(manifest), "RTTI Diff Explorer");
    }

    [DataTestMethod]
    [DataRow("not json")]
    [DataRow("{\"schemaVersion\":\"2.0\",\"tool\":{\"name\":\"RTTI Diff Explorer\"},\"artifacts\":[]}")]
    [DataRow("{\"schemaVersion\":\"1.0\",\"tool\":{\"name\":\"Other\"},\"artifacts\":[]}")]
    [DataRow("{\"schemaVersion\":\"1.0\",\"tool\":{\"name\":\"RTTI Diff Explorer\"}}")]
    public async Task RefusesUnrecognizedManifestWithoutChangingDirectory(string manifest)
    {
        using var temp = new WorkflowTemporaryDirectory();
        var request = Request(Path.Combine(temp.Path, "report")) with { Overwrite = true };
        Directory.CreateDirectory(request.OutputDirectory);
        var path = Path.Combine(request.OutputDirectory, "rtti-diff-manifest.json");
        File.WriteAllText(path, manifest);
        await Assert.ThrowsExceptionAsync<ComparisonOutputException>(() =>
            new ComparisonWorkflow().RunAsync(request, null, CancellationToken.None));
        Assert.AreEqual(manifest, File.ReadAllText(path));
    }

    private static ComparisonWorkflowRequest Request(string output) => new(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-old"),
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal-new"), "2.31", "2.5", output,
        new HashSet<ReportFormat> { ReportFormat.Json }, false);

    private sealed class InlineProgress<T>(Action<T> action) : IProgress<T> { public void Report(T value) => action(value); }
    private sealed class WorkflowTemporaryDirectory : IDisposable
    {
        public WorkflowTemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-workflow-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }
        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, true);
    }
}
