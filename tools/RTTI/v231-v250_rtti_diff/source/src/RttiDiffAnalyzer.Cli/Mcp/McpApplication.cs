using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli.Mcp;

public interface IMcpApplication
{
    Task<int> RunAsync(Stream input, Stream output, TextWriter diagnostics, CancellationToken cancellationToken);
}

public sealed class McpApplication : IMcpApplication
{
    public const string TestDataRootEnvironmentVariable = "RTTI_DIFF_EXPLORER_DATA_ROOT";
    public const string ServerInstructions = "Start with get_server_status, list_allowed_folders, list_dumps, list_reports, and get_report_summary. Use search_changes before requesting details, then get_source_fragments only for selected changes that need verified Old/New evidence. Results are bounded and paged; reuse opaque IDs and continuation cursors. Never invent filesystem paths. If access is missing, ask the user to approve the minimal required directory in Settings > Add allowed folder…; MCP tools cannot change permissions. Comparisons run as cancellable jobs: call compare_dumps, then poll get_job_status. Write-producing tools create only reports or context packs under configured Reports roots; no deletion tool exists.";

    private readonly ApplicationPaths? _paths;
    private readonly GuiSettings? _settings;

    public McpApplication(ApplicationPaths? paths = null, GuiSettings? settings = null)
    {
        _paths = paths;
        _settings = settings;
    }

    public async Task<int> RunAsync(Stream input, Stream output, TextWriter diagnostics, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(diagnostics);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = _paths ?? ResolvePaths();
        paths.EnsureManagedFolders();
        var settings = _settings ?? (await new GuiSettingsStore().LoadAsync(paths.Settings, cancellationToken,
            upgradeSchema: false).ConfigureAwait(false)).Settings;
        var registry = await McpRegistryService.DiscoverAsync(paths, settings, cancellationToken).ConfigureAwait(false);
        var refreshGate = new McpRegistryRefreshGate(paths, settings, registry);
        using var jobs = new ComparisonJobManager(new ComparisonWorkflow(), registry, paths.Reports, cancellationToken);
        var tools = new ExplorerMcpTools(registry, jobs: jobs, reportsRoot: paths.Reports);
        var adapter = new ExplorerMcpSdkTools(tools, refreshGate);
        var collection = new McpServerPrimitiveCollection<McpServerTool>(StringComparer.Ordinal);
        foreach (var method in typeof(ExplorerMcpSdkTools).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                     .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null))
        {
            collection.Add(McpServerTool.Create(method, adapter));
        }
        var version = typeof(McpApplication).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        var options = new McpServerOptions
        {
            ServerInfo = new Implementation { Name = "rtti-diff-explorer", Title = ToolInfo.ProductName, Version = version },
            ServerInstructions = ServerInstructions,
            ToolCollection = collection,
        };
        await diagnostics.WriteLineAsync($"{ToolInfo.ProductName} MCP stdio server starting with {collection.Count} tools.")
            .ConfigureAwait(false);
        await diagnostics.FlushAsync(cancellationToken).ConfigureAwait(false);
        await using var transport = new StreamServerTransport(new CallerOwnedStream(input), new CallerOwnedStream(output),
            "rtti-diff-explorer", NullLoggerFactory.Instance);
        await using var server = McpServer.Create(transport, options, NullLoggerFactory.Instance, serviceProvider: null);
        try
        {
            await server.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await diagnostics.WriteLineAsync($"{ToolInfo.ProductName} MCP stdio server stopped by cancellation.")
                .ConfigureAwait(false);
        }
        return 0;
    }

    private static ApplicationPaths ResolvePaths()
    {
        var overrideRoot = Environment.GetEnvironmentVariable(TestDataRootEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(overrideRoot))
            return ApplicationPaths.Resolve(new EnvironmentKnownFolderProvider());
        var root = Path.GetFullPath(overrideRoot);
        return new(root, Path.Combine(root, "Dumps"), Path.Combine(root, "Reports"),
            Path.Combine(root, "settings.json"), Path.Combine(root, "Logs"));
    }

    private sealed class CallerOwnedStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.WriteAsync(buffer, cancellationToken);
        protected override void Dispose(bool disposing) { }
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
