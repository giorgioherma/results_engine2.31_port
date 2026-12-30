using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using RttiDiffExplorer.Desktop.Wpf;
using RttiDiffExplorer.Desktop.Wpf.Platform;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class WindowChromeTests
{
    [TestMethod]
    public void OffScreenSavedBoundsRecoverInsideAWorkArea()
    {
        var workArea = new Rect(0, 0, 1920, 1040);
        var saved = new WindowPlacementState(new Rect(6000, 4000, 1440, 900), Maximized: true);

        var recovered = WindowsWindowStateStore.Recover(saved, [workArea], new Size(960, 640));

        Assert.IsTrue(workArea.IntersectsWith(recovered.Bounds));
        Assert.IsTrue(recovered.Bounds.Width >= 960);
        Assert.IsTrue(recovered.Bounds.Height >= 640);
        Assert.IsTrue(recovered.Maximized);
    }

    [TestMethod]
    public void InvalidSavedBoundsRecoverToUsableDefaults()
    {
        var workArea = new Rect(-1920, 0, 1920, 1040);
        var invalid = new WindowPlacementState(Rect.Empty, Maximized: false);

        var recovered = WindowsWindowStateStore.Recover(invalid, [workArea], new Size(960, 640));

        Assert.IsTrue(workArea.Contains(recovered.Bounds.TopLeft));
        Assert.IsTrue(workArea.Contains(recovered.Bounds.BottomRight));
        Assert.IsTrue(recovered.Bounds.Width >= 960);
        Assert.IsTrue(recovered.Bounds.Height >= 640);
    }

    [TestMethod]
    public void MainWindowUsesNativeChromeAndKeepsCaptionButtonsInteractive()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var window = new MainWindow();
            var chrome = WindowChrome.GetWindowChrome(window);

            Assert.IsNotNull(chrome);
            Assert.IsTrue(chrome.CaptionHeight >= 40);
            Assert.IsTrue(chrome.ResizeBorderThickness.Left >= 6);
            Assert.IsFalse(chrome.UseAeroCaptionButtons);
            Assert.IsTrue(window.MinWidth >= 960);
            Assert.IsTrue(window.MinHeight >= 640);

            var dragRegion = (FrameworkElement)window.FindName("TitleBarDragRegion");
            Assert.IsFalse(WindowChrome.GetIsHitTestVisibleInChrome(dragRegion));
            foreach (var name in new[] { "MinimizeButton", "MaximizeButton", "CloseButton" })
            {
                var button = (Button)window.FindName(name);
                Assert.IsTrue(WindowChrome.GetIsHitTestVisibleInChrome(button), name);
                Assert.IsTrue(button.Focusable, name);
            }

            window.Close();
            return true;
        });
    }
}
