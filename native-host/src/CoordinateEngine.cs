using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

namespace ZhillyNative
{
    public struct PixelRect
    {
        public int X, Y, W, H;
        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }
        public int CenterX { get { return X + W / 2; } }
        public int CenterY { get { return Y + H / 2; } }
        public bool Contains(int px, int py) { return W > 0 && H > 0 && px >= X && px <= X + W && py >= Y && py <= Y + H; }
        public override string ToString() { return string.Format("({0},{1},{2}x{3})", X, Y, W, H); }
    }

    public sealed class WindowFrameMetrics
    {
        public IntPtr Hwnd;
        public string Title;
        public PixelRect WindowRect;
        public PixelRect FrameBounds;
        public PixelRect ClientScreenRect;
        public int TitlebarHeight;
        public int LeftBorder;
        public double MonitorScale;
        public uint MonitorDpi;
    }

    public sealed class ClickVerifyResult
    {
        public bool Ok;
        public string TargetLabel;
        public string ElementType;
        public double LogicalX, LogicalY;
        public int PhysicalX, PhysicalY;
        public PixelRect BoundingBox;
        public bool InsideBoundingBox;
        public double DpiScale;
        public uint MonitorDpi;
        public int VirtualOriginX, VirtualOriginY;
        public bool PostClickResponded;
        public string PostClickReason;
    }

    public sealed class UiSnapshot
    {
        public IntPtr ForegroundHwnd;
        public string ForegroundTitle;
        public string FocusedName;
        public string FocusedRuntimeId;
        public int VisibleWindowCount;
        public bool TargetStillPresent;
        public string TargetStateText;
    }

    public sealed class CoordinateEngine
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int SM_XVIRTUALSCREEN = 76;
        public const int SM_YVIRTUALSCREEN = 77;
        public const int SM_CXVIRTUALSCREEN = 78;
        public const int SM_CYVIRTUALSCREEN = 79;

        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int MDT_EFFECTIVE_DPI = 0;
        public const uint MONITOR_DEFAULTTONEAREST = 2;

        public const uint INPUT_MOUSE = 0;
        public const uint INPUT_KEYBOARD = 1;
        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;
        public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
        public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;

        public const int SW_RESTORE = 9;
        public const int WM_HOTKEY = 0x0312;
        public const int MOD_ALT = 0x0001;
        public const int MOD_CONTROL = 0x0002;
        public const int VK_Q = 0x51;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion U; }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate bool ConsoleCtrlDelegate(int ctrlType);

        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("shcore.dll")] public static extern int SetProcessDpiAwareness(int awareness);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("kernel32.dll")] public static extern bool SetConsoleCtrlHandler(ConsoleCtrlDelegate handler, bool add);

        private readonly AgentLogger _logger;
        public Action<int, int, string, bool> OnVisualCursorEvent; // (physX, physY, label, isClick)

        public CoordinateEngine(AgentLogger logger)
        {
            _logger = logger;
        }

        public static string EnablePerMonitorDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return "PerMonitorV2";
            }
            catch { }
            try
            {
                if (SetProcessDpiAwareness(2) == 0) return "PerMonitorV1";
            }
            catch { }
            try
            {
                if (SetProcessDPIAware()) return "SystemDPIAware";
            }
            catch { }
            return "Unaware";
        }

        public PixelRect GetVirtualDesktopRect()
        {
            int x = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int y = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int w = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (w <= 0) w = Math.Max(1, GetSystemMetrics(0));
            if (h <= 0) h = Math.Max(1, GetSystemMetrics(1));
            return new PixelRect { X = x, Y = y, W = w, H = h };
        }

        public uint GetDpiAtPoint(int physX, int physY)
        {
            try
            {
                IntPtr hMon = MonitorFromPoint(new POINT { X = physX, Y = physY }, MONITOR_DEFAULTTONEAREST);
                uint dx, dy;
                if (hMon != IntPtr.Zero && GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out dx, out dy) == 0 && dx >= 72)
                    return dx;
            }
            catch { }
            return 96;
        }

        public double GetScaleAtPoint(int physX, int physY)
        {
            return GetDpiAtPoint(physX, physY) / 96.0;
        }

        public WindowFrameMetrics GetWindowMetrics(IntPtr hwnd)
        {
            var m = new WindowFrameMetrics { Hwnd = hwnd, MonitorDpi = 96, MonitorScale = 1.0 };
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return m;

            m.Title = ReadWindowTitle(hwnd);
            RECT wr;
            GetWindowRect(hwnd, out wr);
            m.WindowRect = new PixelRect { X = wr.Left, Y = wr.Top, W = wr.Right - wr.Left, H = wr.Bottom - wr.Top };

            RECT fb = wr;
            try { DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out fb, Marshal.SizeOf(typeof(RECT))); } catch { }
            m.FrameBounds = new PixelRect { X = fb.Left, Y = fb.Top, W = fb.Right - fb.Left, H = fb.Bottom - fb.Top };

            RECT cr;
            GetClientRect(hwnd, out cr);
            POINT tl = new POINT { X = 0, Y = 0 };
            ClientToScreen(hwnd, ref tl);
            m.ClientScreenRect = new PixelRect { X = tl.X, Y = tl.Y, W = cr.Right - cr.Left, H = cr.Bottom - cr.Top };
            m.TitlebarHeight = Math.Max(0, m.ClientScreenRect.Y - m.FrameBounds.Y);
            m.LeftBorder = Math.Max(0, m.ClientScreenRect.X - m.FrameBounds.X);
            m.MonitorDpi = GetDpiAtPoint(m.FrameBounds.CenterX, m.FrameBounds.CenterY);
            m.MonitorScale = m.MonitorDpi / 96.0;
            return m;
        }

        public static string ReadWindowTitle(IntPtr hwnd)
        {
            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        public static string ReadWindowClass(IntPtr hwnd)
        {
            var sb = new StringBuilder(128);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public void MoveAbsolutePhysical(int physX, int physY, string label, bool notifyOverlay)
        {
            var vd = GetVirtualDesktopRect();
            int clampedX = Math.Max(vd.X, Math.Min(vd.Right - 1, physX));
            int clampedY = Math.Max(vd.Y, Math.Min(vd.Bottom - 1, physY));

            if (notifyOverlay && OnVisualCursorEvent != null)
            {
                OnVisualCursorEvent(clampedX, clampedY, label ?? "", false);
            }

            // Exact Windows virtual desktop normalized coords [0..65535]
            int nx = (int)Math.Round(((clampedX - vd.X) * 65535.0) / Math.Max(1, vd.W - 1));
            int ny = (int)Math.Round(((clampedY - vd.Y) * 65535.0) / Math.Max(1, vd.H - 1));

            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dx = nx;
            inputs[0].U.mi.dy = ny;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
            SetCursorPos(clampedX, clampedY);
        }

        private void SendMouseButton(uint flags)
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = flags;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static PixelRect RectToPixelRect(Rect r)
        {
            if (r.IsEmpty || double.IsNaN(r.Left) || double.IsNaN(r.Top) || r.Width <= 0 || r.Height <= 0)
                return new PixelRect();
            return new PixelRect
            {
                X = (int)Math.Round(r.Left),
                Y = (int)Math.Round(r.Top),
                W = (int)Math.Round(r.Width),
                H = (int)Math.Round(r.Height)
            };
        }

        public static int CountVisibleTopWindows()
        {
            int c = 0;
            EnumWindows((h, lp) =>
            {
                if (IsWindowVisible(h) && GetWindowTextLength(h) > 0) c++;
                return true;
            }, IntPtr.Zero);
            return c;
        }

        public static string ReadElementStateText(AutomationElement el)
        {
            if (el == null) return "";
            try
            {
                object pat;
                if (el.TryGetCurrentPattern(TogglePattern.Pattern, out pat))
                    return "toggle=" + ((TogglePattern)pat).Current.ToggleState;
                if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pat))
                    return "selected=" + ((SelectionItemPattern)pat).Current.IsSelected;
                if (el.TryGetCurrentPattern(ValuePattern.Pattern, out pat))
                    return "value=" + ((ValuePattern)pat).Current.Value;
                if (el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pat))
                    return "expand=" + ((ExpandCollapsePattern)pat).Current.ExpandCollapseState;
                return "name=" + (el.Current.Name ?? "");
            }
            catch { return "detached"; }
        }

        public UiSnapshot CaptureUiSnapshot(AutomationElement target)
        {
            var snap = new UiSnapshot();
            snap.ForegroundHwnd = GetForegroundWindow();
            snap.ForegroundTitle = ReadWindowTitle(snap.ForegroundHwnd);
            snap.VisibleWindowCount = CountVisibleTopWindows();
            try
            {
                var foc = AutomationElement.FocusedElement;
                if (foc != null)
                {
                    snap.FocusedName = foc.Current.Name ?? "";
                    snap.FocusedRuntimeId = string.Join(".", foc.GetRuntimeId());
                }
            }
            catch { }
            if (target != null)
            {
                try
                {
                    var r = target.Current.BoundingRectangle;
                    snap.TargetStillPresent = !r.IsEmpty && r.Width > 0 && r.Height > 0;
                    snap.TargetStateText = ReadElementStateText(target);
                }
                catch
                {
                    snap.TargetStillPresent = false;
                    snap.TargetStateText = "detached";
                }
            }
            return snap;
        }

        public bool VerifyPostClick(UiSnapshot before, AutomationElement target, int timeoutMs, out string reason)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                Thread.Sleep(35);
                var after = CaptureUiSnapshot(target);
                if (after.ForegroundHwnd != before.ForegroundHwnd || after.ForegroundTitle != before.ForegroundTitle)
                {
                    reason = "window_changed(" + after.ForegroundTitle + ")";
                    return true;
                }
                if (after.VisibleWindowCount != before.VisibleWindowCount)
                {
                    reason = "dialog_transition(windows=" + before.VisibleWindowCount + "->" + after.VisibleWindowCount + ")";
                    return true;
                }
                if (target != null && before.TargetStillPresent && !after.TargetStillPresent)
                {
                    reason = "element_closed";
                    return true;
                }
                if (target != null && after.TargetStateText != before.TargetStateText)
                {
                    reason = "state_changed(" + before.TargetStateText + "->" + after.TargetStateText + ")";
                    return true;
                }
                if (!string.IsNullOrEmpty(after.FocusedRuntimeId) && after.FocusedRuntimeId != before.FocusedRuntimeId)
                {
                    reason = "focus_changed(" + after.FocusedName + ")";
                    return true;
                }
            }
            reason = "no_ui_delta_detected";
            return false;
        }

        public ClickVerifyResult VerifiedClickElement(AutomationElement el, string button = "left", int settleMs = 350, bool focusWindowFirst = true)
        {
            var res = new ClickVerifyResult();
            if (el == null) { res.Ok = false; res.PostClickReason = "null_element"; return res; }

            // Always fetch FRESH bounding rectangle (never use stale cached coordinates!)
            Rect rawRect;
            try
            {
                res.TargetLabel = (el.Current.Name ?? "").Trim();
                res.ElementType = el.Current.ControlType.ProgrammaticName.Replace("ControlType.", "");
                rawRect = el.Current.BoundingRectangle;
            }
            catch (Exception ex)
            {
                res.Ok = false;
                res.PostClickReason = "uia_read_error:" + ex.Message;
                return res;
            }

            res.BoundingBox = RectToPixelRect(rawRect);
            if (res.BoundingBox.W <= 0 || res.BoundingBox.H <= 0)
            {
                res.Ok = false;
                res.PostClickReason = "empty_bbox";
                _logger.Log("CLICK_VERIFY", string.Format("ABORT empty bbox target='{0}' type={1}", res.TargetLabel, res.ElementType));
                return res;
            }

            if (focusWindowFirst)
            {
                try
                {
                    var walker = TreeWalker.RawViewWalker;
                    AutomationElement cur = el;
                    while (cur != null)
                    {
                        int hwndVal = cur.Current.NativeWindowHandle;
                        if (hwndVal != 0)
                        {
                            IntPtr h = new IntPtr(hwndVal);
                            if (IsWindow(h)) { SetForegroundWindow(h); break; }
                        }
                        cur = walker.GetParent(cur);
                    }
                    Thread.Sleep(25);
                    // Re-read bbox after focus in case window moved/restored
                    res.BoundingBox = RectToPixelRect(el.Current.BoundingRectangle);
                }
                catch { }
            }

            var vd = GetVirtualDesktopRect();
            res.VirtualOriginX = vd.X;
            res.VirtualOriginY = vd.Y;

            // Compute verified center (x + w/2, y + h/2)
            res.PhysicalX = res.BoundingBox.CenterX;
            res.PhysicalY = res.BoundingBox.CenterY;
            res.MonitorDpi = GetDpiAtPoint(res.PhysicalX, res.PhysicalY);
            res.DpiScale = res.MonitorDpi / 96.0;
            res.LogicalX = Math.Round(res.PhysicalX / res.DpiScale, 1);
            res.LogicalY = Math.Round(res.PhysicalY / res.DpiScale, 1);
            res.InsideBoundingBox = res.BoundingBox.Contains(res.PhysicalX, res.PhysicalY);

            _logger.Log("CLICK_VERIFY", string.Format(
                "target='{0}' type={1} logical=({2},{3}) physical=({4},{5}) bbox={6} insideBox={7} dpi={8}({9:0.##}x) vdeskOrigin=({10},{11})",
                res.TargetLabel, res.ElementType, res.LogicalX, res.LogicalY,
                res.PhysicalX, res.PhysicalY, res.BoundingBox, res.InsideBoundingBox,
                res.MonitorDpi, res.DpiScale, res.VirtualOriginX, res.VirtualOriginY));

            if (!res.InsideBoundingBox)
            {
                res.Ok = false;
                res.PostClickReason = "outside_bbox_blocked";
                return res;
            }

            var before = CaptureUiSnapshot(el);
            MoveAbsolutePhysical(res.PhysicalX, res.PhysicalY, "Click: " + res.TargetLabel, true);
            Thread.Sleep(30);

            if (OnVisualCursorEvent != null) OnVisualCursorEvent(res.PhysicalX, res.PhysicalY, "Click: " + res.TargetLabel, true);

            if (button == "right")
            {
                SendMouseButton(MOUSEEVENTF_RIGHTDOWN);
                Thread.Sleep(24);
                SendMouseButton(MOUSEEVENTF_RIGHTUP);
            }
            else if (button == "double")
            {
                SendMouseButton(MOUSEEVENTF_LEFTDOWN); Thread.Sleep(22); SendMouseButton(MOUSEEVENTF_LEFTUP);
                Thread.Sleep(70);
                SendMouseButton(MOUSEEVENTF_LEFTDOWN); Thread.Sleep(22); SendMouseButton(MOUSEEVENTF_LEFTUP);
            }
            else
            {
                SendMouseButton(MOUSEEVENTF_LEFTDOWN);
                Thread.Sleep(26);
                SendMouseButton(MOUSEEVENTF_LEFTUP);
            }

            string postReason;
            res.PostClickResponded = VerifyPostClick(before, el, settleMs, out postReason);
            res.PostClickReason = postReason;
            _logger.Log("POST_CLICK", string.Format("target='{0}' responded={1} detail={2}", res.TargetLabel, res.PostClickResponded, postReason));
            res.Ok = true;
            return res;
        }

        public ClickVerifyResult ClickScreenPoint(int x, int y, bool inputIsLogical, string label, string button = "left")
        {
            var vd = GetVirtualDesktopRect();
            double scale = GetScaleAtPoint(x, y);
            int px = inputIsLogical ? (int)Math.Round(x * scale) : x;
            int py = inputIsLogical ? (int)Math.Round(y * scale) : y;
            px = Math.Max(vd.X, Math.Min(vd.Right - 1, px));
            py = Math.Max(vd.Y, Math.Min(vd.Bottom - 1, py));

            // Check UIA element under target point for bbox logging
            AutomationElement el = null;
            PixelRect bbox = new PixelRect { X = px - 1, Y = py - 1, W = 2, H = 2 };
            string elType = "Point";
            try
            {
                el = AutomationElement.FromPoint(new Point(px, py));
                if (el != null)
                {
                    var br = RectToPixelRect(el.Current.BoundingRectangle);
                    if (br.W > 0 && br.H > 0) bbox = br;
                    elType = el.Current.ControlType.ProgrammaticName.Replace("ControlType.", "");
                }
            }
            catch { }

            bool inside = bbox.Contains(px, py);
            uint dpi = GetDpiAtPoint(px, py);
            _logger.Log("CLICK_VERIFY", string.Format(
                "target='{0}' type={1} logical=({2},{3}) physical=({4},{5}) bbox={6} insideBox={7} dpi={8}({9:0.##}x) vdeskOrigin=({10},{11})",
                label ?? "point", elType, Math.Round(px / scale, 1), Math.Round(py / scale, 1),
                px, py, bbox, inside, dpi, dpi / 96.0, vd.X, vd.Y));

            var before = CaptureUiSnapshot(el);
            MoveAbsolutePhysical(px, py, label ?? "Click", true);
            Thread.Sleep(30);
            if (OnVisualCursorEvent != null) OnVisualCursorEvent(px, py, label ?? "Click", true);
            if (button == "right") { SendMouseButton(MOUSEEVENTF_RIGHTDOWN); Thread.Sleep(24); SendMouseButton(MOUSEEVENTF_RIGHTUP); }
            else if (button == "double") { SendMouseButton(MOUSEEVENTF_LEFTDOWN); Thread.Sleep(22); SendMouseButton(MOUSEEVENTF_LEFTUP); Thread.Sleep(70); SendMouseButton(MOUSEEVENTF_LEFTDOWN); Thread.Sleep(22); SendMouseButton(MOUSEEVENTF_LEFTUP); }
            else { SendMouseButton(MOUSEEVENTF_LEFTDOWN); Thread.Sleep(26); SendMouseButton(MOUSEEVENTF_LEFTUP); }

            string postReason;
            bool responded = VerifyPostClick(before, el, 320, out postReason);
            _logger.Log("POST_CLICK", string.Format("target='{0}' responded={1} detail={2}", label ?? "point", responded, postReason));

            return new ClickVerifyResult
            {
                Ok = true,
                TargetLabel = label ?? "point",
                ElementType = elType,
                LogicalX = Math.Round(px / scale, 1),
                LogicalY = Math.Round(py / scale, 1),
                PhysicalX = px,
                PhysicalY = py,
                BoundingBox = bbox,
                InsideBoundingBox = inside,
                MonitorDpi = dpi,
                DpiScale = dpi / 96.0,
                VirtualOriginX = vd.X,
                VirtualOriginY = vd.Y,
                PostClickResponded = responded,
                PostClickReason = postReason
            };
        }

        public static AutomationElement FindElementInWindow(IntPtr hwnd, string nameQuery, ControlType preferredType = null)
        {
            if (hwnd == IntPtr.Zero || string.IsNullOrWhiteSpace(nameQuery)) return null;
            string q = nameQuery.Trim().ToLowerInvariant();
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) return null;
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                AutomationElement fallback = null;
                foreach (AutomationElement el in all)
                {
                    try
                    {
                        string name = (el.Current.Name ?? "").Trim();
                        string aid = (el.Current.AutomationId ?? "").Trim();
                        bool match = name.ToLowerInvariant() == q || aid.ToLowerInvariant() == q
                                  || name.ToLowerInvariant().Contains(q);
                        if (!match) continue;
                        var r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;
                        if (preferredType != null && el.Current.ControlType == preferredType) return el;
                        if (name.ToLowerInvariant() == q || aid.ToLowerInvariant() == q) return el;
                        if (fallback == null) fallback = el;
                    }
                    catch { }
                }
                return fallback;
            }
            catch { return null; }
        }

        public static void TypeUnicode(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var list = new List<INPUT>(text.Length * 2);
            foreach (char ch in text)
            {
                if (ch == '\r') continue;
                if (ch == '\n') { AddVk(list, 0x0D, false); AddVk(list, 0x0D, true); continue; }
                if (ch == '\t') { AddVk(list, 0x09, false); AddVk(list, 0x09, true); continue; }
                var d = new INPUT { type = INPUT_KEYBOARD }; d.U.ki.wScan = ch; d.U.ki.dwFlags = KEYEVENTF_UNICODE;
                var u = new INPUT { type = INPUT_KEYBOARD }; u.U.ki.wScan = ch; u.U.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                list.Add(d); list.Add(u);
            }
            int size = Marshal.SizeOf(typeof(INPUT));
            for (int i = 0; i < list.Count; i += 64)
            {
                int n = Math.Min(64, list.Count - i);
                SendInput((uint)n, list.GetRange(i, n).ToArray(), size);
            }
        }

        private static void AddVk(List<INPUT> list, ushort vk, bool up)
        {
            var inp = new INPUT { type = INPUT_KEYBOARD };
            inp.U.ki.wVk = vk;
            inp.U.ki.dwFlags = up ? KEYEVENTF_KEYUP : 0;
            if (vk == 0x21 || vk == 0x22 || vk == 0x23 || vk == 0x24 || vk == 0x25 || vk == 0x26 ||
                vk == 0x27 || vk == 0x28 || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C)
                inp.U.ki.dwFlags |= KEYEVENTF_EXTENDEDKEY;
            list.Add(inp);
        }

        public static bool SendHotkey(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return false;
            var parts = combo.ToLowerInvariant().Split(new[] { '+', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var vks = new List<ushort>();
            foreach (var p in parts)
            {
                ushort vk = ResolveVk(p);
                if (vk != 0) vks.Add(vk);
            }
            if (vks.Count == 0) return false;
            var list = new List<INPUT>(vks.Count * 2);
            foreach (var vk in vks) AddVk(list, vk, false);
            for (int i = vks.Count - 1; i >= 0; i--) AddVk(list, vks[i], true);
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            return true;
        }

        private static ushort ResolveVk(string k)
        {
            switch (k)
            {
                case "ctrl": case "control": return 0x11;
                case "alt": case "menu": return 0x12;
                case "shift": return 0x10;
                case "win": case "meta": case "cmd": case "super": return 0x5B;
                case "enter": case "return": return 0x0D;
                case "tab": return 0x09;
                case "esc": case "escape": return 0x1B;
                case "space": return 0x20;
                case "backspace": return 0x08;
                case "delete": case "del": return 0x2E;
                case "home": return 0x24;
                case "end": return 0x23;
                case "left": return 0x25;
                case "up": return 0x26;
                case "right": return 0x27;
                case "down": return 0x28;
            }
            if (k.Length == 1)
            {
                char c = k[0];
                if (c >= 'a' && c <= 'z') return (ushort)(c - 'a' + 0x41);
                if (c >= '0' && c <= '9') return (ushort)(c - '0' + 0x30);
            }
            if (k.StartsWith("f"))
            {
                int n;
                if (int.TryParse(k.Substring(1), out n) && n >= 1 && n <= 12) return (ushort)(0x6F + n);
            }
            return 0;
        }

        public static List<Dictionary<string, object>> ListVisibleWindows()
        {
            var list = new List<Dictionary<string, object>>();
            EnumWindows((h, lp) =>
            {
                if (!IsWindowVisible(h)) return true;
                string title = ReadWindowTitle(h);
                if (string.IsNullOrEmpty(title) || title == "Program Manager") return true;
                list.Add(new Dictionary<string, object> { { "hwnd", h.ToInt64() }, { "title", title } });
                return list.Count < 40;
            }, IntPtr.Zero);
            return list;
        }
    }
}
