using System.Windows;
using VideoDownloader.App.Services;

namespace VideoDownloader.App;

public partial class App : Application
{
    private static Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(true, "VideoD.App.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            // Zaten calisan ornek var: onu one getir ve cik
            PipeServer.TrySendToRunningInstance("{\"type\":\"activate\"}");
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
