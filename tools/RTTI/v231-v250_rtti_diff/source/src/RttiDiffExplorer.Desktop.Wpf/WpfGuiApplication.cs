using System.Windows;
using System.Windows.Threading;
using System.IO;
using RttiDiffAnalyzer;
using RttiDiffAnalyzer.Application.Hosting;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffExplorer.Desktop.Wpf.Platform;

namespace RttiDiffExplorer.Desktop.Wpf;

public sealed class WpfGuiApplication : IGuiHost
{
    private const int SuccessExitCode = 0;
    private const int OutputErrorExitCode = 4;
    private const int InternalErrorExitCode = 5;

    public int Run()
    {
        try
        {
            WindowsTaskbarIdentity.TryApply();
            var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri(
                    "pack://application:,,,/RttiDiffExplorer.Design.Wpf;component/Themes/Theme.xaml",
                    UriKind.Absolute),
            });
            using var accessibilityTheme = new AccessibilityThemeService(application.Resources);
            application.DispatcherUnhandledException += HandleUnhandledException;

            var paths = ApplicationPaths.Resolve(new EnvironmentKnownFolderProvider());
            var migration = new ApplicationDataMigration()
                .MigrateAsync(paths, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            paths = migration.Paths;
            paths.EnsureManagedFolders();

            var statePath = Path.Combine(
                Path.GetDirectoryName(paths.Settings) ?? paths.DataRoot,
                "window-state.json");
            var stateStore = new WindowsWindowStateStore(statePath);
            var window = new MainWindow(paths);
            window.ApplyPlacement(stateStore.Load(new Size(window.MinWidth, window.MinHeight)));
            window.Closing += (_, _) => SavePlacement(stateStore, window);
            application.MainWindow = window;

            if (!string.IsNullOrWhiteSpace(migration.Warning))
            {
                window.Loaded += (_, _) => MessageBox.Show(
                    window,
                    migration.Warning,
                    ToolInfo.ProductName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            _ = application.Run(window);
            return SuccessExitCode;
        }
        catch (ApplicationPathException exception)
        {
            MessageBox.Show(
                exception.Message,
                ToolInfo.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return OutputErrorExitCode;
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"RTTI Diff Explorer could not start: {exception.Message}",
                ToolInfo.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return InternalErrorExitCode;
        }
    }

    private static void SavePlacement(WindowsWindowStateStore store, MainWindow window)
    {
        try
        {
            store.Save(window.CapturePlacement());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Window state is optional; a write failure must never block application shutdown.
        }
    }

    private static void HandleUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        MessageBox.Show(
            $"An unexpected error occurred: {eventArgs.Exception.Message}",
            ToolInfo.ProductName,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        eventArgs.Handled = true;
        if (sender is Application application)
        {
            application.Shutdown(InternalErrorExitCode);
        }
    }
}
