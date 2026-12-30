using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using RttiDiffAnalyzer.Classification;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Navigation;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed class ExplorerMcpTools
{
    public const string ContractVersion = "1.1";
    public const int DefaultPageSize = 25;
    public const int MaximumPageSize = 100;
    private const int MaximumDetailItems = 100;

    private static readonly IReadOnlyList<McpToolDefinition> ToolDefinitions = Array.AsReadOnly(new[]
    {
        Definition("get_server_status", "Return protocol, application, report-schema, and compatibility-rule versions.", """
            {"type":"object","properties":{},"additionalProperties":false}
            """),
        Definition("list_allowed_folders", "List the built-in and user-approved folders currently available to MCP tools.", """
            {"type":"object","properties":{},"additionalProperties":false}
            """),
        Definition("list_dumps", "List registered compatible RTTI dump candidates using bounded deterministic pages.", PagingSchema),
        Definition("validate_dump", "Validate one registered RTTI dump and return its safe identity and entity counts.", """
            {"type":"object","properties":{"dumpId":{"type":"string","minLength":1}},"required":["dumpId"],"additionalProperties":false}
            """),
        Definition("list_reports", "List registered report sets and their integrity state using bounded deterministic pages.", PagingSchema),
        Definition("get_report_summary", "Return compact totals, safe source identities, and affected domains for one report.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1}},"required":["reportId"],"additionalProperties":false}
            """),
        Definition("search_changes", "Search and filter report changes server-side, returning a bounded deterministic page.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"text":{"type":"string"},"severities":{"type":"array","items":{"type":"string"}},"entityKinds":{"type":"array","items":{"type":"string"}},"changeKinds":{"type":"array","items":{"type":"string"}},"confidences":{"type":"array","items":{"type":"string"}},"domains":{"type":"array","items":{"type":"string"}},"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"required":["reportId"],"additionalProperties":false}
            """),
        Definition("list_affected_owners", "List compact affected owner summaries with bounded deterministic pages and factual distributions.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"severities":{"type":"array","items":{"type":"string"}},"domains":{"type":"array","items":{"type":"string"}},"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"required":["reportId"],"additionalProperties":false}
            """),
        Definition("get_change_details", "Return one stable change with factual deltas, evidence, and bounded annotations.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"changeId":{"type":"string","minLength":1}},"required":["reportId","changeId"],"additionalProperties":false}
            """),
        Definition("get_entity_context", "Return bounded changes and relations associated with one report entity path.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"entityPath":{"type":"string","minLength":1},"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"required":["reportId","entityPath"],"additionalProperties":false}
            """),
        Definition("get_source_fragments", "Return fingerprint-verified bounded Old/New source fragments for one report change.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"changeId":{"type":"string","minLength":1}},"required":["reportId","changeId"],"additionalProperties":false}
            """),
        Definition("compare_dumps", "Start one cancellable comparison job using two registered dumps and a safe report name.", """
            {"type":"object","properties":{"oldDumpId":{"type":"string","minLength":1},"newDumpId":{"type":"string","minLength":1},"outputName":{"type":"string","maxLength":120},"formats":{"type":"array","items":{"type":"string","enum":["Json","Markdown","Html"]}},"overwrite":{"type":"boolean"}},"required":["oldDumpId","newDumpId"],"additionalProperties":false}
            """, false),
        Definition("get_job_status", "Return bounded progress and terminal metadata for one process-lifetime comparison job.", """
            {"type":"object","properties":{"jobId":{"type":"string","minLength":1}},"required":["jobId"],"additionalProperties":false}
            """),
        Definition("cancel_job", "Request cooperative cancellation for one active comparison job.", """
            {"type":"object","properties":{"jobId":{"type":"string","minLength":1}},"required":["jobId"],"additionalProperties":false}
            """, false),
        Definition("export_context_pack", "Write an explicit bounded context pack for selected report changes under Reports.", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"changeIds":{"type":"array","minItems":1,"maxItems":100,"items":{"type":"string","minLength":1}},"fileName":{"type":"string","maxLength":120}},"required":["reportId","changeIds"],"additionalProperties":false}
            """, false),
    });

    private const string PagingSchema = """
        {"type":"object","properties":{"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"additionalProperties":false}
        """;

    private readonly McpRegistryService _registry;
    private readonly ISourceValidationService _sourceValidation;
    private readonly CanonicalReportReader _reportReader;
    private readonly ComparisonJobManager? _jobs;
    private readonly string? _reportsRoot;
    private readonly ContextPackWriter _contextWriter;
    private readonly ContextEvidenceBuilder _evidenceBuilder;
    private readonly VerifiedSourceEvidenceService _evidenceService;

    public ExplorerMcpTools(McpRegistryService registry, ISourceValidationService? sourceValidation = null,
        CanonicalReportReader? reportReader = null, ComparisonJobManager? jobs = null, string? reportsRoot = null,
        ContextPackWriter? contextWriter = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _sourceValidation = sourceValidation ?? new SourceValidationService();
        _reportReader = reportReader ?? new CanonicalReportReader();
        _jobs = jobs;
        _reportsRoot = string.IsNullOrWhiteSpace(reportsRoot)
            ? null
            : Path.TrimEndingDirectorySeparator(Path.GetFullPath(reportsRoot));
        _contextWriter = contextWriter ?? new ContextPackWriter();
        _evidenceBuilder = new ContextEvidenceBuilder();
        _evidenceService = new VerifiedSourceEvidenceService(DumpReadLimits.Default);
    }

    public static IReadOnlyList<McpToolDefinition> Definitions => ToolDefinitions;

    public McpResponse<McpServerStatus> GetServerStatus()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        return McpResponse<McpServerStatus>.Success(new(ContractVersion, ToolInfo.ProductName, version,
            ToolInfo.ReportSchemaVersion, CompatibilityRules.RuleSetVersion, "stdio"));
    }

    public McpResponse<IReadOnlyList<McpAllowedFolder>> ListAllowedFolders() =>
        McpResponse<IReadOnlyList<McpAllowedFolder>>.Success(_registry.AllowedRoots
            .Select(item => new McpAllowedFolder(item.Path, item.Kind)).ToArray());

    public McpResponse<McpPage<McpDumpItem>> ListDumps(int? pageSize, string? cursor)
    {
        var items = _registry.Dumps.Select(item => new McpDumpItem(
            item.Id, item.DisplayName, item.SourceKind.ToString(), item.Fingerprint)).ToArray();
        return Page(items, pageSize, cursor, "dumps:" + Digest(string.Join('|', items.Select(item => item.Id))));
    }

    public async Task<McpResponse<McpDumpValidation>> ValidateDumpAsync(string dumpId, CancellationToken cancellationToken)
    {
        var resolution = _registry.ResolveDump(dumpId);
        if (resolution.Kind == McpPathResolutionKind.AccessDenied)
            return AccessDenied<McpDumpValidation>("dump", resolution.RequiredDirectory!);
        if (resolution.Kind != McpPathResolutionKind.Found) return NotFound<McpDumpValidation>("dump");
        var path = resolution.Path!;
        var validation = await _sourceValidation.ValidateAsync(path, null, cancellationToken).ConfigureAwait(false);
        if (!validation.IsValid || validation.Identity is null || validation.Counts is null)
            return McpResponse<McpDumpValidation>.Failure(McpErrorCodes.SourceInvalid, "The registered dump failed validation.");
        return McpResponse<McpDumpValidation>.Success(new(true, Identity(validation.Identity), new(
            validation.Counts.Classes, validation.Counts.Enums, validation.Counts.Bitfields,
            validation.Counts.GlobalFunctions)));
    }

    public McpResponse<McpPage<McpReportItem>> ListReports(int? pageSize, string? cursor)
    {
        var items = _registry.Reports.Select(item => new McpReportItem(
            item.Id, item.DisplayName, item.Integrity.ToString(), item.Fingerprint)).ToArray();
        return Page(items, pageSize, cursor, "reports:" + Digest(string.Join('|', items.Select(item => item.Id))));
    }

    public async Task<McpResponse<McpReportSummary>> GetReportSummaryAsync(string reportId,
        CancellationToken cancellationToken)
    {
        var reportResult = await ReadReportAsync(reportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null) return McpResponse<McpReportSummary>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        var report = reportResult.Data!;
        var domains = report.Changes.SelectMany(DomainClassifier.Classify)
            .GroupBy(item => item.DomainId, StringComparer.Ordinal)
            .Select(group => new McpDomainCount(group.Key, group.Count()))
            .OrderByDescending(item => item.Count).ThenBy(item => item.DomainId, StringComparer.Ordinal).ToArray();
        return McpResponse<McpReportSummary>.Success(new(report.Summary.Total, Identity(report.OldSource),
            Identity(report.NewSource), Counts(report.Summary.BySeverity), Counts(report.Summary.ByEntityKind),
            Counts(report.Summary.ByChangeKind), domains));
    }

    public async Task<McpResponse<McpPage<McpChangeItem>>> SearchChangesAsync(McpSearchChangesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reportResult = await ReadReportAsync(request.ReportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpPage<McpChangeItem>>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        if (!TryEnums<ChangeSeverity>(request.Severities, out var severities) ||
            !TryEnums<RttiEntityKind>(request.EntityKinds, out var entityKinds) ||
            !TryEnums<ChangeKind>(request.ChangeKinds, out var changeKinds) ||
            !TryEnums<ChangeConfidence>(request.Confidences, out var confidences) ||
            !TryDomains(request.Domains, out var domains))
            return McpResponse<McpPage<McpChangeItem>>.Failure(McpErrorCodes.InvalidRequest,
                "One or more filter values are unsupported.");
        var report = reportResult.Data!;
        var matches = SearchAll(report, new ReportQuery
        {
            Text = request.Text,
            Severities = severities,
            EntityKinds = entityKinds,
            ChangeKinds = changeKinds,
            Confidences = confidences,
            PageSize = MaximumPageSize,
        }).Where(change => MatchesDomains(change, domains)).Select(ChangeItem).ToArray();
        return Page(matches, request.PageSize, request.Cursor, SearchScope(request, matches));
    }

    public async Task<McpResponse<McpPage<McpAffectedOwner>>> ListAffectedOwnersAsync(
        McpAffectedOwnersRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reportResult = await ReadReportAsync(request.ReportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpPage<McpAffectedOwner>>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        if (!TryEnums<ChangeSeverity>(request.Severities, out var severities) ||
            !TryDomains(request.Domains, out var domains))
            return McpResponse<McpPage<McpAffectedOwner>>.Failure(McpErrorCodes.InvalidRequest,
                "One or more filter values are unsupported.");

        var changes = reportResult.Data!.Changes.Where(change =>
            (severities is null || severities.Count == 0 || severities.Contains(change.Severity)) &&
            MatchesDomains(change, domains));
        var owners = changes.GroupBy(change => ExploreOwnerPath.From(change.EntityPath), StringComparer.Ordinal)
            .Select(group => new McpAffectedOwner(
                SafeText(group.Key),
                group.Count(),
                ExploreSeverity.Highest(group.Select(change => change.Severity)).ToString(),
                Counts(group.GroupBy(change => change.EntityKind).ToDictionary(item => item.Key, item => item.Count())),
                Counts(group.GroupBy(change => change.Confidence).ToDictionary(item => item.Key, item => item.Count())),
                group.SelectMany(DomainClassifier.Classify)
                    .GroupBy(annotation => annotation.DomainId, StringComparer.Ordinal)
                    .Select(item => new McpDomainCount(item.Key, item.Count()))
                    .OrderByDescending(item => item.Count).ThenBy(item => item.DomainId, StringComparer.Ordinal).ToArray()))
            .OrderBy(item => ExploreSeverity.Rank(Enum.Parse<ChangeSeverity>(item.HighestSeverity)))
            .ThenBy(item => item.OwnerPath, StringComparer.Ordinal)
            .ToArray();
        var scope = $"owners:{request.ReportId}:{FilterValues(request.Severities)}:{FilterValues(request.Domains)}:" +
            Digest(string.Join('|', owners.Select(owner => owner.OwnerPath)));
        return Page(owners, request.PageSize, request.Cursor, scope);
    }

    public async Task<McpResponse<McpChangeDetails>> GetChangeDetailsAsync(string reportId, string changeId,
        CancellationToken cancellationToken)
    {
        var reportResult = await ReadReportAsync(reportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpChangeDetails>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        var change = reportResult.Data!.Changes.FirstOrDefault(item => string.Equals(item.Id, changeId, StringComparison.Ordinal));
        if (change is null) return NotFound<McpChangeDetails>("change");
        var deltas = change.Deltas.Take(MaximumDetailItems).Select(item => new McpDelta(item.Field, item.OldValue, item.NewValue)).ToArray();
        var related = change.RelatedCandidates.Take(MaximumDetailItems).ToArray();
        var annotations = DomainClassifier.Classify(change).Take(MaximumDetailItems).Select(Annotation).ToArray();
        var truncated = deltas.Length < change.Deltas.Count || related.Length < change.RelatedCandidates.Count;
        return McpResponse<McpChangeDetails>.Success(new(change.Id, change.EntityPath, change.EntityKind.ToString(),
            change.ChangeKind.ToString(), change.Severity.ToString(), change.Confidence.ToString(), change.RuleCode,
            change.Rationale, deltas, related, annotations, truncated));
    }

    public async Task<McpResponse<McpPage<McpChangeItem>>> GetEntityContextAsync(McpEntityContextRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.EntityPath))
            return McpResponse<McpPage<McpChangeItem>>.Failure(McpErrorCodes.InvalidRequest, "Entity path is required.");
        var reportResult = await ReadReportAsync(request.ReportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpPage<McpChangeItem>>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        var prefix = request.EntityPath.Trim();
        var changes = reportResult.Data!.Changes.Where(item =>
            string.Equals(item.EntityPath, prefix, StringComparison.OrdinalIgnoreCase) ||
            item.EntityPath.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase) ||
            item.RelatedCandidates.Contains(prefix, StringComparer.OrdinalIgnoreCase))
            .Select(ChangeItem).ToArray();
        return Page(changes, request.PageSize, request.Cursor, $"entity:{request.ReportId}:{prefix.ToUpperInvariant()}");
    }

    public async Task<McpResponse<McpSourceFragments>> GetSourceFragmentsAsync(
        McpSourceFragmentsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reportResult = await ReadReportAsync(request.ReportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpSourceFragments>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        var report = reportResult.Data!;
        var change = report.Changes.FirstOrDefault(item => string.Equals(item.Id, request.ChangeId, StringComparison.Ordinal));
        if (change is null) return NotFound<McpSourceFragments>("change");

        var old = await ResolveFragmentAsync(report, change, SourceEvidenceSide.Old, cancellationToken).ConfigureAwait(false);
        var @new = await ResolveFragmentAsync(report, change, SourceEvidenceSide.New, cancellationToken).ConfigureAwait(false);
        return McpResponse<McpSourceFragments>.Success(new(change.Id, SafeText(change.RuleCode),
            DomainClassifier.Classify(change).Take(MaximumDetailItems).Select(Annotation).ToArray(),
            Fragment(old), Fragment(@new)));
    }

    public McpResponse<McpJobAccepted> CompareDumps(McpCompareDumpsRequest request,
        CancellationToken clientCancellation) => _jobs is null
        ? McpResponse<McpJobAccepted>.Failure(McpErrorCodes.WriteUnavailable, "Comparison jobs are unavailable in this host.")
        : _jobs.StartComparison(request, clientCancellation);

    public McpResponse<McpJobStatus> GetJobStatus(string jobId) => _jobs is null
        ? McpResponse<McpJobStatus>.Failure(McpErrorCodes.WriteUnavailable, "Comparison jobs are unavailable in this host.")
        : _jobs.GetJobStatus(jobId);

    public McpResponse<McpCancelResult> CancelJob(string jobId) => _jobs is null
        ? McpResponse<McpCancelResult>.Failure(McpErrorCodes.WriteUnavailable, "Comparison jobs are unavailable in this host.")
        : _jobs.CancelJob(jobId);

    public async Task<McpResponse<McpExportedArtifact>> ExportContextPackAsync(McpExportContextRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_reportsRoot is null)
            return McpResponse<McpExportedArtifact>.Failure(McpErrorCodes.WriteUnavailable,
                "Context export is unavailable in this host.");
        if (!TryContextFileName(request.FileName, out var fileName))
            return McpResponse<McpExportedArtifact>.Failure(McpErrorCodes.InvalidRequest,
                "Context file name must be a safe JSON file name, not a path.");
        var reportResult = await ReadReportAsync(request.ReportId, cancellationToken).ConfigureAwait(false);
        if (reportResult.Error is not null)
            return McpResponse<McpExportedArtifact>.Failure(reportResult.Error.Code, reportResult.Error.Message);
        var directory = Path.Combine(_reportsRoot, "Context Packs");
        var destination = Path.Combine(directory, fileName);
        if (File.Exists(destination) || Directory.Exists(destination))
            return McpResponse<McpExportedArtifact>.Failure(McpErrorCodes.OutputExists,
                "A context artifact with that name already exists.");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".{fileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var selection = await _evidenceBuilder.BuildAsync(reportResult.Data!, request.ChangeIds,
                    (change, side, token) => ResolveFragmentAsync(reportResult.Data!, change, side, token),
                    cancellationToken).ConfigureAwait(false);
                await _contextWriter.WriteAsync(reportResult.Data!, selection, stream,
                    cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            File.Move(temporary, destination, overwrite: false);
            return McpResponse<McpExportedArtifact>.Success(new(fileName, new FileInfo(destination).Length));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException
                                           or ArgumentException or KeyNotFoundException)
        {
            return McpResponse<McpExportedArtifact>.Failure(McpErrorCodes.InvalidRequest,
                "The context pack request could not be exported.");
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    private async Task<McpResponse<CanonicalReport>> ReadReportAsync(string reportId, CancellationToken cancellationToken)
    {
        var resolution = _registry.ResolveReport(reportId);
        if (resolution.Kind == McpPathResolutionKind.AccessDenied)
            return AccessDenied<CanonicalReport>("report", resolution.RequiredDirectory!);
        if (resolution.Kind != McpPathResolutionKind.Found) return NotFound<CanonicalReport>("report");
        var path = resolution.Path!;
        try
        {
            return McpResponse<CanonicalReport>.Success(await _reportReader.ReadAsync(path, cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return McpResponse<CanonicalReport>.Failure(McpErrorCodes.ReportInvalid,
                "The registered report is invalid or unavailable.");
        }
    }

    private Task<VerifiedSourceFragment> ResolveFragmentAsync(CanonicalReport report, ClassifiedChange change,
        SourceEvidenceSide side, CancellationToken cancellationToken)
    {
        var expected = side == SourceEvidenceSide.Old ? report.OldSource : report.NewSource;
        IReadOnlyList<string> candidates = _registry.TryResolveDumpFingerprint(expected.ContentHash, out var path)
            ? [path]
            : Array.Empty<string>();
        return _evidenceService.ResolveFragmentAsync(new(expected, change, side, candidates, null),
            ContextPackWriter.MaximumFragmentBytes, cancellationToken);
    }

    private static McpSourceFragmentSide Fragment(VerifiedSourceFragment fragment)
    {
        var limitations = fragment.Limitations.Select(SafeText).ToList();
        var content = fragment.Content;
        var emittedBytes = fragment.EmittedByteCount;
        var truncated = fragment.Truncated;
        if (content is not null && ContainsAbsolutePath(content))
        {
            content = "[redacted-absolute-path]";
            emittedBytes = Encoding.UTF8.GetByteCount(content);
            truncated = true;
            limitations.Add("Absolute path-like source content was redacted.");
        }
        return new(fragment.State.ToString(), SafeNullable(fragment.LogicalPath), fragment.Range is null ? null : new(
                fragment.Range.JsonPointer, fragment.Range.StartLine, fragment.Range.StartColumn,
                fragment.Range.EndLine, fragment.Range.EndColumn),
            content, fragment.OriginalByteCount, emittedBytes, truncated, limitations);
    }

    private static string SafeText(string value) => ContainsAbsolutePath(value) ? "[redacted-absolute-path]" : value;
    private static string? SafeNullable(string? value) => value is null ? null : SafeText(value);

    private static bool ContainsAbsolutePath(string value)
    {
        if (value.Contains(@"\\", StringComparison.Ordinal) ||
            value.Contains("file://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/", StringComparison.Ordinal) || value.Contains(" /", StringComparison.Ordinal)) return true;
        for (var index = 0; index + 2 < value.Length; index++)
            if (char.IsAsciiLetter(value[index]) && value[index + 1] == ':' && value[index + 2] is '\\' or '/') return true;
        return false;
    }

    private static McpResponse<McpPage<T>> Page<T>(IReadOnlyList<T> items, int? requestedSize, string? cursor, string scope)
    {
        var size = NormalizePageSize(requestedSize);
        if (!TryReadCursor(cursor, scope, size, items.Count, out var offset))
            return McpResponse<McpPage<T>>.Failure(McpErrorCodes.InvalidCursor, "The continuation cursor is invalid or stale.");
        var page = items.Skip(offset).Take(size).ToArray();
        var nextOffset = offset + page.Length;
        var next = nextOffset < items.Count ? CreateCursor(scope, size, nextOffset) : null;
        return McpResponse<McpPage<T>>.Success(new(page, items.Count, next is not null, next));
    }

    private static int NormalizePageSize(int? size) => Math.Clamp(size ?? DefaultPageSize, 1, MaximumPageSize);

    private static string CreateCursor(string scope, int size, int offset)
    {
        var payload = $"1:{Digest(scope)}:{size.ToString(CultureInfo.InvariantCulture)}:{offset.ToString(CultureInfo.InvariantCulture)}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{payload}:{Digest(payload)}"));
    }

    private static bool TryReadCursor(string? cursor, string scope, int size, int total, out int offset)
    {
        offset = 0;
        if (cursor is null) return true;
        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var parts = decoded.Split(':');
            if (parts.Length != 5 || parts[0] != "1" || parts[1] != Digest(scope) ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var cursorSize) || cursorSize != size ||
                !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out offset) ||
                offset <= 0 || offset >= total || offset % size != 0 ||
                parts[4] != Digest(string.Join(':', parts.Take(4))) ||
                cursor != Convert.ToBase64String(Encoding.UTF8.GetBytes(decoded)))
            {
                offset = 0;
                return false;
            }
            return true;
        }
        catch (FormatException)
        {
            offset = 0;
            return false;
        }
    }

    private static string Digest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static bool TryContextFileName(string? requested, out string fileName)
    {
        fileName = string.IsNullOrWhiteSpace(requested)
            ? $"context-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json"
            : requested.Trim();
        return fileName.Length is >= 6 and <= 120 && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
            !Path.IsPathRooted(fileName) && string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) &&
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !fileName.EndsWith(' ') && !fileName.EndsWith('.');
    }

    private static McpChangeItem ChangeItem(ClassifiedChange change) => new(change.Id, change.EntityPath,
        change.EntityKind.ToString(), change.ChangeKind.ToString(), change.Severity.ToString(), change.Confidence.ToString(),
        DomainClassifier.Classify(change).Select(item => item.DomainId).ToArray());

    private static McpAnnotation Annotation(DomainAnnotation annotation) => new(annotation.DomainId,
        annotation.Confidence.ToString(), annotation.RuleId, annotation.Evidence);

    private static McpSourceIdentity Identity(InputIdentity identity) => new(identity.DisplayName,
        identity.DeclaredLabel, identity.LabelVerified, identity.SourceKind.ToString(), identity.ContainerHash,
        identity.ContentHash, identity.AdapterSchemaVersion);

    private static IReadOnlyList<McpCount> Counts<T>(IReadOnlyDictionary<T, int> counts) where T : notnull =>
        counts.OrderBy(item => item.Key?.ToString(), StringComparer.Ordinal)
            .Select(item => new McpCount(item.Key!.ToString()!, item.Value)).ToArray();

    private static IReadOnlyList<ClassifiedChange> SearchAll(CanonicalReport report, ReportQuery query)
    {
        var matches = new List<ClassifiedChange>();
        string? cursor = null;
        do
        {
            var page = report.Search(query with { Cursor = cursor });
            if (page.Error is not null) throw new InvalidOperationException(page.Error);
            matches.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        return matches;
    }

    private static bool MatchesDomains(ClassifiedChange change, IReadOnlyCollection<string>? domains) =>
        domains is null || domains.Count == 0 || DomainClassifier.Classify(change).Any(annotation =>
            domains.Contains(annotation.DomainId, StringComparer.OrdinalIgnoreCase));

    private static string SearchScope(McpSearchChangesRequest request, IReadOnlyList<McpChangeItem> matches) =>
        $"changes:{request.ReportId}:{request.Text?.Trim().ToUpperInvariant()}:" +
        $"{FilterValues(request.Severities)}:{FilterValues(request.EntityKinds)}:{FilterValues(request.ChangeKinds)}:" +
        $"{FilterValues(request.Confidences)}:{FilterValues(request.Domains)}:" +
        Digest(string.Join('|', matches.Select(change => change.Id)));

    private static string FilterValues(IReadOnlyList<string>? values) => values is null
        ? string.Empty
        : string.Join(',', values.Select(value => value.Trim().ToUpperInvariant()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static bool TryDomains(IReadOnlyList<string>? values, out IReadOnlyCollection<string>? parsed)
    {
        if (values is null || values.Count == 0)
        {
            parsed = null;
            return true;
        }
        var result = new List<string>();
        foreach (var value in values)
        {
            var domain = DomainRulePack.DomainIds.SingleOrDefault(item =>
                string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
            if (domain is null)
            {
                parsed = null;
                return false;
            }
            if (!result.Contains(domain, StringComparer.Ordinal)) result.Add(domain);
        }
        parsed = result;
        return true;
    }

    private static bool TryEnums<T>(IReadOnlyList<string>? values, out IReadOnlyCollection<T>? parsed) where T : struct, Enum
    {
        if (values is null || values.Count == 0)
        {
            parsed = null;
            return true;
        }
        var result = new List<T>();
        foreach (var value in values)
        {
            var name = Enum.GetNames<T>().SingleOrDefault(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
            if (name is null || !Enum.TryParse<T>(name, out var item))
            {
                parsed = null;
                return false;
            }
            if (!result.Contains(item)) result.Add(item);
        }
        parsed = result;
        return true;
    }

    private static McpResponse<T> NotFound<T>(string kind) =>
        McpResponse<T>.Failure(McpErrorCodes.ObjectNotFound, $"The registered {kind} ID was not found.");

    private static McpResponse<T> AccessDenied<T>(string kind, string requiredDirectory) =>
        McpResponse<T>.Failure(McpErrorCodes.AccessDenied,
            $"Access to the registered {kind} was revoked. Ask the user to approve this minimal directory in Settings > Add allowed folder…: {requiredDirectory}");

    private static McpToolDefinition Definition(string name, string description, string inputSchema, bool readOnly = true) =>
        new(name, description, readOnly, inputSchema);
}
