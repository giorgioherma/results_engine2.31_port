using System.Windows;
using System.Windows.Media;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public enum ShellPage
{
    Dashboard,
    Compare,
    Explore,
    Reports,
    AiConnection,
    Settings,
}

public sealed record ShellNavigationItem(ShellPage Page, string Label, Geometry Icon, string Description);

public interface IWindowCommands
{
    void Minimize();
    void ToggleMaximizeRestore();
    void Close();
}

public sealed class ShellViewModel : ObservableObject
{
    private const double CompactBreakpoint = 1080;
    private readonly IWindowCommands _windowCommands;
    private ShellPage _selectedPage;
    private bool _isCompact;
    private string _statusText = "Ready";

    public ShellViewModel(IWindowCommands windowCommands)
    {
        _windowCommands = windowCommands ?? throw new ArgumentNullException(nameof(windowCommands));
        NavigationItems =
        [
            new(ShellPage.Dashboard, "Dashboard", FindIcon("Icon.Dashboard"), "Overview and recent RTTI activity"),
            new(ShellPage.Compare, "Compare", FindIcon("Icon.Compare"), "Select two RTTI snapshots and compare them"),
            new(ShellPage.Explore, "Explore", FindIcon("Icon.Explore"), "Inspect changes and source evidence"),
            new(ShellPage.Reports, "Reports", FindIcon("Icon.Reports"), "Open generated comparison reports"),
            new(ShellPage.AiConnection, "AI connection", FindIcon("Icon.AiConnection"), "Connect Codex or another MCP client"),
            new(ShellPage.Settings, "Settings", FindIcon("Icon.Settings"), "Configure paths and application behavior"),
        ];

        NavigateCommand = new AsyncCommand(parameter =>
        {
            if (parameter is ShellPage page)
            {
                SelectPage(page);
            }

            return Task.CompletedTask;
        });
        MinimizeCommand = new AsyncCommand(_ =>
        {
            _windowCommands.Minimize();
            return Task.CompletedTask;
        });
        ToggleMaximizeCommand = new AsyncCommand(_ =>
        {
            _windowCommands.ToggleMaximizeRestore();
            return Task.CompletedTask;
        });
        CloseCommand = new AsyncCommand(_ =>
        {
            _windowCommands.Close();
            return Task.CompletedTask;
        });
    }

    public IReadOnlyList<ShellNavigationItem> NavigationItems { get; }

    public ShellPage SelectedPage
    {
        get => _selectedPage;
        private set
        {
            if (!SetProperty(ref _selectedPage, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CurrentPageTitle));
            OnPropertyChanged(nameof(CurrentPageDescription));
        }
    }

    public bool IsCompact
    {
        get => _isCompact;
        private set
        {
            if (!SetProperty(ref _isCompact, value))
            {
                return;
            }

            OnPropertyChanged(nameof(ShowNavigationLabels));
            OnPropertyChanged(nameof(NavigationWidth));
        }
    }

    public bool ShowNavigationLabels => !IsCompact;

    public double NavigationWidth => IsCompact ? 76 : 236;

    public string CurrentPageTitle => CurrentItem.Label;

    public string CurrentPageDescription => CurrentItem.Description;

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, string.IsNullOrWhiteSpace(value) ? "Ready" : value.Trim());
    }

    public AsyncCommand NavigateCommand { get; }
    public AsyncCommand MinimizeCommand { get; }
    public AsyncCommand ToggleMaximizeCommand { get; }
    public AsyncCommand CloseCommand { get; }

    public void SelectPage(ShellPage page)
    {
        if (NavigationItems.All(item => item.Page != page))
        {
            throw new ArgumentOutOfRangeException(nameof(page));
        }

        SelectedPage = page;
    }

    public void SetViewportWidth(double width)
    {
        if (!double.IsFinite(width) || width <= 0)
        {
            return;
        }

        IsCompact = width < CompactBreakpoint;
    }

    private ShellNavigationItem CurrentItem =>
        NavigationItems.First(item => item.Page == SelectedPage);

    private static Geometry FindIcon(string key)
    {
        if (Application.Current?.TryFindResource(key) is not Geometry geometry)
            throw new InvalidOperationException($"Navigation icon resource '{key}' is unavailable.");
        return geometry;
    }
}
