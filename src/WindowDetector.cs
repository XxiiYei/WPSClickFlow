using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace WPSClickFlow
{
    internal static class WindowDetector
    {
        private static readonly uint _selfPid = (uint)Process.GetCurrentProcess().Id;

        private static readonly HashSet<string> _ignoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "Progman",
            "WorkerW",
            "TaskListThumbnailWnd",
            "MultitaskingViewFrame",
            "XamlExplorerHostIslandWindow",
            "TopLevelWindowForOverflowXamlIsland",
            "Windows.UI.Core.CoreWindow",
            "#32768" // Win32 popup context menus
        };

        private static readonly HashSet<string> _wpsProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "wps",
            "et",
            "wpp",
            "wpsoffice",
            "wpspdf"
        };

        private static readonly HashSet<string> _excelProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "excel"
        };

        private static readonly Dictionary<uint, CachedProc> _procCache = new Dictionary<uint, CachedProc>();

        private struct CachedProc
        {
            public string Name;
            public long Tick;
        }

        public static bool IsPointOnOwnProcess(NativeMethods.POINT pt)
        {
            IntPtr hwnd = NativeMethods.WindowFromPoint(pt);
            if (hwnd == IntPtr.Zero) return false;
            IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
            if (root == IntPtr.Zero) root = hwnd;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(root, out pid);
            return pid == _selfPid;
        }

        /// <summary>
        /// Validates a completed click or drag-selection (downPt -> upPt) entirely via non-blocking
        /// kernel queries (NEVER sends cross-process WM_NCHITTEST messages, preventing hook timeouts).
        /// </summary>
        public static bool IsClickTargetValid(NativeMethods.POINT downPt, NativeMethods.POINT upPt, TargetScope scope)
        {
            string reason;
            return IsClickTargetValid(downPt, upPt, scope, out reason);
        }

        public static bool IsClickTargetValid(NativeMethods.POINT downPt, NativeMethods.POINT upPt, TargetScope scope, out string reason)
        {
            reason = "ok";
            if (IsPointOnOwnProcess(downPt) || IsPointOnOwnProcess(upPt))
            {
                reason = "own-process";
                return false;
            }

            IntPtr hwnd = NativeMethods.WindowFromPoint(downPt);
            if (hwnd == IntPtr.Zero)
            {
                hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero)
                {
                    reason = "no-hwnd";
                    return false;
                }
            }

            IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
            if (root == IntPtr.Zero) root = hwnd;

            uint rootPid;
            NativeMethods.GetWindowThreadProcessId(root, out rootPid);
            uint childPid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out childPid);

            if (rootPid == _selfPid || childPid == _selfPid)
            {
                reason = "own-pid";
                return false;
            }

            string rootClass = GetWindowClass(root);
            string childClass = (hwnd != root) ? GetWindowClass(hwnd) : rootClass;

            if (_ignoredClasses.Contains(rootClass) || _ignoredClasses.Contains(childClass))
            {
                reason = "ignored-class:" + rootClass + "/" + childClass;
                return false;
            }

            if (IsLikelyTitleBarOrResizeEdge(root, downPt))
            {
                reason = "titlebar-or-edge";
                return false;
            }

            if (MatchesScope(rootPid, rootClass, scope) || MatchesScope(childPid, childClass, scope))
            {
                reason = "matched:" + GetProcessNameFast(rootPid) + "/" + GetProcessNameFast(childPid);
                return true;
            }

            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && fg != root)
            {
                uint fgPid;
                NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                if (fgPid != 0 && fgPid != _selfPid)
                {
                    string fgClass = GetWindowClass(fg);
                    if (!_ignoredClasses.Contains(fgClass) && MatchesScope(fgPid, fgClass, scope))
                    {
                        reason = "matched-fg:" + GetProcessNameFast(fgPid);
                        return true;
                    }
                }
            }

            reason = "scope-miss:" + GetProcessNameFast(rootPid) + "(" + rootClass + ")";
            return false;
        }

        public static bool IsForegroundTargetValid(TargetScope scope)
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;

            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            if (pid == 0 || pid == _selfPid) return false;

            string cls = GetWindowClass(fg);
            if (_ignoredClasses.Contains(cls)) return false;

            return MatchesScope(pid, cls, scope);
        }

        private static bool IsLikelyTitleBarOrResizeEdge(IntPtr rootHwnd, NativeMethods.POINT pt)
        {
            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(rootHwnd, out rect))
            {
                return false;
            }

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width < 120 || height < 80)
            {
                return false;
            }

            // Outer 5px resize border
            if (pt.X < rect.Left + 5 || pt.X > rect.Right - 5 || pt.Y > rect.Bottom - 5)
            {
                return true;
            }

            // Top titlebar / window control buttons strip (handle maximized -8px DWM shadow offset)
            int visibleTop = rect.Top < 0 ? 0 : rect.Top;
            if (pt.Y >= visibleTop && pt.Y < visibleTop + 30)
            {
                return true;
            }

            return false;
        }

        private static bool MatchesScope(uint pid, string winClass, TargetScope scope)
        {
            if (scope == TargetScope.Global)
            {
                return pid != 0 && pid != _selfPid;
            }

            string procName = GetProcessNameFast(pid);
            if (!string.IsNullOrEmpty(procName))
            {
                if (_wpsProcesses.Contains(procName))
                {
                    return true;
                }
                if (scope == TargetScope.WpsAndExcel && _excelProcesses.Contains(procName))
                {
                    return true;
                }
                return false;
            }

            // Fallback by class name if process query was denied (e.g. elevated window)
            if (!string.IsNullOrEmpty(winClass))
            {
                if (winClass.IndexOf("WPS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    winClass.IndexOf("Prometheus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    winClass.Equals("OpusApp", StringComparison.OrdinalIgnoreCase) ||
                    winClass.Equals("XLMAIN", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetWindowClass(IntPtr hwnd)
        {
            var sb = new StringBuilder(128);
            int len = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString() : "";
        }

        private static string GetProcessNameFast(uint pid)
        {
            if (pid == 0) return "";
            long now = Environment.TickCount;
            CachedProc cached;
            if (_procCache.TryGetValue(pid, out cached))
            {
                if (Math.Abs(now - cached.Tick) < 3000)
                {
                    return cached.Name;
                }
            }

            string name = QueryProcessName(pid);
            if (_procCache.Count > 128)
            {
                _procCache.Clear();
            }
            _procCache[pid] = new CachedProc { Name = name, Tick = now };
            return name;
        }

        private static string QueryProcessName(uint pid)
        {
            IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc != IntPtr.Zero)
            {
                try
                {
                    var sb = new StringBuilder(512);
                    uint size = (uint)sb.Capacity;
                    if (NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size))
                    {
                        return Path.GetFileNameWithoutExtension(sb.ToString());
                    }
                }
                finally
                {
                    NativeMethods.CloseHandle(hProc);
                }
            }

            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName;
                }
            }
            catch
            {
                return "";
            }
        }
    }
}
