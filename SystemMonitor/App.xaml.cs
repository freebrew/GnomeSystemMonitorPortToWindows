using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Windows;
using SystemMonitor.Rendering;
using SystemMonitor.Services;

namespace SystemMonitor;

[SuppressMessage("Design", "CA1001", Justification = "WPF owns the lifetime; the mutex is disposed in OnExit.")]
public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(initiallyOwned: true, @"Local\SystemMonitor.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            // Exit in an orderly way, so the tray icon is removed, and say why.
            Log.Error("Unhandled error", args.Exception);
            args.Handled = true;
            MessageBox.Show(
                $"System Monitor has to close. Details are in {Log.FilePath}",
                "System Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        };
        ChartSetup.UseDarkTheme();
        MainWindow = new MainWindow();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
