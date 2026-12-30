using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class AccessibilityThemeService : IDisposable
{
    private readonly ResourceDictionary _resources;

    public AccessibilityThemeService(ResourceDictionary resources)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        ApplySystemPreferences();
    }

    public static void ApplyHighContrastResources(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        resources["Brush.Background"] = SystemColors.WindowBrush;
        resources["Brush.Navigation"] = SystemColors.ControlBrush;
        resources["Brush.Surface"] = SystemColors.WindowBrush;
        resources["Brush.SurfaceRaised"] = SystemColors.ControlBrush;
        resources["Brush.Border"] = SystemColors.WindowTextBrush;
        resources["Brush.Accent"] = SystemColors.HighlightBrush;
        resources["Brush.Focus"] = SystemColors.HighlightBrush;
        resources["Brush.Text"] = SystemColors.WindowTextBrush;
        resources["Brush.TextMuted"] = SystemColors.GrayTextBrush;
        resources["Brush.Breaking"] = SystemColors.HotTrackBrush;
        resources["Brush.Review"] = SystemColors.HighlightBrush;
        resources["Brush.Compatible"] = SystemColors.HighlightBrush;
        resources["Brush.Informational"] = SystemColors.HotTrackBrush;
    }

    public void Dispose() => SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;

    private void ApplySystemPreferences()
    {
        if (SystemParameters.HighContrast) ApplyHighContrastResources(_resources);
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(SystemParameters.HighContrast)) ApplySystemPreferences();
    }
}
