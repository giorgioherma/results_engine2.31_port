using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RttiDiffExplorer.Design.Wpf.Controls;

public partial class StatusBadge : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(StatusBadge), new PropertyMetadata("Ready"));

    public static readonly DependencyProperty BadgeBrushProperty = DependencyProperty.Register(
        nameof(BadgeBrush), typeof(Brush), typeof(StatusBadge), new PropertyMetadata(Brushes.MediumPurple));

    public StatusBadge() => InitializeComponent();

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Brush BadgeBrush
    {
        get => (Brush)GetValue(BadgeBrushProperty);
        set => SetValue(BadgeBrushProperty, value);
    }
}
