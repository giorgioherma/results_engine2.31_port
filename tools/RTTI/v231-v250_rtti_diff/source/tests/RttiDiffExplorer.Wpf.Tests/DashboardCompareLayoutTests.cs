using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class DashboardCompareLayoutTests
{
    [DataTestMethod]
    [DataRow(960, 640)]
    [DataRow(1240, 840)]
    [DataRow(1920, 1080)]
    public void DashboardAndCompareFillViewportAndKeepPrimaryActionsVisible(int width, int height)
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var dashboard = new DashboardView();
            var compare = new CompareView
            {
                DataContext = new LayoutProbeViewModel(),
            };

            Arrange(dashboard, width, height);
            Arrange(compare, width, height);

            Assert.AreEqual(width, dashboard.ActualWidth, 0.5);
            Assert.AreEqual(width, compare.ActualWidth, 0.5);
            Assert.IsTrue(((Button)dashboard.FindName("StartComparisonButton")).ActualWidth > 0);
            Assert.IsTrue(((Button)compare.FindName("CompareButton")).ActualWidth > 0);
            Assert.AreEqual(width < 1080, compare.IsCompactLayout);
            return true;
        });
    }

    [TestMethod]
    public void LongSourcePathsRemainContainedAndCompactCardsDoNotOverlap()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var compare = new CompareView
            {
                DataContext = new LayoutProbeViewModel
                {
                    OldSource = Source("C:\\very\\long\\path\\" + new string('a', 240)),
                    NewSource = Source("C:\\very\\long\\path\\" + new string('b', 240)),
                    OutputPath = "C:\\reports\\" + new string('o', 280),
                },
            };
            Arrange(compare, 960, 640);

            var oldCard = (FrameworkElement)compare.FindName("OldSourceCard");
            var newCard = (FrameworkElement)compare.FindName("NewSourceCard");
            var oldBounds = oldCard.TransformToAncestor(compare).TransformBounds(new Rect(oldCard.RenderSize));
            var newBounds = newCard.TransformToAncestor(compare).TransformBounds(new Rect(newCard.RenderSize));

            Assert.IsTrue(oldBounds.Bottom <= newBounds.Top + 0.5);
            Assert.IsTrue(oldCard.ActualWidth <= compare.ActualWidth);
            Assert.IsTrue(newCard.ActualWidth <= compare.ActualWidth);
            var output = (FrameworkElement)compare.FindName("OutputPathBox");
            var outputBounds = output.TransformToAncestor(compare).TransformBounds(new Rect(output.RenderSize));
            Assert.IsTrue(outputBounds.Right <= compare.ActualWidth + 0.5);
            return true;
        });
    }

    [TestMethod]
    public void CompareUsesAmethystFormatSelectorAndStartsAtTop()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var compare = new CompareView { DataContext = new LayoutProbeViewModel() };
            Arrange(compare, 1280, 800);

            var viewer = (ScrollViewer)compare.FindName("CompareScrollViewer");
            var format = (ComboBox)compare.FindName("FormatCombo");

            Assert.AreEqual(0, viewer.VerticalOffset, 0.01);
            Assert.AreNotEqual(Colors.White, ((SolidColorBrush)format.Background).Color);
            Assert.AreSame(Application.Current.FindResource("Field.ComboBoxItem"), format.ItemContainerStyle);
            return true;
        });
    }

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static SourceCardViewState Source(string path) =>
        new(path, "A very long declared source label", SourceValidationStatus.Valid, "Directory", "hash", new(1, 1, 1, 1), null, null);

    private sealed class LayoutProbeViewModel
    {
        public SourceCardViewState OldSource { get; set; } = Source("old");
        public SourceCardViewState NewSource { get; set; } = Source("new");
        public string? OutputPath { get; set; } = "reports";
        public bool CanCompare { get; set; } = true;
        public bool IsComparing { get; set; }
        public string StatusText { get; set; } = "Ready";
    }
}
