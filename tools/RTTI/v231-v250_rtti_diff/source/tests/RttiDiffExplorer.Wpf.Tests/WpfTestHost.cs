using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Windows;

namespace RttiDiffExplorer.Wpf.Tests;

internal static class WpfTestHost
{
    private static readonly BlockingCollection<Action> Work = new();
    private static readonly ManualResetEventSlim Ready = new();
    private static readonly Thread UiThread = StartUiThread();
    private static ResourceDictionary? Theme;

    public static T Run<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Thread.CurrentThread == UiThread)
        {
            return action();
        }

        Ready.Wait();
        T? result = default;
        Exception? failure = null;
        using var completed = new ManualResetEventSlim();
        Work.Add(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                completed.Set();
            }
        });
        completed.Wait();
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return result!;
    }

    public static ResourceDictionary LoadTheme() => Run(() =>
    {
        if (Theme is not null)
        {
            return Theme;
        }

        Theme = new ResourceDictionary
        {
            Source = new Uri(
                "pack://application:,,,/RttiDiffExplorer.Design.Wpf;component/Themes/Theme.xaml",
                UriKind.Absolute),
        };
        Application.Current.Resources.MergedDictionaries.Add(Theme);
        return Theme;
    });

    private static Thread StartUiThread()
    {
        var thread = new Thread(() =>
        {
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Ready.Set();
            foreach (var action in Work.GetConsumingEnumerable())
            {
                action();
            }
        })
        {
            IsBackground = true,
            Name = "WPF test host",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return thread;
    }
}
