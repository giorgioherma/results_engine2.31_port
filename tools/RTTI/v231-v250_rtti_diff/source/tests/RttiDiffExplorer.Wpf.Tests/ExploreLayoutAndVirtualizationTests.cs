using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.Controls;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ExploreLayoutAndVirtualizationTests
{
    [TestMethod]
    public void NineteenThousandChangesStayVirtualizedAndLongPathsRemainContained()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var items = Enumerable.Range(0, 19_009).Select(index => new ExploreListItem(
                $"change-{index:D5}",
                $"class:{new string('V', 180)}{index:D5}/property:{new string('p', 80)}",
                RttiEntityKind.Property,
                ChangeKind.Modified,
                ChangeSeverity.ReviewRequired,
                ChangeConfidence.Medium,
                ["Vehicles"])).ToArray();
            var control = new ChangeListView { ItemsSource = items };
            Arrange(control, 720, 620);

            Assert.IsTrue(VirtualizingPanel.GetIsVirtualizing(control.ChangeList));
            Assert.AreEqual(VirtualizationMode.Recycling, VirtualizingPanel.GetVirtualizationMode(control.ChangeList));
            Assert.IsTrue(control.ChangeList.ActualWidth <= 720);
            Assert.IsNull(control.ChangeList.ItemContainerGenerator.ContainerFromIndex(19_008));
            return true;
        });
    }

    [TestMethod]
    public void WorkspaceHasAdjustableDividerAndStacksAtMinimumWidthWithoutToolbarOverlap()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new ExploreView();
            Arrange(view, 900, 720);

            Assert.IsNotNull(view.FindName("InspectorSplitter") as GridSplitter);
            Assert.AreEqual(ExploreWorkspaceLayout.Stacked, view.WorkspaceLayout);
            var search = (FrameworkElement)view.FindName("SearchBox");
            var filters = (FrameworkElement)view.FindName("FilterToolbar");
            Assert.IsTrue(search.ActualWidth > 0);
            Assert.IsTrue(filters.ActualWidth > 0);
            Assert.IsTrue(Grid.GetRow(search) != Grid.GetRow(filters) || !search.TransformToAncestor(view).TransformBounds(new Rect(search.RenderSize)).IntersectsWith(
                filters.TransformToAncestor(view).TransformBounds(new Rect(filters.RenderSize))));
            return true;
        });
    }

    [TestMethod]
    public void Stacked_workspace_has_bounded_vertical_scroll_without_rigid_row_minimums()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new ExploreView();
            Arrange(view, 960, 640);

            var scroll = (ScrollViewer)view.FindName("WorkspaceScroll");
            var workspace = (Grid)view.FindName("WorkspaceGrid");
            var list = (FrameworkElement)view.FindName("ChangeListHost");
            var inspector = (FrameworkElement)view.FindName("InspectorHost");

            Assert.AreEqual(ExploreWorkspaceLayout.Stacked, view.WorkspaceLayout);
            Assert.AreEqual(ScrollBarVisibility.Auto, scroll.VerticalScrollBarVisibility);
            Assert.AreEqual(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
            Assert.IsTrue(workspace.RowDefinitions.All(row => row.MinHeight == 0));
            Assert.IsTrue(workspace.ActualHeight >= scroll.ViewportHeight);
            Assert.IsTrue(list.ActualHeight > 0);
            Assert.IsTrue(inspector.ActualHeight > 0);
            return true;
        });
    }

    [TestMethod]
    public void ExploreTableAndInspectorUseSharedDarkTemplates()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new ExploreView();
            Arrange(view, 1240, 840);

            var changeList = (ChangeListView)view.FindName("ChangeListHost");
            var header = changeList.FindVisualChildren<GridViewColumnHeader>().First();
            var inspector = (ChangeInspectorView)view.FindName("InspectorHost");
            var tabs = inspector.FindVisualChildren<TabControl>().Single();
            var tabItems = tabs.Items.Cast<TabItem>().ToArray();

            Assert.AreNotEqual(Colors.White, ((SolidColorBrush)header.Background).Color);
            Assert.AreSame(Application.Current.FindResource("Tabs.Control"), tabs.Style);
            Assert.IsTrue(tabItems.All(item => ReferenceEquals(
                Application.Current.FindResource("Tabs.Item"), item.Style)));
            CollectionAssert.AreEqual(
                new[] { "Summary", "Old", "New", "Compare", "Context" },
                tabItems.Select(item => item.Header?.ToString()).ToArray());
            Assert.AreEqual(0, inspector.FindVisualChildren<Button>().Count(button =>
                Equals(button.Content, "Old") || Equals(button.Content, "New") || Equals(button.Content, "Compare")));
            return true;
        });
    }

    [TestMethod]
    public void LongEntityPathRemainsContainedAndVisuallyTrimmed()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var item = new ExploreListItem(
                "change-long",
                $"class:{new string('V', 480)}/property:{new string('p', 220)}",
                RttiEntityKind.Property,
                ChangeKind.Modified,
                ChangeSeverity.ReviewRequired,
                ChangeConfidence.High,
                ["Vehicles"]);
            var control = new ChangeListView { ItemsSource = new[] { item } };
            Arrange(control, 720, 360);

            var gridView = (GridView)control.ChangeList.View;
            var entityText = (TextBlock)gridView.Columns[0].CellTemplate.LoadContent();
            Assert.AreEqual(TextTrimming.CharacterEllipsis, entityText.TextTrimming);
            Assert.IsTrue(control.ActualWidth <= 720);
            Assert.IsTrue(VirtualizingPanel.GetIsVirtualizing(control.ChangeList));
            return true;
        });
    }

    [TestMethod]
    public void NativeExploreRendersSummaryAndAllDynamicFacetFamilies()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new ExploreView();
            Arrange(view, 1240, 900);

            Assert.IsNotNull(view.FindName("SummaryCards"));
            Assert.IsNotNull(view.FindName("SeverityFilters"));
            Assert.IsNotNull(view.FindName("EntityKindFilters"));
            Assert.IsNotNull(view.FindName("ChangeKindFilters"));
            Assert.IsNotNull(view.FindName("ConfidenceFilters"));
            Assert.IsNotNull(view.FindName("DomainFilters"));
            Assert.IsNotNull(view.FindName("ViewModePicker"));
            Assert.IsNotNull(view.FindName("SortPicker"));
            Assert.IsNotNull(view.FindName("OwnerList"));
            return true;
        });
    }

    [TestMethod]
    public void UnavailableAndTruncatedSourceEvidenceIsVisibleInOldNewAndCompareTabs()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var inspector = new ChangeInspectorViewModel();
            inspector.SetPreview(new(SourceEvidenceSide.Old, SourceLocationState.SourceUnavailable,
                null, null, "Old source unavailable.", false));
            inspector.SetPreview(new(SourceEvidenceSide.New, SourceLocationState.Exact,
                "json/classes/Player.json", "{ \"name\": \"Player\" }", "Verified source preview.", true));
            var view = new ChangeInspectorView { DataContext = new { Inspector = inspector } };
            Arrange(view, 900, 620);
            var tabs = view.FindVisualChildren<TabControl>().Single();

            tabs.SelectedIndex = 1;
            view.UpdateLayout();
            var oldStatus = (TextBlock)view.FindName("OldPreviewStatus");
            StringAssert.Contains(oldStatus.Text, "unavailable");

            tabs.SelectedIndex = 2;
            view.UpdateLayout();
            var newStatus = (TextBlock)view.FindName("NewPreviewStatus");
            Assert.AreEqual("Verified source preview.", newStatus.Text);
            var newTruncation = (TextBlock)view.FindName("NewPreviewTruncation");
            Assert.AreEqual(Visibility.Visible, newTruncation.Visibility);

            tabs.SelectedIndex = 3;
            view.UpdateLayout();
            StringAssert.Contains(((TextBlock)view.FindName("OldCompareStatus")).Text, "unavailable");
            Assert.AreEqual(Visibility.Visible, ((TextBlock)view.FindName("NewCompareTruncation")).Visibility);
            Assert.AreEqual("Old source status", AutomationProperties.GetName(oldStatus));
            return true;
        });
    }

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }
}
