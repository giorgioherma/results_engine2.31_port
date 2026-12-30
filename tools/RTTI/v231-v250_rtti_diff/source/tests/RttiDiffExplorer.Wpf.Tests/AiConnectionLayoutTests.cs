using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using RttiDiffExplorer.Desktop.Wpf.Controls;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class AiConnectionLayoutTests
{
    [TestMethod]
    public void ScopeRadioButtonsUseOneWayBindingsForReadOnlyProjectionProperties()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new AiConnectionView();
            view.Measure(new Size(980, 720));
            view.Arrange(new Rect(0, 0, 980, 720));
            view.UpdateLayout();
            var bindings = view.FindVisualChildren<RadioButton>()
                .Select(button => BindingOperations.GetBinding(button, ToggleButton.IsCheckedProperty))
                .Where(binding => binding?.Path.Path is "IsGlobalScope" or "IsProjectScope")
                .ToArray();

            Assert.AreEqual(2, bindings.Length);
            Assert.IsTrue(bindings.All(binding => binding!.Mode == BindingMode.OneWay));
            return true;
        });
    }

    [TestMethod]
    public void PageHasOneTitleWrappedRootsAndScrollableCodeSurfaces()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new AiConnectionView();
            view.Measure(new Size(980, 720));
            view.Arrange(new Rect(0, 0, 980, 720));
            view.UpdateLayout();

            Assert.AreEqual(1, view.FindVisualChildren<TextBlock>().Count(item => item.Text == "AI connection"));
            Assert.IsNotNull(view.FindName("AllowedRootsList"));
            Assert.IsNotNull(view.FindName("JsonCodeBlock") as CodeBlockView);
            return true;
        });
    }

    [TestMethod]
    public void CodeBlockScrollViewerChangesOffsetForLongConfiguration()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var block = new CodeBlockView { Code = string.Join(Environment.NewLine, Enumerable.Range(0, 300).Select(i => $"line {i}")) };
            block.Measure(new Size(500, 180));
            block.Arrange(new Rect(0, 0, 500, 180));
            block.UpdateLayout();
            block.ScrollViewer.ScrollToEnd();
            block.UpdateLayout();
            Assert.IsTrue(block.ScrollViewer.VerticalOffset > 0);
            return true;
        });
    }

    [TestMethod]
    public void AiConnectionUsesDarkTabsReadableCopyActionsAndTwoAxisCodeScrolling()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new AiConnectionView
            {
                DataContext = new
                {
                    Tools = Enumerable.Range(1, 14).Select(index => $"tool-{index}").ToArray(),
                    GenericJson = new string('J', 900) + Environment.NewLine + string.Join(Environment.NewLine, Enumerable.Range(0, 300).Select(i => $"line {i}")),
                },
            };
            view.Measure(new Size(1240, 840));
            view.Arrange(new Rect(0, 0, 1240, 840));
            view.UpdateLayout();

            var tabs = (TabControl)view.FindName("ConfigurationTabs");
            Assert.AreSame(Application.Current.FindResource("Tabs.Control"), tabs.Style);
            Assert.IsTrue(tabs.Items.Cast<TabItem>().All(item =>
                ReferenceEquals(Application.Current.FindResource("Tabs.Item"), item.Style)));
            Assert.AreEqual(14, view.FindVisualChildren<ItemsControl>()
                .First(control => AutomationProperties.GetName(control) == "Canonical MCP tools").Items.Count);

            foreach (var name in new[] { "CopyJsonButton", "CopyTomlButton", "CopyGuidanceButton" })
            {
                var button = (Button)view.FindName(name);
                Assert.AreNotEqual(Colors.Transparent, ((SolidColorBrush)button.Foreground).Color);
            }

            var block = (CodeBlockView)view.FindName("JsonCodeBlock");
            block.ScrollViewer.ScrollToHorizontalOffset(180);
            block.ScrollViewer.ScrollToVerticalOffset(140);
            block.UpdateLayout();
            Assert.IsTrue(block.ScrollViewer.HorizontalOffset > 0);
            Assert.IsTrue(block.ScrollViewer.VerticalOffset > 0);
            return true;
        });
    }

    [TestMethod]
    public void GenericClientGuidancePrecedesConfigurationsAndExplainsStandardUserControlledWorkflow()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new AiConnectionView();
            view.Measure(new Size(900, 600));
            view.Arrange(new Rect(0, 0, 900, 600));
            view.UpdateLayout();

            var headings = view.FindVisualChildren<TextBlock>().ToArray();
            Assert.AreEqual(1, headings.Count(item => item.Text == "Codex automatic setup"));
            var otherClients = (TextBlock)view.FindName("OtherMcpClientsHeading");
            var workflow = (TextBlock)view.FindName("GenericMcpWorkflowText");
            var tabs = (TabControl)view.FindName("ConfigurationTabs");
            StringAssert.Contains(workflow.Text, "JSON or TOML");
            StringAssert.Contains(workflow.Text, "get_server_status");
            StringAssert.Contains(workflow.Text, "list_allowed_folders");
            StringAssert.Contains(workflow.Text, "user");
            StringAssert.Contains(workflow.Text, "Settings > Add allowed folder");
            Assert.IsTrue(otherClients.TransformToAncestor(view).Transform(new Point()).Y <
                          tabs.TransformToAncestor(view).Transform(new Point()).Y);
            var scroll = (ScrollViewer)view.FindName("AiConnectionScroll");
            Assert.IsTrue(scroll.ScrollableHeight > 0);
            Assert.IsTrue(scroll.Focusable);
            return true;
        });
    }
}

internal static class VisualTreeTestExtensions
{
    public static IEnumerable<T> FindVisualChildren<T>(this DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var descendant in child.FindVisualChildren<T>()) yield return descendant;
        }
    }
}
