using System.Security.Cryptography;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed class ComparisonJobManager : IDisposable
{
    private readonly object _gate = new();
    private readonly IComparisonWorkflow _workflow;
    private readonly McpRegistryService _registry;
    private readonly string _reportsRoot;
    private readonly CancellationToken _serverCancellation;
    private readonly Dictionary<string, ComparisonJob> _jobs = new(StringComparer.Ordinal);
    private string? _activeJobId;
    private bool _disposed;

    public ComparisonJobManager(IComparisonWorkflow workflow, McpRegistryService registry, string reportsRoot,
        CancellationToken serverCancellation)
    {
        _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsRoot);
        _reportsRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(reportsRoot));
        _serverCancellation = serverCancellation;
    }

    public McpResponse<McpJobAccepted> StartComparison(McpCompareDumpsRequest request,
        CancellationToken clientCancellation)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!_registry.TryResolveDump(request.OldDumpId, out var oldPath) ||
            !_registry.TryResolveDump(request.NewDumpId, out var newPath))
            return McpResponse<McpJobAccepted>.Failure(McpErrorCodes.ObjectNotFound,
                "One or more registered dump IDs were not found.");
        if (string.Equals(request.OldDumpId, request.NewDumpId, StringComparison.Ordinal))
            return McpResponse<McpJobAccepted>.Failure(McpErrorCodes.InvalidRequest,
                "Old and new dump IDs must be different.");
        if (!TryFormats(request.Formats, out var formats))
            return McpResponse<McpJobAccepted>.Failure(McpErrorCodes.InvalidRequest,
                "One or more report formats are unsupported.");

        var id = "job_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        if (!TryOutputPath(request.OutputName, id, out var outputPath))
            return McpResponse<McpJobAccepted>.Failure(McpErrorCodes.InvalidRequest,
                "Output name must be a safe Windows directory name, not a path.");
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_serverCancellation, clientCancellation);
        var job = new ComparisonJob(id, cancellation);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_activeJobId is not null)
            {
                cancellation.Dispose();
                return McpResponse<McpJobAccepted>.Failure(McpErrorCodes.JobAlreadyRunning,
                    "Another comparison job is already active.");
            }
            _jobs.Add(id, job);
            _activeJobId = id;
        }
        var workflowRequest = new ComparisonWorkflowRequest(oldPath, newPath, null, null, outputPath, formats,
            request.Overwrite);
        _ = RunAsync(job, workflowRequest);
        return McpResponse<McpJobAccepted>.Success(new(id, job.Snapshot().State));
    }

    public McpResponse<McpJobStatus> GetJobStatus(string jobId)
    {
        lock (_gate)
        {
            return _jobs.TryGetValue(jobId, out var job)
                ? McpResponse<McpJobStatus>.Success(job.Snapshot())
                : McpResponse<McpJobStatus>.Failure(McpErrorCodes.JobNotFound, "The comparison job ID was not found.");
        }
    }

    public McpResponse<McpCancelResult> CancelJob(string jobId)
    {
        ComparisonJob? job;
        lock (_gate)
        {
            if (!_jobs.TryGetValue(jobId, out job))
                return McpResponse<McpCancelResult>.Failure(McpErrorCodes.JobNotFound,
                    "The comparison job ID was not found.");
        }
        return McpResponse<McpCancelResult>.Success(new(jobId, job.RequestCancellation()));
    }

    private async Task RunAsync(ComparisonJob job, ComparisonWorkflowRequest request)
    {
        job.Start();
        try
        {
            var result = await _workflow.RunAsync(request, new InlineProgress(job.Progress),
                job.Cancellation.Token).ConfigureAwait(false);
            job.Cancellation.Token.ThrowIfCancellationRequested();
            var descriptor = (await ReportCatalog.ScanAsync(_reportsRoot, job.Cancellation.Token).ConfigureAwait(false))
                .SingleOrDefault(item => string.Equals(Path.GetFullPath(item.DirectoryPath),
                    Path.GetFullPath(result.OutputDirectory), PathComparison));
            if (descriptor is null || descriptor.State != ReportIntegrityState.Valid)
                throw new InvalidDataException("Published report could not be cataloged.");
            var reportId = _registry.RegisterReport(descriptor);
            job.Succeed(reportId, result.Summary.Total);
        }
        catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
        {
            job.Cancelled();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException
                                           or ComparisonInputException or ComparisonOutputException or InvalidOperationException)
        {
            job.Fail(exception switch
            {
                ComparisonInputException => "Comparison input was invalid or unavailable.",
                ComparisonOutputException => "Comparison output was rejected or unavailable.",
                _ => "Comparison failed before a valid report could be registered.",
            });
        }
        finally
        {
            lock (_gate)
            {
                if (string.Equals(_activeJobId, job.Id, StringComparison.Ordinal)) _activeJobId = null;
            }
        }
    }

    private bool TryOutputPath(string? outputName, string jobId, out string path)
    {
        var name = string.IsNullOrWhiteSpace(outputName)
            ? $"comparison-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{jobId[^8..]}"
            : outputName.Trim();
        path = string.Empty;
        if (name.Length is < 1 or > 120 || name is "." or ".." || Path.IsPathRooted(name) ||
            !string.Equals(Path.GetFileName(name), name, StringComparison.Ordinal) ||
            name.EndsWith(' ') || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            IsReservedWindowsName(name))
            return false;
        path = Path.Combine(_reportsRoot, name);
        return true;
    }

    private static bool IsReservedWindowsName(string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem is null) return false;
        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("NUL", StringComparison.OrdinalIgnoreCase)) return true;
        return stem.Length == 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
            stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && stem[3] is >= '1' and <= '9';
    }

    private static bool TryFormats(IReadOnlyList<string>? values, out IReadOnlySet<ReportFormat> formats)
    {
        if (values is null || values.Count == 0)
        {
            formats = new HashSet<ReportFormat>(Enum.GetValues<ReportFormat>());
            return true;
        }
        var result = new HashSet<ReportFormat>();
        foreach (var value in values)
        {
            var name = Enum.GetNames<ReportFormat>().SingleOrDefault(item =>
                string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
            if (name is null || !Enum.TryParse<ReportFormat>(name, out var format))
            {
                formats = new HashSet<ReportFormat>();
                return false;
            }
            result.Add(format);
        }
        formats = result;
        return true;
    }

    private static StringComparison PathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    public void Dispose()
    {
        ComparisonJob[] jobs;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            jobs = _jobs.Values.ToArray();
        }
        foreach (var job in jobs) job.RequestCancellation();
        foreach (var job in jobs.Where(item => item.Snapshot().State is
                     JobState.Succeeded or JobState.Failed or JobState.Cancelled)) job.Dispose();
    }

    private sealed class InlineProgress(Action<ComparisonStage> target) : IProgress<ComparisonStage>
    {
        public void Report(ComparisonStage value) => target(value);
    }
}
