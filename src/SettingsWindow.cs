using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WPSClickFlow
{
    public class SettingsWindow : Window
    {
        private readonly SequenceEngine _engine;
        private readonly Action _applyBallAppearance;
        private readonly Action _resetBallPos;
        private readonly Action _exitApp;

        private bool _allowClose;
        private bool _isLoadingUi;
        private bool _suppressStepRebuild;

        // Header controls
        private Border _statusPill;
        private TextBlock _statusPillText;
        private Button _toggleBtn;

        // Preset & Mode controls
        private ComboBox _presetCombo;
        private RadioButton _loopRadio;
        private RadioButton _onceRadio;
        private ComboBox _scopeCombo;

        // Step list controls
        private TextBlock _stepCountText;
        private StackPanel _stepsPanel;

        // General tab controls
        private CheckBox _chkToggleHotkey;
        private Button _btnRecordToggle;
        private CheckBox _chkResetHotkey;
        private Button _btnRecordReset;
        private Slider _delaySlider;
        private TextBlock _delayValueText;
        private Slider _sizeSlider;
        private TextBlock _sizeValueText;
        private Slider _opacitySlider;
        private TextBlock _opacityValueText;
        private CheckBox _chkCursorBadge;

        // Hotkey recording state
        private Action<string> _activeHotkeyCaptureCallback;
        private Button _activeHotkeyCaptureButton;
        private string _activeHotkeyRestoreText;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI");

        public SettingsWindow(
            SequenceEngine engine,
            Action applyBallAppearance,
            Action resetBallPos,
            Action exitApp)
        {
            _engine = engine;
            _applyBallAppearance = applyBallAppearance;
            _resetBallPos = resetBallPos;
            _exitApp = exitApp;

            Title = "WPS 鼠标序列助手 — 自定义设置";
            Width = 820;
            Height = 670;
            MinWidth = 740;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BrushFromHex("#F1F5F9");
            FontFamily = UiFont;

            BuildLayout();

            Closing += OnWindowClosing;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            Deactivated += delegate { CancelHotkeyCapture(); };

            _engine.StateChanged += OnEngineStateChanged;
            RefreshAllUi();
        }

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }

        public void ShowAndActivate()
        {
            if (!IsVisible)
            {
                Show();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
            RefreshAllUi();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CancelHotkeyCapture();
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        }

        private void BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var tabs = new TabControl();
            tabs.Margin = new Thickness(16, 12, 16, 16);
            tabs.Background = Brushes.Transparent;
            tabs.BorderThickness = new Thickness(0);

            var tabSeq = new TabItem();
            tabSeq.Header = CreateTabHeader("序列与方案配置");
            tabSeq.Content = BuildSequenceTab();
            tabs.Items.Add(tabSeq);

            var tabGen = new TabItem();
            tabGen.Header = CreateTabHeader("快捷键与悬浮球设置");
            tabGen.Content = BuildGeneralTab();
            tabs.Items.Add(tabGen);

            Grid.SetRow(tabs, 1);
            root.Children.Add(tabs);

            Content = root;
        }

        private static UIElement CreateTabHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(8, 4, 8, 4),
                Foreground = BrushFromHex("#1E293B")
            };
        }

        private UIElement BuildHeader()
        {
            var border = new Border();
            border.Background = Brushes.White;
            border.BorderBrush = BrushFromHex("#E2E8F0");
            border.BorderThickness = new Thickness(0, 0, 0, 1);
            border.Padding = new Thickness(20, 14, 20, 14);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var logoCircle = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Margin = new Thickness(0, 0, 12, 0),
                Background = new LinearGradientBrush(
                    ColorFromHex("#2563EB"),
                    ColorFromHex("#0D9488"),
                    45)
            };
            logoCircle.Child = new TextBlock
            {
                Text = "✦",
                Foreground = Brushes.White,
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftStack.Children.Add(logoCircle);

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "WPS 鼠标序列助手",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#0F172A")
            });

            _statusPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _statusPillText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            _statusPill.Child = _statusPillText;
            titleStack.Children.Add(_statusPill);
            leftStack.Children.Add(titleStack);

            Grid.SetColumn(leftStack, 0);
            grid.Children.Add(leftStack);

            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _toggleBtn = CreateStyledButton("启用序列", "#2563EB", "#FFFFFF", "#1D4ED8");
            _toggleBtn.MinWidth = 98;
            _toggleBtn.Click += delegate { _engine.ToggleEnabled(); };
            rightStack.Children.Add(_toggleBtn);

            var resetBtn = CreateStyledButton("重置第1步", "#F1F5F9", "#334155", "#CBD5E1");
            resetBtn.Margin = new Thickness(8, 0, 0, 0);
            resetBtn.Click += delegate { _engine.ResetToFirstStep(); };
            rightStack.Children.Add(resetBtn);

            var exitBtn = CreateStyledButton("退出程序", "#FFF1F2", "#BE123C", "#FECDD3");
            exitBtn.Margin = new Thickness(8, 0, 0, 0);
            exitBtn.Click += delegate { if (_exitApp != null) _exitApp(); };
            rightStack.Children.Add(exitBtn);

            Grid.SetColumn(rightStack, 1);
            grid.Children.Add(rightStack);

            border.Child = grid;
            return border;
        }

        private UIElement BuildSequenceTab()
        {
            var grid = new Grid();
            grid.Margin = new Thickness(0, 10, 0, 0);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Card 1: Preset & Mode
            var topCard = CreateCard();
            topCard.Margin = new Thickness(0, 0, 0, 12);

            var topStack = new StackPanel();

            // Row 1: Preset selector
            var row1 = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 12) };

            var lblPreset = new TextBlock
            {
                Text = "当前方案：",
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#334155"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(lblPreset, Dock.Left);
            row1.Children.Add(lblPreset);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
            var btnNew = CreateSmallButton("新建");
            btnNew.Click += OnNewPresetClick;
            var btnDup = CreateSmallButton("复制");
            btnDup.Margin = new Thickness(6, 0, 0, 0);
            btnDup.Click += OnDuplicatePresetClick;
            var btnRename = CreateSmallButton("重命名");
            btnRename.Margin = new Thickness(6, 0, 0, 0);
            btnRename.Click += OnRenamePresetClick;
            var btnDel = CreateSmallButton("删除");
            btnDel.Margin = new Thickness(6, 0, 0, 0);
            btnDel.Foreground = BrushFromHex("#BE123C");
            btnDel.Click += OnDeletePresetClick;

            btnRow.Children.Add(btnNew);
            btnRow.Children.Add(btnDup);
            btnRow.Children.Add(btnRename);
            btnRow.Children.Add(btnDel);
            DockPanel.SetDock(btnRow, Dock.Right);
            row1.Children.Add(btnRow);

            _presetCombo = new ComboBox
            {
                Height = 32,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            _presetCombo.SelectionChanged += OnPresetSelectionChanged;
            row1.Children.Add(_presetCombo);

            topStack.Children.Add(row1);

            // Row 2: Loop & Scope
            var row2 = new Grid();
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var loopPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            loopPanel.Children.Add(new TextBlock
            {
                Text = "执行模式：",
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#334155"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _loopRadio = new RadioButton
            {
                Content = "循环执行 (↻)",
                GroupName = "LoopModeGroup",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0),
                FontSize = 13
            };
            _loopRadio.Checked += OnLoopModeChanged;

            _onceRadio = new RadioButton
            {
                Content = "非循环 (走完自动暂停 ⇥)",
                GroupName = "LoopModeGroup",
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            _onceRadio.Checked += OnLoopModeChanged;

            loopPanel.Children.Add(_loopRadio);
            loopPanel.Children.Add(_onceRadio);
            Grid.SetColumn(loopPanel, 0);
            row2.Children.Add(loopPanel);

            var scopePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            scopePanel.Children.Add(new TextBlock
            {
                Text = "生效范围：",
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#334155"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _scopeCombo = new ComboBox
            {
                Width = 175,
                Height = 30,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 12.5
            };
            _scopeCombo.Items.Add("仅 WPS 生效（推荐）");
            _scopeCombo.Items.Add("WPS 和 Excel 生效");
            _scopeCombo.Items.Add("全局所有软件生效");
            _scopeCombo.SelectionChanged += OnScopeChanged;
            scopePanel.Children.Add(_scopeCombo);

            Grid.SetColumn(scopePanel, 1);
            row2.Children.Add(scopePanel);

            topStack.Children.Add(row2);
            topCard.Child = topStack;
            Grid.SetRow(topCard, 0);
            grid.Children.Add(topCard);

            // Card 2: Step Sequence Editor
            var stepsCard = CreateCard();
            var stepsCardGrid = new Grid();
            stepsCardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stepsCardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            stepsCardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stepHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _stepCountText = new TextBlock
            {
                Text = "点击步骤序列",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#0F172A"),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_stepCountText, Dock.Left);
            stepHeader.Children.Add(_stepCountText);

            var hintText = new TextBlock
            {
                Text = "左键点中/框选单元格，松开后自动触发当前步骤",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            stepHeader.Children.Add(hintText);
            Grid.SetRow(stepHeader, 0);
            stepsCardGrid.Children.Add(stepHeader);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 4, 0)
            };
            _stepsPanel = new StackPanel();
            scroll.Content = _stepsPanel;
            Grid.SetRow(scroll, 1);
            stepsCardGrid.Children.Add(scroll);

            // Quick-add bar
            var addBarBorder = new Border
            {
                BorderBrush = BrushFromHex("#E2E8F0"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 10, 0, 0),
                Margin = new Thickness(0, 8, 0, 0)
            };
            var addWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            addWrap.Children.Add(new TextBlock
            {
                Text = "快捷添加步骤：",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#475569"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 4)
            });

            ActionType[] quickTypes = new ActionType[]
            {
                ActionType.Copy,
                ActionType.Normal,
                ActionType.Paste,
                ActionType.PasteValues,
                ActionType.Cut,
                ActionType.Delete,
                ActionType.Undo,
                ActionType.Enter,
                ActionType.CustomHotkey,
                ActionType.FixedText
            };

            foreach (ActionType qt in quickTypes)
            {
                ActionType captured = qt;
                ActionMetadata meta = ActionCatalog.Get(qt);
                var chip = CreateQuickAddChip("+ " + meta.ShortLabel, meta.PrimaryColorHex);
                chip.Click += delegate
                {
                    AddStep(captured);
                };
                addWrap.Children.Add(chip);
            }

            addBarBorder.Child = addWrap;
            Grid.SetRow(addBarBorder, 2);
            stepsCardGrid.Children.Add(addBarBorder);

            stepsCard.Child = stepsCardGrid;
            Grid.SetRow(stepsCard, 1);
            grid.Children.Add(stepsCard);

            return grid;
        }

        private UIElement BuildGeneralTab()
        {
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 10, 0, 0)
            };
            var stack = new StackPanel();

            // Hotkeys Card
            var hkCard = CreateCard();
            hkCard.Margin = new Thickness(0, 0, 0, 12);
            var hkStack = new StackPanel();

            hkStack.Children.Add(new TextBlock
            {
                Text = "全局快捷键设置",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#0F172A"),
                Margin = new Thickness(0, 0, 0, 12)
            });

            // Toggle hotkey row
            var rToggle = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _chkToggleHotkey = new CheckBox
            {
                Content = "启用“切换运行 / 暂停”全局快捷键",
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            _chkToggleHotkey.Checked += OnGeneralOptionChanged;
            _chkToggleHotkey.Unchecked += OnGeneralOptionChanged;
            DockPanel.SetDock(_chkToggleHotkey, Dock.Left);
            rToggle.Children.Add(_chkToggleHotkey);

            _btnRecordToggle = CreateSmallButton("F8");
            _btnRecordToggle.MinWidth = 130;
            _btnRecordToggle.HorizontalAlignment = HorizontalAlignment.Right;
            _btnRecordToggle.Click += delegate
            {
                StartHotkeyCapture(_btnRecordToggle, delegate(string keyStr)
                {
                    _engine.Config.ToggleHotkey = keyStr;
                    _engine.NotifyConfigMutated();
                    RefreshGeneralTab();
                });
            };
            rToggle.Children.Add(_btnRecordToggle);
            hkStack.Children.Add(rToggle);

            // Reset hotkey row
            var rReset = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _chkResetHotkey = new CheckBox
            {
                Content = "启用“重置回第 1 步”全局快捷键",
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            _chkResetHotkey.Checked += OnGeneralOptionChanged;
            _chkResetHotkey.Unchecked += OnGeneralOptionChanged;
            DockPanel.SetDock(_chkResetHotkey, Dock.Left);
            rReset.Children.Add(_chkResetHotkey);

            _btnRecordReset = CreateSmallButton("Esc");
            _btnRecordReset.MinWidth = 130;
            _btnRecordReset.HorizontalAlignment = HorizontalAlignment.Right;
            _btnRecordReset.Click += delegate
            {
                StartHotkeyCapture(_btnRecordReset, delegate(string keyStr)
                {
                    _engine.Config.ResetHotkey = keyStr;
                    _engine.NotifyConfigMutated();
                    RefreshGeneralTab();
                });
            };
            rReset.Children.Add(_btnRecordReset);
            hkStack.Children.Add(rReset);

            hkStack.Children.Add(new TextBlock
            {
                Text = "提示：点击右侧按键按钮后直接按下键盘组合键即可修改。重置键为 Esc 时不会拦截 WPS 本身的 Esc 取消操作。",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                TextWrapping = TextWrapping.Wrap
            });

            hkCard.Child = hkStack;
            stack.Children.Add(hkCard);

            // Behavior & Floating Ball Card
            var ballCard = CreateCard();
            ballCard.Margin = new Thickness(0, 0, 0, 12);
            var ballStack = new StackPanel();

            ballStack.Children.Add(new TextBlock
            {
                Text = "触发时机与悬浮球外观",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#0F172A"),
                Margin = new Thickness(0, 0, 0, 12)
            });

            // Delay slider
            ballStack.Children.Add(BuildSliderRow(
                "点击松开后触发延迟：",
                "WPS 选中单元格后等待片刻再发送按键，电脑较卡时可适当调大",
                15, 300, 5,
                out _delaySlider, out _delayValueText));
            _delaySlider.ValueChanged += OnDelaySliderChanged;

            // Size slider
            ballStack.Children.Add(BuildSliderRow(
                "悬浮球直径大小：",
                "实时调整悬浮球视觉尺寸",
                52, 96, 2,
                out _sizeSlider, out _sizeValueText));
            _sizeSlider.ValueChanged += OnBallAppearanceSliderChanged;

            // Opacity slider
            ballStack.Children.Add(BuildSliderRow(
                "悬浮球不透明度：",
                "鼠标移入悬浮球时会自动恢复完全清晰",
                45, 100, 1,
                out _opacitySlider, out _opacityValueText));
            _opacitySlider.ValueChanged += OnBallAppearanceSliderChanged;

            _chkCursorBadge = new CheckBox
            {
                Content = "在鼠标指针旁显示跟随提示小标签（运行且位于目标窗口内时显示）",
                FontSize = 13,
                Margin = new Thickness(0, 8, 0, 14)
            };
            _chkCursorBadge.Checked += OnGeneralOptionChanged;
            _chkCursorBadge.Unchecked += OnGeneralOptionChanged;
            ballStack.Children.Add(_chkCursorBadge);

            var posRow = new StackPanel { Orientation = Orientation.Horizontal };
            var resetPosBtn = CreateStyledButton("重置悬浮球到屏幕右侧", "#F1F5F9", "#334155", "#CBD5E1");
            resetPosBtn.Click += delegate { if (_resetBallPos != null) _resetBallPos(); };
            posRow.Children.Add(resetPosBtn);
            ballStack.Children.Add(posRow);

            ballCard.Child = ballStack;
            stack.Children.Add(ballCard);

            // About / Tips card
            var infoCard = CreateCard();
            var infoStack = new StackPanel();
            infoStack.Children.Add(new TextBlock
            {
                Text = "使用技巧与说明",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#0F172A"),
                Margin = new Thickness(0, 0, 0, 6)
            });
            infoStack.Children.Add(new TextBlock
            {
                Text = "• 悬浮球交互：左键单击 = 启用/暂停，双击或右键 = 打开本设置窗口，按住左键拖动 = 自由移动位置。\n" +
                       "• 点击本程序悬浮球、窗口标题栏、关闭/最小化按钮或系统任务栏时，不会误触发序列步骤。\n" +
                       "• 拖动框选多个单元格松开鼠标时，会自动选中整个区域后再执行该步骤动作（如批量复制）。\n" +
                       "• 所有配置自动保存在：" + ConfigStore.ConfigPath,
                FontSize = 12,
                Foreground = BrushFromHex("#475569"),
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap
            });
            infoCard.Child = infoStack;
            stack.Children.Add(infoCard);

            scroll.Content = stack;
            return scroll;
        }

        private UIElement BuildSliderRow(
            string label,
            string subHint,
            double min,
            double max,
            double step,
            out Slider slider,
            out TextBlock valueLabel)
        {
            var container = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };

            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });

            top.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#334155"),
                VerticalAlignment = VerticalAlignment.Center
            });

            slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                TickFrequency = step,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 10, 0)
            };
            Grid.SetColumn(slider, 1);
            top.Children.Add(slider);

            valueLabel = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#2563EB"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(valueLabel, 2);
            top.Children.Add(valueLabel);

            container.Children.Add(top);
            container.Children.Add(new TextBlock
            {
                Text = subHint,
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                Margin = new Thickness(0, 2, 0, 0)
            });

            return container;
        }

        private void OnEngineStateChanged()
        {
            RefreshHeaderStatus();
            if (!_suppressStepRebuild && IsVisible)
            {
                RefreshStepRows();
            }
        }

        private void RefreshAllUi()
        {
            _isLoadingUi = true;
            try
            {
                RefreshHeaderStatus();
                RefreshPresetSelector();
                RefreshModeAndScope();
                RefreshStepRows();
                RefreshGeneralTab();
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        private void RefreshHeaderStatus()
        {
            ClickStep next = _engine.CurrentStep;
            int stepNo = _engine.CurrentStepIndex + 1;
            int total = _engine.ActivePreset.Steps.Count;

            if (_engine.IsEnabled)
            {
                _statusPill.Background = BrushFromHex("#DCFCE7");
                _statusPillText.Foreground = BrushFromHex("#15803D");
                _statusPillText.Text = string.Format("● 运行中  ·  下一步 ({0}/{1})：{2}", stepNo, total, next.GetFullSummary());

                _toggleBtn.Content = "暂停运行";
                _toggleBtn.Background = BrushFromHex("#F59E0B");
                _toggleBtn.BorderBrush = BrushFromHex("#D97706");
            }
            else
            {
                _statusPill.Background = BrushFromHex("#E2E8F0");
                _statusPillText.Foreground = BrushFromHex("#475569");
                _statusPillText.Text = string.Format("● 已暂停  ·  待命步骤 ({0}/{1})：{2}", stepNo, total, next.GetFullSummary());

                _toggleBtn.Content = "立即启用";
                _toggleBtn.Background = BrushFromHex("#2563EB");
                _toggleBtn.BorderBrush = BrushFromHex("#1D4ED8");
            }
        }

        private void RefreshPresetSelector()
        {
            _presetCombo.Items.Clear();
            int selectedIdx = 0;
            for (int i = 0; i < _engine.Config.Presets.Count; i++)
            {
                SequencePreset p = _engine.Config.Presets[i];
                _presetCombo.Items.Add(new ComboBoxItem
                {
                    Content = string.Format("{0}  ({1}步 · {2})", p.Name, p.Steps.Count, p.Loop ? "循环" : "非循环"),
                    Tag = p.Id
                });
                if (p.Id == _engine.Config.ActivePresetId)
                {
                    selectedIdx = i;
                }
            }
            if (_presetCombo.Items.Count > 0)
            {
                _presetCombo.SelectedIndex = selectedIdx;
            }
        }

        private void RefreshModeAndScope()
        {
            SequencePreset preset = _engine.ActivePreset;
            _loopRadio.IsChecked = preset.Loop;
            _onceRadio.IsChecked = !preset.Loop;

            int scopeIdx = (int)_engine.Config.ScopeEnum;
            if (scopeIdx < 0 || scopeIdx >= _scopeCombo.Items.Count) scopeIdx = 0;
            _scopeCombo.SelectedIndex = scopeIdx;
        }

        private void RefreshStepRows()
        {
            SequencePreset preset = _engine.ActivePreset;
            _stepCountText.Text = string.Format("点击步骤序列（共 {0} 步）", preset.Steps.Count);
            _stepsPanel.Children.Clear();

            for (int i = 0; i < preset.Steps.Count; i++)
            {
                _stepsPanel.Children.Add(CreateStepRow(preset, i));
            }
        }

        private UIElement CreateStepRow(SequencePreset preset, int index)
        {
            ClickStep step = preset.Steps[index];
            ActionMetadata meta = ActionCatalog.Get(step.ActionEnum);
            bool isCurrent = (index == _engine.CurrentStepIndex);

            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(isCurrent ? 1.5 : 1),
                BorderBrush = isCurrent ? BrushFromHex(meta.PrimaryColorHex) : BrushFromHex("#E2E8F0"),
                Background = isCurrent ? BrushFromHex("#F0F9FF") : BrushFromHex("#FFFFFF"),
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(0, 6, 8, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });       // Color accent bar
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });      // Step #
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });     // Action combo
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Param
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });      // Ball label
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });         // Controls

            // Accent stripe
            var stripe = new Border
            {
                Background = BrushFromHex(meta.PrimaryColorHex),
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(4, 2, 0, 2)
            };
            Grid.SetColumn(stripe, 0);
            grid.Children.Add(stripe);

            // Step number badge
            var numPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 4, 0)
            };
            if (isCurrent)
            {
                numPanel.Children.Add(new TextBlock
                {
                    Text = "▶ ",
                    FontSize = 11,
                    Foreground = BrushFromHex(meta.PrimaryColorHex),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            numPanel.Children.Add(new TextBlock
            {
                Text = string.Format("第 {0} 步", index + 1),
                FontSize = 12.5,
                FontWeight = isCurrent ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = isCurrent ? BrushFromHex("#0F172A") : BrushFromHex("#475569"),
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(numPanel, 1);
            grid.Children.Add(numPanel);

            // Action selector
            var actionCombo = new ComboBox
            {
                Height = 30,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 8, 0),
                FontSize = 12.5
            };
            int selectedActionIdx = 0;
            for (int a = 0; a < ActionCatalog.All.Count; a++)
            {
                ActionMetadata am = ActionCatalog.All[a];
                actionCombo.Items.Add(am.DisplayName);
                if (am.Type == step.ActionEnum) selectedActionIdx = a;
            }
            actionCombo.SelectedIndex = selectedActionIdx;
            actionCombo.SelectionChanged += delegate
            {
                if (_isLoadingUi) return;
                int sel = actionCombo.SelectedIndex;
                if (sel >= 0 && sel < ActionCatalog.All.Count)
                {
                    ActionType newType = ActionCatalog.All[sel].Type;
                    step.ActionEnum = newType;
                    if (newType == ActionType.CustomHotkey && string.IsNullOrWhiteSpace(step.Param))
                    {
                        step.Param = "Ctrl+Shift+V";
                    }
                    _engine.NotifyConfigMutated();
                    RefreshPresetSelector();
                }
            };
            Grid.SetColumn(actionCombo, 2);
            grid.Children.Add(actionCombo);

            // Parameter editor
            if (step.ActionEnum == ActionType.CustomHotkey)
            {
                var hkGrid = new Grid { Margin = new Thickness(0, 0, 8, 0) };
                hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tb = new TextBox
                {
                    Text = step.Param ?? "",
                    Height = 30,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(6, 0, 6, 0),
                    FontSize = 12,
                    ToolTip = "可手动输入如 Ctrl+Shift+V，或点击右侧录制按钮"
                };
                tb.TextChanged += delegate
                {
                    if (_isLoadingUi) return;
                    step.Param = tb.Text;
                    _suppressStepRebuild = true;
                    _engine.NotifyConfigMutated();
                    _suppressStepRebuild = false;
                };
                Grid.SetColumn(tb, 0);
                hkGrid.Children.Add(tb);

                var recBtn = CreateSmallButton("录制");
                recBtn.Margin = new Thickness(4, 0, 0, 0);
                recBtn.Height = 30;
                recBtn.Click += delegate
                {
                    StartHotkeyCapture(recBtn, delegate(string captured)
                    {
                        step.Param = captured;
                        tb.Text = captured;
                        _engine.NotifyConfigMutated();
                    });
                };
                Grid.SetColumn(recBtn, 1);
                hkGrid.Children.Add(recBtn);

                Grid.SetColumn(hkGrid, 3);
                grid.Children.Add(hkGrid);
            }
            else if (step.ActionEnum == ActionType.FixedText)
            {
                var tb = new TextBox
                {
                    Text = step.Param ?? "",
                    Height = 30,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(6, 0, 6, 0),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 12,
                    ToolTip = "点击单元格后自动填入此段固定文本"
                };
                tb.TextChanged += delegate
                {
                    if (_isLoadingUi) return;
                    step.Param = tb.Text;
                    _suppressStepRebuild = true;
                    _engine.NotifyConfigMutated();
                    _suppressStepRebuild = false;
                };
                Grid.SetColumn(tb, 3);
                grid.Children.Add(tb);
            }
            else
            {
                var desc = new TextBlock
                {
                    Text = meta.Description,
                    FontSize = 11.5,
                    Foreground = BrushFromHex("#64748B"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(2, 0, 8, 0)
                };
                Grid.SetColumn(desc, 3);
                grid.Children.Add(desc);
            }

            // Optional short ball label
            var lblBox = new TextBox
            {
                Text = step.CustomLabel ?? "",
                Height = 30,
                MaxLength = 4,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(5, 0, 5, 0),
                Margin = new Thickness(0, 0, 8, 0),
                FontSize = 11.5,
                ToolTip = "自定义悬浮球显示简称（留空默认显示：" + meta.ShortLabel + "）"
            };
            lblBox.TextChanged += delegate
            {
                if (_isLoadingUi) return;
                step.CustomLabel = lblBox.Text;
                _suppressStepRebuild = true;
                _engine.NotifyConfigMutated();
                _suppressStepRebuild = false;
            };
            Grid.SetColumn(lblBox, 4);
            grid.Children.Add(lblBox);

            // Reorder & Delete buttons
            var ops = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var btnUp = CreateIconButton("↑", "上移一步");
            btnUp.IsEnabled = index > 0;
            btnUp.Click += delegate { MoveStep(index, index - 1); };

            var btnDown = CreateIconButton("↓", "下移一步");
            btnDown.IsEnabled = index < preset.Steps.Count - 1;
            btnDown.Margin = new Thickness(4, 0, 0, 0);
            btnDown.Click += delegate { MoveStep(index, index + 1); };

            var btnDel = CreateIconButton("✕", "删除此步骤");
            btnDel.IsEnabled = preset.Steps.Count > 1;
            btnDel.Foreground = BrushFromHex("#E11D48");
            btnDel.Margin = new Thickness(4, 0, 0, 0);
            btnDel.Click += delegate { DeleteStep(index); };

            ops.Children.Add(btnUp);
            ops.Children.Add(btnDown);
            ops.Children.Add(btnDel);

            Grid.SetColumn(ops, 5);
            grid.Children.Add(ops);

            rowBorder.Child = grid;
            return rowBorder;
        }

        private void RefreshGeneralTab()
        {
            _isLoadingUi = true;
            try
            {
                AppConfig cfg = _engine.Config;
                _chkToggleHotkey.IsChecked = cfg.EnableToggleHotkey;
                _btnRecordToggle.Content = string.Format("按键：{0}", cfg.ToggleHotkey);
                _btnRecordToggle.IsEnabled = cfg.EnableToggleHotkey;

                _chkResetHotkey.IsChecked = cfg.EnableResetHotkey;
                _btnRecordReset.Content = string.Format("按键：{0}", cfg.ResetHotkey);
                _btnRecordReset.IsEnabled = cfg.EnableResetHotkey;

                _delaySlider.Value = cfg.ActionDelayMs;
                _delayValueText.Text = cfg.ActionDelayMs + " ms";

                _sizeSlider.Value = cfg.BallSize;
                _sizeValueText.Text = ((int)cfg.BallSize) + " px";

                int opacityPct = (int)Math.Round(cfg.BallOpacity * 100);
                _opacitySlider.Value = opacityPct;
                _opacityValueText.Text = opacityPct + "%";

                _chkCursorBadge.IsChecked = cfg.ShowCursorBadge;
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        // --- Event handlers ---

        private void OnPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            var item = _presetCombo.SelectedItem as ComboBoxItem;
            if (item == null || item.Tag == null) return;
            string id = item.Tag.ToString();
            if (id != _engine.Config.ActivePresetId)
            {
                _engine.SelectPreset(id);
                RefreshAllUi();
            }
        }

        private void OnNewPresetClick(object sender, RoutedEventArgs e)
        {
            string name = PromptForText("新建方案", "请输入新方案名称：", "我的WPS方案");
            if (string.IsNullOrWhiteSpace(name)) return;

            var preset = new SequencePreset();
            preset.Name = name.Trim();
            preset.Loop = true;
            preset.Steps = new List<ClickStep>
            {
                new ClickStep(ActionType.Copy, "", ""),
                new ClickStep(ActionType.Paste, "", "")
            };
            _engine.Config.Presets.Add(preset);
            _engine.SelectPreset(preset.Id);
            RefreshAllUi();
        }

        private void OnDuplicatePresetClick(object sender, RoutedEventArgs e)
        {
            SequencePreset cur = _engine.ActivePreset;
            string name = PromptForText("复制方案", "请输入副本名称：", cur.Name + " - 副本");
            if (string.IsNullOrWhiteSpace(name)) return;

            SequencePreset copy = cur.Clone(name.Trim());
            _engine.Config.Presets.Add(copy);
            _engine.SelectPreset(copy.Id);
            RefreshAllUi();
        }

        private void OnRenamePresetClick(object sender, RoutedEventArgs e)
        {
            SequencePreset cur = _engine.ActivePreset;
            string name = PromptForText("重命名方案", "请输入新的方案名称：", cur.Name);
            if (string.IsNullOrWhiteSpace(name)) return;

            cur.Name = name.Trim();
            _engine.NotifyConfigMutated();
            RefreshAllUi();
        }

        private void OnDeletePresetClick(object sender, RoutedEventArgs e)
        {
            if (_engine.Config.Presets.Count <= 1)
            {
                MessageBox.Show(this, "至少需要保留一套方案。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            SequencePreset cur = _engine.ActivePreset;
            MessageBoxResult res = MessageBox.Show(
                this,
                string.Format("确定要删除方案“{0}”吗？", cur.Name),
                "确认删除",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
            {
                _engine.Config.Presets.Remove(cur);
                _engine.SelectPreset(_engine.Config.Presets[0].Id);
                RefreshAllUi();
            }
        }

        private void OnLoopModeChanged(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            _engine.ActivePreset.Loop = (_loopRadio.IsChecked == true);
            _engine.NotifyConfigMutated();
            _isLoadingUi = true;
            RefreshPresetSelector();
            _isLoadingUi = false;
        }

        private void OnScopeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (_scopeCombo.SelectedIndex >= 0)
            {
                _engine.Config.Scope = _scopeCombo.SelectedIndex;
                _engine.NotifyConfigMutated();
            }
        }

        private void AddStep(ActionType type)
        {
            string defaultParam = "";
            if (type == ActionType.CustomHotkey) defaultParam = "Ctrl+Shift+V";
            else if (type == ActionType.FixedText) defaultParam = "已核对";

            _engine.ActivePreset.Steps.Add(new ClickStep(type, defaultParam, ""));
            _engine.NotifyConfigMutated();
            _isLoadingUi = true;
            RefreshPresetSelector();
            _isLoadingUi = false;
        }

        private void MoveStep(int fromIndex, int toIndex)
        {
            List<ClickStep> steps = _engine.ActivePreset.Steps;
            if (fromIndex < 0 || fromIndex >= steps.Count || toIndex < 0 || toIndex >= steps.Count) return;

            ClickStep item = steps[fromIndex];
            steps.RemoveAt(fromIndex);
            steps.Insert(toIndex, item);
            _engine.NotifyConfigMutated();
        }

        private void DeleteStep(int index)
        {
            List<ClickStep> steps = _engine.ActivePreset.Steps;
            if (steps.Count <= 1 || index < 0 || index >= steps.Count) return;

            steps.RemoveAt(index);
            _engine.NotifyConfigMutated();
            _isLoadingUi = true;
            RefreshPresetSelector();
            _isLoadingUi = false;
        }

        private void OnGeneralOptionChanged(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            _engine.Config.EnableToggleHotkey = (_chkToggleHotkey.IsChecked == true);
            _engine.Config.EnableResetHotkey = (_chkResetHotkey.IsChecked == true);
            _engine.Config.ShowCursorBadge = (_chkCursorBadge.IsChecked == true);
            _engine.NotifyConfigMutated();
            RefreshGeneralTab();
        }

        private void OnDelaySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isLoadingUi) return;
            int val = (int)Math.Round(_delaySlider.Value);
            _delayValueText.Text = val + " ms";
            _engine.Config.ActionDelayMs = val;
            _engine.NotifyConfigMutated();
        }

        private void OnBallAppearanceSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isLoadingUi) return;
            double sz = Math.Round(_sizeSlider.Value);
            int opPct = (int)Math.Round(_opacitySlider.Value);

            _sizeValueText.Text = ((int)sz) + " px";
            _opacityValueText.Text = opPct + "%";

            _engine.Config.BallSize = sz;
            _engine.Config.BallOpacity = opPct / 100.0;
            ConfigStore.Save(_engine.Config);
            if (_applyBallAppearance != null)
            {
                _applyBallAppearance();
            }
        }

        // --- Hotkey Capture ---

        private void StartHotkeyCapture(Button targetButton, Action<string> onCaptured)
        {
            CancelHotkeyCapture();
            _activeHotkeyCaptureButton = targetButton;
            _activeHotkeyCaptureCallback = onCaptured;
            _activeHotkeyRestoreText = targetButton.Content != null ? targetButton.Content.ToString() : "";

            _engine.SuspendHotkeys = true;
            targetButton.Content = "请按键盘组合键...";
            targetButton.Background = BrushFromHex("#FEF3C7");
            targetButton.BorderBrush = BrushFromHex("#F59E0B");
            targetButton.Foreground = BrushFromHex("#B45309");
            Focus();
        }

        private void CancelHotkeyCapture()
        {
            if (_activeHotkeyCaptureButton != null)
            {
                _activeHotkeyCaptureButton.Content = _activeHotkeyRestoreText;
                _activeHotkeyCaptureButton.Background = Brushes.White;
                _activeHotkeyCaptureButton.BorderBrush = BrushFromHex("#CBD5E1");
                _activeHotkeyCaptureButton.Foreground = BrushFromHex("#334155");
            }
            _activeHotkeyCaptureButton = null;
            _activeHotkeyCaptureCallback = null;
            _engine.SuspendHotkeys = false;
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_activeHotkeyCaptureCallback == null) return;

            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
            string formatted = HotkeyParser.FormatFromWpfKey(key, Keyboard.Modifiers);
            e.Handled = true;

            if (string.IsNullOrEmpty(formatted))
            {
                return;
            }

            Action<string> cb = _activeHotkeyCaptureCallback;
            CancelHotkeyCapture();
            cb(formatted);
        }

        private string PromptForText(string title, string prompt, string defaultValue)
        {
            var dlg = new Window
            {
                Title = title,
                Width = 380,
                Height = 175,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = Brushes.White,
                FontFamily = UiFont
            };

            var stack = new StackPanel { Margin = new Thickness(18) };
            stack.Children.Add(new TextBlock
            {
                Text = prompt,
                FontSize = 13,
                Foreground = BrushFromHex("#334155"),
                Margin = new Thickness(0, 0, 0, 10)
            });

            var tb = new TextBox
            {
                Text = defaultValue,
                Height = 32,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 13
            };
            tb.SelectAll();
            stack.Children.Add(tb);

            var btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };
            var ok = CreateStyledButton("确定", "#2563EB", "#FFFFFF", "#1D4ED8");
            ok.IsDefault = true;
            ok.Click += delegate { dlg.DialogResult = true; };

            var cancel = CreateStyledButton("取消", "#F1F5F9", "#334155", "#CBD5E1");
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(8, 0, 0, 0);

            btns.Children.Add(ok);
            btns.Children.Add(cancel);
            stack.Children.Add(btns);

            dlg.Content = stack;
            dlg.Loaded += delegate { tb.Focus(); };

            if (dlg.ShowDialog() == true)
            {
                return tb.Text;
            }
            return null;
        }

        // --- UI Factory Helpers ---

        private static Border CreateCard()
        {
            return new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(10),
                BorderBrush = BrushFromHex("#E2E8F0"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 16, 14)
            };
        }

        private static Button CreateStyledButton(string text, string bgHex, string fgHex, string borderHex)
        {
            return new Button
            {
                Content = text,
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex(bgHex),
                Foreground = BrushFromHex(fgHex),
                BorderBrush = BrushFromHex(borderHex),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
        }

        private static Button CreateSmallButton(string text)
        {
            return new Button
            {
                Content = text,
                Height = 30,
                Padding = new Thickness(10, 0, 10, 0),
                FontSize = 12,
                Background = Brushes.White,
                Foreground = BrushFromHex("#334155"),
                BorderBrush = BrushFromHex("#CBD5E1"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
        }

        private static Button CreateIconButton(string glyph, string tooltip)
        {
            return new Button
            {
                Content = glyph,
                Width = 28,
                Height = 28,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Background = BrushFromHex("#F8FAFC"),
                Foreground = BrushFromHex("#475569"),
                BorderBrush = BrushFromHex("#CBD5E1"),
                BorderThickness = new Thickness(1),
                ToolTip = tooltip,
                Cursor = Cursors.Hand
            };
        }

        private static Button CreateQuickAddChip(string text, string accentHex)
        {
            Color c = ColorFromHex(accentHex);
            return new Button
            {
                Content = text,
                Height = 27,
                Padding = new Thickness(9, 0, 9, 0),
                Margin = new Thickness(0, 0, 6, 4),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromArgb(24, c.R, c.G, c.B)),
                Foreground = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(Color.FromArgb(95, c.R, c.G, c.B)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
        }

        private static Color ColorFromHex(string hex)
        {
            try
            {
                object obj = ColorConverter.ConvertFromString(hex);
                if (obj is Color) return (Color)obj;
            }
            catch { }
            return Colors.SteelBlue;
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            return new SolidColorBrush(ColorFromHex(hex));
        }
    }
}
