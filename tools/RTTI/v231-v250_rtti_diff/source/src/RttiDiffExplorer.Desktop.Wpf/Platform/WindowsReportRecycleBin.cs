using System.IO;
using Microsoft.VisualBasic.FileIO;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

internal interface IWindowsRecycleBinOperations
{
    void SendDirectory(string directoryPath);
}

internal sealed class VisualBasicRecycleBinOperations : IWindowsRecycleBinOperations
{
    public void SendDirectory(string directoryPath) => FileSystem.DeleteDirectory(
        directoryPath,
        UIOption.OnlyErrorDialogs,
        RecycleOption.SendToRecycleBin,
        UICancelOption.ThrowException);
}

public sealed class WindowsReportRecycleBin : IReportRecycleBin
{
    private readonly IWindowsRecycleBinOperations _operations;

    public WindowsReportRecycleBin() : this(new VisualBasicRecycleBinOperations())
    {
    }

    internal WindowsReportRecycleBin(IWindowsRecycleBinOperations operations)
    {
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    }

    public Task<ReportRecycleResult> RecycleAsync(string directoryPath, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromResult(new ReportRecycleResult(
                ReportRecycleOutcome.Cancelled,
                "Report removal was cancelled."));

        try
        {
            _operations.SendDirectory(directoryPath);
            return Task.FromResult(new ReportRecycleResult(ReportRecycleOutcome.Removed));
        }
        catch (OperationCanceledException exception)
        {
            return Task.FromResult(new ReportRecycleResult(
                ReportRecycleOutcome.Cancelled,
                $"Report removal was cancelled: {exception.Message}"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Task.FromResult(new ReportRecycleResult(
                ReportRecycleOutcome.Failed,
                $"Unable to move the report to the Windows Recycle Bin: {exception.Message}"));
        }
    }
}
