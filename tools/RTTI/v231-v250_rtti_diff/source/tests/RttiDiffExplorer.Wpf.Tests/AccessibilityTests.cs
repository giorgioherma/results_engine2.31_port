using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using RttiDiffExplorer.Desktop.Wpf.Platform;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class AccessibilityTests
{
    [TestMethod]
    public void InteractiveControlsExposeAnAccessibleNameOrVisibleLabel()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            foreach (var page in Pages())
            {
                Arrange(page, 1240, 840);
                foreach (var control in page.FindVisualChildren<Control>().Where(item => item.Focusable))
                {
                    var name = AutomationProperties.GetName(control);
                    var label = control switch
                    {
                        ContentControl content => content.Content?.ToString(),
                        TextBox textBox => textBox.ToolTip?.ToString(),
                        _ => control.ToolTip?.ToString(),
                    };
                    Assert.IsFalse(string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(label),
                        $"{page.GetType().Name}: {control.GetType().Name} has no accessible name or visible label.");
                }
            }
            return true;
        });
    }

    [TestMethod]
    public void HighContrastFallbackReplacesSemanticBrushesWithSystemColors()
    {
        WpfTestHost.Run(() =>
        {
            var resources = new ResourceDictionary();
            AccessibilityThemeService.ApplyHighContrastResources(resources);
            Assert.AreEqual(SystemColors.WindowBrush.Color, ((SolidColorBrush)resources["Brush.Background"]).Color);
            Assert.AreEqual(SystemColors.WindowTextBrush.Color, ((SolidColorBrush)resources["Brush.Text"]).Color);
            Assert.AreEqual(SystemColors.HighlightBrush.Color, ((SolidColorBrush)resources["Brush.Focus"]).Color);
            return true;
        });
    }

    [TestMethod]
    public void CustomTemplatesResolveUnderHighContrastAndDisabledStates()
    {
        WpfTestHost.Run(() =>
        {
            var theme = WpfTestHost.LoadTheme();
            var host = new StackPanel();
            host.Resources.MergedDictionaries.Add(theme);
            AccessibilityThemeService.ApplyHighContrastResources(host.Resources);

            var combo = new ComboBox
            {
                IsEnabled = false,
                Style = (Style)host.FindResource("Field.ComboBox"),
                ItemsSource = new[] { "JSON" },
            };
            var tabs = new TabControl
            {
                IsEnabled = false,
                Style = (Style)host.FindResource("Tabs.Control"),
                Items = { new TabItem { Header = "Summary", Style = (Style)host.FindResource("Tabs.Item") } },
            };
            host.Children.Add(combo);
            host.Children.Add(tabs);
            Arrange(host, 640, 320);
            combo.ApplyTemplate();
            tabs.ApplyTemplate();

            Assert.IsFalse(combo.IsEnabled);
            Assert.AreEqual(SystemColors.WindowTextBrush.Color, ((SolidColorBrush)combo.Foreground).Color);
            Assert.AreEqual(SystemColors.WindowBrush.Color, ((SolidColorBrush)combo.Background).Color);
            Assert.AreEqual(SystemColors.WindowTextBrush.Color, ((SolidColorBrush)combo.BorderBrush).Color);
            Assert.IsFalse(tabs.IsEnabled);
            Assert.AreEqual(SystemColors.WindowTextBrush.Color, ((SolidColorBrush)tabs.Foreground).Color);
            Assert.AreEqual(SystemColors.WindowBrush.Color, ((SolidColorBrush)tabs.Background).Color);
            Assert.AreEqual(SystemColors.WindowTextBrush.Color, ((SolidColorBrush)tabs.BorderBrush).Color);
            return true;
        });
    }

    private static FrameworkElement[] Pages() =>
        [new DashboardView(), new CompareView(), new ExploreView(), new ReportsView(), new AiConnectionView(), new SettingsView()];
    private static void Arrange(FrameworkElement element, double width, double height)
    { element.Measure(new Size(width, height)); element.Arrange(new Rect(0, 0, width, height)); element.UpdateLayout(); }
}
