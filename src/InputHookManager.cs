using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace WPSClickFlow
{
    public class SequenceEngine : IDisposable
    {
        private struct PendingAction
        {
            public ClickStep Step;
            public int DelayMs;
        }

        private readonly Dispatcher _dispatcher;
        private readonly AppConfig _config;

        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private NativeMethods.LowLevelHookProc _mouseProc;
        private NativeMethods.LowLevelHookProc _keyboardProc;

        private bool _isEnabled;
        private int _currentStepIndex;
        private bool _hasPendingDown;
        private NativeMethods.POINT _downPoint;
        private bool _suspendHotkeys;

        private HotkeySpec _toggleSpec;
        private HotkeySpec _resetSpec;

        private readonly Queue<PendingAction> _actionQueue = new Queue<PendingAction>();
        private bool _isDrainingQueue;

        public event Action StateChanged;
        public event Action<ClickStep, int> StepExecuted;

        public SequenceEngine(AppConfig config, Dispatcher dispatcher)
        {
            _config = config;
            _dispatcher = dispatcher;
            _isEnabled = false;
            _currentStepIndex = 0;
            RefreshHotkeys();
        }

        public AppConfig Config
        {
            get { return _config; }
        }

        public bool IsEnabled
        {
            get { return _isEnabled; }
        }

        public int CurrentStepIndex
        {
            get { return _currentStepIndex; }
        }

        public bool SuspendHotkeys
        {
            get { return _suspendHotkeys; }
            set { _suspendHotkeys = value; }
        }

        public SequencePreset ActivePreset
        {
            get { return _config.GetActivePreset(); }
        }

        public ClickStep CurrentStep
        {
            get
            {
                SequencePreset preset = ActivePreset;
                if (preset.Steps == null || preset.Steps.Count == 0)
                {
                    return new ClickStep(ActionType.Normal, "", "");
                }
                if (_currentStepIndex < 0 || _currentStepIndex >= preset.Steps.Count)
                {
                    _currentStepIndex = 0;
                }
                return preset.Steps[_currentStepIndex];
            }
        }

        public void StartHooks()
        {
            UninstallHooks();
            IntPtr hMod = NativeMethods.GetModuleHandle(null);
            _mouseProc = MouseHookCallback;
            _keyboardProc = KeyboardHookCallback;
            _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
            _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
        }

        private void UninstallHooks()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
        }

        public void RefreshHotkeys()
        {
            _toggleSpec = _config.EnableToggleHotkey
                ? HotkeyParser.Parse(_config.ToggleHotkey)
                : new HotkeySpec();
            _resetSpec = _config.EnableResetHotkey
                ? HotkeyParser.Parse(_config.ResetHotkey)
                : new HotkeySpec();
        }

        public void SetEnabled(bool enabled)
        {
            if (_isEnabled == enabled) return;
            _isEnabled = enabled;
            _hasPendingDown = false;
            EnsureValidIndex();

            // Re-ensure low-level hooks are fresh when re-enabling (recovers from sleep/UAC/OS resets)
            if (_isEnabled)
            {
                StartHooks();
            }

            RaiseStateChanged();
        }

        public void ToggleEnabled()
        {
            SetEnabled(!_isEnabled);
        }

        public void ResetToFirstStep()
        {
            _currentStepIndex = 0;
            _hasPendingDown = false;
            RaiseStateChanged();
        }

        public void SelectPreset(string presetId)
        {
            _config.ActivePresetId = presetId;
            _currentStepIndex = 0;
            _hasPendingDown = false;
            ConfigStore.Save(_config);
            RaiseStateChanged();
        }

        public void NotifyConfigMutated()
        {
            EnsureValidIndex();
            RefreshHotkeys();
            ConfigStore.Save(_config);
            RaiseStateChanged();
        }

        private void EnsureValidIndex()
        {
            SequencePreset preset = ActivePreset;
            if (preset.Steps == null || preset.Steps.Count == 0)
            {
                _currentStepIndex = 0;
            }
            else if (_currentStepIndex >= preset.Steps.Count || _currentStepIndex < 0)
            {
                _currentStepIndex = 0;
            }
        }

        /// <summary>
        /// Ultra-lightweight WH_MOUSE_LL callback: performs ZERO cross-process Win32 calls
        /// so Windows never times out or silently removes the hook during WPS drag-selection.
        /// </summary>
        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isEnabled)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));

                    if ((info.flags & NativeMethods.LLMHF_INJECTED) == 0)
                    {
                        _downPoint = info.pt;
                        _hasPendingDown = true;
                    }
                }
                else if (msg == NativeMethods.WM_LBUTTONUP)
                {
                    if (_hasPendingDown)
                    {
                        _hasPendingDown = false;
                        NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                            lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));

                        if ((info.flags & NativeMethods.LLMHF_INJECTED) == 0)
                        {
                            NativeMethods.POINT downPt = _downPoint;
                            NativeMethods.POINT upPt = info.pt;
                            _dispatcher.BeginInvoke(
                                new Action(delegate { ProcessMouseReleaseOnUiThread(downPt, upPt); }),
                                DispatcherPriority.Send);
                        }
                    }
                }
            }
            else if (!_isEnabled)
            {
                _hasPendingDown = false;
            }

            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_suspendHotkeys)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
                {
                    NativeMethods.KBDLLHOOKSTRUCT info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));

                    bool isInjected = ((info.flags & NativeMethods.LLKHF_INJECTED) != 0) ||
                                      (info.dwExtraInfo == NativeMethods.INJECTED_EXTRA_INFO);

                    if (!isInjected)
                    {
                        if (_config.EnableToggleHotkey && HotkeyParser.MatchesHookEvent(_toggleSpec, info.vkCode))
                        {
                            _dispatcher.BeginInvoke(new Action(ToggleEnabled), DispatcherPriority.Send);
                            return (IntPtr)1;
                        }

                        if (_config.EnableResetHotkey && HotkeyParser.MatchesHookEvent(_resetSpec, info.vkCode))
                        {
                            _dispatcher.BeginInvoke(new Action(ResetToFirstStep), DispatcherPriority.Send);
                            bool isBareEsc = !_resetSpec.Ctrl && !_resetSpec.Alt && !_resetSpec.Shift && !_resetSpec.Win && _resetSpec.VirtualKey == 0x1B;
                            if (!isBareEsc)
                            {
                                return (IntPtr)1;
                            }
                        }
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private void ProcessMouseReleaseOnUiThread(NativeMethods.POINT downPt, NativeMethods.POINT upPt)
        {
            if (!_isEnabled) return;

            bool ctrlDown = NativeMethods.IsKeyDown(0x11);
            bool altDown = NativeMethods.IsKeyDown(0x12);
            if (ctrlDown || altDown)
            {
                TraceLog(string.Format("SKIP mod-held ctrl={0} alt={1} ({2},{3})->({4},{5})",
                    ctrlDown, altDown, downPt.X, downPt.Y, upPt.X, upPt.Y));
                return;
            }

            string reason;
            if (!WindowDetector.IsClickTargetValid(downPt, upPt, _config.ScopeEnum, out reason))
            {
                TraceLog(string.Format("SKIP target={0} ({1},{2})->({3},{4})",
                    reason, downPt.X, downPt.Y, upPt.X, upPt.Y));
                return;
            }

            int dragDist = Math.Max(Math.Abs(upPt.X - downPt.X), Math.Abs(upPt.Y - downPt.Y));
            int effectiveDelay = Math.Max(_config.ActionDelayMs, 65);
            if (dragDist > 10 && effectiveDelay < 280)
            {
                // WPS Spreadsheets runs a ~150-250ms post-drag routine (floating toolbar / selection commit)
                // after multi-cell drag selection; waiting 280ms prevents WPS from cancelling the copy marquee.
                effectiveDelay = 280;
            }

            uint seqNow = NativeMethods.GetClipboardSequenceNumber();
            TraceLog(string.Format("FIRE target={0} drag={1}px delay={2}ms step={3}:{4} clipSeq={5}",
                reason, dragDist, effectiveDelay, _currentStepIndex + 1, CurrentStep.ActionEnum, seqNow));

            HandleValidLeftClickUp(effectiveDelay);
        }

        private static void TraceLog(string msg)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "WPSClickFlow");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "trace.log");
                if (File.Exists(path) && new FileInfo(path).Length > 32768)
                {
                    File.WriteAllText(path, "");
                }
                File.AppendAllText(path, string.Format("[{0:HH:mm:ss.fff}] {1}\r\n", DateTime.Now, msg));
            }
            catch { }
        }

        private void HandleValidLeftClickUp()
        {
            HandleValidLeftClickUp(_config.ActionDelayMs);
        }

        private void HandleValidLeftClickUp(int delayMs)
        {
            if (!_isEnabled) return;

            SequencePreset preset = ActivePreset;
            if (preset.Steps == null || preset.Steps.Count == 0) return;

            EnsureValidIndex();
            int firedIndex = _currentStepIndex;
            ClickStep stepToRun = preset.Steps[firedIndex].Clone();

            if (firedIndex + 1 < preset.Steps.Count)
            {
                _currentStepIndex = firedIndex + 1;
            }
            else if (preset.Loop)
            {
                _currentStepIndex = 0;
            }
            else
            {
                _currentStepIndex = 0;
                _isEnabled = false;
            }

            RaiseStateChanged();
            Action<ClickStep, int> executed = StepExecuted;
            if (executed != null)
            {
                executed(stepToRun, firedIndex);
            }

            if (stepToRun.ActionEnum != ActionType.Normal)
            {
                _actionQueue.Enqueue(new PendingAction { Step = stepToRun, DelayMs = delayMs });
                if (!_isDrainingQueue)
                {
                    DrainActionQueueAsync();
                }
            }
        }

        private async void DrainActionQueueAsync()
        {
            _isDrainingQueue = true;
            try
            {
                while (_actionQueue.Count > 0)
                {
                    PendingAction item = _actionQueue.Dequeue();
                    if (item.DelayMs > 0)
                    {
                        await Task.Delay(item.DelayMs);
                    }
                    uint seqBefore = NativeMethods.GetClipboardSequenceNumber();
                    await ActionExecutor.ExecuteStepAsync(item.Step);
                    uint seqAfter = NativeMethods.GetClipboardSequenceNumber();
                    TraceLog(string.Format("DONE action={0} clipSeq={1}->{2}",
                        item.Step.ActionEnum, seqBefore, seqAfter));
                }
            }
            catch (Exception ex)
            {
                TraceLog("ERR " + ex.Message);
            }
            finally
            {
                _isDrainingQueue = false;
            }
        }

        private void RaiseStateChanged()
        {
            Action handler = StateChanged;
            if (handler != null)
            {
                handler();
            }
        }

        public void Dispose()
        {
            UninstallHooks();
        }
    }
}
