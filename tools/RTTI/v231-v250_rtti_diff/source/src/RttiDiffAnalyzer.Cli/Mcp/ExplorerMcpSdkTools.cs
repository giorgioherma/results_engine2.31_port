using System.ComponentModel;
using ModelContextProtocol.Server;

namespace RttiDiffAnalyzer.Cli.Mcp;

[McpServerToolType]
internal sealed class ExplorerMcpSdkTools(ExplorerMcpTools tools, McpRegistryRefreshGate refreshGate)
{
    [McpServerTool(Name = "get_server_status", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return protocol, application, report-schema, and compatibility-rule versions.")]
    public Task<McpResponse<McpServerStatus>> GetServerStatusAsync(CancellationToken cancellationToken = default) =>
        CurrentAsync(tools.GetServerStatus, cancellationToken);

    [McpServerTool(Name = "list_allowed_folders", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the built-in and user-approved folders currently available to MCP tools.")]
    public Task<McpResponse<IReadOnlyList<McpAllowedFolder>>> ListAllowedFoldersAsync(
        CancellationToken cancellationToken = default) =>
        CurrentAsync(tools.ListAllowedFolders, cancellationToken);

    [McpServerTool(Name = "list_dumps", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List registered compatible RTTI dump candidates using bounded deterministic pages.")]
    public Task<McpResponse<McpPage<McpDumpItem>>> ListDumpsAsync(
        [Description("Page size from 1 to 100; defaults to 25.")] int? pageSize = null,
        [Description("Opaque continuation cursor returned by the preceding page.")] string? cursor = null,
        CancellationToken cancellationToken = default) =>
        CurrentAsync(() => tools.ListDumps(pageSize, cursor), cancellationToken);

    [McpServerTool(Name = "validate_dump", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Validate one registered RTTI dump and return its safe identity and entity counts.")]
    public Task<McpResponse<McpDumpValidation>> ValidateDumpAsync(
        [Description("Opaque dump ID returned by list_dumps.")] string dumpId,
        CancellationToken cancellationToken) =>
        CurrentAsync(() => tools.ValidateDumpAsync(dumpId, cancellationToken), cancellationToken);

    [McpServerTool(Name = "list_reports", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List registered report sets and their integrity state using bounded deterministic pages.")]
    public Task<McpResponse<McpPage<McpReportItem>>> ListReportsAsync(
        [Description("Page size from 1 to 100; defaults to 25.")] int? pageSize = null,
        [Description("Opaque continuation cursor returned by the preceding page.")] string? cursor = null,
        CancellationToken cancellationToken = default) =>
        CurrentAsync(() => tools.ListReports(pageSize, cursor), cancellationToken);

    [McpServerTool(Name = "get_report_summary", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return compact totals, safe source identities, and affected domains for one report.")]
    public Task<McpResponse<McpReportSummary>> GetReportSummaryAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        CancellationToken cancellationToken) =>
        CurrentAsync(() => tools.GetReportSummaryAsync(reportId, cancellationToken), cancellationToken);

    [McpServerTool(Name = "search_changes", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Search and filter report changes server-side, returning a bounded deterministic page.")]
    public Task<McpResponse<McpPage<McpChangeItem>>> SearchChangesAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("Optional factual text search.")] string? text = null,
        [Description("Optional severity names.")] string[]? severities = null,
        [Description("Optional entity-kind names.")] string[]? entityKinds = null,
        [Description("Optional change-kind names.")] string[]? changeKinds = null,
        [Description("Optional confidence names.")] string[]? confidences = null,
        [Description("Optional factual domains: Combat, Cyberware, Player, UI, Vehicles, or Unknown.")] string[]? domains = null,
        [Description("Page size from 1 to 100; defaults to 25.")] int? pageSize = null,
        [Description("Opaque continuation cursor returned by the preceding page.")] string? cursor = null,
        CancellationToken cancellationToken = default) => CurrentAsync(() => tools.SearchChangesAsync(new(reportId)
        {
            Text = text,
            Severities = severities,
            EntityKinds = entityKinds,
            ChangeKinds = changeKinds,
            Confidences = confidences,
            Domains = domains,
            PageSize = pageSize,
            Cursor = cursor,
        }, cancellationToken), cancellationToken);

    [McpServerTool(Name = "list_affected_owners", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List compact affected owner summaries with bounded deterministic pages and factual distributions.")]
    public Task<McpResponse<McpPage<McpAffectedOwner>>> ListAffectedOwnersAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("Optional severity names.")] string[]? severities = null,
        [Description("Optional factual domains: Combat, Cyberware, Player, UI, Vehicles, or Unknown.")] string[]? domains = null,
        [Description("Page size from 1 to 100; defaults to 25.")] int? pageSize = null,
        [Description("Opaque continuation cursor returned by the preceding page.")] string? cursor = null,
        CancellationToken cancellationToken = default) => CurrentAsync(() => tools.ListAffectedOwnersAsync(new(reportId)
        {
            Severities = severities,
            Domains = domains,
            PageSize = pageSize,
            Cursor = cursor,
        }, cancellationToken), cancellationToken);

    [McpServerTool(Name = "get_change_details", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return one stable change with factual deltas, evidence, and bounded annotations.")]
    public Task<McpResponse<McpChangeDetails>> GetChangeDetailsAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("Stable change ID returned by search_changes.")] string changeId,
        CancellationToken cancellationToken) =>
        CurrentAsync(() => tools.GetChangeDetailsAsync(reportId, changeId, cancellationToken), cancellationToken);

    [McpServerTool(Name = "get_entity_context", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return bounded changes and relations associated with one report entity path.")]
    public Task<McpResponse<McpPage<McpChangeItem>>> GetEntityContextAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("Exact entity path or owner prefix from the report.")] string entityPath,
        [Description("Page size from 1 to 100; defaults to 25.")] int? pageSize = null,
        [Description("Opaque continuation cursor returned by the preceding page.")] string? cursor = null,
        CancellationToken cancellationToken = default) => CurrentAsync(() => tools.GetEntityContextAsync(new(reportId, entityPath)
        {
            PageSize = pageSize,
            Cursor = cursor,
        }, cancellationToken), cancellationToken);

    [McpServerTool(Name = "get_source_fragments", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return fingerprint-verified bounded Old/New source fragments for one report change.")]
    public Task<McpResponse<McpSourceFragments>> GetSourceFragmentsAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("Stable change ID returned by search_changes.")] string changeId,
        CancellationToken cancellationToken) =>
        CurrentAsync(() => tools.GetSourceFragmentsAsync(new(reportId, changeId), cancellationToken), cancellationToken);

    [McpServerTool(Name = "compare_dumps", ReadOnly = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Start one cancellable comparison job using two registered dumps and a safe report name.")]
    public Task<McpResponse<McpJobAccepted>> CompareDumpsAsync(
        [Description("Opaque old dump ID returned by list_dumps.")] string oldDumpId,
        [Description("Opaque new dump ID returned by list_dumps.")] string newDumpId,
        [Description("Optional safe report directory name, never a path.")] string? outputName = null,
        [Description("Optional subset of Json, Markdown, and Html.")] string[]? formats = null,
        [Description("Allow replacement only when the destination is a recognized Explorer report.")] bool overwrite = false,
        CancellationToken cancellationToken = default) => CurrentAsync(() => tools.CompareDumps(new(oldDumpId, newDumpId)
        {
            OutputName = outputName,
            Formats = formats,
            Overwrite = overwrite,
        }, cancellationToken), cancellationToken);

    [McpServerTool(Name = "get_job_status", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Return bounded progress and terminal metadata for one process-lifetime comparison job.")]
    public Task<McpResponse<McpJobStatus>> GetJobStatusAsync(
        [Description("Opaque job ID returned by compare_dumps.")] string jobId,
        CancellationToken cancellationToken = default) =>
        CurrentAsync(() => tools.GetJobStatus(jobId), cancellationToken);

    [McpServerTool(Name = "cancel_job", ReadOnly = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Request cooperative cancellation for one active comparison job.")]
    public Task<McpResponse<McpCancelResult>> CancelJobAsync(
        [Description("Opaque job ID returned by compare_dumps.")] string jobId,
        CancellationToken cancellationToken = default) =>
        CurrentAsync(() => tools.CancelJob(jobId), cancellationToken);

    [McpServerTool(Name = "export_context_pack", ReadOnly = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Write an explicit bounded context pack for selected report changes under Reports.")]
    public Task<McpResponse<McpExportedArtifact>> ExportContextPackAsync(
        [Description("Opaque report ID returned by list_reports.")] string reportId,
        [Description("One to 100 stable change IDs.")] string[] changeIds,
        [Description("Optional safe JSON file name, never a path.")] string? fileName = null,
        CancellationToken cancellationToken = default) => CurrentAsync(() => tools.ExportContextPackAsync(new(reportId, changeIds)
        {
            FileName = fileName,
        }, cancellationToken), cancellationToken);

    private async Task<T> CurrentAsync<T>(Func<T> action, CancellationToken cancellationToken)
    {
        await refreshGate.EnsureCurrentAsync(cancellationToken).ConfigureAwait(false);
        return action();
    }

    private async Task<T> CurrentAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await refreshGate.EnsureCurrentAsync(cancellationToken).ConfigureAwait(false);
        return await action().ConfigureAwait(false);
    }
}
