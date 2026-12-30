using System.Windows;
using System.Windows.Media;
using RttiDiffExplorer.Desktop.Wpf;
using RttiDiffExplorer.Desktop.Wpf.Platform;
using RttiDiffExplorer.Desktop.Wpf.Views;
using RttiDiffExplorer.Design.Wpf.Controls;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ResponsiveShellQualificationTests
{
    [TestMethod]
    public void EveryPageArrangesAcrossReleaseSizeAndLogicalDpiMatrix()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var sizes = new[] { new Size(960, 640), new Size(1240, 840), new Size(1920, 1080), new Size(2560, 1080) };
            var scales = new[] { 1.0, 1.25, 1.5, 2.0 };
            foreach (var page in Pages())
            foreach (var size in sizes)
            foreach (var scale in scales)
            {
                page.LayoutTransform = new ScaleTransform(scale, scale);
                page.Measure(size);
                page.Arrange(new Rect(new Point(), size));
                page.UpdateLayout();
                Assert.IsTrue(page.ActualWidth > 0 && page.ActualHeight > 0, $"{page.GetType().Name} failed at {size} / {scale:P0}.");
                Assert.IsTrue(double.IsFinite(page.DesiredSize.Width) && double.IsFinite(page.DesiredSize.Height));
            }
            return true;
        });
    }

    [TestMethod]
    public void ShellPlacementRoundTripsAndRespectsMinimumResizeConstraints()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var window = new MainWindow();
            window.ApplyPlacement(new WindowPlacementState(new Rect(120, 80, 1280, 800), false));
            var placement = window.CapturePlacement();
            Assert.AreEqual(1280, placement.Bounds.Width);
            Assert.AreEqual(800, placement.Bounds.Height);
            Assert.IsTrue(window.MinWidth >= 960 && window.MinHeight >= 640);
            return true;
        });
    }

    [TestMethod]
    public void ShellFooter_has_no_implementation_badge()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var window = new MainWindow();
            window.Measure(new Size(1280, 800));
            window.Arrange(new Rect(0, 0, 1280, 800));
            window.UpdateLayout();

            Assert.IsFalse(window.FindVisualChildren<StatusBadge>()
                .Any(badge => string.Equals(badge.Text, "WPF", StringComparison.Ordinal)));
            return true;
        });
    }

    [DataTestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public void AffectedPagePrimaryActionsRemainArrangedAtReferenceViewport(double scale)
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var cases = new (FrameworkElement Page, string[] Names)[]
            {
                (new CompareView(), ["CompareButton"]),
                (new ReportsView(), ["OpenFolderButton", "OpenHtmlButton", "ExploreSelectedButton"]),
                (new SettingsView(), ["AddRootButton", "ResetPreferencesButton"]),
                (new AiConnectionView(), ["VerifyConnectionButton", "CopyJsonButton"]),
            };
            foreach (var item in cases)
            {
                item.Page.LayoutTransform = new ScaleTransform(scale, scale);
                item.Page.Measure(new Size(1280, 800));
                item.Page.Arrange(new Rect(0, 0, 1280, 800));
                item.Page.UpdateLayout();
                foreach (var name in item.Names)
                {
                    var action = (FrameworkElement)item.Page.FindName(name);
                    Assert.IsNotNull(action, $"{item.Page.GetType().Name}.{name}");
                    Assert.IsTrue(action.ActualWidth > 0 && action.ActualHeight > 0,
                        $"{item.Page.GetType().Name}.{name} at {scale:P0}");
                }
            }
            return true;
        });
    }

    private static FrameworkElement[] Pages() =>
        [new DashboardView(), new CompareView(), new ExploreView(), new ReportsView(), new AiConnectionView(), new SettingsView()];
}
