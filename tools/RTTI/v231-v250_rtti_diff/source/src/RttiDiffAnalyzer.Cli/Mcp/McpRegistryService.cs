using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed record McpRegisteredDump(
    string Id,
    string DisplayName,
    RttiDiffAnalyzer.Model.DumpSourceKind SourceKind,
    string Fingerprint);

public sealed record McpRegisteredReport(
    string Id,
    string DisplayName,
    ReportIntegrityState Integrity,
    string Fingerprint);

public enum McpPathResolutionKind
{
    Found,
    NotFound,
    AccessDenied,
}

public sealed record McpPathResolution(McpPathResolutionKind Kind, string? Path = null,
    string? RequiredDirectory = null);

public sealed class McpRegistryService
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly object _gate = new();
    private AllowedRootRegistry _allowedRoots;
    private Dictionary<string, DumpRegistration> _dumps = new(StringComparer.Ordinal);
    private Dictionary<string, ReportRegistration> _reports = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DumpRegistration> _knownDumps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReportRegistration> _knownReports = new(StringComparer.Ordinal);

    public McpRegistryService(AllowedRootRegistry allowedRoots)
    {
        _allowedRoots = allowedRoots ?? throw new ArgumentNullException(nameof(allowedRoots));
    }

    public static async Task<McpRegistryService> DiscoverAsync(ApplicationPaths paths, GuiSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(settings);
        var service = new McpRegistryService(AllowedRootRegistry.Create(paths, settings));
        await service.ReloadAsync(paths, settings, cancellationToken).ConfigureAwait(false);
        return service;
    }

    public async Task ReloadAsync(ApplicationPaths paths, GuiSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(settings);
        var candidate = new McpRegistryService(AllowedRootRegistry.Create(paths, settings));
        await DiscoverIntoAsync(candidate, paths, settings, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            foreach (var item in _dumps) _knownDumps[item.Key] = item.Value;
            foreach (var item in _reports) _knownReports[item.Key] = item.Value;
            foreach (var item in candidate._dumps) _knownDumps[item.Key] = item.Value;
            foreach (var item in candidate._reports) _knownReports[item.Key] = item.Value;
            _allowedRoots = candidate._allowedRoots;
            _dumps = new(candidate._dumps, StringComparer.Ordinal);
            _reports = new(candidate._reports, StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<AllowedRootDescriptor> AllowedRoots
    {
        get
        {
            lock (_gate) return _allowedRoots.Roots.ToArray();
        }
    }

    private static async Task DiscoverIntoAsync(McpRegistryService service, ApplicationPaths paths,
        GuiSettings settings, CancellationToken cancellationToken)
    {
        var additionalRoots = settings.AdditionalAllowedRoots ?? Array.Empty<string>();
        var dumpRoots = new[] { paths.Dumps }.Concat(additionalRoots)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(PathComparer)
            .ToArray();
        var reportRoots = new[] { paths.Reports }.Concat(additionalRoots)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(PathComparer)
            .ToArray();
        var validator = new SourceValidationService();
        foreach (var root in dumpRoots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!service._allowedRoots.TryResolveExistingPath(root, out var safeRoot) || !Directory.Exists(safeRoot))
                continue;
            var directValidation = await validator.ValidateAsync(safeRoot, null, cancellationToken).ConfigureAwait(false);
            if (directValidation.IsValid && directValidation.Identity is not null)
            {
                service.RegisterDump(new DumpCandidate(
                    safeRoot,
                    Path.GetFileName(Path.TrimEndingDirectorySeparator(safeRoot)),
                    RttiDiffAnalyzer.Model.DumpSourceKind.Directory,
                    0,
                    DumpCandidateState.Valid,
                    null), directValidation.Identity.ContentHash);
                continue;
            }
            IReadOnlyList<DumpCandidate> dumps;
            try
            {
                dumps = await DumpLibrary.ScanAsync(safeRoot, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                dumps = Array.Empty<DumpCandidate>();
            }
            foreach (var dump in dumps.Where(item => item.State == DumpCandidateState.Valid))
            {
                if (!service._allowedRoots.TryResolveExistingPath(dump.Path, out _)) continue;
                var validation = await validator.ValidateAsync(dump.Path, null, cancellationToken).ConfigureAwait(false);
                if (validation.IsValid && validation.Identity is not null)
                    service.RegisterDump(dump, validation.Identity.ContentHash);
            }

        }
        foreach (var root in reportRoots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!service._allowedRoots.TryResolveExistingPath(root, out var safeRoot) || !Directory.Exists(safeRoot))
                continue;
            if (File.Exists(Path.Combine(safeRoot, ReportCatalog.ManifestFileName)))
            {
                var direct = await ReportCatalog.InspectAsync(safeRoot, cancellationToken).ConfigureAwait(false);
                service.RegisterReport(direct, ReportFingerprint(direct));
                continue;
            }
            IReadOnlyList<ReportDescriptor> reports;
            try
            {
                reports = await ReportCatalog.ScanAsync(safeRoot, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                reports = Array.Empty<ReportDescriptor>();
            }
            foreach (var report in reports)
            {
                if (!service._allowedRoots.TryResolveExistingPath(report.DirectoryPath, out _)) continue;
                service.RegisterReport(report, ReportFingerprint(report));
            }
        }
    }

    public IReadOnlyList<McpRegisteredDump> Dumps
    {
        get
        {
            lock (_gate)
                return _dumps.Values.Select(item => item.Public)
                    .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
        }
    }

    public IReadOnlyList<McpRegisteredReport> Reports
    {
        get
        {
            lock (_gate)
                return _reports.Values.Select(item => item.Public)
                    .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
        }
    }

    public string RegisterDump(DumpCandidate candidate, string contentFingerprint)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.State != DumpCandidateState.Valid)
            throw new InvalidOperationException("Only validated dump candidates can be registered.");
        var id = McpObjectId.Create("dump", contentFingerprint);
        lock (_gate)
        {
            if (!_allowedRoots.TryResolveExistingPath(candidate.Path, out var path))
                throw new InvalidOperationException("Dump candidate is unavailable or outside the allowed roots.");
            var registration = new DumpRegistration(
                new(id, candidate.DisplayName, candidate.SourceKind, NormalizeFingerprint(contentFingerprint)), path);
            KeepDeterministic(_dumps, id, registration, item => item.Path);
            KeepDeterministic(_knownDumps, id, registration, item => item.Path);
        }
        return id;
    }

    public string RegisterReport(ReportDescriptor report, string reportFingerprint)
    {
        ArgumentNullException.ThrowIfNull(report);
        var id = McpObjectId.Create("report", reportFingerprint);
        lock (_gate)
        {
            if (!_allowedRoots.TryResolveExistingPath(report.DirectoryPath, out var path) || !Directory.Exists(path))
                throw new InvalidOperationException("Report is unavailable or outside the allowed roots.");
            var registration = new ReportRegistration(
                new(id, report.DisplayName, report.State, NormalizeFingerprint(reportFingerprint)), path);
            KeepDeterministic(_reports, id, registration, item => item.Path);
            KeepDeterministic(_knownReports, id, registration, item => item.Path);
        }
        return id;
    }

    public string RegisterReport(ReportDescriptor report) => RegisterReport(report, ReportFingerprint(report));

    public McpPathResolution ResolveDump(string id) =>
        Resolve(_dumps, _knownDumps, id, item => item.Path);

    public McpPathResolution ResolveReport(string id) =>
        Resolve(_reports, _knownReports, id, item => item.Path);

    public bool TryResolveDump(string id, out string path) => TryResolve(ResolveDump(id), out path);

    public bool TryResolveDumpFingerprint(string contentFingerprint, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(contentFingerprint)) return false;
        return TryResolveDump(McpObjectId.Create("dump", contentFingerprint), out path);
    }

    public bool TryResolveReport(string id, out string path) => TryResolve(ResolveReport(id), out path);

    private McpPathResolution Resolve<T>(IReadOnlyDictionary<string, T> registrations,
        IReadOnlyDictionary<string, T> knownRegistrations, string id, Func<T, string> pathSelector)
    {
        if (string.IsNullOrWhiteSpace(id) || Path.IsPathRooted(id))
            return new(McpPathResolutionKind.NotFound);
        T? current;
        T? known;
        AllowedRootRegistry allowedRoots;
        lock (_gate)
        {
            registrations.TryGetValue(id, out current);
            knownRegistrations.TryGetValue(id, out known);
            allowedRoots = _allowedRoots;
        }
        if (current is not null && allowedRoots.TryResolveExistingPath(pathSelector(current), out var path))
            return new(McpPathResolutionKind.Found, path);
        if (known is null) return new(McpPathResolutionKind.NotFound);
        var knownPath = pathSelector(known);
        if (allowedRoots.ContainsPath(knownPath)) return new(McpPathResolutionKind.NotFound);
        return new(McpPathResolutionKind.AccessDenied, RequiredDirectory: MinimalRequiredDirectory(knownPath));
    }

    private static bool TryResolve(McpPathResolution resolution, out string path)
    {
        path = resolution.Kind == McpPathResolutionKind.Found ? resolution.Path! : string.Empty;
        return resolution.Kind == McpPathResolutionKind.Found;
    }

    private static string MinimalRequiredDirectory(string path) => Directory.Exists(path)
        ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))
        : Path.GetDirectoryName(Path.GetFullPath(path)) ?? Path.GetFullPath(path);

    private static void KeepDeterministic<T>(Dictionary<string, T> registrations, string id, T candidate,
        Func<T, string> pathSelector)
    {
        if (!registrations.TryGetValue(id, out var current) ||
            PathComparer.Compare(pathSelector(candidate), pathSelector(current)) < 0)
        {
            registrations[id] = candidate;
        }
    }

    private static string NormalizeFingerprint(string fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        return fingerprint.Trim().ToUpperInvariant();
    }

    private static string ReportFingerprint(ReportDescriptor report) => string.Join('|',
        report.State,
        report.Tool?.Name,
        report.Tool?.Version,
        report.Tool?.RuleSetVersion,
        report.OldSource?.ContentHash,
        report.NewSource?.ContentHash,
        report.GeneratedAtUtc?.ToUniversalTime().ToString("O"),
        report.DisplayName);

    private sealed record DumpRegistration(McpRegisteredDump Public, string Path);
    private sealed record ReportRegistration(McpRegisteredReport Public, string Path);
}
