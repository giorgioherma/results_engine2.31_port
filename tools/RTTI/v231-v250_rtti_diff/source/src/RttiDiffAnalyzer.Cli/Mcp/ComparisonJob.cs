using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli.Mcp;

public enum JobState
{
    Queued,
    Running,
    Cancelling,
    Succeeded,
    Failed,
    Cancelled,
}

public sealed record McpCompareDumpsRequest(string OldDumpId, string NewDumpId)
{
    public string? OutputName { get; init; }
    public IReadOnlyList<string>? Formats { get; init; }
    public bool Overwrite { get; init; }
}

public sealed record McpJobAccepted(string JobId, JobState State);

public sealed record McpCancelResult(string JobId, bool CancellationRequested);

public sealed record McpJobStatus(string JobId, JobState State, string? CurrentStage,
    IReadOnlyList<string> ProgressStages, string? ReportId, int? TotalChanges, string? ErrorMessage);

internal sealed class ComparisonJob : IDisposable
{
    private readonly object _gate = new();
    private readonly List<string> _progress = new();
    private JobState _state = JobState.Queued;
    private string? _reportId;
    private int? _totalChanges;
    private string? _error;

    public ComparisonJob(string id, CancellationTokenSource cancellation)
    {
        Id = id;
        Cancellation = cancellation;
    }

    public string Id { get; }
    public CancellationTokenSource Cancellation { get; }

    public void Start()
    {
        lock (_gate) _state = JobState.Running;
    }

    public void Progress(ComparisonStage stage)
    {
        lock (_gate)
        {
            var value = stage.ToString();
            if (_progress.Count == 0 || !string.Equals(_progress[^1], value, StringComparison.Ordinal))
                _progress.Add(value);
        }
    }

    public bool RequestCancellation()
    {
        var request = false;
        lock (_gate)
        {
            if (_state is JobState.Succeeded or JobState.Failed or JobState.Cancelled) return false;
            _state = JobState.Cancelling;
            request = true;
        }
        if (request) Cancellation.Cancel();
        return request;
    }

    public void Succeed(string reportId, int totalChanges)
    {
        lock (_gate)
        {
            _state = JobState.Succeeded;
            _reportId = reportId;
            _totalChanges = totalChanges;
        }
    }

    public void Fail(string message)
    {
        lock (_gate)
        {
            _state = JobState.Failed;
            _error = message;
        }
    }

    public void Cancelled()
    {
        lock (_gate) _state = JobState.Cancelled;
    }

    public McpJobStatus Snapshot()
    {
        lock (_gate)
        {
            return new(Id, _state, _progress.LastOrDefault(), _progress.ToArray(), _reportId, _totalChanges, _error);
        }
    }

    public void Dispose() => Cancellation.Dispose();
}
