using System.Text.Json;
using System.Text.Json.Serialization;

namespace RttiDiffAnalyzer.Cli.Gui;

public sealed record GuiSettingsLoadResult(GuiSettings Settings, string? Warning);

public sealed class GuiSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IApplicationFileSystem _fileSystem;

    public GuiSettingsStore(IApplicationFileSystem? fileSystem = null)
    {
        _fileSystem = fileSystem ?? new ApplicationFileSystem();
    }

    public async Task<GuiSettingsLoadResult> LoadAsync(string path, CancellationToken cancellationToken,
        bool upgradeSchema = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!_fileSystem.FileExists(path)) return new(GuiSettings.Default, null);

        try
        {
            var json = await _fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            var settings = JsonSerializer.Deserialize<GuiSettings>(json, JsonOptions);
            if (settings is null)
            {
                return new(GuiSettings.Default, "Settings file is empty or invalid; defaults were restored.");
            }
            if (settings.SchemaVersion is < 1 or > GuiSettings.CurrentSchemaVersion)
            {
                return new(GuiSettings.Default,
                    $"Unsupported settings schema {settings.SchemaVersion}; defaults were restored.");
            }
            string? warning = null;
            if (!string.IsNullOrWhiteSpace(settings.CustomDumpsRoot))
            {
                try
                {
                    _ = Path.TrimEndingDirectorySeparator(Path.GetFullPath(settings.CustomDumpsRoot.Trim()));
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    warning = $"The configured dump library path is invalid and was ignored: {exception.Message}";
                }
            }

            var normalized = settings.Normalize();
            if (settings.SchemaVersion < GuiSettings.CurrentSchemaVersion && upgradeSchema)
            {
                try
                {
                    await SaveAsync(path, normalized, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    return new(normalized, $"Settings were loaded, but the schema upgrade could not be saved: {exception.Message}");
                }
            }
            return new(normalized, warning);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return new(GuiSettings.Default, $"Unable to load settings; defaults were restored: {exception.Message}");
        }
    }

    public async Task SaveAsync(string path, GuiSettings settings, CancellationToken cancellationToken,
        bool overwrite = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) _fileSystem.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory ?? string.Empty, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var json = JsonSerializer.Serialize(settings.Normalize(), JsonOptions);
            await _fileSystem.WriteAllTextAsync(temporaryPath, json, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _fileSystem.MoveFile(temporaryPath, path, overwrite);
        }
        finally
        {
            _fileSystem.DeleteFile(temporaryPath);
        }
    }
}
