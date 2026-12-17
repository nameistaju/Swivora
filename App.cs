using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SwivoraWin
{
    public class SwivoraApp : Application
    {
        private SwivoraState _state;
        private LeftNotchWindow _left;
        private RightNotchWindow _right;
        private Forms.NotifyIcon _tray;
        private IntPtr _hotkeyHwnd;

        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_LEFT = 0x25;
        private const uint VK_RIGHT = 0x27;
        private const uint VK_V = 0x56;
        private const uint VK_M = 0x4D;

        private const int HK_LEFT_NOTCH = 9001;
        private const int HK_RIGHT_NOTCH = 9002;
        private const int HK_CLIPS = 9003;
        private const int HK_MIC_MUTE = 9004;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "SwivoraWin_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew) return;
                var app = new SwivoraApp();
                app.Run();
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            DispatcherUnhandledException += (s, ex) =>
            {
                AppLogger.Log("DispatcherUnhandledException", ex.Exception);
                ex.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
            {
                AppLogger.Log("AppDomain.UnhandledException", ex.ExceptionObject as Exception);
            };
            TaskScheduler.UnobservedTaskException += (s, ex) =>
            {
                AppLogger.Log("UnobservedTaskException", ex.Exception);
                ex.SetObserved();
            };

            _state = SwivoraStore.Load();
            Action save = () => SwivoraStore.Save(_state);

            Func<bool> fsGuard = () => _state.SuppressInFullscreen && FullscreenDetector.IsFullscreenActive();

            _left = new LeftNotchWindow(_state, save) { SuppressHoverCheck = fsGuard };
            _right = new RightNotchWindow(_state, save) { SuppressHoverCheck = fsGuard };
            _left.Show();
            _right.Show();

            RegisterGlobalHotkeys();
            SetupTray();

            var trimOnce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            trimOnce.Tick += (s, args) =>
            {
                trimOnce.Stop();
                SystemTools.TrimMemory();
            };
            trimOnce.Start();
        }

        private void RegisterGlobalHotkeys()
        {
            try
            {
                _hotkeyHwnd = new WindowInteropHelper(_right).Handle;
                if (_hotkeyHwnd == IntPtr.Zero) return;

                var src = HwndSource.FromHwnd(_hotkeyHwnd);
                if (src != null) src.AddHook(HotkeyWndProc);

                RegisterHotKey(_hotkeyHwnd, HK_LEFT_NOTCH, MOD_ALT, VK_LEFT);
                RegisterHotKey(_hotkeyHwnd, HK_RIGHT_NOTCH, MOD_ALT, VK_RIGHT);
                RegisterHotKey(_hotkeyHwnd, HK_CLIPS, MOD_CONTROL | MOD_SHIFT, VK_V);
                RegisterHotKey(_hotkeyHwnd, HK_MIC_MUTE, MOD_CONTROL | MOD_SHIFT, VK_M);
            }
            catch (Exception ex) { AppLogger.Log("RegisterGlobalHotkeys", ex); }
        }

        private IntPtr HotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HK_LEFT_NOTCH) { _left.ToggleForSearch(); handled = true; }
                else if (id == HK_RIGHT_NOTCH) { _right.ToggleExpand(); handled = true; }
                else if (id == HK_CLIPS) { _left.OpenToClipsTab(); handled = true; }
                else if (id == HK_MIC_MUTE)
                {
                    bool muted = _left.ToggleMicFromHotkey();
                    if (_tray != null)
                        _tray.ShowBalloonTip(1200, "SwivoraWin", muted ? "Microphone Muted" : "Microphone Live", Forms.ToolTipIcon.None);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void UnregisterGlobalHotkeys()
        {
            if (_hotkeyHwnd == IntPtr.Zero) return;
            try
            {
                UnregisterHotKey(_hotkeyHwnd, HK_LEFT_NOTCH);
                UnregisterHotKey(_hotkeyHwnd, HK_RIGHT_NOTCH);
                UnregisterHotKey(_hotkeyHwnd, HK_CLIPS);
                UnregisterHotKey(_hotkeyHwnd, HK_MIC_MUTE);
            }
            catch { }
        }

        private void SetupTray()
        {
            _tray = new Forms.NotifyIcon
            {
                Text = "SwivoraWin (Alt+Left / Alt+Right / Ctrl+Shift+V / Ctrl+Shift+M)",
                Icon = CreateTrayIconSafe(),
                Visible = true
            };

            var menu = new Forms.ContextMenuStrip();

            var startupItem = new Forms.ToolStripMenuItem("Start with Windows")
            {
                Checked = StartupManager.IsEnabled(),
                CheckOnClick = true
            };
            startupItem.CheckedChanged += (s, e) =>
            {
                bool ok = StartupManager.SetEnabled(startupItem.Checked);
                if (!ok) startupItem.Checked = StartupManager.IsEnabled();
            };
            menu.Items.Add(startupItem);

            var fsItem = new Forms.ToolStripMenuItem("Suppress in Fullscreen (Games/Movies)")
            {
                Checked = _state.SuppressInFullscreen,
                CheckOnClick = true
            };
            fsItem.CheckedChanged += (s, e) =>
            {
                _state.SuppressInFullscreen = fsItem.Checked;
                SwivoraStore.Save(_state);
            };
            menu.Items.Add(fsItem);
            menu.Items.Add(new Forms.ToolStripSeparator());

            var pinBoth = new Forms.ToolStripMenuItem("Pin Both Notches Open");
            pinBoth.Click += (s, e) => { _left.SetPinned(true); _right.SetPinned(true); };
            menu.Items.Add(pinBoth);

            var autoHideBoth = new Forms.ToolStripMenuItem("Auto-Hide Both (Hover Edge)");
            autoHideBoth.Click += (s, e) => { _left.SetPinned(false); _right.SetPinned(false); };
            menu.Items.Add(autoHideBoth);

            menu.Items.Add(new Forms.ToolStripSeparator());

            var toggleLeft = new Forms.ToolStripMenuItem("Show Left Notch (Drop & Tools)") { Checked = true, CheckOnClick = true };
            toggleLeft.CheckedChanged += (s, e) => { if (toggleLeft.Checked) _left.Show(); else _left.Hide(); };
            menu.Items.Add(toggleLeft);

            var toggleRight = new Forms.ToolStripMenuItem("Show Right Notch (Overview & Convert)") { Checked = true, CheckOnClick = true };
            toggleRight.CheckedChanged += (s, e) => { if (toggleRight.Checked) _right.Show(); else _right.Hide(); };
            menu.Items.Add(toggleRight);

            menu.Items.Add(new Forms.ToolStripSeparator());
            var exit = new Forms.ToolStripMenuItem("Exit SwivoraWin");
            exit.Click += (s, e) =>
            {
                UnregisterGlobalHotkeys();
                SystemTools.DisableKeepAwake();
                _tray.Visible = false;
                _tray.Dispose();
                Shutdown();
            };
            menu.Items.Add(exit);

            _tray.ContextMenuStrip = menu;
        }

        private static Icon CreateTrayIconSafe()
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(14, 14, 18));
                using (var b1 = new SolidBrush(Color.FromArgb(168, 85, 247)))
                    g.FillRectangle(b1, 2, 3, 4, 10);
                using (var b2 = new SolidBrush(Color.FromArgb(56, 189, 248)))
                    g.FillRectangle(b2, 10, 3, 4, 10);

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            UnregisterGlobalHotkeys();
            SystemTools.DisableKeepAwake();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            base.OnExit(e);
        }
    }
}
