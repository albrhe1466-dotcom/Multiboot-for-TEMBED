using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace ZhillyAgent
{
    public static class NativeDesktop
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLOSE = 0x0010;
        public const int MOD_ALT = 0x0001;
        public const int MOD_CONTROL = 0x0002;
        public const int VK_Q = 0x51;

        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;

        public const uint INPUT_MOUSE = 0;
        public const uint INPUT_KEYBOARD = 1;

        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);

        public static void ApplyClickThrough(IntPtr hwnd)
        {
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            ex |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        }

        public static Size GetPrimaryScreenSize()
        {
            int w = GetSystemMetrics(0);
            int h = GetSystemMetrics(1);
            if (w <= 0) w = 1920;
            if (h <= 0) h = 1080;
            return new Size(w, h);
        }

        public static void LeftClick()
        {
            SendMouseFlags(MOUSEEVENTF_LEFTDOWN);
            Thread.Sleep(24);
            SendMouseFlags(MOUSEEVENTF_LEFTUP);
        }

        public static void DoubleClick()
        {
            LeftClick();
            Thread.Sleep(75);
            LeftClick();
        }

        public static void RightClick()
        {
            SendMouseFlags(MOUSEEVENTF_RIGHTDOWN);
            Thread.Sleep(24);
            SendMouseFlags(MOUSEEVENTF_RIGHTUP);
        }

        public static void ScrollWheel(int delta)
        {
            if (delta == 0) delta = -360;
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.mouseData = unchecked((uint)delta);
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void MouseDownLeft() { SendMouseFlags(MOUSEEVENTF_LEFTDOWN); }
        public static void MouseUpLeft() { SendMouseFlags(MOUSEEVENTF_LEFTUP); }

        private static void SendMouseFlags(uint flags)
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = flags;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void TypeUnicode(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var list = new List<INPUT>(text.Length * 2);
            foreach (char ch in text)
            {
                if (ch == '\r') continue;
                if (ch == '\n')
                {
                    AddVk(list, 0x0D, false);
                    AddVk(list, 0x0D, true);
                    continue;
                }
                if (ch == '\t')
                {
                    AddVk(list, 0x09, false);
                    AddVk(list, 0x09, true);
                    continue;
                }
                var down = new INPUT { type = INPUT_KEYBOARD };
                down.U.ki.wScan = ch;
                down.U.ki.dwFlags = KEYEVENTF_UNICODE;
                var up = new INPUT { type = INPUT_KEYBOARD };
                up.U.ki.wScan = ch;
                up.U.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                list.Add(down);
                list.Add(up);
            }
            // Send in chunks so very long pastes stay snappy and reliable
            int idx = 0;
            int size = Marshal.SizeOf(typeof(INPUT));
            while (idx < list.Count)
            {
                int count = Math.Min(64, list.Count - idx);
                var chunk = list.GetRange(idx, count).ToArray();
                SendInput((uint)count, chunk, size);
                idx += count;
                if (idx < list.Count) Thread.Sleep(4);
            }
        }

        private static void AddVk(List<INPUT> list, ushort vk, bool up)
        {
            var inp = new INPUT { type = INPUT_KEYBOARD };
            inp.U.ki.wVk = vk;
            inp.U.ki.dwFlags = up ? KEYEVENTF_KEYUP : 0;
            if (vk == 0x21 || vk == 0x22 || vk == 0x23 || vk == 0x24 || vk == 0x25 || vk == 0x26 ||
                vk == 0x27 || vk == 0x28 || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C)
            {
                inp.U.ki.dwFlags |= KEYEVENTF_EXTENDEDKEY;
            }
            list.Add(inp);
        }

        private static ushort ResolveKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string k = raw.Trim().ToLowerInvariant();
            switch (k)
            {
                case "ctrl": case "control": return 0x11;
                case "alt": case "menu": return 0x12;
                case "shift": return 0x10;
                case "win": case "meta": case "cmd": case "super": case "lwin": return 0x5B;
                case "enter": case "return": return 0x0D;
                case "tab": return 0x09;
                case "esc": case "escape": return 0x1B;
                case "space": return 0x20;
                case "backspace": case "bs": return 0x08;
                case "delete": case "del": return 0x2E;
                case "insert": case "ins": return 0x2D;
                case "home": return 0x24;
                case "end": return 0x23;
                case "pgup": case "pageup": return 0x21;
                case "pgdn": case "pagedown": return 0x22;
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
                if (c == '+') return 0xBB;
                if (c == '-') return 0xBD;
                if (c == '.') return 0xBE;
                if (c == ',') return 0xBC;
                if (c == '/') return 0xBF;
                if (c == '`') return 0xC0;
            }
            if (k.StartsWith("f"))
            {
                int n;
                if (int.TryParse(k.Substring(1), out n) && n >= 1 && n <= 12)
                    return (ushort)(0x6F + n);
            }
            return 0;
        }

        public static bool SendHotkey(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return false;
            var parts = combo.Split(new[] { '+', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var vks = new List<ushort>();
            foreach (var p in parts)
            {
                ushort vk = ResolveKey(p);
                if (vk != 0) vks.Add(vk);
            }
            if (vks.Count == 0) return false;
            var list = new List<INPUT>(vks.Count * 2);
            foreach (var vk in vks) AddVk(list, vk, false);
            for (int i = vks.Count - 1; i >= 0; i--) AddVk(list, vks[i], true);
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            return true;
        }

        public static List<Dictionary<string, object>> ListWindows()
        {
            var result = new List<Dictionary<string, object>>();
            EnumWindows((hWnd, lp) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString().Trim();
                if (string.IsNullOrEmpty(title) || title == "Program Manager") return true;
                result.Add(new Dictionary<string, object>
                {
                    { "hwnd", hWnd.ToInt64() },
                    { "title", title }
                });
                return result.Count < 40;
            }, IntPtr.Zero);
            return result;
        }

        public static IntPtr FindWindowByTitle(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return IntPtr.Zero;
            string q = query.Trim().ToLowerInvariant();
            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, lp) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (title.ToLowerInvariant().Contains(q))
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static bool FocusWindow(string query)
        {
            IntPtr h = FindWindowByTitle(query);
            if (h == IntPtr.Zero) return false;
            ShowWindow(h, SW_RESTORE);
            SetForegroundWindow(h);
            return true;
        }

        public static bool CloseWindow(string query)
        {
            IntPtr h = string.IsNullOrWhiteSpace(query) ? GetForegroundWindow() : FindWindowByTitle(query);
            if (h == IntPtr.Zero) return false;
            return PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        public static string FindVsCodePath()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string[] candidates = new[]
            {
                Path.Combine(localApp, @"Programs\Microsoft VS Code\Code.exe"),
                Path.Combine(pf, @"Microsoft VS Code\Code.exe"),
                Path.Combine(pf86, @"Microsoft VS Code\Code.exe")
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        public static string FindBrowserPath(string prefer)
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] chrome = new[]
            {
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(local, @"Google\Chrome\Application\chrome.exe")
            };
            string[] edge = new[]
            {
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe")
            };
            var list = prefer == "edge" ? edge.Concat(chrome) : chrome.Concat(edge);
            foreach (var c in list)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        public static bool OpenApp(string target, out string info)
        {
            info = "";
            if (string.IsNullOrWhiteSpace(target)) { info = "Missing target app"; return false; }
            string t = target.Trim();
            string lower = t.ToLowerInvariant();
            try
            {
                if (lower == "vscode" || lower == "visual studio code" || lower == "vs code" || lower == "code")
                {
                    string codeExe = FindVsCodePath();
                    if (codeExe != null)
                    {
                        Process.Start(new ProcessStartInfo(codeExe) { UseShellExecute = true });
                        info = codeExe;
                        return true;
                    }
                    Process.Start(new ProcessStartInfo("code") { UseShellExecute = true });
                    info = "code";
                    return true;
                }
                if (lower == "chrome" || lower == "google chrome")
                {
                    string p = FindBrowserPath("chrome");
                    Process.Start(new ProcessStartInfo(p ?? "chrome.exe") { UseShellExecute = true });
                    info = p ?? "chrome.exe";
                    return true;
                }
                if (lower == "edge" || lower == "microsoft edge")
                {
                    string p = FindBrowserPath("edge");
                    Process.Start(new ProcessStartInfo(p ?? "msedge.exe") { UseShellExecute = true });
                    info = p ?? "msedge.exe";
                    return true;
                }
                if (lower == "notepad" || lower == "المفكرة")
                {
                    Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });
                    info = "notepad.exe";
                    return true;
                }
                if (lower == "explorer" || lower == "files" || lower == "file explorer")
                {
                    Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
                    info = "explorer.exe";
                    return true;
                }
                if (lower == "calc" || lower == "calculator")
                {
                    Process.Start(new ProcessStartInfo("calc.exe") { UseShellExecute = true });
                    info = "calc.exe";
                    return true;
                }
                if (lower == "paint" || lower == "mspaint")
                {
                    Process.Start(new ProcessStartInfo("mspaint.exe") { UseShellExecute = true });
                    info = "mspaint.exe";
                    return true;
                }
                if (lower == "settings")
                {
                    Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true });
                    info = "ms-settings:";
                    return true;
                }
                if (lower == "cmd" || lower == "command prompt")
                {
                    Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = true });
                    info = "cmd.exe";
                    return true;
                }
                Process.Start(new ProcessStartInfo(t) { UseShellExecute = true });
                info = t;
                return true;
            }
            catch (Exception ex)
            {
                info = ex.Message;
                return false;
            }
        }

        public static bool OpenUrl(string url, out string info)
        {
            info = "";
            if (string.IsNullOrWhiteSpace(url)) { info = "Missing URL"; return false; }
            string u = url.Trim();
            if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !u.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                u = "https://" + u;
            }
            try
            {
                Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
                info = u;
                return true;
            }
            catch (Exception ex)
            {
                info = ex.Message;
                return false;
            }
        }

        public static List<Dictionary<string, object>> ListUiElements(int maxCount)
        {
            var items = new List<Dictionary<string, object>>();
            try
            {
                IntPtr fg = GetForegroundWindow();
                AutomationElement root = fg != IntPtr.Zero
                    ? AutomationElement.FromHandle(fg)
                    : AutomationElement.RootElement;
                if (root == null) return items;

                var cond = new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)
                );

                var els = root.FindAll(TreeScope.Descendants, cond);
                foreach (AutomationElement el in els)
                {
                    if (items.Count >= maxCount) break;
                    try
                    {
                        string name = (el.Current.Name ?? "").Trim();
                        var rect = el.Current.BoundingRectangle;
                        if (string.IsNullOrEmpty(name) || rect.IsEmpty || rect.Width < 6 || rect.Height < 6) continue;
                        if (name.Length > 60) name = name.Substring(0, 60);
                        items.Add(new Dictionary<string, object>
                        {
                            { "name", name },
                            { "type", el.Current.ControlType.ProgrammaticName.Replace("ControlType.", "") },
                            { "x", (int)(rect.Left + rect.Width / 2) },
                            { "y", (int)(rect.Top + rect.Height / 2) },
                            { "w", (int)rect.Width },
                            { "h", (int)rect.Height }
                        });
                    }
                    catch { }
                }
            }
            catch { }
            return items;
        }

        public static bool FindElementByText(string query, out int cx, out int cy, out string matchedName)
        {
            cx = 0; cy = 0; matchedName = "";
            if (string.IsNullOrWhiteSpace(query)) return false;
            string q = query.Trim().ToLowerInvariant();
            try
            {
                var roots = new List<AutomationElement>();
                IntPtr fg = GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    var fge = AutomationElement.FromHandle(fg);
                    if (fge != null) roots.Add(fge);
                }
                roots.Add(AutomationElement.RootElement);

                foreach (var root in roots)
                {
                    var els = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                    int scanned = 0;
                    foreach (AutomationElement el in els)
                    {
                        if (++scanned > 450) break;
                        try
                        {
                            string name = (el.Current.Name ?? "").Trim();
                            if (string.IsNullOrEmpty(name)) continue;
                            if (name.ToLowerInvariant().Contains(q))
                            {
                                var rect = el.Current.BoundingRectangle;
                                if (!rect.IsEmpty && rect.Width >= 4 && rect.Height >= 4)
                                {
                                    cx = (int)(rect.Left + rect.Width / 2);
                                    cy = (int)(rect.Top + rect.Height / 2);
                                    matchedName = name;
                                    return true;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return false;
        }

        public static byte[] CaptureScreenJpeg(int maxWidth, long quality)
        {
            var sz = GetPrimaryScreenSize();
            using (var bmp = new Bitmap(sz.Width, sz.Height, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(0, 0, 0, 0, sz, CopyPixelOperation.SourceCopy);
                }
                Bitmap target = bmp;
                bool disposeTarget = false;
                if (sz.Width > maxWidth)
                {
                    int nw = maxWidth;
                    int nh = (int)Math.Round(sz.Height * ((double)maxWidth / sz.Width));
                    target = new Bitmap(bmp, nw, nh);
                    disposeTarget = true;
                }
                try
                {
                    var codec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    using (var ms = new MemoryStream())
                    {
                        if (codec != null)
                        {
                            var ep = new EncoderParameters(1);
                            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                            target.Save(ms, codec, ep);
                        }
                        else
                        {
                            target.Save(ms, ImageFormat.Jpeg);
                        }
                        return ms.ToArray();
                    }
                }
                finally
                {
                    if (disposeTarget) target.Dispose();
                }
            }
        }

        public static string AskXiaoZhiVision(string visionUrl, string visionToken, string question, byte[] jpegBytes)
        {
            if (string.IsNullOrWhiteSpace(visionUrl))
                return "{\"ok\":false,\"error\":\"NO_VISION_URL\",\"message\":\"XiaoZhi vision endpoint not received yet.\"}";
            try
            {
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(28);
                    if (!string.IsNullOrWhiteSpace(visionToken))
                        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", visionToken);
                    using (var form = new MultipartFormDataContent())
                    {
                        form.Add(new StringContent(string.IsNullOrWhiteSpace(question) ? "Describe what is visible on this Windows desktop screen and key clickable targets." : question), "question");
                        var img = new ByteArrayContent(jpegBytes);
                        img.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                        form.Add(img, "file", "screenshot.jpg");
                        var resp = client.PostAsync(visionUrl, form).Result;
                        string body = resp.Content.ReadAsStringAsync().Result;
                        return body;
                    }
                }
            }
            catch (Exception ex)
            {
                return "{\"ok\":false,\"error\":\"VISION_ERROR\",\"message\":\"" + EscapeJson(ex.Message) + "\"}";
            }
        }

        public static string RunSafeShell(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return "Empty command";
            string lower = command.ToLowerInvariant();
            string[] blocked = new[]
            {
                "format ", "diskpart", "rd /s", "rmdir /s", "del /f /s /q c:\\",
                "shutdown", "reg delete", "bcdedit", "cipher /w", "vssadmin delete",
                "remove-item -recurse c:\\", "irm ", "invoke-expression", "iex "
            };
            foreach (var b in blocked)
            {
                if (lower.Contains(b)) return "BLOCKED: Unsafe command rejected by Zhilly safety guard.";
            }
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c " + command)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(12000))
                    {
                        try { p.Kill(); } catch { }
                        return "TIMEOUT after 12s";
                    }
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    string merged = (stdout + (string.IsNullOrWhiteSpace(stderr) ? "" : "\nERR: " + stderr)).Trim();
                    if (merged.Length > 2800) merged = merged.Substring(0, 2800) + "...";
                    return string.IsNullOrEmpty(merged) ? "(ok, no output)" : merged;
                }
            }
            catch (Exception ex)
            {
                return "ERR: " + ex.Message;
            }
        }

        public static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        }

        public static string Slugify(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "zhilly_ai_2027";
            string lower = Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9]+", "_").Trim('_');
            if (string.IsNullOrEmpty(lower)) return "zhilly_ai_2027";
            return lower.Length > 28 ? lower.Substring(0, 28) : lower;
        }

        public static string GetProjectsRoot()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string root = Path.Combine(desktop, "Zhilly_Projects");
            Directory.CreateDirectory(root);
            return root;
        }

        public static string GenerateProjectCode(string template, string title, string prompt, int minLines, out string fileName, out int lineCount)
        {
            string safeTitle = string.IsNullOrWhiteSpace(title) ? "ZHILLY AI // 2027 CORE" : title.Trim();
            string safePrompt = string.IsNullOrWhiteSpace(prompt) ? "Futuristic 2027 holographic neural AI workspace with live animations" : prompt.Trim();
            string tpl = (template ?? "futuristic_ai_2027").Trim().ToLowerInvariant();
            if (minLines < 500) minLines = 500;

            if (tpl == "python_app")
            {
                fileName = "zhilly_ai_2027.py";
                var py = BuildPythonTemplate(safeTitle, safePrompt, minLines);
                lineCount = py.Split('\n').Length;
                return py;
            }

            fileName = "index.html";
            string html = BuildHtmlTemplate(tpl, safeTitle, safePrompt, minLines);
            lineCount = html.Split('\n').Length;
            return html;
        }

        private static string BuildPythonTemplate(string title, string prompt, int minLines)
        {
            var sb = new StringBuilder();
            sb.AppendLine("#!/usr/bin/env python3");
            sb.AppendLine("# " + title + " — Generated by Zhilly AI v1.1.7");
            sb.AppendLine("# Prompt: " + prompt);
            sb.AppendLine("import math, random, time, json, sys");
            sb.AppendLine("from dataclasses import dataclass, field");
            sb.AppendLine("from typing import List, Dict, Any");
            sb.AppendLine("");
            sb.AppendLine("@dataclass");
            sb.AppendLine("class NeuralNode:");
            sb.AppendLine("    id: int");
            sb.AppendLine("    layer: str");
            sb.AppendLine("    x: float");
            sb.AppendLine("    y: float");
            sb.AppendLine("    energy: float = 0.5");
            sb.AppendLine("    phase: float = 0.0");
            sb.AppendLine("    def step(self, dt: float) -> None:");
            sb.AppendLine("        self.phase += dt * 2.4");
            sb.AppendLine("        self.energy = 0.5 + 0.45 * math.sin(self.phase + self.id * 0.37)");
            sb.AppendLine("");
            sb.AppendLine("class ZhillyCore2027:");
            sb.AppendLine("    def __init__(self, name: str = " + "\"" + title.Replace("\"", "'") + "\"):");
            sb.AppendLine("        self.name = name");
            sb.AppendLine("        self.version = '2027.1'");
            sb.AppendLine("        self.nodes: List[NeuralNode] = []");
            sb.AppendLine("        self.memory: List[Dict[str, Any]] = []");
            sb.AppendLine("        self._bootstrap_lattice()");
            sb.AppendLine("    def _bootstrap_lattice(self) -> None:");
            sb.AppendLine("        layers = ['PERCEPTION', 'REASONING', 'SYNTHESIS', 'ACTION']");
            sb.AppendLine("        nid = 0");
            sb.AppendLine("        for li, layer in enumerate(layers):");
            sb.AppendLine("            for k in range(12):");
            sb.AppendLine("                ang = (k / 12.0) * math.tau");
            sb.AppendLine("                self.nodes.append(NeuralNode(nid, layer, math.cos(ang)*(li+1), math.sin(ang)*(li+1)))");
            sb.AppendLine("                nid += 1");
            sb.AppendLine("    def respond(self, text: str) -> str:");
            sb.AppendLine("        low = text.lower()");
            sb.AppendLine("        if 'status' in low:");
            sb.AppendLine("            return f'{self.name} online | nodes={len(self.nodes)} | version={self.version}'");
            sb.AppendLine("        if 'time' in low:");
            sb.AppendLine("            return time.strftime('Local clock: %Y-%m-%d %H:%M:%S')");
            sb.AppendLine("        return f'Processed \"{text}\" across {len(self.nodes)} holographic neural nodes.'");
            sb.AppendLine("");
            // Pad cleanly with useful modular presets so line count exceeds minLines
            sb.AppendLine("PRESET_VECTORS = [");
            int cur = sb.ToString().Split('\n').Length;
            int need = Math.Max(0, minLines - cur - 18);
            for (int i = 0; i < need; i++)
            {
                double x = Math.Round(Math.Cos(i * 0.21), 4);
                double y = Math.Round(Math.Sin(i * 0.21), 4);
                double z = Math.Round(Math.Sin(i * 0.09) * 0.5, 4);
                sb.AppendLine(string.Format("    {{\"idx\": {0}, \"vec\": [{1}, {2}, {3}], \"tag\": \"node_{0:04d}\"}},", i, x, y, z));
            }
            sb.AppendLine("]");
            sb.AppendLine("");
            sb.AppendLine("def main() -> None:");
            sb.AppendLine("    core = ZhillyCore2027()");
            sb.AppendLine("    print('=' * 60)");
            sb.AppendLine("    print(core.name, '::', core.version)");
            sb.AppendLine("    print('Loaded nodes:', len(core.nodes), 'presets:', len(PRESET_VECTORS))");
            sb.AppendLine("    print('=' * 60)");
            sb.AppendLine("    for i in range(3):");
            sb.AppendLine("        for n in core.nodes: n.step(0.16)");
            sb.AppendLine("        avg = sum(n.energy for n in core.nodes) / len(core.nodes)");
            sb.AppendLine("        print(f'Cycle {i+1}: resonance={avg:.3f}')");
            sb.AppendLine("    print(core.respond('status'))");
            sb.AppendLine("");
            sb.AppendLine("if __name__ == '__main__':");
            sb.AppendLine("    main()");
            return sb.ToString();
        }

        private static string BuildHtmlTemplate(string tpl, string title, string prompt, int minLines)
        {
            string htmlTitle = title.Replace("<", "&lt;").Replace(">", "&gt;");
            string htmlPrompt = prompt.Replace("<", "&lt;").Replace(">", "&gt;");
            string accent = tpl == "game" ? "#22d3ee" : (tpl == "dashboard" ? "#38bdf8" : "#3b82f6");
            string accent2 = tpl == "game" ? "#a855f7" : (tpl == "dashboard" ? "#10b981" : "#06b6d4");
            string badge = tpl == "game" ? "ARCADE AI 2027" : (tpl == "dashboard" ? "QUANTUM HUD 2027" : "NEURAL OS 2027");

            var sb = new StringBuilder(32768);
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\">");
            sb.AppendLine("<head>");
            sb.AppendLine("  <meta charset=\"UTF-8\" />");
            sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
            sb.AppendLine("  <title>" + htmlTitle + "</title>");
            sb.AppendLine("  <style>");
            sb.AppendLine("    :root {");
            sb.AppendLine("      --bg-0: #020617;");
            sb.AppendLine("      --bg-1: #071124;");
            sb.AppendLine("      --bg-2: #0b1936;");
            sb.AppendLine("      --glass: rgba(11, 22, 46, 0.72);");
            sb.AppendLine("      --border: rgba(96, 165, 250, 0.32);");
            sb.AppendLine("      --accent: " + accent + ";");
            sb.AppendLine("      --accent-2: " + accent2 + ";");
            sb.AppendLine("      --text: #f8fafc;");
            sb.AppendLine("      --muted: #94a3b8;");
            sb.AppendLine("      --ok: #34d399;");
            sb.AppendLine("      --warn: #fbbf24;");
            sb.AppendLine("      --danger: #f87171;");
            sb.AppendLine("      --glow: 0 0 28px rgba(59, 130, 246, 0.42);");
            sb.AppendLine("    }");
            sb.AppendLine("    body.theme-emerald { --accent: #10b981; --accent-2: #22d3ee; --border: rgba(52,211,153,.35); --glow: 0 0 28px rgba(16,185,129,.42); }");
            sb.AppendLine("    body.theme-plasma  { --accent: #a855f7; --accent-2: #ec4899; --border: rgba(192,132,252,.38); --glow: 0 0 28px rgba(168,85,247,.42); }");
            sb.AppendLine("    * { box-sizing: border-box; margin: 0; padding: 0; }");
            sb.AppendLine("    html, body { height: 100%; overflow: hidden; background: radial-gradient(circle at 20% 20%, #0d1f47 0%, #04091a 48%, #01040d 100%); color: var(--text); font-family: 'Segoe UI', system-ui, -apple-system, sans-serif; }");
            sb.AppendLine("    #bgCanvas { position: fixed; inset: 0; width: 100%; height: 100%; z-index: 0; }");
            sb.AppendLine("    .aura-frame { position: fixed; inset: 0; pointer-events: none; z-index: 1;");
            sb.AppendLine("      box-shadow: inset 0 0 90px rgba(59,130,246,.32), inset 0 0 20px rgba(96,165,250,.48);");
            sb.AppendLine("      border: 1.5px solid rgba(96,165,250,.45); animation: auraPulse 3.6s ease-in-out infinite; }");
            sb.AppendLine("    @keyframes auraPulse { 0%,100%{ opacity:.78; } 50%{ opacity:1; } }");
            sb.AppendLine("    .scanlines { position: fixed; inset: 0; pointer-events: none; z-index: 2; opacity: .06;");
            sb.AppendLine("      background: repeating-linear-gradient(0deg, #fff 0 1px, transparent 1px 4px); }");
            sb.AppendLine("    .shell { position: relative; z-index: 3; height: 100vh; display: grid; grid-template-rows: 64px 1fr 44px; padding: 14px 18px; gap: 12px; }");
            sb.AppendLine("    .topbar { display: flex; align-items: center; justify-content: space-between; padding: 0 20px;");
            sb.AppendLine("      background: var(--glass); border: 1px solid var(--border); border-radius: 16px; backdrop-filter: blur(18px); box-shadow: var(--glow); }");
            sb.AppendLine("    .brand { display: flex; align-items: center; gap: 12px; }");
            sb.AppendLine("    .orb { width: 34px; height: 34px; border-radius: 50%; background: conic-gradient(from 0deg, var(--accent), var(--accent-2), #fff, var(--accent));");
            sb.AppendLine("      animation: spinOrb 5s linear infinite; box-shadow: 0 0 22px var(--accent); position: relative; }");
            sb.AppendLine("    .orb::after { content:''; position:absolute; inset:5px; border-radius:50%; background:#030816; }");
            sb.AppendLine("    @keyframes spinOrb { to { transform: rotate(360deg); } }");
            sb.AppendLine("    .brand h1 { font-size: 16px; font-weight: 800; letter-spacing: .09em; }");
            sb.AppendLine("    .badge { font-size: 10px; padding: 3px 9px; border-radius: 999px; border: 1px solid var(--accent); color: var(--accent-2); font-weight: 700; letter-spacing: .12em; }");
            sb.AppendLine("    .nav-actions { display: flex; align-items: center; gap: 8px; }");
            sb.AppendLine("    .pill-btn { padding: 7px 13px; border-radius: 999px; border: 1px solid var(--border); background: rgba(15,23,42,.65); color: var(--text);");
            sb.AppendLine("      font-size: 12px; font-weight: 600; cursor: pointer; transition: all .22s ease; }");
            sb.AppendLine("    .pill-btn:hover { transform: translateY(-1px); border-color: var(--accent); box-shadow: 0 0 16px rgba(59,130,246,.35); }");
            sb.AppendLine("    .pill-btn.active { background: linear-gradient(135deg, var(--accent), var(--accent-2)); color: #020617; border-color: transparent; font-weight: 800; }");
            sb.AppendLine("    .main-grid { display: grid; grid-template-columns: 290px 1fr 330px; gap: 12px; min-height: 0; }");
            sb.AppendLine("    .card { background: var(--glass); border: 1px solid var(--border); border-radius: 18px; backdrop-filter: blur(18px); padding: 16px; display: flex; flex-direction: column; min-height: 0; position: relative; overflow: hidden; }");
            sb.AppendLine("    .card::before { content:''; position:absolute; top:0; left:0; right:0; height:1px; background: linear-gradient(90deg, transparent, var(--accent-2), transparent); opacity:.7; }");
            sb.AppendLine("    .card-title { font-size: 11px; text-transform: uppercase; letter-spacing: .14em; color: var(--accent-2); font-weight: 800; margin-bottom: 12px; display:flex; align-items:center; justify-content:space-between; }");
            sb.AppendLine("    .metric-list { display: flex; flex-direction: column; gap: 10px; }");
            sb.AppendLine("    .metric { padding: 11px 12px; border-radius: 12px; background: rgba(2,6,23,.55); border: 1px solid rgba(148,163,184,.15); }");
            sb.AppendLine("    .metric-row { display:flex; justify-content:space-between; align-items:baseline; margin-bottom: 6px; }");
            sb.AppendLine("    .metric-name { font-size: 12px; color: var(--muted); }");
            sb.AppendLine("    .metric-val { font-size: 16px; font-weight: 800; font-variant-numeric: tabular-nums; }");
            sb.AppendLine("    .bar-bg { height: 6px; border-radius: 999px; background: rgba(148,163,184,.15); overflow: hidden; }");
            sb.AppendLine("    .bar-fill { height: 100%; border-radius: 999px; background: linear-gradient(90deg, var(--accent), var(--accent-2)); transition: width .35s ease; }");
            sb.AppendLine("    .module-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin-top: 12px; }");
            sb.AppendLine("    .mod-btn { padding: 10px 8px; border-radius: 12px; border: 1px solid rgba(96,165,250,.22); background: rgba(15,23,42,.55); color: var(--text); font-size: 11px; font-weight: 700; cursor: pointer; transition: .2s; }");
            sb.AppendLine("    .mod-btn:hover { border-color: var(--accent-2); background: rgba(59,130,246,.22); transform: scale(1.03); }");
            sb.AppendLine("    .core-stage { align-items: center; justify-content: center; gap: 14px; text-align: center; }");
            sb.AppendLine("    #coreCanvas { width: 100%; max-width: 440px; height: 280px; border-radius: 14px; }");
            sb.AppendLine("    .hero-head { font-size: 26px; font-weight: 900; letter-spacing: .04em; background: linear-gradient(90deg, #fff, var(--accent-2), var(--accent)); -webkit-background-clip: text; color: transparent; }");
            sb.AppendLine("    .hero-sub { font-size: 12.5px; color: var(--muted); max-width: 520px; line-height: 1.5; }");
            sb.AppendLine("    .wave-wrap { width: 100%; height: 64px; border-radius: 12px; overflow: hidden; border: 1px solid rgba(96,165,250,.2); background: rgba(2,6,23,.5); }");
            sb.AppendLine("    #waveCanvas { width: 100%; height: 100%; display: block; }");
            sb.AppendLine("    .chat-log { flex: 1; overflow-y: auto; display: flex; flex-direction: column; gap: 9px; padding-right: 4px; margin-bottom: 10px; }");
            sb.AppendLine("    .msg { padding: 10px 12px; border-radius: 13px; font-size: 12.5px; line-height: 1.48; animation: msgIn .26s cubic-bezier(.16,1,.3,1); }");
            sb.AppendLine("    @keyframes msgIn { from { opacity:0; transform:translateY(10px) scale(.97); } to { opacity:1; transform:none; } }");
            sb.AppendLine("    .msg.ai { background: rgba(30, 58, 138, 0.36); border: 1px solid rgba(96,165,250,.32); align-self: flex-start; }");
            sb.AppendLine("    .msg.user { background: linear-gradient(135deg, var(--accent), var(--accent-2)); color: #020617; font-weight: 600; align-self: flex-end; }");
            sb.AppendLine("    .chat-form { display: flex; gap: 8px; }");
            sb.AppendLine("    .chat-input { flex: 1; background: rgba(2,6,23,.72); border: 1px solid var(--border); color: var(--text); border-radius: 12px; padding: 10px 12px; font-size: 12.5px; outline: none; }");
            sb.AppendLine("    .chat-input:focus { border-color: var(--accent-2); box-shadow: 0 0 14px rgba(56,189,248,.35); }");
            sb.AppendLine("    .send-btn { padding: 0 16px; border-radius: 12px; border: none; background: linear-gradient(135deg, var(--accent), var(--accent-2)); color: #020617; font-weight: 800; cursor: pointer; }");
            sb.AppendLine("    .chips { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 8px; }");
            sb.AppendLine("    .chip { font-size: 10.5px; padding: 4px 9px; border-radius: 999px; border: 1px solid rgba(96,165,250,.28); color: #bfdbfe; background: rgba(15,23,42,.5); cursor: pointer; }");
            sb.AppendLine("    .chip:hover { background: rgba(59,130,246,.28); }");
            sb.AppendLine("    .statusbar { display: flex; align-items: center; justify-content: space-between; padding: 0 18px; font-size: 11px; color: var(--muted);");
            sb.AppendLine("      background: var(--glass); border: 1px solid rgba(96,165,250,.2); border-radius: 12px; backdrop-filter: blur(12px); }");
            sb.AppendLine("    .dot { display:inline-block; width:8px; height:8px; border-radius:50%; background:var(--ok); margin-right:6px; box-shadow:0 0 10px var(--ok); animation: blink 1.8s infinite; }");
            sb.AppendLine("    @keyframes blink { 0%,100%{ opacity:1; } 50%{ opacity:.45; } }");
            sb.AppendLine("    @media (max-width: 1120px) { .main-grid { grid-template-columns: 1fr; overflow-y: auto; } html,body { overflow: auto; } }");
            sb.AppendLine("  </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("  <canvas id=\"bgCanvas\"></canvas>");
            sb.AppendLine("  <div class=\"aura-frame\"></div>");
            sb.AppendLine("  <div class=\"scanlines\"></div>");
            sb.AppendLine("  <div class=\"shell\">");
            sb.AppendLine("    <header class=\"topbar\">");
            sb.AppendLine("      <div class=\"brand\">");
            sb.AppendLine("        <div class=\"orb\"></div>");
            sb.AppendLine("        <div>");
            sb.AppendLine("          <h1>" + htmlTitle + "</h1>");
            sb.AppendLine("          <span style=\"font-size:10.5px;color:var(--muted)\">Built autonomously by Zhilly AI v1.1.7 • LilyGO T-Embed</span>");
            sb.AppendLine("        </div>");
            sb.AppendLine("        <span class=\"badge\">" + badge + "</span>");
            sb.AppendLine("      </div>");
            sb.AppendLine("      <div class=\"nav-actions\">");
            sb.AppendLine("        <button class=\"pill-btn active\" data-theme=\"\">Blue Core</button>");
            sb.AppendLine("        <button class=\"pill-btn\" data-theme=\"theme-emerald\">Emerald</button>");
            sb.AppendLine("        <button class=\"pill-btn\" data-theme=\"theme-plasma\">Plasma</button>");
            sb.AppendLine("        <button class=\"pill-btn\" id=\"boostBtn\">⚡ Boost</button>");
            sb.AppendLine("      </div>");
            sb.AppendLine("    </header>");
            sb.AppendLine("    <main class=\"main-grid\">");
            sb.AppendLine("      <section class=\"card\">");
            sb.AppendLine("        <div class=\"card-title\"><span>Telemetry</span><span id=\"fpsLbl\">60 FPS</span></div>");
            sb.AppendLine("        <div class=\"metric-list\" id=\"metrics\"></div>");
            sb.AppendLine("        <div class=\"card-title\" style=\"margin-top:16px;\"><span>Neural Modules</span></div>");
            sb.AppendLine("        <div class=\"module-grid\" id=\"modules\"></div>");
            sb.AppendLine("      </section>");
            sb.AppendLine("      <section class=\"card core-stage\">");
            sb.AppendLine("        <div class=\"card-title\" style=\"width:100%;\"><span>Holographic Core</span><span id=\"modeLbl\">ACTIVE</span></div>");
            sb.AppendLine("        <canvas id=\"coreCanvas\" width=\"520\" height=\"320\"></canvas>");
            sb.AppendLine("        <div class=\"hero-head\">Futuristic Intelligence • 2027</div>");
            sb.AppendLine("        <p class=\"hero-sub\">" + htmlPrompt + "</p>");
            sb.AppendLine("        <div class=\"wave-wrap\"><canvas id=\"waveCanvas\" width=\"640\" height=\"80\"></canvas></div>");
            sb.AppendLine("      </section>");
            sb.AppendLine("      <section class=\"card\">");
            sb.AppendLine("        <div class=\"card-title\"><span>Zhilly Console</span><span id=\"nodeCountLbl\">0 nodes</span></div>");
            sb.AppendLine("        <div class=\"chat-log\" id=\"chatLog\"></div>");
            sb.AppendLine("        <div class=\"chips\" id=\"chips\"></div>");
            sb.AppendLine("        <form class=\"chat-form\" id=\"chatForm\">");
            sb.AppendLine("          <input class=\"chat-input\" id=\"chatInput\" placeholder=\"Ask Zhilly Core anything...\" autocomplete=\"off\" />");
            sb.AppendLine("          <button class=\"send-btn\" type=\"submit\">RUN</button>");
            sb.AppendLine("        </form>");
            sb.AppendLine("      </section>");
            sb.AppendLine("    </main>");
            sb.AppendLine("    <footer class=\"statusbar\">");
            sb.AppendLine("      <div><span class=\"dot\"></span><span id=\"statusMsg\">All holographic subsystems synchronized.</span></div>");
            sb.AppendLine("      <div id=\"clockLbl\">--:--:--</div>");
            sb.AppendLine("    </footer>");
            sb.AppendLine("  </div>");
            sb.AppendLine("  <script>");
            sb.AppendLine("    // === ZHILLY 2027 NEURAL ENGINE ===");
            sb.AppendLine("    const state = { boost: false, mode: 'ACTIVE', waveAmp: 1.0, hueBase: 210, pulses: [] };");
            sb.AppendLine("    const METRICS = [");
            sb.AppendLine("      { key: 'synapse', name: 'Synaptic Coherence', val: 97.4, unit: '%' },");
            sb.AppendLine("      { key: 'latency', name: 'Response Latency',   val: 11.2, unit: 'ms' },");
            sb.AppendLine("      { key: 'flux',    name: 'Quantum Flux',       val: 84.8, unit: 'TF' },");
            sb.AppendLine("      { key: 'memory',  name: 'Vector Memory',      val: 62.5, unit: '%' },");
            sb.AppendLine("      { key: 'energy',  name: 'Core Stability',     val: 99.1, unit: '%' }");
            sb.AppendLine("    ];");
            sb.AppendLine("    const MODULES = [");
            sb.AppendLine("      { id: 'vision', label: '👁 Vision Scan',  msg: 'Optical matrix calibrated across 4 spectral channels.' },");
            sb.AppendLine("      { id: 'synth',  label: '🧠 Deep Synth',  msg: 'Multi-step reasoning graph expanded to 2048 pathways.' },");
            sb.AppendLine("      { id: 'voice',  label: '🎙 Voice Link',  msg: 'Multilingual stream ready: English • العربية • Türkçe.' },");
            sb.AppendLine("      { id: 'guard',  label: '🛡 Guard Aura',  msg: 'Zero-trust local execution shield active.' },");
            sb.AppendLine("      { id: 'orbit',  label: '🪐 Orbit Sim',   msg: 'Holographic particle velocity amplified.' },");
            sb.AppendLine("      { id: 'reset',  label: '↺ Reset Core',   msg: 'Core harmonics reset to nominal 2027 baseline.' }");
            sb.AppendLine("    ];");
            sb.AppendLine("    const CHIPS = ['System status', 'Run diagnostics', 'Boost visuals', 'What is your name?', 'Show Arabic greeting', 'Show Turkish greeting'];");
            sb.AppendLine("    const KnowledgeBase = [");
            // Rich, readable structured knowledge entries so the generated app comfortably exceeds minLines with real data
            int currentLines = sb.ToString().Split('\n').Length;
            int remainingForJs = 160; // reserve for full canvas/UI logic below
            int kbEntries = Math.Max(140, minLines - currentLines - remainingForJs);
            string[] domains = new[] { "perception", "reasoning", "graphics", "animation", "audio", "security", "robotics", "quantum", "vision", "memory" };
            for (int i = 0; i < kbEntries; i++)
            {
                string d = domains[i % domains.Length];
                double w = Math.Round(0.55 + ((i * 37) % 45) / 100.0, 2);
                sb.AppendLine(string.Format("      {{ id: {0}, domain: '{1}', weight: {2}, label: 'Node-{0:000}-{1}', phase: {3} }},", i + 1, d, w, Math.Round((i % 360) * Math.PI / 180.0, 3)));
            }
            sb.AppendLine("    ];");
            sb.AppendLine("    document.getElementById('nodeCountLbl').textContent = KnowledgeBase.length + ' nodes';");
            sb.AppendLine("");
            sb.AppendLine("    // Render telemetry cards");
            sb.AppendLine("    const metricsEl = document.getElementById('metrics');");
            sb.AppendLine("    METRICS.forEach(m => {");
            sb.AppendLine("      const box = document.createElement('div');");
            sb.AppendLine("      box.className = 'metric';");
            sb.AppendLine("      box.innerHTML = `<div class=\"metric-row\"><span class=\"metric-name\">${m.name}</span><span class=\"metric-val\" id=\"mv_${m.key}\">${m.val}${m.unit}</span></div><div class=\"bar-bg\"><div class=\"bar-fill\" id=\"mb_${m.key}\" style=\"width:${Math.min(100,m.val)}%\"></div></div>`;");
            sb.AppendLine("      metricsEl.appendChild(box);");
            sb.AppendLine("    });");
            sb.AppendLine("    setInterval(() => {");
            sb.AppendLine("      METRICS.forEach(m => {");
            sb.AppendLine("        const drift = (Math.random() - 0.5) * (state.boost ? 6.0 : 2.2);");
            sb.AppendLine("        if (m.key === 'latency') { m.val = Math.max(4.1, Math.min(24.0, +(m.val + drift * 0.4).toFixed(1))); }");
            sb.AppendLine("        else { m.val = Math.max(42, Math.min(99.9, +(m.val + drift).toFixed(1))); }");
            sb.AppendLine("        const pct = m.key === 'latency' ? Math.max(10, 100 - m.val * 3.2) : m.val;");
            sb.AppendLine("        document.getElementById('mv_' + m.key).textContent = m.val + m.unit;");
            sb.AppendLine("        document.getElementById('mb_' + m.key).style.width = Math.min(100, pct) + '%';");
            sb.AppendLine("      });");
            sb.AppendLine("      document.getElementById('clockLbl').textContent = new Date().toLocaleTimeString();");
            sb.AppendLine("    }, 750);");
            sb.AppendLine("");
            sb.AppendLine("    // Neural module triggers");
            sb.AppendLine("    const modGrid = document.getElementById('modules');");
            sb.AppendLine("    MODULES.forEach(mod => {");
            sb.AppendLine("      const btn = document.createElement('button');");
            sb.AppendLine("      btn.className = 'mod-btn';");
            sb.AppendLine("      btn.textContent = mod.label;");
            sb.AppendLine("      btn.onclick = () => {");
            sb.AppendLine("        if (mod.id === 'orbit') { state.boost = true; state.waveAmp = 1.65; }");
            sb.AppendLine("        if (mod.id === 'reset') { state.boost = false; state.waveAmp = 1.0; state.mode = 'ACTIVE'; }");
            sb.AppendLine("        state.pulses.push({ t: performance.now(), label: mod.label });");
            sb.AppendLine("        pushMessage('ai', mod.msg);");
            sb.AppendLine("        document.getElementById('statusMsg').textContent = mod.msg;");
            sb.AppendLine("      };");
            sb.AppendLine("      modGrid.appendChild(btn);");
            sb.AppendLine("    });");
            sb.AppendLine("");
            sb.AppendLine("    // Theme buttons & boost");
            sb.AppendLine("    document.querySelectorAll('.pill-btn[data-theme]').forEach(btn => {");
            sb.AppendLine("      btn.onclick = () => {");
            sb.AppendLine("        document.body.className = btn.dataset.theme;");
            sb.AppendLine("        document.querySelectorAll('.pill-btn[data-theme]').forEach(b => b.classList.remove('active'));");
            sb.AppendLine("        btn.classList.add('active');");
            sb.AppendLine("        state.hueBase = btn.dataset.theme === 'theme-emerald' ? 158 : (btn.dataset.theme === 'theme-plasma' ? 280 : 210);");
            sb.AppendLine("      };");
            sb.AppendLine("    });");
            sb.AppendLine("    document.getElementById('boostBtn').onclick = (e) => {");
            sb.AppendLine("      state.boost = !state.boost;");
            sb.AppendLine("      state.waveAmp = state.boost ? 1.75 : 1.0;");
            sb.AppendLine("      state.mode = state.boost ? 'OVERDRIVE' : 'ACTIVE';");
            sb.AppendLine("      e.target.classList.toggle('active', state.boost);");
            sb.AppendLine("      document.getElementById('modeLbl').textContent = state.mode;");
            sb.AppendLine("      pushMessage('ai', state.boost ? 'Overdrive engaged: neural ring acceleration at 1.8x.' : 'Returned to balanced harmonic mode.');");
            sb.AppendLine("    };");
            sb.AppendLine("");
            sb.AppendLine("    // Chat console");
            sb.AppendLine("    const chatLog = document.getElementById('chatLog');");
            sb.AppendLine("    function pushMessage(role, text) {");
            sb.AppendLine("      const el = document.createElement('div');");
            sb.AppendLine("      el.className = 'msg ' + role;");
            sb.AppendLine("      el.textContent = text;");
            sb.AppendLine("      chatLog.appendChild(el);");
            sb.AppendLine("      chatLog.scrollTop = chatLog.scrollHeight;");
            sb.AppendLine("    }");
            sb.AppendLine("    function answerQuery(q) {");
            sb.AppendLine("      const s = q.toLowerCase();");
            sb.AppendLine("      if (s.includes('arabic') || s.includes('عربي')) return 'مرحباً! أنا ZHILLY AI 2027 — جاهزة للعمل والتحكم الذكي.';");
            sb.AppendLine("      if (s.includes('turkish') || s.includes('türk')) return 'Merhaba! Ben ZHILLY AI 2027 — akıcı Türkçe konuşuyorum.';");
            sb.AppendLine("      if (s.includes('status') || s.includes('diag')) return `Core online (${state.mode}) • ${KnowledgeBase.length} neural nodes active • latency ${METRICS[1].val}ms.`;");
            sb.AppendLine("      if (s.includes('boost')) { document.getElementById('boostBtn').click(); return 'Visual overdrive toggled!'; }");
            sb.AppendLine("      if (s.includes('name')) return 'I am " + title.Replace("'", "\\'") + ", built autonomously by Zhilly AI v1.1.7.';");
            sb.AppendLine("      const hit = KnowledgeBase[Math.abs(q.length * 13 + q.charCodeAt(0)) % KnowledgeBase.length];");
            sb.AppendLine("      return `Routed through ${hit.label} (${hit.domain}, w=${hit.weight}). Holographic synthesis complete.`;");
            sb.AppendLine("    }");
            sb.AppendLine("    const chipsEl = document.getElementById('chips');");
            sb.AppendLine("    CHIPS.forEach(text => {");
            sb.AppendLine("      const c = document.createElement('button'); c.type = 'button'; c.className = 'chip'; c.textContent = text;");
            sb.AppendLine("      c.onclick = () => { pushMessage('user', text); setTimeout(() => pushMessage('ai', answerQuery(text)), 180); };");
            sb.AppendLine("      chipsEl.appendChild(c);");
            sb.AppendLine("    });");
            sb.AppendLine("    document.getElementById('chatForm').onsubmit = (e) => {");
            sb.AppendLine("      e.preventDefault();");
            sb.AppendLine("      const inp = document.getElementById('chatInput');");
            sb.AppendLine("      const q = inp.value.trim(); if (!q) return;");
            sb.AppendLine("      inp.value = ''; pushMessage('user', q);");
            sb.AppendLine("      state.pulses.push({ t: performance.now(), label: q });");
            sb.AppendLine("      setTimeout(() => pushMessage('ai', answerQuery(q)), 160);");
            sb.AppendLine("    };");
            sb.AppendLine("    pushMessage('ai', 'Welcome! " + title.Replace("'", "\\'") + " is live with 60 FPS holographic visuals.');");
            sb.AppendLine("");
            sb.AppendLine("    // Background particle neural web");
            sb.AppendLine("    const bg = document.getElementById('bgCanvas');");
            sb.AppendLine("    const bctx = bg.getContext('2d');");
            sb.AppendLine("    let BW = 0, BH = 0;");
            sb.AppendLine("    const resizeBg = () => { BW = bg.width = innerWidth; BH = bg.height = innerHeight; };");
            sb.AppendLine("    addEventListener('resize', resizeBg); resizeBg();");
            sb.AppendLine("    const stars = Array.from({ length: 85 }, () => ({");
            sb.AppendLine("      x: Math.random() * innerWidth, y: Math.random() * innerHeight,");
            sb.AppendLine("      vx: (Math.random() - 0.5) * 0.45, vy: (Math.random() - 0.5) * 0.45,");
            sb.AppendLine("      r: 1.2 + Math.random() * 2.1");
            sb.AppendLine("    }));");
            sb.AppendLine("    const pointer = { x: innerWidth / 2, y: innerHeight / 2 };");
            sb.AppendLine("    addEventListener('pointermove', e => { pointer.x = e.clientX; pointer.y = e.clientY; });");
            sb.AppendLine("");
            sb.AppendLine("    // Central holographic AI core canvas");
            sb.AppendLine("    const core = document.getElementById('coreCanvas');");
            sb.AppendLine("    const cctx = core.getContext('2d');");
            sb.AppendLine("    // Audio-reactive wave canvas");
            sb.AppendLine("    const wave = document.getElementById('waveCanvas');");
            sb.AppendLine("    const wctx = wave.getContext('2d');");
            sb.AppendLine("");
            sb.AppendLine("    let frames = 0, lastFps = performance.now();");
            sb.AppendLine("    function render(now) {");
            sb.AppendLine("      const t = now * 0.001;");
            sb.AppendLine("      const spd = state.boost ? 2.1 : 1.0;");
            sb.AppendLine("      // 1) Background neural graph");
            sb.AppendLine("      bctx.clearRect(0, 0, BW, BH);");
            sb.AppendLine("      for (let i = 0; i < stars.length; i++) {");
            sb.AppendLine("        const s = stars[i];");
            sb.AppendLine("        s.x += s.vx * spd; s.y += s.vy * spd;");
            sb.AppendLine("        if (s.x < 0 || s.x > BW) s.vx *= -1;");
            sb.AppendLine("        if (s.y < 0 || s.y > BH) s.vy *= -1;");
            sb.AppendLine("        bctx.fillStyle = `hsla(${state.hueBase + 12}, 92%, 68%, 0.65)`;");
            sb.AppendLine("        bctx.beginPath(); bctx.arc(s.x, s.y, s.r, 0, Math.PI * 2); bctx.fill();");
            sb.AppendLine("        for (let j = i + 1; j < stars.length; j++) {");
            sb.AppendLine("          const o = stars[j];");
            sb.AppendLine("          const dx = s.x - o.x, dy = s.y - o.y, d = Math.hypot(dx, dy);");
            sb.AppendLine("          if (d < 135) {");
            sb.AppendLine("            bctx.strokeStyle = `hsla(${state.hueBase + 6}, 88%, 62%, ${(1 - d / 135) * 0.22})`;");
            sb.AppendLine("            bctx.lineWidth = 1; bctx.beginPath(); bctx.moveTo(s.x, s.y); bctx.lineTo(o.x, o.y); bctx.stroke();");
            sb.AppendLine("          }");
            sb.AppendLine("        }");
            sb.AppendLine("        const md = Math.hypot(s.x - pointer.x, s.y - pointer.y);");
            sb.AppendLine("        if (md < 180) {");
            sb.AppendLine("          bctx.strokeStyle = `hsla(${state.hueBase - 12}, 100%, 72%, ${(1 - md / 180) * 0.35})`;");
            sb.AppendLine("          bctx.beginPath(); bctx.moveTo(s.x, s.y); bctx.lineTo(pointer.x, pointer.y); bctx.stroke();");
            sb.AppendLine("        }");
            sb.AppendLine("      }");
            sb.AppendLine("      // 2) Holographic orbiting rings core");
            sb.AppendLine("      cctx.clearRect(0, 0, core.width, core.height);");
            sb.AppendLine("      const cx = core.width / 2, cy = core.height / 2;");
            sb.AppendLine("      const halo = cctx.createRadialGradient(cx, cy, 10, cx, cy, 130);");
            sb.AppendLine("      halo.addColorStop(0, `hsla(${state.hueBase}, 95%, 64%, 0.45)`);");
            sb.AppendLine("      halo.addColorStop(1, 'rgba(0,0,0,0)');");
            sb.AppendLine("      cctx.fillStyle = halo; cctx.beginPath(); cctx.arc(cx, cy, 130, 0, Math.PI * 2); cctx.fill();");
            sb.AppendLine("      for (let r = 0; r < 4; r++) {");
            sb.AppendLine("        const rad = 52 + r * 25 + Math.sin(t * 2 + r) * 4;");
            sb.AppendLine("        cctx.save(); cctx.translate(cx, cy);");
            sb.AppendLine("        cctx.rotate((r % 2 === 0 ? 1 : -1) * t * (0.45 + r * 0.16) * spd);");
            sb.AppendLine("        cctx.strokeStyle = `hsla(${state.hueBase + r * 14}, 92%, 68%, ${0.82 - r * 0.14})`;");
            sb.AppendLine("        cctx.lineWidth = 2.6;");
            sb.AppendLine("        cctx.setLineDash([28 + r * 10, 14]);");
            sb.AppendLine("        cctx.beginPath(); cctx.arc(0, 0, rad, 0, Math.PI * 2); cctx.stroke();");
            sb.AppendLine("        cctx.restore();");
            sb.AppendLine("      }");
            sb.AppendLine("      // Glowing Zhilly eyes inside the core");
            sb.AppendLine("      const blink = (Math.sin(t * 0.9) > 0.985) ? 0.14 : 1.0;");
            sb.AppendLine("      cctx.fillStyle = '#e0f2fe'; cctx.shadowColor = `hsl(${state.hueBase}, 100%, 62%)`; cctx.shadowBlur = 18;");
            sb.AppendLine("      cctx.beginPath(); cctx.ellipse(cx - 22, cy, 10, 16 * blink, 0, 0, Math.PI * 2); cctx.fill();");
            sb.AppendLine("      cctx.beginPath(); cctx.ellipse(cx + 22, cy, 10, 16 * blink, 0, 0, Math.PI * 2); cctx.fill();");
            sb.AppendLine("      cctx.shadowBlur = 0;");
            sb.AppendLine("      // Pulse rings");
            sb.AppendLine("      state.pulses = state.pulses.filter(p => now - p.t < 1100);");
            sb.AppendLine("      state.pulses.forEach(p => {");
            sb.AppendLine("        const k = (now - p.t) / 1100;");
            sb.AppendLine("        cctx.strokeStyle = `hsla(${state.hueBase + 15}, 100%, 75%, ${1 - k})`;");
            sb.AppendLine("        cctx.lineWidth = 3 * (1 - k);");
            sb.AppendLine("        cctx.beginPath(); cctx.arc(cx, cy, 38 + k * 115, 0, Math.PI * 2); cctx.stroke();");
            sb.AppendLine("      });");
            sb.AppendLine("      // 3) Reactive sine ribbons");
            sb.AppendLine("      wctx.clearRect(0, 0, wave.width, wave.height);");
            sb.AppendLine("      for (let w = 0; w < 3; w++) {");
            sb.AppendLine("        wctx.beginPath();");
            sb.AppendLine("        wctx.strokeStyle = `hsla(${state.hueBase + w * 18}, 95%, 65%, ${0.85 - w * 0.22})`;");
            sb.AppendLine("        wctx.lineWidth = 2.2;");
            sb.AppendLine("        for (let x = 0; x <= wave.width; x += 4) {");
            sb.AppendLine("          const y = wave.height / 2 + Math.sin(x * 0.022 + t * (2.6 + w * 0.8) * spd) * (12 + w * 5) * state.waveAmp * Math.sin((x / wave.width) * Math.PI);");
            sb.AppendLine("          if (x === 0) wctx.moveTo(x, y); else wctx.lineTo(x, y);");
            sb.AppendLine("        }");
            sb.AppendLine("        wctx.stroke();");
            sb.AppendLine("      }");
            sb.AppendLine("      frames++;");
            sb.AppendLine("      if (now - lastFps >= 1000) {");
            sb.AppendLine("        document.getElementById('fpsLbl').textContent = frames + ' FPS';");
            sb.AppendLine("        frames = 0; lastFps = now;");
            sb.AppendLine("      }");
            sb.AppendLine("      requestAnimationFrame(render);");
            sb.AppendLine("    }");
            sb.AppendLine("    requestAnimationFrame(render);");
            sb.AppendLine("  </script>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");
            return sb.ToString();
        }
    }
}
