using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Cli.Integration.Codex;
using RttiDiffAnalyzer.Cli.Integration.Mcp;
using RttiDiffAnalyzer.Workflow;
using RttiDiffExplorer.Desktop.Wpf.Platform;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;
using RttiDiffExplorer.Desktop.Wpf.Views;

namespace RttiDiffExplorer.Desktop.Wpf;

public partial class MainWindow : Window
{
    private readonly Dictionary<ShellPage, FrameworkElement> _pages = new();
    private DashboardViewModel? _dashboardViewModel;
    private CompareViewModel? _compareViewModel;
    private ExploreViewModel? _exploreViewModel;
    private AiConnectionViewModel? _aiConnectionViewModel;
    private ReportsViewModel? _reportsViewModel;
    private SettingsViewModel? _settingsViewModel;

    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new ShellViewModel(new NativeWindowCommands(this));
        DataContext = ViewModel;
        ViewModel.PropertyChanged += OnShellPropertyChanged;
        SizeChanged += (_, _) => ViewModel.SetViewportWidth(ActualWidth);
        StateChanged += (_, _) => UpdateWindowStateVisuals();
        Loaded += (_, _) =>
        {
            ViewModel.SetViewportWidth(ActualWidth);
            UpdateWindowStateVisuals();
        };
        Closed += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnShellPropertyChanged;
            _compareViewModel?.Dispose();
        };
        ShowSelectedPage();
    }

    public MainWindow(ApplicationPaths paths)
        : this()
    {
        ConfigureWorkspace(paths);
    }

    public ShellViewModel ViewModel { get; }

    public void ApplyPlacement(WindowPlacementState placement)
    {
        Left = placement.Bounds.Left;
        Top = placement.Bounds.Top;
        Width = placement.Bounds.Width;
        Height = placement.Bounds.Height;
        if (placement.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    public WindowPlacementState CapturePlacement()
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        return new(bounds, WindowState == WindowState.Maximized);
    }

    private void ConfigureWorkspace(ApplicationPaths paths)
    {
        var shell = new WindowsShellLauncher();
        var scanner = new DumpLibraryScanner();
        _settingsViewModel = new(
            paths,
            new GuiSettingsStore(),
            new WpfDialogService(this),
            new WpfConfirmationService(this),
            shell);
        var workspaceRoots = new WorkspaceRootProvider(paths, _settingsViewModel.CurrentSettings);
        _dashboardViewModel = new(
            workspaceRoots,
            paths.Reports,
            scanner,
            new ReportCatalogScanner(),
            shell,
            ViewModel.SelectPage);
        _compareViewModel = new(
            paths,
            workspaceRoots,
            scanner,
            new SourceValidationService(),
            new WpfDialogService(this),
            shell,
            new GuiComparisonController(new ComparisonWorkflow(), shell));
        _exploreViewModel = new(
            new WpfExploreInteractionService(this, paths.Reports),
            new VerifiedChangePreviewService(paths, () => _settingsViewModel.CurrentSettings));
        _reportsViewModel = new(
            paths.Reports,
            new ReportCatalogScanner(),
            shell,
            async (directory, cancellationToken) =>
            {
                if (await _exploreViewModel.OpenAsync(directory, cancellationToken).ConfigureAwait(true))
                    ViewModel.SelectPage(ShellPage.Explore);
            },
            new WpfReportRemovalConfirmationService(this),
            new WindowsReportRecycleBin());
        _aiConnectionViewModel = new(
            new CodexMcpConnectionService(new CodexProcessRunner(), new McpProcessHealthVerifier()),
            new GenericMcpConfigurationWriter(),
            new WpfAiConnectionInteractionService(this),
            Environment.ProcessPath ?? throw new InvalidOperationException("The application executable path is unavailable."),
            [Path.GetFullPath(paths.Dumps), Path.GetFullPath(paths.Reports)]);
        _settingsViewModel.SettingsChanged += async (_, settings) =>
        {
            workspaceRoots.Update(settings);
            _aiConnectionViewModel.UpdateAllowedRoots(
                [workspaceRoots.DumpsRoot, Path.GetFullPath(paths.Reports), .. settings.AdditionalAllowedRoots]);
            await _dashboardViewModel.RefreshAsync(CancellationToken.None);
            await _compareViewModel.InitializeAsync(CancellationToken.None);
        };
        _compareViewModel.PropertyChanged += (_, eventArgs) =>
        {
            if (eventArgs.PropertyName == nameof(CompareViewModel.StatusText))
            {
                ViewModel.StatusText = _compareViewModel.StatusText;
            }
        };
        _compareViewModel.ComparisonCompleted += async (_, _) =>
        {
            await _dashboardViewModel.RefreshAsync(CancellationToken.None);
            await _reportsViewModel.RefreshAsync(CancellationToken.None);
        };
        _reportsViewModel.ReportRemoved += async (_, _) =>
        {
            await _dashboardViewModel.RefreshAsync(CancellationToken.None);
        };

        _pages[ShellPage.Dashboard] = new DashboardView { DataContext = _dashboardViewModel };
        _pages[ShellPage.Compare] = new CompareView { DataContext = _compareViewModel };
        _pages[ShellPage.Explore] = new ExploreView { DataContext = _exploreViewModel };
        _pages[ShellPage.Reports] = new ReportsView { DataContext = _reportsViewModel };
        _pages[ShellPage.AiConnection] = new AiConnectionView { DataContext = _aiConnectionViewModel };
        _pages[ShellPage.Settings] = new SettingsView { DataContext = _settingsViewModel };
        ShowSelectedPage();
        Loaded += async (_, _) =>
        {
            await _dashboardViewModel.RefreshAsync(CancellationToken.None);
            await _compareViewModel.InitializeAsync(CancellationToken.None);
            await _reportsViewModel.RefreshAsync(CancellationToken.None);
            await _settingsViewModel.LoadAsync(CancellationToken.None);
            await _aiConnectionViewModel.LoadAsync(CancellationToken.None);
        };
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(ShellViewModel.SelectedPage))
        {
            ShowSelectedPage();
        }
    }

    private void ShowSelectedPage()
    {
        PageContentHost.Content = _pages.TryGetValue(ViewModel.SelectedPage, out var page)
            ? page
            : BuildPlaceholder();
    }

    private FrameworkElement BuildPlaceholder()
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 560,
        };
        var title = new TextBlock
        {
            Text = ViewModel.CurrentPageTitle,
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var message = new TextBlock
        {
            Text = "This workspace will be connected to the existing application services in the next migration step.",
            Margin = new Thickness(0, 10, 0, 0),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        panel.Children.Add(title);
        panel.Children.Add(message);
        return panel;
    }

    private void UpdateWindowStateVisuals()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "❐" : "□";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
        WindowFrame.CornerRadius = maximized ? new CornerRadius(0) : FindCornerRadius("Radius.Window");
    }

    private CornerRadius FindCornerRadius(string key) =>
        TryFindResource(key) is CornerRadius radius ? radius : new CornerRadius(16);

    private sealed class NativeWindowCommands(MainWindow window) : IWindowCommands
    {
        public void Minimize() => SystemCommands.MinimizeWindow(window);

        public void ToggleMaximizeRestore()
        {
            if (window.WindowState == WindowState.Maximized)
            {
                SystemCommands.RestoreWindow(window);
            }
            else
            {
                SystemCommands.MaximizeWindow(window);
            }
        }

        public void Close() => SystemCommands.CloseWindow(window);
    }
}
