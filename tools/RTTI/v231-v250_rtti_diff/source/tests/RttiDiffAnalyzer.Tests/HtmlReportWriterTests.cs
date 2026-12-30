using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed partial class HtmlReportWriterTests
{
    [TestMethod]
    public async Task DisplaysExplorerPublicIdentityInBrowserTitleAndMainHeading()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "<title>RTTI Diff Explorer Report</title>");
        StringAssert.Contains(html, "<h1>RTTI Diff Explorer</h1>");
        StringAssert.Contains(html, "--accent: #6f2cff");
        StringAssert.Contains(html, "--radius-card: 12px");
        StringAssert.Contains(html, "outline: 2px solid var(--focus)");
    }

    [TestMethod]
    public async Task UsesCompactScopeDisclaimerAndAmethystStandalonePalette()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "class=\"scope-note\"");
        StringAssert.Contains(html, "Observable RTTI fields only");
        StringAssert.Contains(html, "--bg: #0b0810");
        StringAssert.Contains(html, "--panel: #17111f");
        StringAssert.Contains(html, "--accent: #6f2cff");
    }

    [TestMethod]
    public async Task HtmlKeepsCompatibilityScopeVisibleAndCompact()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "role=\"note\"");
        StringAssert.Contains(html, "Observable RTTI fields only.");
        StringAssert.Contains(html, "does not prove ABI, layout, behavioral, or runtime compatibility");
        StringAssert.Contains(html, "header { padding: 2.5rem 0 1.25rem; }");
        StringAssert.Contains(html, "margin-top: .65rem;");
        StringAssert.Contains(html, "padding: .4rem .65rem;");
        StringAssert.Contains(html, "font-size: .78rem;");
    }

    [TestMethod]
    public async Task EmbedsReportFactsButNeverCompleteSourceDocumentsOrFragments()
    {
        var html = await RenderAsync(ReportTestData.Context());
        using var data = JsonDocument.Parse(ExtractEmbeddedJson(html));

        Assert.IsFalse(data.RootElement.TryGetProperty("sourceDocuments", out _));
        foreach (var change in data.RootElement.GetProperty("changes").EnumerateArray())
        {
            Assert.IsFalse(change.TryGetProperty("fragments", out _));
            Assert.IsFalse(change.TryGetProperty("oldSource", out _));
            Assert.IsFalse(change.TryGetProperty("newSource", out _));
        }
    }

    [TestMethod]
    public async Task EmbedsFactualDomainAnnotationsAndDomainFilterWithoutChangingCanonicalFields()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "id=\"domain-filter\"");
        StringAssert.Contains(html, "dataset.domain");
        using var data = JsonDocument.Parse(ExtractEmbeddedJson(html));
        var domains = data.RootElement.GetProperty("changes")[0].GetProperty("domains");
        Assert.IsTrue(domains.GetArrayLength() > 0);
        Assert.IsFalse(string.IsNullOrWhiteSpace(domains[0].GetProperty("domainId").GetString()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(domains[0].GetProperty("confidence").GetString()));
    }

    [TestMethod]
    public async Task ProducesOneOfflineSelfContainedAndSafelyEncodedDocument()
    {
        const string hostile = "</script><img onerror=alert(1)>&\u2028\u2029";
        var baseContext = ReportTestData.Context();
        var change = baseContext.Changes.Single() with { EntityPath = hostile, Rationale = hostile };
        var context = baseContext with { Changes = [change], Summary = DiffSummary.Create([change]) };

        var html = await RenderAsync(context);

        Assert.IsFalse(html.Contains("http:", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(html.Contains("https:", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(html.Contains("fetch(", StringComparison.Ordinal));
        Assert.IsFalse(ExternalSourceRegex().IsMatch(html));
        Assert.IsFalse(html.Contains(hostile, StringComparison.Ordinal));
        Assert.IsFalse(html.Contains("<img onerror", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(html, "\\u003C/script\\u003E");
        StringAssert.Contains(html, "\\u0026");

        using var data = JsonDocument.Parse(ExtractEmbeddedJson(html));
        Assert.AreEqual(hostile, data.RootElement.GetProperty("changes")[0].GetProperty("entityPath").GetString());
        Assert.AreEqual(hostile, data.RootElement.GetProperty("changes")[0].GetProperty("rationale").GetString());
    }

    [TestMethod]
    public async Task PreservesTemplateMarkerTextInsideRttiDataWithoutRescanningIt()
    {
        const string markers = "{{CSS}} {{DATA}} {{JS}}";
        var baseContext = ReportTestData.Context();
        var change = baseContext.Changes.Single() with
        {
            EntityPath = $"class:{markers}/function:{markers}",
            Rationale = markers,
            Deltas = [new(markers, markers, markers)],
            RelatedCandidates = [markers],
        };
        var context = baseContext with { Changes = [change], Summary = DiffSummary.Create([change]) };

        var html = await RenderAsync(context);
        using var data = JsonDocument.Parse(ExtractEmbeddedJson(html));
        var embedded = data.RootElement.GetProperty("changes")[0];

        Assert.AreEqual(change.EntityPath, embedded.GetProperty("entityPath").GetString());
        Assert.AreEqual(markers, embedded.GetProperty("rationale").GetString());
        Assert.AreEqual(markers, embedded.GetProperty("deltas")[0].GetProperty("field").GetString());
        Assert.AreEqual(markers, embedded.GetProperty("relatedCandidates")[0].GetString());
    }

    [TestMethod]
    public async Task ContainsAccessibleInteractiveReportContract()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "aria-label=\"Search changes\"");
        StringAssert.Contains(html, "id=\"severity-filter\"");
        StringAssert.Contains(html, "id=\"category-filter\"");
        StringAssert.Contains(html, "id=\"change-kind-filter\"");
        StringAssert.Contains(html, "id=\"result-count\"");
        StringAssert.Contains(html, "aria-live=\"polite\"");
        StringAssert.Contains(html, "id=\"summary-cards\"");
        StringAssert.Contains(html, "Before");
        StringAssert.Contains(html, "After");
        StringAssert.Contains(html, "ruleCode");
        StringAssert.Contains(html, "rationale");
        StringAssert.Contains(html, "does not prove ABI, layout, behavioral, or runtime compatibility");
        StringAssert.Contains(html, "stableFragmentId");
        StringAssert.Contains(html, "textContent");
    }

    [TestMethod]
    public async Task ProvidesVisibleAnchorFeedbackAndClickToggleFilters()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "tr:target");
        StringAssert.Contains(html, "class=\"filter-options\"");
        StringAssert.Contains(html, "aria-pressed");
        StringAssert.Contains(html, "toggleFilterSelection");
    }

    [TestMethod]
    public async Task ContainsGroupedWorkspaceAndInspectorContract()
    {
        var html = await RenderAsync(ReportTestData.Context());

        foreach (var id in new[]
        {
            "confidence-filter",
            "view-grouped",
            "view-flat",
            "sort-order",
            "change-workspace",
            "change-groups",
            "change-table",
            "entity-inspector",
            "inspector-summary",
            "inspector-deltas",
            "inspector-copy-feedback",
            "inspector-canonical",
            "inspector-close",
            "inspector-previous",
            "inspector-next",
            "active-filter-count",
            "clear-filters",
            "back-to-filters",
        })
        {
            StringAssert.Contains(html, $"id=\"{id}\"");
        }

        StringAssert.Contains(html, "aria-expanded");
        StringAssert.Contains(html, "aria-current");
        StringAssert.Contains(html, "aria-live=\"polite\"");
        StringAssert.Contains(html, "id=\"inspector-selection-status\"");
        StringAssert.Contains(html, "tabindex=\"-1\"");
        StringAssert.Contains(html, "item.id = stableFragmentId(change.id)");
        StringAssert.Contains(html, "data-owner-path");
        StringAssert.Contains(html, "data-change-id");
        StringAssert.Contains(html, "if (shouldMaterializeOwnerChildren(expanded))");
        StringAssert.Contains(html, "focusOwnerAfterRefresh");
        Assert.IsFalse(html.Contains("setAttribute('role', 'option')", StringComparison.Ordinal));
        StringAssert.Contains(html, "prefers-reduced-motion");
        StringAssert.Contains(html, ".entity-inspector");
        StringAssert.Contains(html, "width: min(1900px, calc(100% - 2rem))");
        StringAssert.Contains(html, "max-height: calc(100vh - 2rem)");
        StringAssert.Contains(html, ".change-group[data-selected-owner=\"true\"]");
        StringAssert.Contains(html, ".group-change[data-selected-change=\"true\"]");
        StringAssert.Contains(html, ".delta-before");
        StringAssert.Contains(html, ".delta-after");
        StringAssert.Contains(html, "<button id=\"back-to-filters\"");
        StringAssert.Contains(html, "@media (forced-colors: active)");
        StringAssert.Contains(html, "@media (max-width: 800px)");
    }

    [TestMethod]
    public async Task ContainsSafeAccessibleCopyActionsAndManualFallback()
    {
        var html = await RenderAsync(ReportTestData.Context());

        StringAssert.Contains(html, "data-copy=\"entity\"");
        StringAssert.Contains(html, "data-copy=\"signature\"");
        StringAssert.Contains(html, "data-copy=\"link\"");
        StringAssert.Contains(html, "id=\"copy-fallback-value\"");
        StringAssert.Contains(html, "for=\"copy-fallback-value\"");
        StringAssert.Contains(html, "readonly");
        StringAssert.Contains(html, "Copy manually");
        StringAssert.Contains(html, "id=\"inspector-copy-feedback\"");
        Assert.IsFalse(html.Contains("execCommand", StringComparison.Ordinal));
        Assert.IsFalse(ExternalSourceRegex().IsMatch(html));
    }

    [TestMethod]
    public async Task EmbedsAllTenThousandChangesInDeterministicOrder()
    {
        var baseContext = ReportTestData.Context();
        var changes = Enumerable.Range(0, 10_000)
            .Reverse()
            .Select(index => baseContext.Changes.Single() with
            {
                Id = $"change-{index:D5}",
                EntityPath = $"class:Example{index:D5}",
            })
            .ToArray();
        var context = baseContext with { Changes = changes, Summary = DiffSummary.Create(changes) };

        var html = await RenderAsync(context);
        using var data = JsonDocument.Parse(ExtractEmbeddedJson(html));
        var embedded = data.RootElement.GetProperty("changes");

        Assert.AreEqual(10_000, embedded.GetArrayLength());
        Assert.AreEqual("class:Example00000", embedded[0].GetProperty("entityPath").GetString());
        Assert.AreEqual("class:Example09999", embedded[9_999].GetProperty("entityPath").GetString());
    }

    private static async Task<string> RenderAsync(ReportContext context)
    {
        await using var stream = new MemoryStream();
        await new HtmlReportWriter().WriteAsync(stream, context, CancellationToken.None);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string ExtractEmbeddedJson(string html)
    {
        const string startMarker = "<script id=\"report-data\" type=\"application/json\">";
        const string endMarker = "</script>";
        var start = html.IndexOf(startMarker, StringComparison.Ordinal);
        Assert.IsTrue(start >= 0);
        start += startMarker.Length;
        var end = html.IndexOf(endMarker, start, StringComparison.Ordinal);
        Assert.IsTrue(end > start);
        return html[start..end];
    }

    [GeneratedRegex("<(script|link)[^>]+(src|href)\\s*=\\s*[\"'](?!#)", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalSourceRegex();
}
