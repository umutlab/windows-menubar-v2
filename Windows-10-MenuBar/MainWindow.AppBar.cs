using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows_10_MenuBar.Interop;
using Windows_10_MenuBar.Services;

namespace Windows_10_MenuBar;

public partial class MainWindow
{
    // ── Gradient theme animation ──────────────────────────────────────────────

    private Storyboard? _activeGradientSb;
    private Storyboard? _activeDynamicColorSb;

    internal void OnGradientThemeRequested(string themeName)
    {
        // Önceki animasyonu temiz durdur
        _activeGradientSb?.Stop(this);
        _activeGradientSb = null;

        if (themeName == "Stop") return;

        try
        {
            // Cache'den al — her değişimde yeni Storyboard oluşturma
            var sb = GradientThemeService.GetStoryboard(themeName);

            // Freeze edilmiş sb doğrudan Begin ile kullanılamaz;
            // Clone alıp bu Window'un NameScope'una register et
            var sbClone = sb.Clone();
            sbClone.Begin(this, HandoffBehavior.SnapshotAndReplace, isControllable: true);
            _activeGradientSb = sbClone;
        }
        catch { }
    }

    // ── Dynamic theme color animation ─────────────────────────────────────────

    internal void OnDynamicThemeAnimationRequested(string hexColor)
    {
        try
        {
            // Önceki animasyonu durdur
            _activeDynamicColorSb?.Stop(this);
            _activeDynamicColorSb = null;

            // Yeni rengi parse et
            var targetColor = (System.Windows.Media.Color)
                System.Windows.Media.ColorConverter.ConvertFromString(hexColor);

            // Smooth color transition (800ms) - optimize için GPU accelerated
            var sb = new Storyboard();
            
            // Stop0 animasyonu
            var anim0 = new System.Windows.Media.Animation.ColorAnimation
            {
                To = targetColor,
                Duration = TimeSpan.FromMilliseconds(800),
                EasingFunction = new System.Windows.Media.Animation.CubicEase 
                { 
                    EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut 
                }
            };
            Storyboard.SetTarget(anim0, BarStop0);
            Storyboard.SetTargetProperty(anim0, new PropertyPath(System.Windows.Media.GradientStop.ColorProperty));
            sb.Children.Add(anim0);

            // Stop1 animasyonu (aynı renk - düz renk efekti)
            var anim1 = new System.Windows.Media.Animation.ColorAnimation
            {
                To = targetColor,
                Duration = TimeSpan.FromMilliseconds(800),
                EasingFunction = new System.Windows.Media.Animation.CubicEase 
                { 
                    EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut 
                }
            };
            Storyboard.SetTarget(anim1, BarStop1);
            Storyboard.SetTargetProperty(anim1, new PropertyPath(System.Windows.Media.GradientStop.ColorProperty));
            sb.Children.Add(anim1);

            // ViewModel'i de güncelle (animasyon bitince)
            sb.Completed += (s, e) =>
            {
                _viewModel.BarBackground = hexColor;
            };

            sb.Begin(this, true);
            _activeDynamicColorSb = sb;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Dynamic animation error: {ex.Message}");
            // Fallback: animasyonsuz değişim
            _viewModel.BarBackground = hexColor;
            ApplyBarVisuals();
        }
    }

    // ── Notification flash ────────────────────────────────────────────────────

    /// <summary>
    /// Bar'ın tamamını kısa süre beyazca parlatır — yeni bildirim sinyali.
    /// FlashOverlay adlı Border'ın Opacity'sini Storyboard ile anime eder.
    /// </summary>
    internal void TriggerFlashAnimation()
    {
        try
        {
            var sb = (System.Windows.Media.Animation.Storyboard)
                FindResource("SbFlash");
            sb.Begin(this, true);
        }
        catch { }
    }

    // ── WndProc ───────────────────────────────────────────────────────────────

    private static readonly int TaskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string message);

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_WINDOWPOSCHANGING = 0x0046;
        const int WM_SYSCOMMAND = 0x0112;
        const int SC_CLOSE = 0xF060;

        // Explorer yeniden başlayınca ayrılan alan kaybolur; yeniden kaydol
        if (msg == TaskbarCreatedMessage)
        {
            AppBarInterop.Forget(hwnd);
            AppBarInterop.RegisterBar(this, _viewModel.Settings.BarHeight);
        }

        // Alt+F4 veya X butonu - kapatmayı engelle, gizle
        if (msg == WM_SYSCOMMAND && ((int)wParam & 0xFFF0) == SC_CLOSE)
        {
            handled = true;
            HideBar();
            App.TrayIcon?.SyncVisibility(false);
            return IntPtr.Zero;
        }

        if (msg == WM_WINDOWPOSCHANGING && !_suppressPositionLock)
        {
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((pos.flags & 0x0002) == 0)   // SWP_NOMOVE not set → monitörün sol üstüne sabitle
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                pos.x = (int)Math.Round(ScreenArea.Left * dpi.DpiScaleX);
                pos.y = (int)Math.Round(ScreenArea.Top  * dpi.DpiScaleY);
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS
    {
        public IntPtr hwnd, hwndInsertAfter;
        public int x, y, cx, cy;
        public uint flags;
    }

    // ── Fullscreen detection ──────────────────────────────────────────────────

    private void FullscreenTimer_Tick(object? sender, EventArgs e)
    {
        bool shouldHide = NativeMethods.IsFullscreenAppRunning(_ownHwnd)
                       && _viewModel.Settings.HideOnFullscreen;

        // Kullanıcı (veya çoklu monitör modu) bar'ı gizlediyse tam ekran mantığı geri açmasın
        if (!IsVisible && !_isHiddenByFullscreen) return;

        if (shouldHide && !_isHiddenByFullscreen)
        {
            _isHiddenByFullscreen = true;
            AppBarInterop.UnregisterBar(this);
            this.Topmost    = false;
            this.Visibility = Visibility.Hidden;
        }
        else if (!shouldHide && _isHiddenByFullscreen)
        {
            _isHiddenByFullscreen = false;
            this.Visibility = Visibility.Visible;
            this.Topmost    = true;
            AppBarInterop.RegisterBar(this, _viewModel.Settings.BarHeight);
            if (_viewModel.Settings.AutoHide) this.Opacity = 0;
        }
    }

    // ── Auto-hide ─────────────────────────────────────────────────────────────

    internal void SetupAutoHide()
    {
        _autoHideTimer?.Stop();
        _autoHideTimer = null;
        this.Opacity   = 0;

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _autoHideTimer.Tick += (_, _) =>
        {
            if (_isHiddenByFullscreen) return;
            GetCursorPos(out var pt);
            // İmleç fiziksel piksel, bar ölçüleri DIP
            var dpi  = VisualTreeHelper.GetDpi(this);
            var x    = pt.X / dpi.DpiScaleX;
            var y    = pt.Y / dpi.DpiScaleY;
            var area = ScreenArea;
            bool isOver = x >= area.Left && x < area.Right
                       && y >= area.Top && y <= area.Top + _viewModel.Settings.BarHeight + 2;
            this.Opacity = isOver || SettingsPopup.IsOpen ? 1 : 0;
        };
        _autoHideTimer.Start();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);
}
