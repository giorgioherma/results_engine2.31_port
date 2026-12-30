using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

public sealed class VirtualJsonDocumentView : UserControl
{
    public static readonly DependencyProperty ViewportProperty = DependencyProperty.Register(
        nameof(Viewport), typeof(VirtualJsonViewport), typeof(VirtualJsonDocumentView));

    public VirtualJsonDocumentView()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var numbers = Box();
        numbers.SetBinding(TextBox.TextProperty, new Binding("Viewport.LineNumberText") { Source = this });
        numbers.SetResourceReference(BackgroundProperty, "Brush.SurfaceRaised");
        var content = Box();
        content.SetBinding(TextBox.TextProperty, new Binding("Viewport.Text") { Source = this });
        Grid.SetColumn(content, 1);
        grid.Children.Add(numbers);
        grid.Children.Add(content);
        Content = grid;
    }

    public VirtualJsonViewport? Viewport { get => (VirtualJsonViewport?)GetValue(ViewportProperty); set => SetValue(ViewportProperty, value); }

    private static TextBox Box()
    {
        var box = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas") };
        box.SetResourceReference(StyleProperty, "Field.TextBox");
        return box;
    }
}
