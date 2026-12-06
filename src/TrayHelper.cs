using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WPSClickFlow
{
    public class TrayHelper : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly SequenceEngine _engine;
        private readonly Action _openSettings;
        private readonly Action _resetBallPos;
        private readonly Action _exitApp;

        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private Icon _activeIcon;
        private Icon _pausedIcon;

        public TrayHelper(SequenceEngine engine, Action openSettings, Action resetBallPos, Action exitApp)
        {
            _engine = engine;
            _openSettings = openSettings;
            _resetBallPos = resetBallPos;
            _exitApp = exitApp;

            _activeIcon = CreateBallIcon(true);
            _pausedIcon = CreateBallIcon(false);

            _menu = new ContextMenuStrip();
            _menu.Opening += OnMenuOpening;

            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = _pausedIcon;
            _notifyIcon.Text = "WPS 鼠标序列助手";
            _notifyIcon.ContextMenuStrip = _menu;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += delegate
            {
                if (_openSettings != null) _openSettings();
            };

            _engine.StateChanged += RefreshTrayIcon;
            RefreshTrayIcon();
        }

        public void ShowStartupBalloon()
        {
            try
            {
                _notifyIcon.ShowBalloonTip(
                    2500,
                    "WPS 鼠标序列助手已启动",
                    "单击悬浮球切换启用/暂停，双击或右键悬浮球打开自定义设置。",
                    ToolTipIcon.Info);
            }
            catch { }
        }

        public void RefreshTrayIcon()
        {
            _notifyIcon.Icon = _engine.IsEnabled ? _activeIcon : _pausedIcon;
            string status = _engine.IsEnabled ? "运行中" : "已暂停";
            string tip = string.Format("WPS鼠标序列助手 - {0} (下一步:{1})", status, _engine.CurrentStep.GetBallLabel());
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _notifyIcon.Text = tip;
        }

        private void OnMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _menu.Items.Clear();

            var openItem = new ToolStripMenuItem("打开自定义设置...");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { if (_openSettings != null) _openSettings(); };
            _menu.Items.Add(openItem);

            string toggleLabel = _engine.IsEnabled ? "暂停鼠标序列" : "启用鼠标序列";
            if (_engine.Config.EnableToggleHotkey && !string.IsNullOrEmpty(_engine.Config.ToggleHotkey))
            {
                toggleLabel += " (" + _engine.Config.ToggleHotkey + ")";
            }
            var toggleItem = new ToolStripMenuItem(toggleLabel);
            toggleItem.Click += delegate { _engine.ToggleEnabled(); };
            _menu.Items.Add(toggleItem);

            string resetLabel = "重置回第 1 步";
            if (_engine.Config.EnableResetHotkey && !string.IsNullOrEmpty(_engine.Config.ResetHotkey))
            {
                resetLabel += " (" + _engine.Config.ResetHotkey + ")";
            }
            var resetItem = new ToolStripMenuItem(resetLabel);
            resetItem.Click += delegate { _engine.ResetToFirstStep(); };
            _menu.Items.Add(resetItem);

            _menu.Items.Add(new ToolStripSeparator());

            var presetMenu = new ToolStripMenuItem("快速切换方案");
            foreach (SequencePreset p in _engine.Config.Presets)
            {
                string id = p.Id;
                var item = new ToolStripMenuItem(p.Name + (p.Loop ? " [循环]" : " [单次]"));
                item.Checked = (p.Id == _engine.Config.ActivePresetId);
                item.Click += delegate { _engine.SelectPreset(id); };
                presetMenu.DropDownItems.Add(item);
            }
            _menu.Items.Add(presetMenu);

            var resetPosItem = new ToolStripMenuItem("重置悬浮球位置到右侧");
            resetPosItem.Click += delegate { if (_resetBallPos != null) _resetBallPos(); };
            _menu.Items.Add(resetPosItem);

            _menu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("退出程序");
            exitItem.Click += delegate { if (_exitApp != null) _exitApp(); };
            _menu.Items.Add(exitItem);
        }

        private static Icon CreateBallIcon(bool active)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color c1 = active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(71, 85, 105);
                Color c2 = active ? Color.FromArgb(13, 148, 136) : Color.FromArgb(30, 41, 59);

                using (var brush = new LinearGradientBrush(new Rectangle(2, 2, 28, 28), c1, c2, 45f))
                {
                    g.FillEllipse(brush, 2, 2, 28, 28);
                }

                using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 1.8f))
                {
                    g.DrawEllipse(pen, 3, 3, 26, 26);
                }

                // Draw crisp white cursor pointer glyph
                PointF[] pointer = new PointF[]
                {
                    new PointF(11f, 8f),
                    new PointF(11f, 23f),
                    new PointF(15.2f, 19.2f),
                    new PointF(18.5f, 24.5f),
                    new PointF(21.2f, 23f),
                    new PointF(17.8f, 17.8f),
                    new PointF(23f, 17.2f)
                };
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillPolygon(white, pointer);
                }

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

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            if (_activeIcon != null) _activeIcon.Dispose();
            if (_pausedIcon != null) _pausedIcon.Dispose();
        }
    }
}
