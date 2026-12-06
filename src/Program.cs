using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace WPSClickFlow
{
    public class ClickFlowApp : Application
    {
        private Mutex _instanceMutex;
        private SequenceEngine _engine;
        private FloatingBallWindow _ballWindow;
        private CursorBadgeWindow _badgeWindow;
        private SettingsWindow _settingsWindow;
        private TrayHelper _tray;

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "WPSClickFlow_SingleInstance_Mutex_v1", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "WPS 鼠标序列助手已经在运行中！\n请查看桌面上的悬浮球或右下角系统托盘图标。",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var app = new ClickFlowApp();
                app._instanceMutex = mutex;
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += OnDispatcherUnhandledException;
                app.Run();
            }
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            // Prevent transient UI/clipboard exceptions from terminating or stalling the hook thread
            e.Handled = true;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            AppConfig config = ConfigStore.Load();
            _engine = new SequenceEngine(config, Dispatcher);

            _ballWindow = new FloatingBallWindow(_engine, OpenSettingsWindow);
            _badgeWindow = new CursorBadgeWindow(_engine);
            _settingsWindow = new SettingsWindow(
                _engine,
                delegate { _ballWindow.ApplyAppearanceAndPosition(false); },
                delegate { _ballWindow.ApplyAppearanceAndPosition(true); },
                ExitApplication);

            _tray = new TrayHelper(
                _engine,
                OpenSettingsWindow,
                delegate { _ballWindow.ApplyAppearanceAndPosition(true); },
                ExitApplication);

            _engine.StartHooks();
            _ballWindow.Show();
            _tray.ShowStartupBalloon();
        }

        private void OpenSettingsWindow()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.ShowAndActivate();
            }
        }

        private void ExitApplication()
        {
            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
            if (_engine != null)
            {
                _engine.Dispose();
                _engine = null;
            }
            if (_settingsWindow != null)
            {
                _settingsWindow.ForceClose();
            }
            if (_badgeWindow != null)
            {
                _badgeWindow.Close();
            }
            if (_ballWindow != null)
            {
                _ballWindow.Close();
            }
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
            if (_engine != null)
            {
                _engine.Dispose();
                _engine = null;
            }
            base.OnExit(e);
        }
    }
}
