using System.Security;

namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public sealed record ReportRemovalCandidate(string DirectoryPath, string DisplayName);

public sealed record ReportRemovalValidation(
    bool IsValid,
    string? CanonicalDirectory,
    string? ErrorMessage);

public enum ReportRecycleOutcome
{
    Removed,
    Cancelled,
    Failed,
}

public sealed record ReportRecycleResult(ReportRecycleOutcome Outcome, string? ErrorMessage = null);

public interface IReportRecycleBin
{
    Task<ReportRecycleResult> RecycleAsync(string directoryPath, CancellationToken cancellationToken);
}

public sealed class ManagedReportRemovalGuard
{
    public ReportRemovalValidation Validate(string reportsRoot, string reportDirectory)
    {
        if (string.IsNullOrWhiteSpace(reportsRoot) || string.IsNullOrWhiteSpace(reportDirectory))
            return Invalid("The managed Reports folder and selected report folder are required.");

        try
        {
            var canonicalRoot = Normalize(reportsRoot);
            var canonicalTarget = Normalize(reportDirectory);

            if (!Directory.Exists(canonicalRoot))
                return Invalid("The managed Reports folder is unavailable.");
            if (!Directory.Exists(canonicalTarget))
                return Invalid("The selected report folder no longer exists.");
            if (string.Equals(canonicalRoot, canonicalTarget, StringComparison.OrdinalIgnoreCase))
                return Invalid("The managed Reports folder itself cannot be removed.");

            var parent = Directory.GetParent(canonicalTarget)?.FullName;
            if (parent is null || !string.Equals(Normalize(parent), canonicalRoot, StringComparison.OrdinalIgnoreCase))
                return Invalid("Only a direct child of the managed Reports folder can be removed.");

            if (ContainsReparsePoint(canonicalTarget))
                return Invalid("The selected report path contains a symbolic link or junction and cannot be removed safely.");

            return new(true, canonicalTarget, null);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException
                                               or IOException or UnauthorizedAccessException or SecurityException)
        {
            return Invalid($"The selected report path cannot be validated safely: {exception.Message}");
        }
    }

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool ContainsReparsePoint(string path)
    {
        for (var current = new DirectoryInfo(path); current is not null; current = current.Parent)
        {
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) return true;
        }

        return false;
    }

    private static ReportRemovalValidation Invalid(string message) => new(false, null, message);
}
