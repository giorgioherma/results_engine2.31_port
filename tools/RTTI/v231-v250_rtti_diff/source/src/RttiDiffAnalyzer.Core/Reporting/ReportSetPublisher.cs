using System.Security.Cryptography;

namespace RttiDiffAnalyzer.Reporting;

public interface IReportFileOperations
{
    bool DirectoryExists(string path);

    void CreateDirectory(string path);

    void DeleteDirectory(string path, bool recursive);

    void MoveDirectory(string source, string destination);
}

public sealed class ReportSetPublisher
{
    private readonly IReportFileOperations _operations;

    public ReportSetPublisher(IReportFileOperations operations)
    {
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    }

    public static Task PublishAsync(
        string outputDirectory,
        bool overwrite,
        IReadOnlyList<IReportWriter> reportWriters,
        ManifestWriter manifestWriter,
        ReportContext context,
        CancellationToken cancellationToken) =>
        new ReportSetPublisher(new PhysicalReportFileOperations()).PublishWithOperationsAsync(
            outputDirectory, overwrite, reportWriters, manifestWriter, context, cancellationToken);

    public async Task PublishWithOperationsAsync(
        string outputDirectory,
        bool overwrite,
        IReadOnlyList<IReportWriter> reportWriters,
        ManifestWriter manifestWriter,
        ReportContext context,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(reportWriters);
        ArgumentNullException.ThrowIfNull(manifestWriter);
        ArgumentNullException.ThrowIfNull(context);

        var destination = Path.GetFullPath(outputDirectory);
        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrEmpty(parent) || string.Equals(destination, Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("The report output must be a non-root directory.");
        }

        ValidateWriters(reportWriters, manifestWriter.FileName);
        if (_operations.DirectoryExists(destination) && !overwrite)
        {
            throw new IOException($"Output directory already exists: {destination}");
        }

        _operations.CreateDirectory(parent);
        var leaf = Path.GetFileName(destination);
        var transaction = Guid.NewGuid().ToString("N");
        var staging = Path.Combine(parent, $"{leaf}.staging-{transaction}");
        var backup = Path.Combine(parent, $"{leaf}.backup-{transaction}");
        var backupCreated = false;

        try
        {
            _operations.CreateDirectory(staging);
            var artifacts = new List<OutputArtifact>(reportWriters.Count);
            foreach (var reportWriter in reportWriters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = Path.Combine(staging, reportWriter.FileName);
                await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, true))
                {
                    await reportWriter.WriteAsync(stream, context, cancellationToken).ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                artifacts.Add(await CreateArtifactAsync(path, reportWriter.FileName, cancellationToken).ConfigureAwait(false));
            }

            var manifestPath = Path.Combine(staging, manifestWriter.FileName);
            await using (var manifestStream = new FileStream(manifestPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, true))
            {
                await manifestWriter.WriteAsync(manifestStream, context, artifacts, cancellationToken).ConfigureAwait(false);
                await manifestStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            if (_operations.DirectoryExists(destination))
            {
                _operations.MoveDirectory(destination, backup);
                backupCreated = true;
            }

            _operations.MoveDirectory(staging, destination);
            if (backupCreated)
            {
                _operations.DeleteDirectory(backup, true);
                backupCreated = false;
            }
        }
        catch
        {
            if (_operations.DirectoryExists(staging))
            {
                _operations.DeleteDirectory(staging, true);
            }

            if (backupCreated && !_operations.DirectoryExists(destination) && _operations.DirectoryExists(backup))
            {
                _operations.MoveDirectory(backup, destination);
                backupCreated = false;
            }

            throw;
        }
        finally
        {
            if (_operations.DirectoryExists(staging))
            {
                _operations.DeleteDirectory(staging, true);
            }

            if (backupCreated && _operations.DirectoryExists(backup) && _operations.DirectoryExists(destination))
            {
                _operations.DeleteDirectory(backup, true);
            }
        }
    }

    private static void ValidateWriters(IReadOnlyList<IReportWriter> writers, string manifestFileName)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { manifestFileName };
        foreach (var writer in writers)
        {
            if (string.IsNullOrWhiteSpace(writer.FileName) ||
                !string.Equals(Path.GetFileName(writer.FileName), writer.FileName, StringComparison.Ordinal) ||
                !names.Add(writer.FileName))
            {
                throw new IOException($"Unsafe or duplicate report file name: {writer.FileName}");
            }
        }
    }

    private static async Task<OutputArtifact> CreateArtifactAsync(string path, string fileName, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
        using var hash = SHA256.Create();
        var digest = await hash.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return new(fileName, stream.Length, Convert.ToHexString(digest).ToLowerInvariant());
    }

    private sealed class PhysicalReportFileOperations : IReportFileOperations
    {
        public bool DirectoryExists(string path) => Directory.Exists(path);

        public void CreateDirectory(string path) => Directory.CreateDirectory(path);

        public void DeleteDirectory(string path, bool recursive) => Directory.Delete(path, recursive);

        public void MoveDirectory(string source, string destination) => Directory.Move(source, destination);
    }
}
