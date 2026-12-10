using System.Threading;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Services;

namespace Windows_10_MenuBar;

public partial class App : System.Windows.Application
{
    public static TrayIconService? TrayIcon { get; private set; }
    public static MonitorManager? MonitorManager { get; private set; }

    /// <summary>
    /// Tüm arka plan servis loop'larını iptal etmek için kullanılır.
    /// OnExit'te Cancel() çağrılır.
    /// </summary>
    public static CancellationTokenSource AppCts { get; } = new();

    /// <summary>Kullanıcı gerçekten çıkmak istedi; pencereler kapanmayı engellemesin.</summary>
    public static bool IsQuitting { get; private set; }

    private MainWindow? _primaryWindow;
    private Mutex? _singleInstance;

    public static void Quit()
    {
        IsQuitting = true;
        Current.Shutdown();
    }

    protected override void OnSessionEnding(System.Windows.SessionEndingCancelEventArgs e)
    {
        IsQuitting = true;
        base.OnSessionEnding(e);
    }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) => Log.Error("beklenmeyen hata", args.Exception);
        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        // İkinci kopya ikinci bir AppBar alanı ayırmasın
        _singleInstance = new Mutex(true, @"Local\Windows10MenuBar", out bool isFirst);
        if (!isFirst)
        {
            Quit();
            return;
        }

        TrayIcon = new TrayIconService();

        var mainWindow = new MainWindow();
        _primaryWindow = mainWindow;
        MainWindow = mainWindow;

        // Çoklu monitör desteğini ayarlardan kontrol et
        if (mainWindow._viewModel.Settings.EnableMultiMonitor)
        {
            // MonitorManager tüm monitörleri yönetir
            MonitorManager = new MonitorManager(mainWindow._viewModel.Settings);
            MonitorManager.Initialize();
            
            // Primary window'u gizle (MonitorManager her monitörde bar açtı)
            mainWindow.Hide();
        }
        else
        {
            // Tek monitör modu - sadece primary window'u göster
            mainWindow.Show();
        }

        TrayIcon.VisibilityToggled += (_, isVisible) =>
        {
            if (mainWindow._viewModel.Settings.EnableMultiMonitor && MonitorManager != null)
            {
                // Çoklu monitör: tüm bar'ları göster/gizle
                var instances = MonitorManager.GetInstances();
                foreach (var instance in instances)
                {
                    if (isVisible) instance.Window.ShowBar();
                    else           instance.Window.HideBar();
                }
            }
            else
            {
                // Tek monitör
                if (isVisible) mainWindow.ShowBar();
                else           mainWindow.HideBar();
            }
            TrayIcon.SyncVisibility(isVisible);
        };
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        // Kendi kaydetme olayı olmayan ayarlar (ör. hava durumu saydamlığı); ikinci kopya yazmasın
        if (TrayIcon != null) SettingsService.Save();
        AppCts.Cancel();      // tüm loop'lara dur sinyali
        AppCts.Dispose();
        MonitorManager?.Dispose();
        TrayIcon?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Çoklu monitör modunu aç/kapat
    /// </summary>
    public static void ToggleMultiMonitor(bool enable, MainWindow primaryWindow)
    {
        if (enable)
        {
            // Çoklu monitör modunu aktifleştir
            if (MonitorManager == null)
            {
                MonitorManager = new MonitorManager(primaryWindow._viewModel.Settings);
                MonitorManager.Initialize();
            }
            
            // Primary window'u gizle ve ayırdığı alanı bırak
            primaryWindow.HideBar();
        }
        else
        {
            // Çoklu monitör modunu kapat
            if (MonitorManager != null)
            {
                MonitorManager.Dispose();
                MonitorManager = null;
            }
            
            // Primary window'u göster
            primaryWindow.ShowBar();
        }
    }

    /// <summary>
    /// Tüm monitörleri senkronize et
    /// </summary>
    public static void SyncAllMonitors()
    {
        MonitorManager?.SyncAllBars();
    }

    /// <summary>
    /// Monitör profillerini eşitle
    /// </summary>
    public static void EqualizeMonitorProfiles()
    {
        MonitorManager?.EqualizeProfiles();
    }
}
