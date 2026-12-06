using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace WPSClickFlow
{
    public class CursorBadgeWindow : Window
    {
        private readonly SequenceEngine _engine;
        private readonly DispatcherTimer _followTimer;
        private readonly Border _pillBorder;
        private readonly TextBlock _badgeText;

        public CursorBadgeWindow(SequenceEngine engine)
        {
            _engine = engine;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;

            _badgeText = new TextBlock();
            _badgeText.FontFamily = new FontFamily("Microsoft YaHei UI");
            _badgeText.FontSize = 11.5;
            _badgeText.FontWeight = FontWeights.SemiBold;
            _badgeText.Foreground = Brushes.White;

            _pillBorder = new Border();
            _pillBorder.CornerRadius = new CornerRadius(10);
            _pillBorder.Padding = new Thickness(8, 3, 8, 3);
            _pillBorder.Margin = new Thickness(4);
            _pillBorder.Child = _badgeText;
            _pillBorder.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 6,
                ShadowDepth = 1,
                Opacity = 0.28
            };

            Content = _pillBorder;

            _followTimer = new DispatcherTimer();
            _followTimer.Interval = TimeSpan.FromMilliseconds(28);
            _followTimer.Tick += OnFollowTick;

            _engine.StateChanged += RefreshState;
            RefreshState();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            IntPtr exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            long newStyle = exStyle.ToInt64()
                | NativeMethods.WS_EX_TOOLWINDOW
                | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_TRANSPARENT;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(newStyle));
        }

        public void RefreshState()
        {
            bool shouldTrack = _engine.Config.ShowCursorBadge && _engine.IsEnabled;
            if (!shouldTrack)
            {
                _followTimer.Stop();
                if (IsVisible) Hide();
                return;
            }

            ClickStep next = _engine.CurrentStep;
            ActionMetadata meta = ActionCatalog.Get(next.ActionEnum);
            int stepNo = _engine.CurrentStepIndex + 1;

            _badgeText.Text = string.Format("{0}·{1}", stepNo, next.GetBallLabel());
            try
            {
                Color c = (Color)ColorConverter.ConvertFromString(meta.PrimaryColorHex);
                _pillBorder.Background = new SolidColorBrush(Color.FromArgb(232, c.R, c.G, c.B));
            }
            catch
            {
                _pillBorder.Background = new SolidColorBrush(Color.FromArgb(232, 37, 99, 235));
            }

            if (!_followTimer.IsEnabled)
            {
                _followTimer.Start();
            }
            UpdatePositionAndVisibility();
        }

        private void OnFollowTick(object sender, EventArgs e)
        {
            UpdatePositionAndVisibility();
        }

        private void UpdatePositionAndVisibility()
        {
            if (!_engine.Config.ShowCursorBadge || !_engine.IsEnabled)
            {
                if (IsVisible) Hide();
                return;
            }

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;

            bool targetActive = WindowDetector.IsForegroundTargetValid(_engine.Config.ScopeEnum);
            if (!targetActive)
            {
                if (IsVisible) Hide();
                return;
            }

            if (!IsVisible)
            {
                Show();
            }

            double scaleX = 1.0;
            double scaleY = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformFromDevice;
                scaleX = m.M11;
                scaleY = m.M22;
            }

            Left = pt.X * scaleX + 16;
            Top = pt.Y * scaleY + 18;
        }
    }
}
