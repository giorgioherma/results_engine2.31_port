using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Reports;
using RttiDiffExplorer.Desktop.Wpf;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ReportsSettingsLayoutTests
{
    [TestMethod]
    public void ReportsTableKeepsVirtualizationAndSemanticDarkSurfaceForLargeCatalog()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var items = Enumerable.Range(0, 3000)
                .Select(index => new ReportItemViewState(
                    $"C:\\reports\\{new string('x', 120)}\\{index}",
                    $"Report {index}",
                    index % 3 == 0 ? ReportIntegrityState.Corrupt : ReportIntegrityState.Valid,
                    DateTimeOffset.UtcNow,
                    "2.31 to 2.5",
                    null,
                    true,
                    true))
                .ToArray();
            var view = new ReportsView { DataContext = new { Items = items, Message = "3,000 reports" } };
            var window = new MainWindow();
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Opacity = 0;
            window.ViewModel.SetViewportWidth(1280);
            var host = (ContentControl)window.FindName("PageContentHost");
            host.Content = view;
            window.Show();
            try
            {
                window.Width = 1280;
                window.Height = 800;
                window.UpdateLayout();
                var list = (ListView)view.FindName("ReportsList");

                Assert.IsTrue(VirtualizingPanel.GetIsVirtualizing(list));
                Assert.AreEqual(VirtualizationMode.Recycling, VirtualizingPanel.GetVirtualizationMode(list));
                Assert.IsNotNull(list.Background);
                Assert.AreNotEqual(System.Windows.Media.Colors.White, ((System.Windows.Media.SolidColorBrush)list.Background).Color);
                var header = list.FindVisualChildren<GridViewColumnHeader>().First();
                Assert.AreSame(Application.Current.FindResource("Table.GridViewColumnHeader"), header.Style);
                var scrollViewer = list.FindVisualChildren<ScrollViewer>().First();
                var firstItem = list.FindVisualChildren<ListViewItem>().FirstOrDefault();
                var rowPresenter = list.FindVisualChildren<GridViewRowPresenter>().FirstOrDefault();
                var realizedText = list.FindVisualChildren<TextBlock>().FirstOrDefault(text => text.Text?.Contains("Report 0", StringComparison.Ordinal) == true);
                Assert.AreEqual(0, scrollViewer.ScrollableWidth, 0.5,
                    $"list={list.ActualWidth}x{list.ActualHeight}; viewport={scrollViewer.ViewportWidth}x{scrollViewer.ViewportHeight}; extent={scrollViewer.ExtentWidth}x{scrollViewer.ExtentHeight}; view={view.ActualWidth}x{view.ActualHeight}; item={firstItem?.ActualWidth}; presenter={rowPresenter?.ActualWidth}; text={realizedText?.ActualWidth}; columns={string.Join(',', ((GridView)list.View).Columns.Select(column => column.ActualWidth))}");
                var gridView = (GridView)list.View;
                var reportName = (TextBlock)gridView.Columns[0].CellTemplate!.LoadContent();
                Assert.AreEqual(TextTrimming.CharacterEllipsis, reportName.TextTrimming);
                Assert.IsNotNull(BindingOperations.GetBinding(reportName, FrameworkElement.ToolTipProperty));
                var openFolder = (Button)view.FindName("OpenFolderButton");
                var openHtml = (Button)view.FindName("OpenHtmlButton");
                var explore = (Button)view.FindName("ExploreSelectedButton");
                var remove = (Button)view.FindName("RemoveReportButton");
                Assert.IsNotNull(remove);
                Assert.AreEqual("Remove", remove.Content);
                Assert.AreSame(Application.Current.FindResource("Button.Ghost"), remove.Style);
                Assert.IsTrue(openFolder.ActualWidth > 0);
                Assert.IsTrue(openHtml.ActualWidth > 0);
                Assert.IsTrue(explore.ActualWidth > 0);
                Assert.AreSame(Application.Current.FindResource("Button.Secondary"), openHtml.Style);
                Assert.AreSame(Application.Current.FindResource("Button.Primary"), explore.Style);
                var folderBounds = Bounds(openFolder, view);
                var htmlBounds = Bounds(openHtml, view);
                var exploreBounds = Bounds(explore, view);
                Assert.IsTrue(folderBounds.Right <= view.ActualWidth + 0.5,
                    $"Open folder ends at {folderBounds.Right} in a {view.ActualWidth}-DIP page.");
                Assert.IsTrue(htmlBounds.Right <= view.ActualWidth + 0.5,
                    $"Open HTML ends at {htmlBounds.Right} in a {view.ActualWidth}-DIP page.");
                Assert.IsTrue(exploreBounds.Right <= view.ActualWidth + 0.5,
                    $"Explore selected ends at {exploreBounds.Right} in a {view.ActualWidth}-DIP page.");
            }
            finally
            {
                window.Close();
            }
            return true;
        });
    }

    [TestMethod]
    public void SettingsKeepsLongRootsContainedAtMinimumWidth()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var roots = new[]
            {
                new AllowedRootViewState("C:\\" + new string('r', 260), true),
                new AllowedRootViewState("D:\\" + new string('a', 260), false),
            };
            var view = new SettingsView { DataContext = new { Roots = roots, Message = "Ready" } };
            Arrange(view, 960, 640);

            Assert.AreEqual(960, view.ActualWidth, 0.5);
            Assert.IsTrue(((ListView)view.FindName("RootsList")).ActualWidth <= view.ActualWidth);
            var list = (ListView)view.FindName("RootsList");
            var itemRoot = (Grid)list.ItemTemplate.LoadContent();
            var kind = (TextBlock)itemRoot.Children[0];
            var path = (TextBlock)itemRoot.Children[1];
            Assert.IsNotNull(BindingOperations.GetBinding(kind, TextBlock.TextProperty));
            Assert.AreEqual(TextTrimming.CharacterEllipsis, path.TextTrimming);
            Assert.IsNotNull(BindingOperations.GetBinding(path, FrameworkElement.ToolTipProperty));
            var add = (Button)view.FindName("AddRootButton");
            var remove = (Button)view.FindName("RemoveRootButton");
            var reset = (Button)view.FindName("ResetPreferencesButton");
            var changeDumps = (Button)view.FindName("ChangeDumpsRootButton");
            var openDumps = (Button)view.FindName("OpenDumpsRootButton");
            var resetDumps = (Button)view.FindName("ResetDumpsRootButton");
            Assert.AreEqual("Change folder…", changeDumps.Content);
            Assert.AreEqual("Open folder", openDumps.Content);
            Assert.AreEqual("Reset to default", resetDumps.Content);
            Assert.AreEqual("Add allowed folder…", add.Content);
            Assert.AreEqual("Remove selected folder", remove.Content);
            Assert.IsFalse(Bounds(add, view).IntersectsWith(Bounds(remove, view)));
            Assert.IsFalse(Bounds(remove, view).IntersectsWith(Bounds(reset, view)));
            return true;
        });
    }

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static Rect Bounds(FrameworkElement element, FrameworkElement ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));
}
