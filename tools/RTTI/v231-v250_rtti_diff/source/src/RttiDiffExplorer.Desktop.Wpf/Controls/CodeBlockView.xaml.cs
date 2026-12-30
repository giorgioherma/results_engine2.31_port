using System.Windows;
using System.Windows.Controls;

namespace RttiDiffExplorer.Desktop.Wpf.Controls;

public partial class CodeBlockView : UserControl
{
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code), typeof(string), typeof(CodeBlockView), new PropertyMetadata(""));
    public CodeBlockView() => InitializeComponent();
    public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }
    public ScrollViewer ScrollViewer => PART_ScrollViewer;
}
