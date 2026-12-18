using System.Windows;
namespace OpenHub.App;

public partial class App : System.Windows.Application
{
    TrayIcon? tray;
    HeadphoneMonitor? headphones;
    Mutex? singleton;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool inspect = e.Args.Contains("--inspect");
        singleton = new Mutex(true, inspect ? @"Local\OpenHub.Inspect" : @"Local\OpenHub.Desktop", out bool first);
        if (!first) { Shutdown(); return; }
        var window = new MainWindow(inspect, e.Args.Contains("--live"), e.Args.Contains("--shortcuts"));
        MainWindow = window;
        if (inspect)
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
            return;
        }
        headphones = new HeadphoneMonitor();
        tray = new TrayIcon(window, headphones);
        if (e.Args.Contains("--firmware")) window.OpenFirmware();
        if (!e.Args.Contains("--tray")) window.Show();
        if (e.Args.Contains("--keyboard")) window.ShowKeyboard();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose(); headphones?.Dispose(); singleton?.Dispose();
        base.OnExit(e);
    }
}
