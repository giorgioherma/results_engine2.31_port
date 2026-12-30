using System.Text;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class MarkdownReportWriterTests
{
    [TestMethod]
    public async Task RendersSourcesLimitationsSummaryAndDetailedChanges()
    {
        var baseContext = ReportTestData.Context();
        var change = baseContext.Changes.Single() with
        {
            EntityPath = "class:Weird*[x]/property:value|pipe",
            Rationale = "Review *carefully*.",
        };
        var context = baseContext with
        {
            Changes = [change],
            Summary = DiffSummary.Create([change]),
            SelectedFormats = new HashSet<ReportFormat> { ReportFormat.Markdown, ReportFormat.Json, ReportFormat.Html },
        };

        var markdown = await RenderAsync(context);

        StringAssert.Contains(markdown, "2.31");
        StringAssert.Contains(markdown, "old-content");
        StringAssert.Contains(markdown, "2.5");
        StringAssert.Contains(markdown, "new-content");
        StringAssert.Contains(markdown, "does not prove ABI, layout, behavioral, or runtime compatibility");
        StringAssert.Contains(markdown, "| Breaking | 1 |");
        StringAssert.Contains(markdown, "| Property | 1 |");
        StringAssert.Contains(markdown, "| Modified | 1 |");
        StringAssert.Contains(markdown, "PROPERTY\\_TYPE\\_CHANGED");
        StringAssert.Contains(markdown, "before");
        StringAssert.Contains(markdown, "after");
        StringAssert.Contains(markdown, "class:Weird\\*\\[x\\]/property:value\\|pipe");
        StringAssert.Contains(markdown, "Review \\*carefully\\*.");
        StringAssert.Contains(markdown, "[JSON report](rtti-diff-report.json)");
        StringAssert.Contains(markdown, "[HTML report](rtti-diff-report.html)");
    }

    [TestMethod]
    public async Task LimitsEachSeverityToTwoHundredDetailsWithoutChangingCanonicalData()
    {
        var baseContext = ReportTestData.Context();
        var changes = Enumerable.Range(0, 205)
            .Select(index => baseContext.Changes.Single() with
            {
                Id = $"change-{index:D3}",
                EntityPath = $"class:Example{index:D3}",
                Severity = ChangeSeverity.Compatible,
            })
            .ToArray();
        var context = baseContext with
        {
            Changes = changes,
            Summary = DiffSummary.Create(changes),
            SelectedFormats = new HashSet<ReportFormat> { ReportFormat.Markdown },
        };

        var markdown = await RenderAsync(context);

        Assert.AreEqual(205, context.Changes.Count);
        Assert.AreEqual(200, markdown.Split("#### class:Example", StringSplitOptions.None).Length - 1);
        StringAssert.Contains(markdown, "5 additional Compatible changes omitted");
        StringAssert.Contains(markdown, "Re-run with `--format all`");
        Assert.IsFalse(markdown.Contains("rtti-diff-report.json", StringComparison.Ordinal));
        Assert.IsFalse(markdown.Contains("rtti-diff-report.html", StringComparison.Ordinal));
    }

    private static async Task<string> RenderAsync(ReportContext context)
    {
        await using var stream = new MemoryStream();
        await new MarkdownReportWriter().WriteAsync(stream, context, CancellationToken.None);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
