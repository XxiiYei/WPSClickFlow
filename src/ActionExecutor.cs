using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace WPSClickFlow
{
    public struct HotkeySpec
    {
        public bool Ctrl;
        public bool Alt;
        public bool Shift;
        public bool Win;
        public ushort VirtualKey;
        public bool IsValid;
    }

    public static class HotkeyParser
    {
        private static readonly Dictionary<string, ushort> _namedKeys = BuildNamedKeys();

        private static Dictionary<string, ushort> BuildNamedKeys()
        {
            var d = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
            d["ESC"] = 0x1B;
            d["ESCAPE"] = 0x1B;
            d["ENTER"] = 0x0D;
            d["RETURN"] = 0x0D;
            d["TAB"] = 0x09;
            d["SPACE"] = 0x20;
            d["BACKSPACE"] = 0x08;
            d["BACK"] = 0x08;
            d["DEL"] = 0x2E;
            d["DELETE"] = 0x2E;
            d["INS"] = 0x2D;
            d["INSERT"] = 0x2D;
            d["HOME"] = 0x24;
            d["END"] = 0x23;
            d["PGUP"] = 0x21;
            d["PAGEUP"] = 0x21;
            d["PGDN"] = 0x22;
            d["PAGEDOWN"] = 0x22;
            d["UP"] = 0x26;
            d["DOWN"] = 0x28;
            d["LEFT"] = 0x25;
            d["RIGHT"] = 0x27;
            d["PRINTSCREEN"] = 0x2C;
            d["PAUSE"] = 0x13;
            d["CAPSLOCK"] = 0x14;
            d["PLUS"] = 0xBB;
            d["MINUS"] = 0xBD;
            d["COMMA"] = 0xBC;
            d["PERIOD"] = 0xBE;
            d["SLASH"] = 0xBF;
            d["SEMICOLON"] = 0xBA;
            d["QUOTE"] = 0xDE;
            d["LBRACKET"] = 0xDB;
            d["RBRACKET"] = 0xDD;
            d["BACKSLASH"] = 0xDC;
            d["TILDE"] = 0xC0;

            for (int i = 1; i <= 24; i++)
            {
                d["F" + i] = (ushort)(0x6F + i);
            }
            for (char c = 'A'; c <= 'Z'; c++)
            {
                d[c.ToString()] = (ushort)c;
            }
            for (char c = '0'; c <= '9'; c++)
            {
                d[c.ToString()] = (ushort)c;
            }
            for (int i = 0; i <= 9; i++)
            {
                d["NUMPAD" + i] = (ushort)(0x60 + i);
            }
            return d;
        }

        public static HotkeySpec Parse(string text)
        {
            var spec = new HotkeySpec();
            if (string.IsNullOrWhiteSpace(text))
            {
                return spec;
            }

            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;

                string upper = p.ToUpperInvariant();
                if (upper == "CTRL" || upper == "CONTROL")
                {
                    spec.Ctrl = true;
                }
                else if (upper == "ALT" || upper == "MENU")
                {
                    spec.Alt = true;
                }
                else if (upper == "SHIFT")
                {
                    spec.Shift = true;
                }
                else if (upper == "WIN" || upper == "WINDOWS")
                {
                    spec.Win = true;
                }
                else
                {
                    ushort vk;
                    if (_namedKeys.TryGetValue(upper, out vk))
                    {
                        spec.VirtualKey = vk;
                    }
                    else
                    {
                        Key wpfKey;
                        if (Enum.TryParse<Key>(p, true, out wpfKey))
                        {
                            int converted = KeyInterop.VirtualKeyFromKey(wpfKey);
                            if (converted > 0)
                            {
                                spec.VirtualKey = (ushort)converted;
                            }
                        }
                    }
                }
            }

            spec.IsValid = spec.VirtualKey != 0;
            return spec;
        }

        public static string FormatFromWpfKey(Key key, ModifierKeys modifiers)
        {
            if (key == Key.System) return "";
            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return "";
            }

            var parts = new List<string>();
            if ((modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
            if ((modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
            if ((modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
            if ((modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");

            string keyName = WpfKeyToFriendlyName(key);
            if (string.IsNullOrEmpty(keyName)) return "";
            parts.Add(keyName);
            return string.Join("+", parts);
        }

        private static string WpfKeyToFriendlyName(Key key)
        {
            if (key >= Key.A && key <= Key.Z) return key.ToString();
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            if (key >= Key.F1 && key <= Key.F24) return key.ToString();
            switch (key)
            {
                case Key.Escape: return "Esc";
                case Key.Return: return "Enter";
                case Key.Space: return "Space";
                case Key.Tab: return "Tab";
                case Key.Back: return "Backspace";
                case Key.Delete: return "Delete";
                case Key.Insert: return "Insert";
                case Key.Home: return "Home";
                case Key.End: return "End";
                case Key.PageUp: return "PageUp";
                case Key.PageDown: return "PageDown";
                case Key.Up: return "Up";
                case Key.Down: return "Down";
                case Key.Left: return "Left";
                case Key.Right: return "Right";
                case Key.OemPlus: return "Plus";
                case Key.OemMinus: return "Minus";
                case Key.OemComma: return "Comma";
                case Key.OemPeriod: return "Period";
                case Key.OemQuestion: return "Slash";
                case Key.OemSemicolon: return "Semicolon";
                case Key.OemQuotes: return "Quote";
                case Key.OemOpenBrackets: return "LBracket";
                case Key.OemCloseBrackets: return "RBracket";
                case Key.OemPipe: return "Backslash";
                case Key.OemTilde: return "Tilde";
                default: return key.ToString();
            }
        }

        public static bool MatchesHookEvent(HotkeySpec spec, uint vkCode)
        {
            if (!spec.IsValid || spec.VirtualKey != vkCode)
            {
                return false;
            }
            bool ctrl = NativeMethods.IsKeyDown(0x11);
            bool alt = NativeMethods.IsKeyDown(0x12);
            bool shift = NativeMethods.IsKeyDown(0x10);
            bool win = NativeMethods.IsKeyDown(0x5B) || NativeMethods.IsKeyDown(0x5C);
            return ctrl == spec.Ctrl && alt == spec.Alt && shift == spec.Shift && win == spec.Win;
        }
    }

    internal static class ActionExecutor
    {
        private const ushort VK_CONTROL = 0x11;
        private const ushort VK_SHIFT = 0x10;
        private const ushort VK_MENU = 0x12;
        private const ushort VK_LCONTROL = 0xA2;
        private const ushort VK_LSHIFT = 0xA0;
        private const ushort VK_LMENU = 0xA4;
        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_RETURN = 0x0D;
        private const ushort VK_DELETE = 0x2E;
        private const ushort VK_C = 0x43;
        private const ushort VK_V = 0x56;
        private const ushort VK_X = 0x58;
        private const ushort VK_Z = 0x5A;

        public static async Task ExecuteStepAsync(ClickStep step)
        {
            if (step == null) return;

            ActionType action = step.ActionEnum;
            switch (action)
            {
                case ActionType.Normal:
                    return;

                case ActionType.Copy:
                    await ExecuteCopyWithRetryAsync();
                    return;

                case ActionType.Paste:
                    await SendComboAsync(true, false, false, false, VK_V);
                    return;

                case ActionType.Cut:
                    await ExecuteCutWithRetryAsync();
                    return;

                case ActionType.PasteValues:
                    await ExecutePasteValuesAsync();
                    return;

                case ActionType.Delete:
                    await WaitModifiersReleasedAsync(false, false, false);
                    await SendSingleKeyAsync(VK_DELETE);
                    return;

                case ActionType.Undo:
                    await SendComboAsync(true, false, false, false, VK_Z);
                    return;

                case ActionType.Enter:
                    await WaitModifiersReleasedAsync(false, false, false);
                    await SendSingleKeyAsync(VK_RETURN);
                    return;

                case ActionType.CustomHotkey:
                    HotkeySpec spec = HotkeyParser.Parse(step.Param);
                    if (spec.IsValid)
                    {
                        await SendComboAsync(spec.Ctrl, spec.Alt, spec.Shift, spec.Win, spec.VirtualKey);
                    }
                    return;

                case ActionType.FixedText:
                    await ExecuteFixedTextAsync(step.Param ?? "");
                    return;
            }
        }

        private static async Task ExecuteCopyWithRetryAsync()
        {
            uint seqBefore = NativeMethods.GetClipboardSequenceNumber();
            await SendComboAsync(true, false, false, false, VK_C);
            await Task.Delay(90);
            uint seqAfter = NativeMethods.GetClipboardSequenceNumber();
            if (seqAfter == seqBefore)
            {
                // WPS multi-cell drag sometimes finishes its post-drag UI update slightly later; retry once
                await Task.Delay(140);
                await SendComboAsync(true, false, false, false, VK_C);
            }
        }

        private static async Task ExecuteCutWithRetryAsync()
        {
            uint seqBefore = NativeMethods.GetClipboardSequenceNumber();
            await SendComboAsync(true, false, false, false, VK_X);
            await Task.Delay(90);
            uint seqAfter = NativeMethods.GetClipboardSequenceNumber();
            if (seqAfter == seqBefore)
            {
                await Task.Delay(140);
                await SendComboAsync(true, false, false, false, VK_X);
            }
        }

        private static async Task ExecutePasteValuesAsync()
        {
            string plainText = TryGetClipboardText();
            if (plainText != null)
            {
                if (TrySetClipboardText(plainText))
                {
                    await SendComboAsync(true, false, false, false, VK_V);
                    return;
                }
            }
            await SendComboAsync(true, false, true, false, VK_V);
        }

        private static async Task ExecuteFixedTextAsync(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            string previousText = TryGetClipboardText();
            if (!TrySetClipboardText(text))
            {
                return;
            }

            await SendComboAsync(true, false, false, false, VK_V);

            if (previousText != null)
            {
                await Task.Delay(130);
                TrySetClipboardText(previousText);
            }
        }

        private static string TryGetClipboardText()
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                    {
                        return Clipboard.GetText(TextDataFormat.UnicodeText);
                    }
                    if (Clipboard.ContainsText())
                    {
                        return Clipboard.GetText();
                    }
                    return null;
                }
                catch
                {
                    Thread.Sleep(15);
                }
            }
            return null;
        }

        private static bool TrySetClipboardText(string text)
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    return true;
                }
                catch
                {
                    Thread.Sleep(15);
                }
            }
            return false;
        }

        /// <summary>
        /// If the user used Shift+Click to select a range, waits briefly for Shift to be released
        /// so Ctrl+C does not turn into Ctrl+Shift+C in WPS Spreadsheets.
        /// </summary>
        private static async Task WaitModifiersReleasedAsync(bool wantCtrl, bool wantAlt, bool wantShift)
        {
            for (int i = 0; i < 20; i++)
            {
                bool shiftConflict = !wantShift && NativeMethods.IsKeyDown(VK_SHIFT);
                bool altConflict = !wantAlt && NativeMethods.IsKeyDown(VK_MENU);
                bool ctrlConflict = !wantCtrl && NativeMethods.IsKeyDown(VK_CONTROL);
                if (!shiftConflict && !altConflict && !ctrlConflict)
                {
                    return;
                }
                await Task.Delay(18);
            }
        }

        public static async Task SendSingleKeyAsync(ushort vk)
        {
            DispatchInputs(new List<NativeMethods.INPUT> { BuildKeyInput(vk, false) });
            await Task.Delay(18);
            DispatchInputs(new List<NativeMethods.INPUT> { BuildKeyInput(vk, true) });
        }

        public static void SendSingleKey(ushort vk)
        {
            var inputs = new List<NativeMethods.INPUT>(2);
            inputs.Add(BuildKeyInput(vk, false));
            inputs.Add(BuildKeyInput(vk, true));
            DispatchInputs(inputs);
        }

        public static async Task SendComboAsync(bool ctrl, bool alt, bool shift, bool win, ushort vk)
        {
            await WaitModifiersReleasedAsync(ctrl, alt, shift);

            var downMods = new List<NativeMethods.INPUT>(4);
            if (ctrl) downMods.Add(BuildKeyInput(VK_LCONTROL, false));
            if (alt) downMods.Add(BuildKeyInput(VK_LMENU, false));
            if (shift) downMods.Add(BuildKeyInput(VK_LSHIFT, false));
            if (win) downMods.Add(BuildKeyInput(VK_LWIN, false));

            if (downMods.Count > 0)
            {
                DispatchInputs(downMods);
                await Task.Delay(20);
            }

            DispatchInputs(new List<NativeMethods.INPUT> { BuildKeyInput(vk, false) });
            await Task.Delay(20);
            DispatchInputs(new List<NativeMethods.INPUT> { BuildKeyInput(vk, true) });

            if (downMods.Count > 0)
            {
                await Task.Delay(20);
                var upMods = new List<NativeMethods.INPUT>(4);
                if (win) upMods.Add(BuildKeyInput(VK_LWIN, true));
                if (shift) upMods.Add(BuildKeyInput(VK_LSHIFT, true));
                if (alt) upMods.Add(BuildKeyInput(VK_LMENU, true));
                if (ctrl) upMods.Add(BuildKeyInput(VK_LCONTROL, true));
                DispatchInputs(upMods);
            }
        }

        private static NativeMethods.INPUT BuildKeyInput(ushort vk, bool keyUp)
        {
            uint flags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0;
            if (IsExtendedKey(vk))
            {
                flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;
            }
            ushort scan = (ushort)NativeMethods.MapVirtualKey(vk, 0);

            var input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            input.U.ki.wVk = vk;
            input.U.ki.wScan = scan;
            input.U.ki.dwFlags = flags;
            input.U.ki.time = 0;
            input.U.ki.dwExtraInfo = NativeMethods.INJECTED_EXTRA_INFO;
            return input;
        }

        private static bool IsExtendedKey(ushort vk)
        {
            return (vk >= 0x21 && vk <= 0x28) || // PageUp..Down
                   vk == 0x2D || // Insert
                   vk == 0x2E || // Delete
                   vk == 0x5B || // LWin
                   vk == 0x5C || // RWin
                   vk == 0xA3 || // RControl
                   vk == 0xA5;   // RAlt
        }

        private static void DispatchInputs(List<NativeMethods.INPUT> inputs)
        {
            if (inputs.Count == 0) return;
            NativeMethods.INPUT[] arr = inputs.ToArray();
            NativeMethods.SendInput((uint)arr.Length, arr, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }
    }
}
