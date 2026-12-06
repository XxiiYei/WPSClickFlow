using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WPSClickFlow
{
    public class FloatingBallWindow : Window
    {
        private const double ShadowMargin = 14.0;

        private readonly SequenceEngine _engine;
        private readonly Action _openSettingsCallback;

        private readonly Grid _rootGrid;
        private readonly Grid _ballContainer;
        private readonly ScaleTransform _pulseScale;
        private readonly Ellipse _bodyEllipse;
        private readonly Ellipse _glossEllipse;
        private readonly Ellipse _trackRing;
        private readonly Path _progressArc;
        private readonly Ellipse _statusDot;
        private readonly TextBlock _topText;
        private readonly TextBlock _mainText;

        private readonly DispatcherTimer _singleClickTimer;
        private bool _waitingSecondClick;

        private bool _mouseDown;
        private bool _isDragging;
        private NativeMethods.POINT _dragStartCursor;
        private double _dragStartLeft;
        private double _dragStartTop;

        public FloatingBallWindow(SequenceEngine engine, Action openSettingsCallback)
        {
            _engine = engine;
            _openSettingsCallback = openSettingsCallback;

            Title = "WPS 鼠标序列悬浮球";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Cursor = Cursors.Hand;

            _pulseScale = new ScaleTransform(1.0, 1.0);

            _rootGrid = new Grid();
            _rootGrid.Background = Brushes.Transparent;

            _ballContainer = new Grid();
            _ballContainer.RenderTransformOrigin = new Point(0.5, 0.5);
            _ballContainer.RenderTransform = _pulseScale;
            _ballContainer.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.34,
                Direction = 270
            };

            _bodyEllipse = new Ellipse();
            _bodyEllipse.Stroke = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
            _bodyEllipse.StrokeThickness = 1.5;

            _glossEllipse = new Ellipse();
            _glossEllipse.IsHitTestVisible = false;
            _glossEllipse.VerticalAlignment = VerticalAlignment.Top;
            _glossEllipse.HorizontalAlignment = HorizontalAlignment.Center;
            _glossEllipse.Fill = new LinearGradientBrush(
                Color.FromArgb(72, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255),
                90);

            _trackRing = new Ellipse();
            _trackRing.IsHitTestVisible = false;
            _trackRing.Fill = Brushes.Transparent;
            _trackRing.Stroke = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
            _trackRing.StrokeThickness = 3.0;

            _progressArc = new Path();
            _progressArc.IsHitTestVisible = false;
            _progressArc.Stroke = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255));
            _progressArc.StrokeThickness = 3.2;
            _progressArc.StrokeStartLineCap = PenLineCap.Round;
            _progressArc.StrokeEndLineCap = PenLineCap.Round;

            var textStack = new StackPanel();
            textStack.VerticalAlignment = VerticalAlignment.Center;
            textStack.HorizontalAlignment = HorizontalAlignment.Center;
            textStack.IsHitTestVisible = false;

            var topRow = new StackPanel();
            topRow.Orientation = Orientation.Horizontal;
            topRow.HorizontalAlignment = HorizontalAlignment.Center;
            topRow.Margin = new Thickness(0, 0, 0, 1);

            _statusDot = new Ellipse();
            _statusDot.Width = 6;
            _statusDot.Height = 6;
            _statusDot.Margin = new Thickness(0, 0, 3, 0);
            _statusDot.VerticalAlignment = VerticalAlignment.Center;

            _topText = new TextBlock();
            _topText.FontFamily = new FontFamily("Microsoft YaHei UI");
            _topText.FontSize = 10;
            _topText.FontWeight = FontWeights.SemiBold;
            _topText.Foreground = new SolidColorBrush(Color.FromArgb(230, 241, 245, 249));
            _topText.VerticalAlignment = VerticalAlignment.Center;

            topRow.Children.Add(_statusDot);
            topRow.Children.Add(_topText);

            _mainText = new TextBlock();
            _mainText.FontFamily = new FontFamily("Microsoft YaHei UI");
            _mainText.FontSize = 15;
            _mainText.FontWeight = FontWeights.Bold;
            _mainText.Foreground = Brushes.White;
            _mainText.HorizontalAlignment = HorizontalAlignment.Center;
            _mainText.TextAlignment = TextAlignment.Center;

            textStack.Children.Add(topRow);
            textStack.Children.Add(_mainText);

            _ballContainer.Children.Add(_bodyEllipse);
            _ballContainer.Children.Add(_glossEllipse);
            _ballContainer.Children.Add(_trackRing);
            _ballContainer.Children.Add(_progressArc);
            _ballContainer.Children.Add(textStack);

            _rootGrid.Children.Add(_ballContainer);
            Content = _rootGrid;

            _singleClickTimer = new DispatcherTimer();
            _singleClickTimer.Interval = TimeSpan.FromMilliseconds(220);
            _singleClickTimer.Tick += OnSingleClickTimerTick;

            MouseLeftButtonDown += OnBallLeftDown;
            MouseMove += OnBallMouseMove;
            MouseLeftButtonUp += OnBallLeftUp;
            MouseRightButtonUp += OnBallRightUp;
            MouseEnter += OnBallMouseEnter;
            MouseLeave += OnBallMouseLeave;

            ApplyAppearanceAndPosition(false);
            RefreshVisualState();

            _engine.StateChanged += RefreshVisualState;
            _engine.StepExecuted += OnStepExecuted;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            IntPtr exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            long newStyle = exStyle.ToInt64() | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(newStyle));
        }

        public void ApplyAppearanceAndPosition(bool resetToDefaultPos)
        {
            AppConfig cfg = _engine.Config;
            double d = cfg.BallSize;
            Width = d + ShadowMargin * 2;
            Height = d + ShadowMargin * 2;

            _ballContainer.Width = d;
            _ballContainer.Height = d;

            _bodyEllipse.Width = d;
            _bodyEllipse.Height = d;

            _glossEllipse.Width = d * 0.72;
            _glossEllipse.Height = d * 0.38;
            _glossEllipse.Margin = new Thickness(0, d * 0.06, 0, 0);

            _trackRing.Width = d - 6;
            _trackRing.Height = d - 6;

            Opacity = cfg.BallOpacity;

            Rect workArea = SystemParameters.WorkArea;
            if (resetToDefaultPos || cfg.BallLeft < 0 || cfg.BallTop < 0)
            {
                Left = workArea.Right - Width - 26;
                Top = workArea.Top + Math.Max(80, (workArea.Height - Height) * 0.35);
                cfg.BallLeft = Left;
                cfg.BallTop = Top;
                ConfigStore.Save(cfg);
            }
            else
            {
                Left = Clamp(cfg.BallLeft, SystemParameters.VirtualScreenLeft - Width * 0.4,
                    SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width * 0.6);
                Top = Clamp(cfg.BallTop, SystemParameters.VirtualScreenTop - Height * 0.4,
                    SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height * 0.6);
            }

            RefreshVisualState();
        }

        public void RefreshVisualState()
        {
            SequencePreset preset = _engine.ActivePreset;
            ClickStep nextStep = _engine.CurrentStep;
            ActionMetadata meta = ActionCatalog.Get(nextStep.ActionEnum);

            int total = (preset.Steps != null && preset.Steps.Count > 0) ? preset.Steps.Count : 1;
            int stepNumber = _engine.CurrentStepIndex + 1;
            string label = nextStep.GetBallLabel();

            if (_engine.IsEnabled)
            {
                Color c1 = ParseColor(meta.PrimaryColorHex, Color.FromRgb(37, 99, 235));
                Color c2 = ParseColor(meta.SecondaryColorHex, Color.FromRgb(29, 78, 216));
                _bodyEllipse.Fill = new LinearGradientBrush(c1, c2, 45);
                _bodyEllipse.Stroke = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255));

                _statusDot.Fill = new SolidColorBrush(Color.FromRgb(134, 239, 172));
                string loopSymbol = preset.Loop ? "↻" : "⇥";
                _topText.Text = string.Format("{0}/{1} {2}", stepNumber, total, loopSymbol);
                _topText.Foreground = new SolidColorBrush(Color.FromArgb(240, 248, 250, 252));

                _mainText.Text = label;
                _mainText.Foreground = Brushes.White;

                _trackRing.Visibility = Visibility.Visible;
                _progressArc.Visibility = Visibility.Visible;
                UpdateProgressArc((double)stepNumber / total);
            }
            else
            {
                _bodyEllipse.Fill = new LinearGradientBrush(
                    Color.FromRgb(51, 65, 85),
                    Color.FromRgb(30, 41, 59),
                    45);
                _bodyEllipse.Stroke = new SolidColorBrush(Color.FromArgb(95, 148, 163, 184));

                _statusDot.Fill = ParseBrush(meta.PrimaryColorHex, Color.FromRgb(148, 163, 184));
                _topText.Text = "已暂停";
                _topText.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));

                _mainText.Text = string.Format("{0}·{1}", stepNumber, label);
                _mainText.Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240));

                _trackRing.Visibility = Visibility.Collapsed;
                _progressArc.Visibility = Visibility.Collapsed;
            }

            // Dynamic font sizing based on ball diameter and label length
            double scale = _engine.Config.BallSize / 70.0;
            _topText.FontSize = Math.Max(8.5, 10.0 * scale);
            int textLen = (_mainText.Text ?? "").Length;
            if (textLen <= 2)
            {
                _mainText.FontSize = 15.5 * scale;
            }
            else if (textLen == 3)
            {
                _mainText.FontSize = 13.0 * scale;
            }
            else if (textLen == 4)
            {
                _mainText.FontSize = 11.5 * scale;
            }
            else
            {
                _mainText.FontSize = 10.2 * scale;
            }

            string scopeText = _engine.Config.ScopeEnum == TargetScope.WpsOnly
                ? "仅 WPS 生效"
                : (_engine.Config.ScopeEnum == TargetScope.WpsAndExcel ? "WPS + Excel 生效" : "全局生效");

            ToolTip = string.Format(
                "方案: {0} ({1})\n状态: {2} | {3}\n下一步: 第 {4} 步 - {5}\n\n左键单击: 启用/暂停  |  双击或右键: 打开设置  |  按住拖动: 移动位置",
                preset.Name,
                preset.Loop ? "循环" : "非循环",
                _engine.IsEnabled ? "运行中" : "已暂停",
                scopeText,
                stepNumber,
                nextStep.GetFullSummary());
        }

        private void UpdateProgressArc(double ratio)
        {
            double d = _engine.Config.BallSize;
            double radius = (d - 6.0) / 2.0;
            double center = d / 2.0;

            if (ratio >= 0.999)
            {
                // Draw nearly full circle (359.5 deg)
                ratio = 0.998;
            }
            if (ratio <= 0.01)
            {
                _progressArc.Data = null;
                return;
            }

            double angleRad = ratio * 2.0 * Math.PI;
            double startX = center;
            double startY = center - radius;
            double endX = center + radius * Math.Sin(angleRad);
            double endY = center - radius * Math.Cos(angleRad);
            bool isLargeArc = ratio > 0.5;

            var figure = new PathFigure();
            figure.StartPoint = new Point(startX, startY);
            figure.IsClosed = false;
            figure.Segments.Add(new ArcSegment(
                new Point(endX, endY),
                new Size(radius, radius),
                0,
                isLargeArc,
                SweepDirection.Clockwise,
                true));

            var geom = new PathGeometry();
            geom.Figures.Add(figure);
            _progressArc.Data = geom;
        }

        private void OnStepExecuted(ClickStep step, int index)
        {
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(65))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

            _pulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            _pulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private void OnBallLeftDown(object sender, MouseButtonEventArgs e)
        {
            _mouseDown = true;
            _isDragging = false;
            NativeMethods.GetCursorPos(out _dragStartCursor);
            _dragStartLeft = Left;
            _dragStartTop = Top;
            CaptureMouse();
            e.Handled = true;
        }

        private void OnBallMouseMove(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;

            NativeMethods.POINT cur;
            if (!NativeMethods.GetCursorPos(out cur)) return;

            int dxPx = cur.X - _dragStartCursor.X;
            int dyPx = cur.Y - _dragStartCursor.Y;

            if (!_isDragging && (Math.Abs(dxPx) > 5 || Math.Abs(dyPx) > 5))
            {
                _isDragging = true;
                _waitingSecondClick = false;
                _singleClickTimer.Stop();
            }

            if (_isDragging)
            {
                double scaleX = 1.0;
                double scaleY = 1.0;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix m = src.CompositionTarget.TransformFromDevice;
                    scaleX = m.M11;
                    scaleY = m.M22;
                }

                Left = _dragStartLeft + dxPx * scaleX;
                Top = _dragStartTop + dyPx * scaleY;
            }
        }

        private void OnBallLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (!_mouseDown) return;
            _mouseDown = false;
            ReleaseMouseCapture();
            e.Handled = true;

            if (_isDragging)
            {
                _isDragging = false;
                _engine.Config.BallLeft = Left;
                _engine.Config.BallTop = Top;
                ConfigStore.Save(_engine.Config);
                return;
            }

            if (_waitingSecondClick)
            {
                _waitingSecondClick = false;
                _singleClickTimer.Stop();
                if (_openSettingsCallback != null)
                {
                    _openSettingsCallback();
                }
            }
            else
            {
                _waitingSecondClick = true;
                _singleClickTimer.Start();
            }
        }

        private void OnSingleClickTimerTick(object sender, EventArgs e)
        {
            _singleClickTimer.Stop();
            if (_waitingSecondClick)
            {
                _waitingSecondClick = false;
                _engine.ToggleEnabled();
            }
        }

        private void OnBallRightUp(object sender, MouseButtonEventArgs e)
        {
            _waitingSecondClick = false;
            _singleClickTimer.Stop();
            e.Handled = true;
            if (_openSettingsCallback != null)
            {
                _openSettingsCallback();
            }
        }

        private void OnBallMouseEnter(object sender, MouseEventArgs e)
        {
            Opacity = 1.0;
        }

        private void OnBallMouseLeave(object sender, MouseEventArgs e)
        {
            Opacity = _engine.Config.BallOpacity;
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            try
            {
                object parsed = ColorConverter.ConvertFromString(hex);
                if (parsed is Color) return (Color)parsed;
            }
            catch { }
            return fallback;
        }

        private static SolidColorBrush ParseBrush(string hex, Color fallback)
        {
            return new SolidColorBrush(ParseColor(hex, fallback));
        }

        private static double Clamp(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
