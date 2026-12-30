using System.IO;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffExplorer.Desktop.Wpf.Platform;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class WindowsReportRecycleBinTests
{
    [TestMethod]
    public async Task RecycleAsync_calls_windows_operation_once_and_returns_removed()
    {
        var operations = new RecordingOperations(_ => { });
        var recycleBin = new WindowsReportRecycleBin(operations);

        var result = await recycleBin.RecycleAsync("C:\\Reports\\report-a", CancellationToken.None);

        Assert.AreEqual(ReportRecycleOutcome.Removed, result.Outcome);
        Assert.IsNull(result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "C:\\Reports\\report-a" }, operations.Paths.ToArray());
    }

    [TestMethod]
    public async Task RecycleAsync_maps_user_cancellation_to_cancelled()
    {
        var recycleBin = new WindowsReportRecycleBin(new RecordingOperations(
            _ => throw new OperationCanceledException("The shell operation was cancelled.")));

        var result = await recycleBin.RecycleAsync("C:\\Reports\\report-a", CancellationToken.None);

        Assert.AreEqual(ReportRecycleOutcome.Cancelled, result.Outcome);
        StringAssert.Contains(result.ErrorMessage!, "cancelled");
    }

    [TestMethod]
    public async Task RecycleAsync_maps_io_or_access_failure_to_failed_with_message()
    {
        foreach (var exception in new Exception[]
                 {
                     new IOException("Recycle Bin unavailable."),
                     new UnauthorizedAccessException("Access denied."),
                     new InvalidOperationException("Shell operation failed."),
                 })
        {
            var recycleBin = new WindowsReportRecycleBin(new RecordingOperations(_ => throw exception));

            var result = await recycleBin.RecycleAsync("C:\\Reports\\report-a", CancellationToken.None);

            Assert.AreEqual(ReportRecycleOutcome.Failed, result.Outcome, exception.GetType().Name);
            StringAssert.Contains(result.ErrorMessage!, exception.Message, exception.GetType().Name);
        }
    }

    [TestMethod]
    public async Task RecycleAsync_honors_pre_cancelled_token_without_calling_windows()
    {
        var operations = new RecordingOperations(_ =>
            throw new AssertFailedException("The Windows operation must not run for a cancelled request."));
        var recycleBin = new WindowsReportRecycleBin(operations);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await recycleBin.RecycleAsync("C:\\Reports\\report-a", cancellation.Token);

        Assert.AreEqual(ReportRecycleOutcome.Cancelled, result.Outcome);
        Assert.AreEqual(0, operations.Paths.Count);
    }

    private sealed class RecordingOperations(Action<string> action) : IWindowsRecycleBinOperations
    {
        public List<string> Paths { get; } = [];

        public void SendDirectory(string directoryPath)
        {
            Paths.Add(directoryPath);
            action(directoryPath);
        }
    }
}
