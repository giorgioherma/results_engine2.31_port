using System.Windows.Media;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ShellViewModelTests
{
    [TestMethod]
    public async Task NavigationAndCaptionCommandsRemainKeyboardInvokable()
    {
        var window = new RecordingWindowCommands();
        var viewModel = new ShellViewModel(window);

        await viewModel.NavigateCommand.ExecuteAsync(ShellPage.Explore);
        await viewModel.MinimizeCommand.ExecuteAsync(null);
        await viewModel.ToggleMaximizeCommand.ExecuteAsync(null);
        await viewModel.CloseCommand.ExecuteAsync(null);

        Assert.AreEqual(ShellPage.Explore, viewModel.SelectedPage);
        Assert.AreEqual(1, window.MinimizeCalls);
        Assert.AreEqual(1, window.ToggleMaximizeCalls);
        Assert.AreEqual(1, window.CloseCalls);
    }

    [TestMethod]
    public void NavigationRailUsesCompactModeWithoutDiscardingSelection()
    {
        var viewModel = new ShellViewModel(new RecordingWindowCommands());
        viewModel.SelectPage(ShellPage.Reports);

        viewModel.SetViewportWidth(900);

        Assert.IsTrue(viewModel.IsCompact);
        Assert.IsFalse(viewModel.ShowNavigationLabels);
        Assert.IsTrue(viewModel.NavigationWidth < 100);
        Assert.AreEqual(ShellPage.Reports, viewModel.SelectedPage);

        viewModel.SetViewportWidth(1440);

        Assert.IsFalse(viewModel.IsCompact);
        Assert.IsTrue(viewModel.ShowNavigationLabels);
        Assert.IsTrue(viewModel.NavigationWidth >= 200);
        Assert.AreEqual(ShellPage.Reports, viewModel.SelectedPage);
    }

    [TestMethod]
    public void NavigationExposesAllApprovedDestinationsInStableOrder()
    {
        var viewModel = new ShellViewModel(new RecordingWindowCommands());

        CollectionAssert.AreEqual(
            new[]
            {
                ShellPage.Dashboard,
                ShellPage.Compare,
                ShellPage.Explore,
                ShellPage.Reports,
                ShellPage.AiConnection,
                ShellPage.Settings,
            },
            viewModel.NavigationItems.Select(item => item.Page).ToArray());
        Assert.IsTrue(viewModel.NavigationItems.All(item =>
            item.Icon is not null && !item.Icon.Bounds.IsEmpty && item.Icon.Bounds.Width > 0 && item.Icon.Bounds.Height > 0));
    }

    private sealed class RecordingWindowCommands : IWindowCommands
    {
        public int MinimizeCalls { get; private set; }
        public int ToggleMaximizeCalls { get; private set; }
        public int CloseCalls { get; private set; }

        public void Minimize() => MinimizeCalls++;
        public void ToggleMaximizeRestore() => ToggleMaximizeCalls++;
        public void Close() => CloseCalls++;
    }
}
