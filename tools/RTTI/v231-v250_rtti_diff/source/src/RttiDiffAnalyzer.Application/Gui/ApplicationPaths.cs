namespace RttiDiffAnalyzer.Cli.Gui;

public interface IKnownFolderProvider
{
    string GetFolderPath(Environment.SpecialFolder folder);
}

public interface IApplicationFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    bool DirectoryHasEntries(string path);

    void CreateDirectory(string path);

    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken);

    Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken);

    void MoveFile(string source, string destination, bool overwrite);

    void DeleteFile(string path);
}

public sealed class ApplicationPathException : Exception
{
    public ApplicationPathException(string message, string? path = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Path = path;
    }

    public string? Path { get; }
}

public sealed record ApplicationPaths(
    string DataRoot,
    string Dumps,
    string Reports,
    string Settings,
    string Logs)
{
    public string? LegacyDataRoot { get; init; }

    public string? LegacyDumps => LegacyDataRoot is null ? null : Path.Combine(LegacyDataRoot, "Dumps");

    public string? LegacyReports => LegacyDataRoot is null ? null : Path.Combine(LegacyDataRoot, "Reports");

    public string? LegacySettings { get; init; }

    public string? LegacyLogs { get; init; }

    public static ApplicationPaths Resolve(IKnownFolderProvider knownFolders)
    {
        ArgumentNullException.ThrowIfNull(knownFolders);
        var documents = ResolveKnownFolder(knownFolders, Environment.SpecialFolder.MyDocuments);
        var localAppData = ResolveKnownFolder(knownFolders, Environment.SpecialFolder.LocalApplicationData);
        var dataRoot = Path.Combine(documents, "DShadow", "RTTI Diff Explorer");
        var localRoot = Path.Combine(localAppData, "DShadow", "RTTI Diff Explorer");
        var legacyLocalRoot = Path.Combine(localAppData, "DShadow", "RTTI Diff Analyzer");
        return new(
            dataRoot,
            Path.Combine(dataRoot, "Dumps"),
            Path.Combine(dataRoot, "Reports"),
            Path.Combine(localRoot, "settings.json"),
            Path.Combine(localRoot, "Logs"))
        {
            LegacyDataRoot = Path.Combine(documents, "DShadow", "RTTI Diff Analyzer"),
            LegacySettings = Path.Combine(legacyLocalRoot, "settings.json"),
            LegacyLogs = Path.Combine(legacyLocalRoot, "Logs"),
        };
    }

    public void EnsureManagedFolders(IApplicationFileSystem? fileSystem = null)
    {
        fileSystem ??= new ApplicationFileSystem();
        foreach (var path in new[] { DataRoot, Dumps, Reports })
        {
            try
            {
                fileSystem.CreateDirectory(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new ApplicationPathException($"Unable to create managed folder '{path}': {exception.Message}", path, exception);
            }
        }
    }

    private static string ResolveKnownFolder(IKnownFolderProvider provider, Environment.SpecialFolder folder)
    {
        var value = provider.GetFolderPath(folder);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ApplicationPathException($"Windows known folder '{folder}' is unavailable.");
        }

        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ApplicationPathException($"Windows known folder '{folder}' is invalid: {exception.Message}", value, exception);
        }
    }
}

public sealed class EnvironmentKnownFolderProvider : IKnownFolderProvider
{
    public string GetFolderPath(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
}

public sealed class ApplicationFileSystem : IApplicationFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool DirectoryHasEntries(string path) =>
        Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
        File.ReadAllTextAsync(path, cancellationToken);

    public Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(path, contents, cancellationToken);

    public void MoveFile(string source, string destination, bool overwrite) => File.Move(source, destination, overwrite);

    public void DeleteFile(string path) => File.Delete(path);
}
