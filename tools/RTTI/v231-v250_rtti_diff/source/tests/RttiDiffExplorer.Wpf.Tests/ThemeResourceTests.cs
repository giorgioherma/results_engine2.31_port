using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ThemeResourceTests
{
    [TestMethod]
    public void ThemeResolvesRequiredSemanticResources()
    {
        var resources = WpfTestHost.LoadTheme();
        var required = new[]
        {
            "Brush.Background", "Brush.Surface", "Brush.Accent", "Brush.Focus",
            "Brush.Breaking", "Spacing.24", "Radius.Card", "Font.Body",
            "Button.Primary", "Table.ListView", "CodeSurface.TextBox", "Window.Chrome",
            "Field.ComboBox", "Field.ComboBoxItem", "Tabs.Control", "Tabs.Item",
            "Table.GridViewColumnHeader", "ScrollBar.Amethyst", "ScrollViewer.Amethyst",
        };

        foreach (var key in required)
        {
            Assert.IsTrue(resources.Contains(key), $"Missing WPF design resource: {key}");
        }
    }

    [TestMethod]
    public void ReusableBrushesAndGeometriesAreFrozen()
    {
        var resources = WpfTestHost.LoadTheme();
        foreach (var value in resources.Values.OfType<Freezable>())
        {
            Assert.IsTrue(value.IsFrozen, $"{value.GetType().Name} should be frozen for reuse.");
        }
    }

    [TestMethod]
    public void DesignAssemblyHasNoThirdPartyPackageDependency()
    {
        var assembly = Assembly.Load("RttiDiffExplorer.Design.Wpf");
        var references = assembly.GetReferencedAssemblies()
            .Select(value => value.Name ?? string.Empty)
            .ToArray();

        Assert.IsFalse(references.Any(name =>
            name.StartsWith("CommunityToolkit", StringComparison.Ordinal) ||
            name.StartsWith("MahApps", StringComparison.Ordinal) ||
            name.StartsWith("MaterialDesign", StringComparison.Ordinal) ||
            name.StartsWith("AvalonEdit", StringComparison.Ordinal)));
    }
}
