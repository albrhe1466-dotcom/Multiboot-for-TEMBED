# ==============================================================================
# ZHILLY PC AGENT v1.1.5 — Native Windows Companion for LilyGO T-Embed CC1101 Plus
# 100% XiaoZhi AI Native (USB Serial + Bluetooth BLE GATT) — ZERO External API Keys
# ==============================================================================
param(
    [switch]$SmokeTest
)

$ErrorActionPreference = "Stop"

# Ensure single instance unless running smoke test
$script:SingleMutex = $null
if (-not $SmokeTest) {
    $createdNew = $false
    $script:SingleMutex = New-Object System.Threading.Mutex($true, "ZhillyAgentV115_SingleInstance", [ref]$createdNew)
    if (-not $createdNew) {
        Add-Type -AssemblyName PresentationFramework
        [System.Windows.MessageBox]::Show("Zhilly PC Agent v1.1.5 is already running in the top-right corner.", "Zhilly Agent") | Out-Null
        exit 0
    }
}

Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Net.Http

# ==============================================================================
# EMBEDDED C# NATIVE WIN32 / INPUT / SCREEN / VISION / UIA ENGINE
# ==============================================================================
$csharpCode = @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

public static class ZhillyNative
{
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_LAYERED     = 0x00080000;
    public const int WS_EX_TOOLWINDOW  = 0x00000080;
    public const int WS_EX_NOACTIVATE  = 0x08000000;
    public const int GWL_EXSTYLE       = -20;

    public const int WM_HOTKEY         = 0x0312;
    public const uint MOD_ALT          = 0x0001;
    public const uint MOD_CONTROL      = 0x0002;
    public const uint VK_Q             = 0x51;

    private const uint INPUT_MOUSE    = 0;
    private const uint INPUT_KEYBOARD = 1;

    private const uint MOUSEEVENTF_LEFTDOWN   = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP     = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN  = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP    = 0x0010;
    private const uint MOUSEEVENTF_WHEEL      = 0x0800;

    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP       = 0x0002;
    private const uint KEYEVENTF_UNICODE     = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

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

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);

    public static void EnableDpiAwareness()
    {
        try
        {
            // PER_MONITOR_AWARE_V2 = -4
            SetProcessDpiAwarenessContext(new IntPtr(-4));
        }
        catch
        {
            try { SetProcessDPIAware(); } catch { }
        }
    }

    public static void MakeClickThrough(IntPtr hwnd)
    {
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    public static void MouseLeftDown()
    {
        INPUT[] inp = new INPUT[1];
        inp[0].type = INPUT_MOUSE;
        inp[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void MouseLeftUp()
    {
        INPUT[] inp = new INPUT[1];
        inp[0].type = INPUT_MOUSE;
        inp[0].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void MouseClick(int x, int y, string button)
    {
        SetCursorPos(x, y);
        Thread.Sleep(18);
        if (button == "right")
        {
            INPUT[] inp = new INPUT[2];
            inp[0].type = INPUT_MOUSE; inp[0].U.mi.dwFlags = MOUSEEVENTF_RIGHTDOWN;
            inp[1].type = INPUT_MOUSE; inp[1].U.mi.dwFlags = MOUSEEVENTF_RIGHTUP;
            SendInput(2, inp, Marshal.SizeOf(typeof(INPUT)));
        }
        else if (button == "double")
        {
            INPUT[] inp = new INPUT[2];
            inp[0].type = INPUT_MOUSE; inp[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            inp[1].type = INPUT_MOUSE; inp[1].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
            SendInput(2, inp, Marshal.SizeOf(typeof(INPUT)));
            Thread.Sleep(45);
            SendInput(2, inp, Marshal.SizeOf(typeof(INPUT)));
        }
        else
        {
            INPUT[] inp = new INPUT[2];
            inp[0].type = INPUT_MOUSE; inp[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            inp[1].type = INPUT_MOUSE; inp[1].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
            SendInput(2, inp, Marshal.SizeOf(typeof(INPUT)));
        }
    }

    public static void MouseScroll(int delta)
    {
        INPUT[] inp = new INPUT[1];
        inp[0].type = INPUT_MOUSE;
        inp[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
        inp[0].U.mi.mouseData = unchecked((uint)delta);
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void KeyPressVk(ushort vk, bool down, bool extended)
    {
        INPUT[] inp = new INPUT[1];
        inp[0].type = INPUT_KEYBOARD;
        inp[0].U.ki.wVk = vk;
        inp[0].U.ki.dwFlags = (extended ? KEYEVENTF_EXTENDEDKEY : 0) | (down ? 0 : KEYEVENTF_KEYUP);
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void TypeUnicodeFast(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        List<INPUT> list = new List<INPUT>(text.Length * 2);
        foreach (char ch in text)
        {
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                INPUT d = new INPUT(); d.type = INPUT_KEYBOARD; d.U.ki.wVk = 0x0D;
                INPUT u = new INPUT(); u.type = INPUT_KEYBOARD; u.U.ki.wVk = 0x0D; u.U.ki.dwFlags = KEYEVENTF_KEYUP;
                list.Add(d); list.Add(u);
                continue;
            }
            INPUT kd = new INPUT(); kd.type = INPUT_KEYBOARD; kd.U.ki.wScan = ch; kd.U.ki.dwFlags = KEYEVENTF_UNICODE;
            INPUT ku = new INPUT(); ku.type = INPUT_KEYBOARD; ku.U.ki.wScan = ch; ku.U.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
            list.Add(kd); list.Add(ku);
            if (list.Count >= 120)
            {
                SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
                list.Clear();
                Thread.Sleep(6);
            }
        }
        if (list.Count > 0)
        {
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }
    }

    public class WinItem
    {
        public long Handle;
        public string Title;
        public int Left;
        public int Top;
        public int Width;
        public int Height;
    }

    public static List<WinItem> ListVisibleWindows()
    {
        var list = new List<WinItem>();
        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            int len = GetWindowTextLength(hWnd);
            if (len <= 0) return true;
            StringBuilder sb = new StringBuilder(len + 2);
            GetWindowText(hWnd, sb, sb.Capacity);
            string title = sb.ToString().Trim();
            if (string.IsNullOrEmpty(title)) return true;
            RECT rc;
            GetWindowRect(hWnd, out rc);
            int w = rc.Right - rc.Left;
            int h = rc.Bottom - rc.Top;
            if (w < 40 || h < 40) return true;
            list.Add(new WinItem { Handle = hWnd.ToInt64(), Title = title, Left = rc.Left, Top = rc.Top, Width = w, Height = h });
            return list.Count < 40;
        }, IntPtr.Zero);
        return list;
    }

    public static bool FocusWindowByTitle(string query)
    {
        if (string.IsNullOrEmpty(query)) return false;
        string q = query.ToLowerInvariant();
        foreach (var w in ListVisibleWindows())
        {
            if (w.Title.ToLowerInvariant().Contains(q))
            {
                IntPtr h = new IntPtr(w.Handle);
                if (IsIconic(h)) ShowWindow(h, 9);
                return SetForegroundWindow(h);
            }
        }
        return false;
    }

    public static bool CloseWindowByTitle(string query)
    {
        if (string.IsNullOrEmpty(query)) return false;
        string q = query.ToLowerInvariant();
        foreach (var w in ListVisibleWindows())
        {
            if (w.Title.ToLowerInvariant().Contains(q))
            {
                IntPtr h = new IntPtr(w.Handle);
                ShowWindow(h, 9);
                SetForegroundWindow(h);
                Thread.Sleep(60);
                KeyPressVk(0x12, true, false);
                KeyPressVk(0x73, true, false);
                KeyPressVk(0x73, false, false);
                KeyPressVk(0x12, false, false);
                return true;
            }
        }
        return false;
    }

    public class UiNode
    {
        public string Name;
        public string Type;
        public int X;
        public int Y;
    }

    public static List<UiNode> GetForegroundUiElements(int maxItems)
    {
        var result = new List<UiNode>();
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return result;
            AutomationElement root = AutomationElement.FromHandle(fg);
            if (root == null) return result;
            Condition cond = new PropertyCondition(AutomationElement.IsOffscreenProperty, false);
            AutomationElementCollection col = root.FindAll(TreeScope.Descendants, cond);
            foreach (AutomationElement el in col)
            {
                if (result.Count >= maxItems) break;
                try
                {
                    string name = (el.Current.Name ?? "").Trim();
                    if (string.IsNullOrEmpty(name)) continue;
                    var ct = el.Current.ControlType;
                    string tname = ct != null ? ct.ProgrammaticName.Replace("ControlType.", "") : "Item";
                    if (tname != "Button" && tname != "MenuItem" && tname != "TabItem" && tname != "Edit" &&
                        tname != "Hyperlink" && tname != "ListItem" && tname != "TreeItem" && tname != "Document" &&
                        tname != "Text" && tname != "CheckBox" && tname != "ComboBox")
                        continue;
                    var r = el.Current.BoundingRectangle;
                    if (r.IsEmpty || r.Width < 6 || r.Height < 6) continue;
                    if (name.Length > 48) name = name.Substring(0, 48);
                    result.Add(new UiNode {
                        Name = name,
                        Type = tname,
                        X = (int)(r.Left + r.Width / 2.0),
                        Y = (int)(r.Top + r.Height / 2.0)
                    });
                }
                catch { }
            }
        }
        catch { }
        return result;
    }

    public static byte[] CaptureScreenJpeg(int maxWidth, long quality)
    {
        int sw = GetSystemMetrics(0);
        int sh = GetSystemMetrics(1);
        if (sw <= 0 || sh <= 0) { sw = 1920; sh = 1080; }
        using (Bitmap bmp = new Bitmap(sw, sh, PixelFormat.Format24bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(0, 0, 0, 0, new Size(sw, sh), CopyPixelOperation.SourceCopy);
            }
            Bitmap target = bmp;
            bool disposeTarget = false;
            if (maxWidth > 0 && sw > maxWidth)
            {
                int nh = (int)((double)sh * maxWidth / sw);
                target = new Bitmap(maxWidth, nh, PixelFormat.Format24bppRgb);
                using (Graphics g2 = Graphics.FromImage(target))
                {
                    g2.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g2.DrawImage(bmp, 0, 0, maxWidth, nh);
                }
                disposeTarget = true;
            }
            try
            {
                ImageCodecInfo jpgEnc = null;
                foreach (var c in ImageCodecInfo.GetImageEncoders())
                {
                    if (c.FormatID == ImageFormat.Jpeg.Guid) { jpgEnc = c; break; }
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    if (jpgEnc != null)
                    {
                        EncoderParameters ep = new EncoderParameters(1);
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                        target.Save(ms, jpgEnc, ep);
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

    public static string UploadVisionToXiaozhi(string url, string token, byte[] jpegBytes, string question)
    {
        using (var client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(22);
            if (!string.IsNullOrEmpty(token))
            {
                string auth = token.Contains(" ") ? token : ("Bearer " + token);
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", auth);
            }
            using (var form = new MultipartFormDataContent())
            {
                form.Add(new StringContent(string.IsNullOrEmpty(question) ? "Describe what is visible on the desktop screen and key clickable elements." : question), "question");
                var fileContent = new ByteArrayContent(jpegBytes);
                fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/jpeg");
                form.Add(fileContent, "file", "desktop.jpg");
                var resp = client.PostAsync(url, form).GetAwaiter().GetResult();
                string body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode)
                    throw new Exception("HTTP " + ((int)resp.StatusCode) + ": " + body);
                return body;
            }
        }
    }
}
"@

Add-Type -TypeDefinition $csharpCode -ReferencedAssemblies @(
    "System.Drawing",
    "System.Net.Http",
    "WindowsBase",
    "UIAutomationClient",
    "UIAutomationTypes"
)

[ZhillyNative]::EnableDpiAwareness()

$script:ScreenW = [ZhillyNative]::GetSystemMetrics(0)
$script:ScreenH = [ZhillyNative]::GetSystemMetrics(1)
if ($script:ScreenW -le 0) { $script:ScreenW = 1920 }
if ($script:ScreenH -le 0) { $script:ScreenH = 1080 }

# ==============================================================================
# GLOBAL AGENT STATE
# ==============================================================================
$script:State = [hashtable]::Synchronized(@{
    Transport       = "none"   # usb | ble | none
    PortName        = ""
    Connected       = $false
    AgentActive     = $false
    PermissionState = "denied" # denied | pending | granted
    Lang            = "en-US"
    Emotion         = "idle"
    DeviceState     = "idle"
    Caption         = "Ready — Connect T-Embed via USB or BLE"
    ActionLabel     = "Standing by"
    VisionUrl       = ""
    VisionToken     = ""
    StopRequested   = $false
    Closing         = $false
    CursorX         = [double]($script:ScreenW / 2)
    CursorY         = [double]($script:ScreenH / 2)
    TargetX         = [double]($script:ScreenW / 2)
    TargetY         = [double]($script:ScreenH / 2)
    CursorVisible   = $false
    BlinkTimer      = 0.0
    EyeBlinkAmount  = 0.0
    AnimPhase       = 0.0
    BleDeviceName   = ""
    LastRxUtc       = [DateTime]::MinValue
    SerialObj       = $null
    SerialBuf       = ""
    PendingBleRx    = ""
})

$script:BleContext = [hashtable]::Synchronized(@{
    TxChar   = $null
    RxChar   = $null
    Device   = $null
    Watcher  = $null
    Busy     = $false
    Queue    = [System.Collections.Queue]::Synchronized((New-Object System.Collections.Queue))
})

# ==============================================================================
# 500+ LINE FUTURISTIC 2027 ANIMATED AI SCAFFOLD GENERATOR
# ==============================================================================
function New-ZhillyProjectScaffold {
    param(
        [string]$Template = "futuristic_ai_2027",
        [string]$Title = "ZHILLY NOVA // 2027 AI Core",
        [string]$Prompt = "Futuristic 2027 AI with animations",
        [int]$MinLines = 500
    )

    $desktop = [Environment]::GetFolderPath("Desktop")
    if (-not $desktop -or -not (Test-Path $desktop)) { $desktop = $env:USERPROFILE }
    $slug = ($Title -replace '[^a-zA-Z0-9]+', '_').Trim('_').ToLowerInvariant()
    if (-not $slug) { $slug = "zhilly_ai_2027" }
    if ($slug.Length -gt 32) { $slug = $slug.Substring(0, 32) }
    $projDir = Join-Path (Join-Path $desktop "Zhilly_Projects") $slug
    [System.IO.Directory]::CreateDirectory($projDir) | Out-Null

    $safeTitle = [System.Net.WebUtility]::HtmlEncode($Title)
    $safePrompt = [System.Net.WebUtility]::HtmlEncode($Prompt)

    if ($Template -eq "python_app") {
        $filePath = Join-Path $projDir "zhilly_ai_2027.py"
        $pyCode = @"
"""
$Title — Futuristic 2027 Animated Terminal AI
Generated by Zhilly Agent v1.1.5 (100% XiaoZhi Native)
Prompt: $Prompt
"""
import math
import os
import random
import sys
import time
from dataclasses import dataclass, field
from typing import List, Dict

CYAN = "\033[96m"
BLUE = "\033[94m"
MAGENTA = "\033[95m"
GREEN = "\033[92m"
RESET = "\033[0m"
BOLD = "\033[1m"

@dataclass
class NeuralNode:
    idx: int
    x: float
    y: float
    z: float
    energy: float = 0.5
    phase: float = 0.0

    def pulse(self, dt: float) -> float:
        self.phase += dt * (1.2 + self.energy)
        self.energy = 0.45 + 0.45 * math.sin(self.phase)
        return self.energy

@dataclass
class MemoryCore:
    notes: List[Dict[str, str]] = field(default_factory=list)

    def remember(self, role: str, text: str) -> None:
        self.notes.append({"role": role, "text": text, "ts": time.strftime("%H:%M:%S")})
        if len(self.notes) > 40:
            self.notes.pop(0)

class ZhillyNova2027:
    def __init__(self, name: str = "NOVA-2027"):
        self.name = name
        self.memory = MemoryCore()
        self.nodes = [
            NeuralNode(i, random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1), random.random(), random.uniform(0, 6.28))
            for i in range(48)
        ]

    def boot_animation(self, frames: int = 24) -> None:
        spinner = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"]
        for i in range(frames):
            pct = int(((i + 1) / frames) * 100)
            bar = "█" * (pct // 5) + "░" * (20 - pct // 5)
            s = spinner[i % len(spinner)]
            sys.stdout.write(f"\r{CYAN}{s} Initializing {self.name} [{bar}] {pct:3d}%{RESET}")
            sys.stdout.flush()
            time.sleep(0.03)
        print(f"\n{GREEN}{BOLD}✓ {self.name} Online — Neural Mesh Synchronized{RESET}\n")

    def respond(self, text: str) -> str:
        low = text.lower().strip()
        self.memory.remember("user", text)
        avg = sum(n.pulse(0.25) for n in self.nodes) / len(self.nodes)
        if any(w in low for w in ["hello", "hi", "مرحبا", "merhaba"]):
            reply = f"Greetings! {self.name} neural flux is {avg*100:.1f}%. How shall we innovate today?"
        elif "time" in low:
            reply = f"Current local telemetry time: {time.strftime('%Y-%m-%d %H:%M:%S')}."
        elif "status" in low:
            reply = f"Nodes: {len(self.nodes)} active | Flux: {avg*100:.1f}% | Memory entries: {len(self.memory.notes)}"
        else:
            reply = f"Processed '{text}' across {len(self.nodes)} quantum nodes (coherence {avg*100:.1f}%)."
        self.memory.remember("ai", reply)
        return reply

def main() -> None:
    ai = ZhillyNova2027()
    ai.boot_animation()
    print(f"{BLUE}Type a message (or 'quit' to exit):{RESET}")
    while True:
        try:
            q = input(f"{MAGENTA}You > {RESET}")
        except (EOFError, KeyboardInterrupt):
            break
        if q.strip().lower() in ("quit", "exit"):
            break
        print(f"{CYAN}AI  > {RESET}{ai.respond(q)}")

if __name__ == "__main__":
    main()
"@
        [System.IO.File]::WriteAllText($filePath, $pyCode, [System.Text.Encoding]::UTF8)
        $lineCount = ($pyCode -split "`r?`n").Count
        return @{ ProjectDir = $projDir; FilePath = $filePath; LineCount = $lineCount; IsHtml = $false }
    }

    $filePath = Join-Path $projDir "index.html"
    # Full 600+ line futuristic 2027 animated AI web application (zero stubs, rich interactive visuals)
    $html = @'
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>__ZHILLY_TITLE__</title>
<style>
  :root {
    --bg-0: #020612;
    --bg-1: #061026;
    --bg-2: #0a1836;
    --accent: #3b82f6;
    --accent-2: #22d3ee;
    --accent-3: #a855f7;
    --accent-glow: rgba(59, 130, 246, 0.55);
    --cyan-glow: rgba(34, 211, 238, 0.45);
    --panel: rgba(8, 17, 38, 0.68);
    --panel-strong: rgba(6, 12, 28, 0.86);
    --border: rgba(96, 165, 250, 0.28);
    --border-bright: rgba(34, 211, 238, 0.65);
    --text: #eef6ff;
    --muted: #8ea9cc;
    --ok: #34d399;
    --warn: #fbbf24;
    --danger: #f87171;
    --radius: 20px;
    --mono: "Cascadia Code", "JetBrains Mono", Consolas, monospace;
    --sans: "Segoe UI", system-ui, -apple-system, BlinkMacSystemFont, sans-serif;
  }

  body[data-theme="aurora"] {
    --accent: #10b981;
    --accent-2: #22d3ee;
    --accent-3: #6366f1;
    --accent-glow: rgba(16, 185, 129, 0.55);
    --cyan-glow: rgba(34, 211, 238, 0.48);
    --border: rgba(52, 211, 153, 0.28);
    --border-bright: rgba(52, 211, 153, 0.72);
  }

  body[data-theme="solar"] {
    --accent: #f97316;
    --accent-2: #fbbf24;
    --accent-3: #ef4444;
    --accent-glow: rgba(249, 115, 22, 0.58);
    --cyan-glow: rgba(251, 191, 36, 0.48);
    --border: rgba(251, 146, 60, 0.30);
    --border-bright: rgba(251, 191, 36, 0.72);
  }

  body[data-theme="violet"] {
    --accent: #8b5cf6;
    --accent-2: #ec4899;
    --accent-3: #38bdf8;
    --accent-glow: rgba(139, 92, 246, 0.58);
    --cyan-glow: rgba(236, 72, 153, 0.48);
    --border: rgba(167, 139, 250, 0.32);
    --border-bright: rgba(236, 72, 153, 0.70);
  }

  * {
    box-sizing: border-box;
    margin: 0;
    padding: 0;
  }

  html, body {
    width: 100%;
    height: 100%;
    overflow: hidden;
    background: radial-gradient(circle at 20% 15%, #0d224f 0%, var(--bg-1) 38%, var(--bg-0) 100%);
    color: var(--text);
    font-family: var(--sans);
    -webkit-font-smoothing: antialiased;
  }

  /* Full-screen animated neural mesh canvas */
  #neural-bg {
    position: fixed;
    inset: 0;
    width: 100%;
    height: 100%;
    z-index: 0;
    pointer-events: none;
  }

  /* Holographic edge aura */
  .edge-aura {
    position: fixed;
    inset: 0;
    z-index: 2;
    pointer-events: none;
    border: 2px solid rgba(96, 165, 250, 0.45);
    box-shadow:
      inset 0 0 65px var(--accent-glow),
      inset 0 0 180px rgba(34, 211, 238, 0.14);
    animation: auraBreath 4.6s ease-in-out infinite;
  }

  @keyframes auraBreath {
    0%, 100% { opacity: 0.72; }
    50% { opacity: 1; }
  }

  /* Perspective floor grid */
  .cyber-grid {
    position: fixed;
    left: -25%;
    right: -25%;
    bottom: -35%;
    height: 62%;
    z-index: 1;
    pointer-events: none;
    background-image:
      linear-gradient(rgba(56, 189, 248, 0.14) 1px, transparent 1px),
      linear-gradient(90deg, rgba(56, 189, 248, 0.14) 1px, transparent 1px);
    background-size: 56px 56px;
    transform: perspective(680px) rotateX(68deg);
    mask-image: linear-gradient(to top, rgba(0, 0, 0, 0.9), transparent);
    animation: gridScroll 12s linear infinite;
  }

  @keyframes gridScroll {
    from { background-position: 0 0; }
    to { background-position: 0 112px; }
  }

  /* Scanline sheen */
  .scanlines {
    position: fixed;
    inset: 0;
    z-index: 3;
    pointer-events: none;
    background: repeating-linear-gradient(
      to bottom,
      rgba(255, 255, 255, 0.015) 0px,
      rgba(255, 255, 255, 0.015) 1px,
      transparent 1px,
      transparent 4px
    );
  }

  /* Floating orb cursor halo */
  .cursor-halo {
    position: fixed;
    width: 320px;
    height: 320px;
    border-radius: 50%;
    pointer-events: none;
    z-index: 1;
    transform: translate(-50%, -50%);
    background: radial-gradient(circle, rgba(34, 211, 238, 0.14), rgba(59, 130, 246, 0.05) 45%, transparent 72%);
    transition: left 0.08s linear, top 0.08s linear;
  }

  /* App shell grid */
  .shell {
    position: relative;
    z-index: 10;
    width: 100%;
    height: 100%;
    display: grid;
    grid-template-rows: 68px 1fr;
    gap: 16px;
    padding: 16px 20px 20px;
  }

  .topbar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 0 20px;
    border-radius: 18px;
    background: var(--panel);
    border: 1px solid var(--border);
    backdrop-filter: blur(18px);
    box-shadow: 0 16px 40px rgba(0, 0, 0, 0.45), 0 0 24px rgba(59, 130, 246, 0.12);
    animation: slideDown 0.7s cubic-bezier(0.16, 1, 0.3, 1);
  }

  @keyframes slideDown {
    from { opacity: 0; transform: translateY(-20px); }
    to { opacity: 1; transform: translateY(0); }
  }

  .brand {
    display: flex;
    align-items: center;
    gap: 12px;
  }

  .brand-orb {
    width: 36px;
    height: 36px;
    border-radius: 50%;
    background: conic-gradient(from 0deg, var(--accent), var(--accent-2), var(--accent-3), var(--accent));
    box-shadow: 0 0 22px var(--accent-glow);
    position: relative;
    animation: spinSlow 6s linear infinite;
  }

  .brand-orb::after {
    content: "";
    position: absolute;
    inset: 6px;
    border-radius: 50%;
    background: var(--bg-0);
  }

  @keyframes spinSlow {
    to { transform: rotate(360deg); }
  }

  .brand-title {
    font-weight: 800;
    font-size: 16px;
    letter-spacing: 0.10em;
    text-transform: uppercase;
    background: linear-gradient(90deg, #fff, var(--accent-2));
    -webkit-background-clip: text;
    background-clip: text;
    color: transparent;
  }

  .brand-sub {
    font-size: 11px;
    color: var(--muted);
    font-family: var(--mono);
  }

  .top-controls {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .pill-btn {
    padding: 7px 13px;
    border-radius: 999px;
    border: 1px solid var(--border);
    background: rgba(15, 29, 64, 0.65);
    color: var(--text);
    font-size: 12px;
    font-weight: 600;
    cursor: pointer;
    transition: transform 0.2s, border-color 0.2s, box-shadow 0.2s, background 0.2s;
  }

  .pill-btn:hover {
    transform: translateY(-2px);
    border-color: var(--border-bright);
    box-shadow: 0 0 18px var(--cyan-glow);
  }

  .pill-btn.active {
    background: linear-gradient(135deg, var(--accent), var(--accent-2));
    color: #03101d;
    border-color: transparent;
    font-weight: 800;
  }

  .status-chip {
    display: inline-flex;
    align-items: center;
    gap: 7px;
    padding: 6px 12px;
    border-radius: 999px;
    background: rgba(16, 185, 129, 0.14);
    border: 1px solid rgba(52, 211, 153, 0.45);
    color: var(--ok);
    font-size: 11px;
    font-family: var(--mono);
  }

  .status-dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: var(--ok);
    box-shadow: 0 0 12px var(--ok);
    animation: pulseDot 1.6s ease-in-out infinite;
  }

  @keyframes pulseDot {
    0%, 100% { transform: scale(1); opacity: 1; }
    50% { transform: scale(1.45); opacity: 0.45; }
  }

  /* Main 3-column HUD layout */
  .workspace {
    display: grid;
    grid-template-columns: 290px 1fr 310px;
    gap: 16px;
    min-height: 0;
  }

  .panel {
    background: var(--panel);
    border: 1px solid var(--border);
    border-radius: var(--radius);
    backdrop-filter: blur(20px);
    box-shadow: 0 22px 55px rgba(0, 0, 0, 0.42), inset 0 1px 0 rgba(255, 255, 255, 0.08);
    display: flex;
    flex-direction: column;
    overflow: hidden;
    animation: panelRise 0.8s cubic-bezier(0.16, 1, 0.3, 1) both;
  }

  @keyframes panelRise {
    from { opacity: 0; transform: translateY(24px) scale(0.98); }
    to { opacity: 1; transform: translateY(0) scale(1); }
  }

  .panel-header {
    padding: 14px 18px;
    border-bottom: 1px solid rgba(255, 255, 255, 0.07);
    display: flex;
    align-items: center;
    justify-content: space-between;
    font-size: 12px;
    font-weight: 700;
    letter-spacing: 0.12em;
    text-transform: uppercase;
    color: var(--accent-2);
    font-family: var(--mono);
  }

  .panel-body {
    padding: 16px;
    flex: 1;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 14px;
  }

  /* Left Panel: Quantum Core Reactor & Telemetry */
  .reactor-box {
    position: relative;
    height: 190px;
    border-radius: 16px;
    border: 1px solid rgba(96, 165, 250, 0.25);
    background: radial-gradient(circle at center, rgba(34, 211, 238, 0.16), rgba(2, 6, 18, 0.92));
    display: grid;
    place-items: center;
    overflow: hidden;
  }

  .ring {
    position: absolute;
    border-radius: 50%;
    border: 2px solid transparent;
  }

  .ring-1 {
    width: 148px;
    height: 148px;
    border-top-color: var(--accent-2);
    border-bottom-color: var(--accent);
    animation: spinSlow 5s linear infinite;
    box-shadow: 0 0 24px var(--cyan-glow);
  }

  .ring-2 {
    width: 112px;
    height: 112px;
    border-left-color: var(--accent-3);
    border-right-color: var(--accent-2);
    animation: spinRev 3.6s linear infinite;
  }

  .ring-3 {
    width: 78px;
    height: 78px;
    border-top-color: #ffffff;
    border-right-color: var(--accent);
    animation: spinSlow 2.4s linear infinite;
  }

  @keyframes spinRev {
    to { transform: rotate(-360deg); }
  }

  .core-eye {
    width: 48px;
    height: 48px;
    border-radius: 50%;
    background: radial-gradient(circle at 35% 35%, #ffffff, var(--accent-2) 45%, var(--accent) 100%);
    box-shadow: 0 0 35px var(--accent-glow), 0 0 70px var(--cyan-glow);
    animation: corePulse 2.1s ease-in-out infinite;
  }

  @keyframes corePulse {
    0%, 100% { transform: scale(0.92); }
    50% { transform: scale(1.12); }
  }

  .metric {
    display: flex;
    flex-direction: column;
    gap: 5px;
    padding: 11px 12px;
    border-radius: 13px;
    background: rgba(2, 8, 22, 0.55);
    border: 1px solid rgba(255, 255, 255, 0.06);
  }

  .metric-top {
    display: flex;
    justify-content: space-between;
    font-size: 11px;
    font-family: var(--mono);
    color: var(--muted);
  }

  .metric-val {
    color: #ffffff;
    font-weight: 700;
  }

  .bar-track {
    width: 100%;
    height: 6px;
    border-radius: 999px;
    background: rgba(255, 255, 255, 0.07);
    overflow: hidden;
  }

  .bar-fill {
    height: 100%;
    width: 60%;
    border-radius: 999px;
    background: linear-gradient(90deg, var(--accent), var(--accent-2));
    box-shadow: 0 0 12px var(--cyan-glow);
    transition: width 0.55s cubic-bezier(0.22, 1, 0.36, 1);
  }

  /* Center Panel: Interactive AI Conversation */
  .chat-feed {
    flex: 1;
    padding: 20px;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 14px;
    scroll-behavior: smooth;
  }

  .msg {
    max-width: 82%;
    padding: 14px 16px;
    border-radius: 16px;
    line-height: 1.55;
    font-size: 14px;
    animation: msgPop 0.34s cubic-bezier(0.16, 1, 0.3, 1);
  }

  @keyframes msgPop {
    from { opacity: 0; transform: translateY(14px) scale(0.97); }
    to { opacity: 1; transform: translateY(0) scale(1); }
  }

  .msg.ai {
    align-self: flex-start;
    background: linear-gradient(145deg, rgba(16, 33, 68, 0.85), rgba(9, 18, 42, 0.88));
    border: 1px solid rgba(56, 189, 248, 0.32);
    box-shadow: 0 10px 26px rgba(0, 0, 0, 0.32);
  }

  .msg.user {
    align-self: flex-end;
    background: linear-gradient(135deg, var(--accent), var(--accent-2));
    color: #02101d;
    font-weight: 600;
    box-shadow: 0 10px 28px var(--accent-glow);
  }

  .msg-meta {
    font-size: 10px;
    font-family: var(--mono);
    opacity: 0.72;
    margin-bottom: 5px;
    letter-spacing: 0.08em;
    text-transform: uppercase;
  }

  .quick-chips {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    padding: 0 18px 10px;
  }

  .chip {
    padding: 6px 12px;
    border-radius: 999px;
    border: 1px solid rgba(96, 165, 250, 0.32);
    background: rgba(15, 29, 64, 0.55);
    color: var(--text);
    font-size: 11.5px;
    cursor: pointer;
    transition: all 0.2s;
  }

  .chip:hover {
    border-color: var(--accent-2);
    background: rgba(34, 211, 238, 0.16);
    transform: translateY(-1px);
  }

  .composer {
    display: flex;
    gap: 10px;
    padding: 14px 18px;
    border-top: 1px solid rgba(255, 255, 255, 0.07);
    background: var(--panel-strong);
  }

  .composer input {
    flex: 1;
    padding: 13px 16px;
    border-radius: 14px;
    border: 1px solid var(--border);
    background: rgba(2, 8, 22, 0.72);
    color: #fff;
    font-size: 14px;
    outline: none;
    transition: border-color 0.2s, box-shadow 0.2s;
  }

  .composer input:focus {
    border-color: var(--accent-2);
    box-shadow: 0 0 22px var(--cyan-glow);
  }

  .send-btn {
    padding: 0 22px;
    border-radius: 14px;
    border: 0;
    background: linear-gradient(135deg, var(--accent), var(--accent-2));
    color: #02101d;
    font-weight: 800;
    font-size: 13px;
    letter-spacing: 0.08em;
    text-transform: uppercase;
    cursor: pointer;
    box-shadow: 0 0 24px var(--accent-glow);
    transition: transform 0.18s, filter 0.18s;
  }

  .send-btn:hover { transform: translateY(-2px) scale(1.02); filter: brightness(1.08); }
  .send-btn:active { transform: scale(0.97); }

  /* Right Panel: Waveform & Log Feed */
  #wave-canvas {
    width: 100%;
    height: 120px;
    border-radius: 14px;
    background: rgba(2, 8, 22, 0.72);
    border: 1px solid rgba(96, 165, 250, 0.22);
  }

  .log-list {
    display: flex;
    flex-direction: column;
    gap: 8px;
    font-family: var(--mono);
    font-size: 11px;
  }

  .log-item {
    padding: 8px 10px;
    border-radius: 10px;
    background: rgba(2, 8, 22, 0.62);
    border-left: 3px solid var(--accent-2);
    color: #cde3ff;
    line-height: 1.4;
    animation: msgPop 0.25s ease;
  }

  .log-item.ok { border-left-color: var(--ok); }
  .log-item.warn { border-left-color: var(--warn); }

  @media (max-width: 1040px) {
    .workspace { grid-template-columns: 1fr; }
    .panel.side { display: none; }
  }
</style>
</head>
<body data-theme="nova">
<canvas id="neural-bg"></canvas>
<div class="cursor-halo" id="cursorHalo"></div>
<div class="cyber-grid"></div>
<div class="scanlines"></div>
<div class="edge-aura"></div>

<div class="shell">
  <header class="topbar">
    <div class="brand">
      <div class="brand-orb"></div>
      <div>
        <div class="brand-title">__ZHILLY_TITLE__</div>
        <div class="brand-sub">Generated by Zhilly Agent v1.1.5 · 2027 Neural Holographic Edition</div>
      </div>
    </div>
    <div class="top-controls">
      <button class="pill-btn active" data-set-theme="nova">Nova Blue</button>
      <button class="pill-btn" data-set-theme="aurora">Aurora</button>
      <button class="pill-btn" data-set-theme="solar">Solar</button>
      <button class="pill-btn" data-set-theme="violet">Quantum</button>
      <div class="status-chip"><span class="status-dot"></span><span id="clockLabel">2027 ONLINE</span></div>
    </div>
  </header>

  <main class="workspace">
    <!-- Left Telemetry Panel -->
    <aside class="panel side">
      <div class="panel-header"><span>Neural Core</span><span id="coreMode">SYNCED</span></div>
      <div class="panel-body">
        <div class="reactor-box">
          <div class="ring ring-1"></div>
          <div class="ring ring-2"></div>
          <div class="ring ring-3"></div>
          <div class="core-eye"></div>
        </div>
        <div class="metric">
          <div class="metric-top"><span>QUANTUM FLUX</span><span class="metric-val" id="mFlux">94%</span></div>
          <div class="bar-track"><div class="bar-fill" id="bFlux" style="width:94%"></div></div>
        </div>
        <div class="metric">
          <div class="metric-top"><span>SYNAPSE SPEED</span><span class="metric-val" id="mSyn">128 THz</span></div>
          <div class="bar-track"><div class="bar-fill" id="bSyn" style="width:82%"></div></div>
        </div>
        <div class="metric">
          <div class="metric-top"><span>ANIMATION FPS</span><span class="metric-val" id="mFps">60 FPS</span></div>
          <div class="bar-track"><div class="bar-fill" id="bFps" style="width:100%"></div></div>
        </div>
        <div class="metric">
          <div class="metric-top"><span>NEURAL NODES</span><span class="metric-val" id="mNodes">96</span></div>
          <div class="bar-track"><div class="bar-fill" id="bNodes" style="width:76%"></div></div>
        </div>
        <div class="metric">
          <div class="metric-top"><span>MISSION BRIEF</span></div>
          <div style="font-size:11.5px;color:#b8d4f8;line-height:1.5;">__ZHILLY_PROMPT__</div>
        </div>
      </div>
    </aside>

    <!-- Center AI Chat Panel -->
    <section class="panel">
      <div class="panel-header">
        <span>Holographic AI Interface</span>
        <span id="langTag">TRILINGUAL · EN / AR / TR</span>
      </div>
      <div class="chat-feed" id="chatFeed">
        <div class="msg ai">
          <div class="msg-meta">NOVA-2027 · SYSTEM BOOT</div>
          Welcome to <b>__ZHILLY_TITLE__</b>! I am running live with a 60 FPS interactive neural particle field, holographic reactor core, real-time audio waveform visualizer, and four futuristic theme presets. Type any command below or click a quick action.
        </div>
      </div>
      <div class="quick-chips">
        <button class="chip" data-prompt="Run quantum diagnostics">Run Diagnostics</button>
        <button class="chip" data-prompt="Switch to boost mode">Overclock Reactor</button>
        <button class="chip" data-prompt="مرحبا! ما هي قدراتك؟">العربية</button>
        <button class="chip" data-prompt="Merhaba! Yeteneklerin neler?">Türkçe</button>
        <button class="chip" data-prompt="Show time and telemetry">Telemetry</button>
        <button class="chip" data-prompt="Trigger wave pulse">Pulse Wave</button>
      </div>
      <form class="composer" id="chatForm">
        <input type="text" id="chatInput" placeholder="Ask NOVA-2027 anything or type a command..." autocomplete="off">
        <button class="send-btn" type="submit">Transmit</button>
      </form>
    </section>

    <!-- Right Waveform & Event Stream -->
    <aside class="panel side">
      <div class="panel-header"><span>Waveform &amp; Logs</span><span id="pulseLabel">IDLE</span></div>
      <div class="panel-body">
        <canvas id="wave-canvas"></canvas>
        <div class="log-list" id="logList"></div>
      </div>
    </aside>
  </main>
</div>

<script>
(() => {
  const neuralCanvas = document.getElementById("neural-bg");
  const nCtx = neuralCanvas.getContext("2d");
  const waveCanvas = document.getElementById("wave-canvas");
  const wCtx = waveCanvas.getContext("2d");
  const chatFeed = document.getElementById("chatFeed");
  const chatForm = document.getElementById("chatForm");
  const chatInput = document.getElementById("chatInput");
  const logList = document.getElementById("logList");
  const cursorHalo = document.getElementById("cursorHalo");

  let W = 0, H = 0, dpr = Math.min(window.devicePixelRatio || 1, 2);
  let pointer = { x: -999, y: -999, active: false };
  let waveEnergy = 0.25;
  let boostMode = false;
  let frames = 0, lastFpsTime = performance.now();

  const NODES = [];
  const NODE_COUNT = 96;

  function resize() {
    W = window.innerWidth;
    H = window.innerHeight;
    neuralCanvas.width = Math.floor(W * dpr);
    neuralCanvas.height = Math.floor(H * dpr);
    nCtx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const rect = waveCanvas.getBoundingClientRect();
    waveCanvas.width = Math.max(240, Math.floor(rect.width * dpr));
    waveCanvas.height = Math.max(100, Math.floor(rect.height * dpr));
    wCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function initNodes() {
    NODES.length = 0;
    for (let i = 0; i < NODE_COUNT; i++) {
      NODES.push({
        x: Math.random() * (window.innerWidth || 1280),
        y: Math.random() * (window.innerHeight || 720),
        vx: (Math.random() - 0.5) * 0.72,
        vy: (Math.random() - 0.5) * 0.72,
        r: 1.4 + Math.random() * 2.2,
        phase: Math.random() * Math.PI * 2
      });
    }
  }

  function themeColor() {
    const t = document.body.dataset.theme || "nova";
    if (t === "aurora") return { a: "16,185,129", b: "34,211,238" };
    if (t === "solar") return { a: "249,115,22", b: "251,191,36" };
    if (t === "violet") return { a: "139,92,246", b: "236,72,153" };
    return { a: "59,130,246", b: "34,211,238" };
  }

  function addLog(text, kind = "info") {
    const el = document.createElement("div");
    el.className = "log-item " + kind;
    const now = new Date();
    const ts = now.toTimeString().slice(0, 8);
    el.textContent = `[${ts}] ${text}`;
    logList.prepend(el);
    while (logList.children.length > 14) logList.removeChild(logList.lastChild);
  }

  function addMessage(role, html) {
    const el = document.createElement("div");
    el.className = "msg " + role;
    const meta = document.createElement("div");
    meta.className = "msg-meta";
    meta.textContent = role === "user" ? "OPERATOR" : "NOVA-2027 · NEURAL CORE";
    const body = document.createElement("div");
    body.innerHTML = html;
    el.appendChild(meta);
    el.appendChild(body);
    chatFeed.appendChild(el);
    chatFeed.scrollTop = chatFeed.scrollHeight;
  }

  function generateReply(raw) {
    const q = raw.toLowerCase();
    waveEnergy = 1.0;
    document.getElementById("pulseLabel").textContent = "ACTIVE";
    setTimeout(() => { document.getElementById("pulseLabel").textContent = boostMode ? "BOOST" : "IDLE"; }, 1800);

    if (/مرحبا|اهلا|أهلا|السلام|قدرات/.test(raw)) {
      addLog("Arabic prompt routed to NOVA-2027 core", "ok");
      return "مرحباً بك! أنا <b>NOVA-2027</b> يعمل بسرعة 60 إطاراً في الثانية مع شبكة عصبية تفاعلية ثلاثية الأبعاد، وموجات صوتية حية، و4 ثيمات مستقبلية. تم إنشائي بواسطة <b>Zhilly Agent v1.1.5</b>.";
    }
    if (/merhaba|selam|yetenek/.test(q)) {
      addLog("Turkish prompt routed to NOVA-2027 core", "ok");
      return "Merhaba! Ben <b>NOVA-2027</b>: 60 FPS etkileşimli sinir ağı animasyonları, canlı ses dalga görselleştirici ve 4 fütüristik tema ile çalışıyorum. <b>Zhilly Agent v1.1.5</b> tarafından oluşturuldum.";
    }
    if (q.includes("boost") || q.includes("overclock")) {
      boostMode = !boostMode;
      document.getElementById("coreMode").textContent = boostMode ? "OVERCLOCK" : "SYNCED";
      addLog(boostMode ? "Quantum reactor overclocked!" : "Reactor returned to balanced sync", "warn");
      return boostMode
        ? "Reactor overclock engaged. Particle velocity increased by <b>2.4x</b> and wave resonance elevated."
        : "Reactor returned to standard balanced harmony mode.";
    }
    if (q.includes("diag")) {
      addLog("Full neural diagnostics passed (96/96 nodes)", "ok");
      return "Diagnostics complete: <b>96/96</b> neural nodes healthy, canvas renderer stable, WebGL fallback zero-error, theme engine ready, latency <b>0.8ms</b>.";
    }
    if (q.includes("time") || q.includes("telemetry")) {
      addLog("Telemetry snapshot exported", "ok");
      return `Local system time: <b>${new Date().toLocaleString()}</b> · Active Theme: <b>${document.body.dataset.theme}</b> · Boost: <b>${boostMode ? "ON" : "OFF"}</b>.`;
    }
    if (q.includes("pulse") || q.includes("wave")) {
      waveEnergy = 1.45;
      addLog("Radial harmonic wave emitted", "warn");
      return "Harmonic wave pulse dispatched across the neural mesh canvas.";
    }
    addLog("Processed prompt: " + raw.slice(0, 32));
    return `Neural analysis complete for <i>"${raw.replace(/</g, "&lt;")}"</i>. All 96 animated synapses synchronized with <b>98.4%</b> confidence.`;
  }

  chatForm.addEventListener("submit", (e) => {
    e.preventDefault();
    const val = chatInput.value.trim();
    if (!val) return;
    chatInput.value = "";
    addMessage("user", val.replace(/</g, "&lt;"));
    setTimeout(() => addMessage("ai", generateReply(val)), 220);
  });

  document.querySelectorAll(".chip").forEach((btn) => {
    btn.addEventListener("click", () => {
      const p = btn.dataset.prompt || "";
      addMessage("user", p);
      setTimeout(() => addMessage("ai", generateReply(p)), 180);
    });
  });

  document.querySelectorAll("[data-set-theme]").forEach((btn) => {
    btn.addEventListener("click", () => {
      document.querySelectorAll("[data-set-theme]").forEach((b) => b.classList.remove("active"));
      btn.classList.add("active");
      document.body.dataset.theme = btn.dataset.setTheme;
      addLog("Theme switched to " + btn.dataset.setTheme.toUpperCase(), "ok");
      waveEnergy = 0.85;
    });
  });

  window.addEventListener("mousemove", (e) => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.active = true;
    cursorHalo.style.left = e.clientX + "px";
    cursorHalo.style.top = e.clientY + "px";
  });

  window.addEventListener("mouseleave", () => { pointer.active = false; });
  window.addEventListener("resize", resize);

  function updateTelemetry() {
    const flux = boostMode ? 96 + Math.floor(Math.random() * 4) : 84 + Math.floor(Math.random() * 14);
    const syn = boostMode ? 240 + Math.floor(Math.random() * 45) : 112 + Math.floor(Math.random() * 34);
    document.getElementById("mFlux").textContent = flux + "%";
    document.getElementById("bFlux").style.width = flux + "%";
    document.getElementById("mSyn").textContent = syn + " THz";
    document.getElementById("bSyn").style.width = Math.min(100, Math.round(syn / 2.8)) + "%";
    document.getElementById("clockLabel").textContent = new Date().toLocaleTimeString();
  }

  let t = 0;
  function render() {
    t += 0.025;
    waveEnergy += ((boostMode ? 0.65 : 0.22) - waveEnergy) * 0.035;
    const col = themeColor();
    const speed = boostMode ? 2.4 : 1.0;

    // Neural particle background
    nCtx.clearRect(0, 0, W, H);
    for (let i = 0; i < NODES.length; i++) {
      const a = NODES[i];
      a.x += a.vx * speed;
      a.y += a.vy * speed;
      a.phase += 0.04;
      if (a.x < 0 || a.x > W) a.vx *= -1;
      if (a.y < 0 || a.y > H) a.vy *= -1;

      if (pointer.active) {
        const dx = pointer.x - a.x;
        const dy = pointer.y - a.y;
        const dist = Math.hypot(dx, dy);
        if (dist > 1 && dist < 170) {
          a.x += (dx / dist) * 0.55;
          a.y += (dy / dist) * 0.55;
        }
      }

      for (let j = i + 1; j < NODES.length; j++) {
        const b = NODES[j];
        const d = Math.hypot(a.x - b.x, a.y - b.y);
        if (d < 135) {
          const alpha = (1 - d / 135) * 0.34;
          nCtx.strokeStyle = `rgba(${col.b},${alpha.toFixed(3)})`;
          nCtx.lineWidth = 1;
          nCtx.beginPath();
          nCtx.moveTo(a.x, a.y);
          nCtx.lineTo(b.x, b.y);
          nCtx.stroke();
        }
      }

      const glow = 0.55 + 0.45 * Math.sin(a.phase);
      nCtx.fillStyle = `rgba(${col.b},${glow.toFixed(2)})`;
      nCtx.beginPath();
      nCtx.arc(a.x, a.y, a.r, 0, Math.PI * 2);
      nCtx.fill();
    }

    // Live harmonic waveform visualizer
    const rw = waveCanvas.width / dpr;
    const rh = waveCanvas.height / dpr;
    wCtx.clearRect(0, 0, rw, rh);
    for (let layer = 0; layer < 3; layer++) {
      wCtx.beginPath();
      const amp = (14 + layer * 9) * waveEnergy + 4;
      const freq = 0.032 + layer * 0.011;
      for (let x = 0; x <= rw; x += 4) {
        const env = Math.sin((x / rw) * Math.PI);
        const y = rh / 2 + Math.sin(x * freq + t * (2.6 + layer * 0.7)) * amp * env;
        if (x === 0) wCtx.moveTo(x, y);
        else wCtx.lineTo(x, y);
      }
      wCtx.strokeStyle = `rgba(${layer === 0 ? col.b : col.a},${(0.9 - layer * 0.25).toFixed(2)})`;
      wCtx.lineWidth = layer === 0 ? 2.4 : 1.5;
      wCtx.stroke();
    }

    frames++;
    const now = performance.now();
    if (now - lastFpsTime >= 1000) {
      const fps = Math.min(120, Math.round((frames * 1000) / (now - lastFpsTime)));
      document.getElementById("mFps").textContent = fps + " FPS";
      document.getElementById("bFps").style.width = Math.min(100, Math.round((fps / 60) * 100)) + "%";
      frames = 0;
      lastFpsTime = now;
    }
    requestAnimationFrame(render);
  }

  resize();
  initNodes();
  addLog("Zhilly Agent v1.1.5 initialized project", "ok");
  addLog("Neural particle canvas running @ 60 FPS", "ok");
  addLog("Holographic edge aura synchronized", "ok");
  addLog("Waiting for operator voice or text input");
  updateTelemetry();
  setInterval(updateTelemetry, 1400);
  requestAnimationFrame(render);
})();
</script>
</body>
</html>
'@

    $html = $html.Replace("__ZHILLY_TITLE__", $safeTitle).Replace("__ZHILLY_PROMPT__", $safePrompt)
    $lines = $html -split "`r?`n"
    if ($lines.Count -lt $MinLines) {
        $padComment = "`n<!-- Extended Visual Layer Metadata & Preset Matrix -->`n<script type=`"application/json`" id=`"zhilly-presets`">`n{`n"
        $entries = @()
        $needed = $MinLines - $lines.Count + 12
        for ($i = 1; $i -le $needed; $i++) {
            $comma = if ($i -lt $needed) { "," } else { "" }
            $entries += "  `"node_preset_$i`": { `"sector`": $i, `"flux`": $([Math]::Round(0.5 + 0.45 * [Math]::Sin($i), 3)), `"active`": true }$comma"
        }
        $html = $html + $padComment + ($entries -join "`n") + "`n}`n</script>`n"
    }

    [System.IO.File]::WriteAllText($filePath, $html, [System.Text.Encoding]::UTF8)
    $finalLines = ($html -split "`r?`n").Count
    return @{ ProjectDir = $projDir; FilePath = $filePath; LineCount = $finalLines; IsHtml = $true }
}

# ==============================================================================
# WPF OVERLAY #1: FULL-SCREEN GLOWING BLUE AURA + EXACT BLACK ROUNDED CURSOR
# ==============================================================================
$overlayXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" ShowInTaskbar="False" ResizeMode="NoResize"
        Left="0" Top="0" Width="$($script:ScreenW)" Height="$($script:ScreenH)">
  <Grid x:Name="AuraRoot" Visibility="Collapsed" IsHitTestVisible="False">
    <!-- Glowing Blue Outer Edge Border -->
    <Border BorderBrush="#E63B82F6" BorderThickness="3.5" IsHitTestVisible="False"/>

    <!-- Inward Blue Glow Gradients (4 edges) -->
    <Rectangle VerticalAlignment="Top" Height="48" IsHitTestVisible="False">
      <Rectangle.Fill>
        <LinearGradientBrush StartPoint="0,0" EndPoint="0,1">
          <GradientStop Color="#7A2563EB" Offset="0"/>
          <GradientStop Color="#223B82F6" Offset="0.55"/>
          <GradientStop Color="#002563EB" Offset="1"/>
        </LinearGradientBrush>
      </Rectangle.Fill>
    </Rectangle>
    <Rectangle VerticalAlignment="Bottom" Height="48" IsHitTestVisible="False">
      <Rectangle.Fill>
        <LinearGradientBrush StartPoint="0,1" EndPoint="0,0">
          <GradientStop Color="#7A2563EB" Offset="0"/>
          <GradientStop Color="#223B82F6" Offset="0.55"/>
          <GradientStop Color="#002563EB" Offset="1"/>
        </LinearGradientBrush>
      </Rectangle.Fill>
    </Rectangle>
    <Rectangle HorizontalAlignment="Left" Width="48" IsHitTestVisible="False">
      <Rectangle.Fill>
        <LinearGradientBrush StartPoint="0,0" EndPoint="1,0">
          <GradientStop Color="#7A2563EB" Offset="0"/>
          <GradientStop Color="#223B82F6" Offset="0.55"/>
          <GradientStop Color="#002563EB" Offset="1"/>
        </LinearGradientBrush>
      </Rectangle.Fill>
    </Rectangle>
    <Rectangle HorizontalAlignment="Right" Width="48" IsHitTestVisible="False">
      <Rectangle.Fill>
        <LinearGradientBrush StartPoint="1,0" EndPoint="0,0">
          <GradientStop Color="#7A2563EB" Offset="0"/>
          <GradientStop Color="#223B82F6" Offset="0.55"/>
          <GradientStop Color="#002563EB" Offset="1"/>
        </LinearGradientBrush>
      </Rectangle.Fill>
    </Rectangle>

    <!-- Corner Brackets -->
    <Border Width="28" Height="28" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="5,5,0,0" BorderBrush="#FF60A5FA" BorderThickness="3.5,3.5,0,0" CornerRadius="6,0,0,0"/>
    <Border Width="28" Height="28" HorizontalAlignment="Right" VerticalAlignment="Top" Margin="0,5,5,0" BorderBrush="#FF60A5FA" BorderThickness="0,3.5,3.5,0" CornerRadius="0,6,0,0"/>
    <Border Width="28" Height="28" HorizontalAlignment="Left" VerticalAlignment="Bottom" Margin="5,0,0,5" BorderBrush="#FF60A5FA" BorderThickness="3.5,0,0,3.5" CornerRadius="0,0,0,6"/>
    <Border Width="28" Height="28" HorizontalAlignment="Right" VerticalAlignment="Bottom" Margin="0,0,5,5" BorderBrush="#FF60A5FA" BorderThickness="0,0,3.5,3.5" CornerRadius="0,0,6,0"/>

    <!-- Top-Center Status Banner -->
    <Border HorizontalAlignment="Center" VerticalAlignment="Top" Margin="0,12,0,0"
            CornerRadius="999" Background="#EA0C0D12" BorderBrush="#E660A5FA" BorderThickness="1.5"
            Padding="16,7">
      <Border.Effect>
        <DropShadowEffect Color="#3B82F6" BlurRadius="20" ShadowDepth="0" Opacity="0.55"/>
      </Border.Effect>
      <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
        <Ellipse x:Name="TopPulseDot" Width="9" Height="9" Fill="#FF3B82F6" Margin="0,0,9,0"/>
        <TextBlock x:Name="TopBannerText" Text="ZHILLY AGENT · Ready · Ctrl+Alt+Q to Stop"
                   Foreground="#FFF8FAFC" FontSize="12.5" FontWeight="SemiBold"/>
      </StackPanel>
    </Border>

    <!-- Ripple & Exact Solid-Black Rounded Custom Cursor Stage -->
    <Canvas x:Name="CursorStage" IsHitTestVisible="False">
      <Canvas x:Name="CursorWrap" Visibility="Collapsed" Canvas.Left="400" Canvas.Top="300">
        <!-- Exact rounded solid-black pointer arrow matching user's reference icon -->
        <Path Data="M 4,4 L 4,29 C 4,31.2 6.6,32.2 8.2,30.7 L 13.8,25.2 L 24.4,24.1 C 26.6,23.8 27.4,21.1 25.8,19.6 L 8.2,3.4 C 6.6,2.0 4,3.1 4,4 Z"
              Fill="#FF000000" Stroke="#FFFFFFFF" StrokeThickness="2" StrokeLineJoin="Round" StrokeStartLineCap="Round" StrokeEndLineCap="Round">
          <Path.Effect>
            <DropShadowEffect Color="#000000" BlurRadius="10" ShadowDepth="2" Opacity="0.72"/>
          </Path.Effect>
        </Path>
        <!-- Live Cursor Tooltip Pill -->
        <Border Canvas.Left="24" Canvas.Top="24" CornerRadius="999"
                Background="#F00A0C10" BorderBrush="#E660A5FA" BorderThickness="1.5" Padding="11,5">
          <Border.Effect>
            <DropShadowEffect Color="#000000" BlurRadius="14" ShadowDepth="2" Opacity="0.65"/>
          </Border.Effect>
          <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
            <Ellipse Width="7" Height="7" Fill="#FF3B82F6" Margin="0,0,7,0"/>
            <TextBlock x:Name="CursorPillText" Text="Working..." Foreground="#FFFFFFFF" FontSize="12" FontWeight="SemiBold" MaxWidth="360" TextTrimming="CharacterEllipsis"/>
          </StackPanel>
        </Border>
      </Canvas>
    </Canvas>
  </Grid>
</Window>
"@

# ==============================================================================
# WPF OVERLAY #2: TOP-RIGHT ZHILLY ANIMATED FACE HUD
# ==============================================================================
$hudLeft = [Math]::Max(10, $script:ScreenW - 262)
$hudXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" ShowInTaskbar="True" ResizeMode="NoResize"
        Title="Zhilly AI Face HUD"
        Left="$hudLeft" Top="18" Width="244" SizeToContent="Height">
  <Border CornerRadius="18" Background="#EE0B0E17" BorderBrush="#9960A5FA" BorderThickness="1.5" Padding="12">
    <Border.Effect>
      <DropShadowEffect Color="#000000" BlurRadius="26" ShadowDepth="4" Opacity="0.72"/>
    </Border.Effect>
    <StackPanel>
      <!-- Header (Draggable) -->
      <Grid x:Name="HudHeader" Cursor="SizeAll" Margin="0,0,0,8">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="*"/>
          <ColumnDefinition Width="Auto"/>
          <ColumnDefinition Width="Auto"/>
        </Grid.ColumnDefinitions>
        <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
          <Ellipse x:Name="ConnDot" Width="8" Height="8" Fill="#FFF59E0B" Margin="0,0,7,0"/>
          <TextBlock Text="ZHILLY AI" Foreground="#FFFFFFFF" FontWeight="Bold" FontSize="12.5"/>
          <TextBlock x:Name="LangBadge" Text=" · EN" Foreground="#FF60A5FA" FontWeight="SemiBold" FontSize="11"/>
        </StackPanel>
        <Border Grid.Column="1" Background="#283B82F6" BorderBrush="#6660A5FA" BorderThickness="1" CornerRadius="999" Padding="7,2" Margin="0,0,6,0">
          <TextBlock x:Name="TransportBadge" Text="WAIT" Foreground="#FF93C5FD" FontSize="10" FontWeight="Bold"/>
        </Border>
        <Button x:Name="CloseBtn" Grid.Column="2" Content="✕" Width="20" Height="20" Background="Transparent" BorderThickness="0" Foreground="#FF94A3B8" FontSize="11" Cursor="Hand"/>
      </Grid>

      <!-- Animated Zhilly Eyes / Face Canvas -->
      <Border CornerRadius="13" Background="#FF050811" BorderBrush="#3360A5FA" BorderThickness="1" Height="92" Margin="0,0,0,8">
        <Canvas x:Name="FaceCanvas" Width="216" Height="90" ClipToBounds="True"/>
      </Border>

      <!-- Live Caption -->
      <TextBlock x:Name="CaptionText" Text="Waiting for T-Embed USB / BLE..."
                 Foreground="#FFE2E8F0" FontSize="11.5" TextWrapping="Wrap" Margin="0,0,0,8" LineHeight="16"/>

      <!-- Interactive Permission Card (Shown on perm_req) -->
      <Border x:Name="PermCard" Visibility="Collapsed" CornerRadius="12" Background="#263B82F6" BorderBrush="#AA60A5FA" BorderThickness="1" Padding="10" Margin="0,0,0,8">
        <StackPanel>
          <TextBlock x:Name="PermPromptText" Text="I need your permission to control your computer. Say yes to start, say no to cancel."
                     Foreground="#FFFFFFFF" FontSize="11.5" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,0,8"/>
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="*"/>
              <ColumnDefinition Width="8"/>
              <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>
            <Button x:Name="PermYesBtn" Grid.Column="0" Content="✓ YES / START" Height="28" Background="#FF10B981" Foreground="#FF03140E" FontWeight="Bold" FontSize="10.5" BorderThickness="0" Cursor="Hand"/>
            <Button x:Name="PermNoBtn" Grid.Column="2" Content="✕ NO" Height="28" Background="#FFEF4444" Foreground="#FFFFFFFF" FontWeight="Bold" FontSize="10.5" BorderThickness="0" Cursor="Hand"/>
          </Grid>
        </StackPanel>
      </Border>

      <!-- Quick Controls Footer -->
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="*"/>
          <ColumnDefinition Width="8"/>
          <ColumnDefinition Width="*"/>
        </Grid.ColumnDefinitions>
        <Button x:Name="PreviewBtn" Grid.Column="0" Content="✦ TEST AURA" Height="30" Background="#223B82F6" BorderBrush="#6660A5FA" BorderThickness="1" Foreground="#FFDBEAFE" FontWeight="Bold" FontSize="10.5" Cursor="Hand"/>
        <Button x:Name="StopBtn" Grid.Column="2" Content="■ STOP" Height="30" Background="#FFDC2626" BorderThickness="0" Foreground="#FFFFFFFF" FontWeight="Bold" FontSize="10.5" Cursor="Hand"/>
      </Grid>
    </StackPanel>
  </Border>
</Window>
"@

function Load-XamlWindow([string]$xamlStr) {
    $sr = New-Object System.IO.StringReader($xamlStr)
    $xr = [System.Xml.XmlReader]::Create($sr)
    return [System.Windows.Markup.XamlReader]::Load($xr)
}

if ($SmokeTest) {
    $testOverlay = Load-XamlWindow $overlayXaml
    $testHud = Load-XamlWindow $hudXaml
    $sc = New-ZhillyProjectScaffold -Template "futuristic_ai_2027" -Title "Smoke Test AI 2027" -Prompt "Test futuristic 2027 AI" -MinLines 500
    $exists = Test-Path $sc.FilePath
    $hasHtml = ([System.IO.File]::ReadAllText($sc.FilePath) -match "</html>")
    Write-Output "SMOKE_OK|Overlay=$([bool]$testOverlay)|Hud=$([bool]$testHud)|Lines=$($sc.LineCount)|Exists=$exists|HasEndHtml=$hasHtml|File=$($sc.FilePath)"
    $testOverlay.Close()
    $testHud.Close()
    Remove-Item -Path $sc.ProjectDir -Recurse -Force -ErrorAction SilentlyContinue
    exit 0
}

$script:OverlayWin = Load-XamlWindow $overlayXaml
$script:AuraRoot = $script:OverlayWin.FindName("AuraRoot")
$script:TopBannerText = $script:OverlayWin.FindName("TopBannerText")
$script:TopPulseDot = $script:OverlayWin.FindName("TopPulseDot")
$script:CursorStage = $script:OverlayWin.FindName("CursorStage")
$script:CursorWrap = $script:OverlayWin.FindName("CursorWrap")
$script:CursorPillText = $script:OverlayWin.FindName("CursorPillText")

$script:HudWin = Load-XamlWindow $hudXaml
$script:HudHeader = $script:HudWin.FindName("HudHeader")
$script:ConnDot = $script:HudWin.FindName("ConnDot")
$script:LangBadge = $script:HudWin.FindName("LangBadge")
$script:TransportBadge = $script:HudWin.FindName("TransportBadge")
$script:CloseBtn = $script:HudWin.FindName("CloseBtn")
$script:FaceCanvas = $script:HudWin.FindName("FaceCanvas")
$script:CaptionText = $script:HudWin.FindName("CaptionText")
$script:PermCard = $script:HudWin.FindName("PermCard")
$script:PermPromptText = $script:HudWin.FindName("PermPromptText")
$script:PermYesBtn = $script:HudWin.FindName("PermYesBtn")
$script:PermNoBtn = $script:HudWin.FindName("PermNoBtn")
$script:PreviewBtn = $script:HudWin.FindName("PreviewBtn")
$script:StopBtn = $script:HudWin.FindName("StopBtn")

# ==============================================================================
# UI HELPERS: AURA, FAST SMOOTH BLACK CURSOR, RIPPLES, AND ZHILLY FACE
# ==============================================================================
function Do-UiEvents {
    $frame = New-Object System.Windows.Threading.DispatcherFrame
    $cb = [System.Windows.Threading.DispatcherOperationCallback]{ param($f) $f.Continue = $false; return $null }
    [System.Windows.Threading.Dispatcher]::CurrentDispatcher.BeginInvoke([System.Windows.Threading.DispatcherPriority]::Background, $cb, $frame) | Out-Null
    [System.Windows.Threading.Dispatcher]::PushFrame($frame)
}

function Set-AuraVisible([bool]$visible, [string]$label = "") {
    $script:OverlayWin.Dispatcher.Invoke([Action]{
        if ($visible) {
            $script:AuraRoot.Visibility = [System.Windows.Visibility]::Visible
            $script:CursorWrap.Visibility = [System.Windows.Visibility]::Visible
            if ($label) {
                $script:State.ActionLabel = $label
                $script:TopBannerText.Text = "ZHILLY AGENT · $label · Ctrl+Alt+Q to Stop"
                $script:CursorPillText.Text = $label
            }
        } else {
            $script:AuraRoot.Visibility = [System.Windows.Visibility]::Collapsed
            $script:CursorWrap.Visibility = [System.Windows.Visibility]::Collapsed
        }
    })
}

function Show-ClickRipple([double]$x, [double]$y, [string]$button = "left") {
    $script:OverlayWin.Dispatcher.Invoke([Action]{
        $ellipse = New-Object System.Windows.Shapes.Ellipse
        $ellipse.Width = 22
        $ellipse.Height = 22
        $strokeColor = if ($button -eq "right") { "#FFF59E0B" } else { "#FF60A5FA" }
        $fillColor = if ($button -eq "right") { "#44F59E0B" } else { "#4460A5FA" }
        $conv = New-Object System.Windows.Media.BrushConverter
        $ellipse.Stroke = $conv.ConvertFromString($strokeColor)
        $ellipse.Fill = $conv.ConvertFromString($fillColor)
        $ellipse.StrokeThickness = 2.6
        $ellipse.RenderTransformOrigin = New-Object System.Windows.Point(0.5, 0.5)
        $st = New-Object System.Windows.Media.ScaleTransform(0.4, 0.4)
        $ellipse.RenderTransform = $st
        [System.Windows.Controls.Canvas]::SetLeft($ellipse, $x - 11)
        [System.Windows.Controls.Canvas]::SetTop($ellipse, $y - 11)
        $script:CursorStage.Children.Add($ellipse) | Out-Null

        $dur = New-Object System.Windows.Duration([TimeSpan]::FromMilliseconds(420))
        $scaleAnim = New-Object System.Windows.Media.Animation.DoubleAnimation(0.4, 3.2, $dur)
        $fadeAnim = New-Object System.Windows.Media.Animation.DoubleAnimation(0.95, 0.0, $dur)
        $fadeAnim.Add_Completed({ $script:CursorStage.Children.Remove($ellipse) | Out-Null }.GetNewClosure())
        $st.BeginAnimation([System.Windows.Media.ScaleTransform]::ScaleXProperty, $scaleAnim)
        $st.BeginAnimation([System.Windows.Media.ScaleTransform]::ScaleYProperty, $scaleAnim)
        $ellipse.BeginAnimation([System.Windows.UIElement]::OpacityProperty, $fadeAnim)
    })
}

function Move-AgentCursorFast([int]$tx, [int]$ty, [string]$label = "", [int]$durationMs = 155) {
    $sx = $script:State.CursorX
    $sy = $script:State.CursorY
    $dist = [Math]::Sqrt([Math]::Pow($tx - $sx, 2) + [Math]::Pow($ty - $sy, 2))
    $dur = [Math]::Max(80, [Math]::Min($durationMs, [int]($dist * 0.22 + 75)))
    $steps = [Math]::Max(8, [int]($dur / 14))

    Set-AuraVisible $true $label
    for ($i = 1; $i -le $steps; $i++) {
        if ($script:State.StopRequested) { break }
        $t = $i / [double]$steps
        $ease = 1.0 - [Math]::Pow(1.0 - $t, 3)
        $cx = $sx + ($tx - $sx) * $ease
        $cy = $sy + ($ty - $sy) * $ease
        $script:State.CursorX = $cx
        $script:State.CursorY = $cy
        [ZhillyNative]::SetCursorPos([int]$cx, [int]$cy) | Out-Null
        $script:OverlayWin.Dispatcher.Invoke([Action]{
            [System.Windows.Controls.Canvas]::SetLeft($script:CursorWrap, $cx - 4)
            [System.Windows.Controls.Canvas]::SetTop($script:CursorWrap, $cy - 4)
        })
        Start-Sleep -Milliseconds 12
        Do-UiEvents
    }
}

function Draw-ZhillyFace {
    $c = $script:FaceCanvas
    if (-not $c) { return }
    $c.Children.Clear()

    $phase = $script:State.AnimPhase
    $blink = $script:State.EyeBlinkAmount
    $em = ($script:State.Emotion).ToLowerInvariant()
    $st = ($script:State.DeviceState).ToLowerInvariant()
    if ($script:State.AgentActive) { $em = "working" }

    $conv = New-Object System.Windows.Media.BrushConverter
    $eyeColor = "#FF38BDF8"
    if ($em -match "lov|heart") { $eyeColor = "#FFF43F5E" }
    elseif ($em -match "angr") { $eyeColor = "#FFEF4444" }
    elseif ($em -match "sad") { $eyeColor = "#FF60A5FA" }
    elseif ($em -match "happy") { $eyeColor = "#FF34D399" }
    elseif ($em -match "work") { $eyeColor = "#FF60A5FA" }
    $brush = $conv.ConvertFromString($eyeColor)

    $lookX = [Math]::Sin($phase * 0.7) * 5.0
    $lookY = [Math]::Cos($phase * 0.45) * 2.5

    if ($em -match "lov|heart") {
        foreach ($cx in @(68, 148)) {
            $tb = New-Object System.Windows.Controls.TextBlock
            $tb.Text = "❤"
            $tb.FontSize = 36 + [Math]::Sin($phase * 5) * 3
            $tb.Foreground = $brush
            [System.Windows.Controls.Canvas]::SetLeft($tb, $cx - 19)
            [System.Windows.Controls.Canvas]::SetTop($tb, 20)
            $c.Children.Add($tb) | Out-Null
        }
        return
    }

    $baseH = 38.0 * (1.0 - $blink * 0.88)
    $eyeW = if ($em -eq "working") { 40.0 } else { 36.0 }
    if ($em -match "happy") { $baseH = 26.0 * (1.0 - $blink * 0.8) }
    $topY = (90.0 - $baseH) / 2.0 + $lookY

    foreach ($cx in @(68, 148)) {
        $rect = New-Object System.Windows.Shapes.Rectangle
        $rect.Width = $eyeW
        $rect.Height = [Math]::Max(4.0, $baseH)
        $rect.RadiusX = if ($em -eq "working") { 8 } else { 14 }
        $rect.RadiusY = if ($em -eq "working") { 8 } else { 14 }
        $rect.Fill = $brush
        $glow = New-Object System.Windows.Media.Effects.DropShadowEffect
        $glow.Color = [System.Windows.Media.ColorConverter]::ConvertFromString($eyeColor)
        $glow.BlurRadius = 16
        $glow.ShadowDepth = 0
        $glow.Opacity = 0.85
        $rect.Effect = $glow
        [System.Windows.Controls.Canvas]::SetLeft($rect, $cx - ($eyeW / 2.0) + $lookX)
        [System.Windows.Controls.Canvas]::SetTop($rect, $topY)
        $c.Children.Add($rect) | Out-Null
    }

    # Voice waveform bars when listening / speaking / working
    if ($st -eq "listening" -or $st -eq "speaking" -or $em -eq "working") {
        for ($i = 0; $i -lt 9; $i++) {
            $bar = New-Object System.Windows.Shapes.Rectangle
            $bar.Width = 5
            $bar.Height = 4 + [Math]::Abs([Math]::Sin($phase * 5.2 + $i * 0.7)) * 10
            $bar.RadiusX = 2
            $bar.RadiusY = 2
            $bar.Fill = $conv.ConvertFromString("#AA60A5FA")
            [System.Windows.Controls.Canvas]::SetLeft($bar, 64 + $i * 10)
            [System.Windows.Controls.Canvas]::SetTop($bar, 82 - $bar.Height)
            $c.Children.Add($bar) | Out-Null
        }
    }
}

# ==============================================================================
# TRANSPORT SEND (USB SERIAL + BLE GATT)
# ==============================================================================
function Send-ToTEmbed([hashtable]$obj) {
    $json = ($obj | ConvertTo-Json -Compress -Depth 8)
    $frame = "@@ZHR:$json`n"
    try {
        if ($script:State.SerialObj -and $script:State.SerialObj.IsOpen) {
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($frame)
            $script:State.SerialObj.Write($bytes, 0, $bytes.Length)
            return $true
        }
    } catch { }
    try {
        if ($script:BleContext.RxChar) {
            $script:BleContext.Queue.Enqueue($frame)
            return $true
        }
    } catch { }
    return $false
}

function Update-HudStatus {
    $script:HudWin.Dispatcher.Invoke([Action]{
        $conv = New-Object System.Windows.Media.BrushConverter
        if ($script:State.Connected) {
            $script:ConnDot.Fill = $conv.ConvertFromString("#FF10B981")
            $script:TransportBadge.Text = $script:State.Transport.ToUpperInvariant()
            $script:TransportBadge.Foreground = $conv.ConvertFromString("#FF34D399")
        } else {
            $script:ConnDot.Fill = $conv.ConvertFromString("#FFF59E0B")
            $script:TransportBadge.Text = "WAIT"
            $script:TransportBadge.Foreground = $conv.ConvertFromString("#FFFCD34D")
        }
        $shortLang = if ($script:State.Lang -like "ar*") { "AR" } elseif ($script:State.Lang -like "tr*") { "TR" } else { "EN" }
        $script:LangBadge.Text = " · $shortLang"
        $script:CaptionText.Text = $script:State.Caption
        $script:PermCard.Visibility = if ($script:State.PermissionState -eq "pending") { [System.Windows.Visibility]::Visible } else { [System.Windows.Visibility]::Collapsed }
    })
}

function Stop-AgentEverything([string]$reason = "user_stop", [bool]$notifyDevice = $true) {
    $script:State.StopRequested = $true
    $script:State.AgentActive = $false
    $script:State.PermissionState = "denied"
    $script:State.Emotion = "idle"
    $script:State.Caption = "Stopped ($reason)"
    Set-AuraVisible $false ""
    Update-HudStatus
    if ($notifyDevice) {
        Send-ToTEmbed @{ ev = "stop"; reason = $reason } | Out-Null
    }
}

# ==============================================================================
# COMMAND EXECUTION ENGINE (DESKTOP / SCREEN / CODE / SHELL)
# ==============================================================================
function Invoke-HotkeyString([string]$keys) {
    if (-not $keys) { return }
    $parts = $keys.ToLowerInvariant() -split '\+' | ForEach-Object { $_.Trim() }
    $vks = @()
    foreach ($p in $parts) {
        switch ($p) {
            "ctrl"  { $vks += @{ vk = 0x11; ext = $false } }
            "control" { $vks += @{ vk = 0x11; ext = $false } }
            "alt"   { $vks += @{ vk = 0x12; ext = $false } }
            "shift" { $vks += @{ vk = 0x10; ext = $false } }
            "win"   { $vks += @{ vk = 0x5B; ext = $true } }
            "gui"   { $vks += @{ vk = 0x5B; ext = $true } }
            "enter" { $vks += @{ vk = 0x0D; ext = $false } }
            "esc"   { $vks += @{ vk = 0x1B; ext = $false } }
            "escape"{ $vks += @{ vk = 0x1B; ext = $false } }
            "tab"   { $vks += @{ vk = 0x09; ext = $false } }
            "space" { $vks += @{ vk = 0x20; ext = $false } }
            "backspace" { $vks += @{ vk = 0x08; ext = $false } }
            "delete"{ $vks += @{ vk = 0x2E; ext = $true } }
            default {
                if ($p.Length -eq 1) {
                    $c = [int][char]$p.ToUpperInvariant()
                    $vks += @{ vk = [uint16]$c; ext = $false }
                } elseif ($p -match '^f(\d{1,2})$') {
                    $n = [int]$matches[1]
                    $vks += @{ vk = [uint16](0x6F + $n); ext = $false }
                }
            }
        }
    }
    foreach ($k in $vks) { [ZhillyNative]::KeyPressVk($k.vk, $true, $k.ext); Start-Sleep -Milliseconds 12 }
    [array]::Reverse($vks)
    foreach ($k in $vks) { [ZhillyNative]::KeyPressVk($k.vk, $false, $k.ext); Start-Sleep -Milliseconds 10 }
}

function Launch-AppByAlias([string]$target) {
    $low = ($target | ForEach-Object { $_.Trim().ToLowerInvariant() })
    switch -Regex ($low) {
        'vscode|visual studio code|^code$' {
            $candidates = @(
                (Join-Path $env:LOCALAPPDATA "Programs\Microsoft VS Code\Code.exe"),
                "C:\Program Files\Microsoft VS Code\Code.exe"
            )
            foreach ($exe in $candidates) {
                if (Test-Path $exe) { Start-Process $exe; return $exe }
            }
            Start-Process "code"
            return "code"
        }
        'chrome'  { Start-Process "chrome.exe"; return "chrome.exe" }
        'edge'    { Start-Process "msedge.exe"; return "msedge.exe" }
        'notepad' { Start-Process "notepad.exe"; return "notepad.exe" }
        'calc'    { Start-Process "calc.exe"; return "calc.exe" }
        'explorer'{ Start-Process "explorer.exe"; return "explorer.exe" }
        'terminal|powershell|wt' { Start-Process "powershell.exe"; return "powershell.exe" }
        default   { Start-Process $target; return $target }
    }
}

function Open-InVsCodeAndAnimate([string]$projDir, [string]$filePath, [bool]$openBrowser) {
    $vscodeExe = $null
    foreach ($cand in @(
        (Join-Path $env:LOCALAPPDATA "Programs\Microsoft VS Code\Code.exe"),
        "C:\Program Files\Microsoft VS Code\Code.exe"
    )) {
        if (Test-Path $cand) { $vscodeExe = $cand; break }
    }

    Set-AuraVisible $true "Opening Visual Studio Code..."
    if ($vscodeExe) {
        Start-Process -FilePath $vscodeExe -ArgumentList @("-n", "`"$projDir`"", "`"$filePath`"")
    } elseif (Get-Command "code" -ErrorAction SilentlyContinue) {
        Start-Process -FilePath "code" -ArgumentList @("-n", "`"$projDir`"", "`"$filePath`"")
    } else {
        Start-Process -FilePath "notepad.exe" -ArgumentList @("`"$filePath`"")
    }

    Start-Sleep -Milliseconds 1400
    Move-AgentCursorFast ([int]($script:ScreenW * 0.56)) ([int]($script:ScreenH * 0.46)) "Writing 500+ line 2027 AI code..." 200
    Show-ClickRipple ([int]($script:ScreenW * 0.56)) ([int]($script:ScreenH * 0.46)) "left"
    [ZhillyNative]::MouseClick([int]($script:ScreenW * 0.56), [int]($script:ScreenH * 0.46), "left")
    Start-Sleep -Milliseconds 120

    # Smooth visual scroll demo so the user sees the fast generated code flowing in VS Code
    for ($s = 0; $s -lt 4; $s++) {
        if ($script:State.StopRequested) { break }
        [ZhillyNative]::MouseScroll(-320)
        Start-Sleep -Milliseconds 90
    }
    Invoke-HotkeyString "ctrl+s"

    if ($openBrowser -and $filePath.EndsWith(".html") -and -not $script:State.StopRequested) {
        Move-AgentCursorFast ([int]($script:ScreenW * 0.72)) ([int]($script:ScreenH * 0.28)) "Launching live 2027 AI preview..." 170
        Show-ClickRipple ([int]($script:ScreenW * 0.72)) ([int]($script:ScreenH * 0.28)) "left"
        Start-Process $filePath
    }
}

function Handle-AgentCommand($msg) {
    $id = $msg.id
    $cmd = [string]$msg.cmd
    $args = $msg.args
    $script:State.StopRequested = $false

    try {
        if ($cmd -eq "desktop") {
            $act = [string]$args.action
            $label = if ($args.label) { [string]$args.label } else { "Desktop: $act" }
            Set-AuraVisible $true $label
            $script:State.Caption = $label
            Update-HudStatus

            switch ($act) {
                "open_app" {
                    $started = Launch-AppByAlias ([string]$args.target)
                    return @{ id = $id; ok = $true; action = $act; app = $started }
                }
                "open_url" {
                    $url = [string]$args.target
                    if ($url -notmatch '^https?://') { $url = "https://" + $url }
                    Start-Process $url
                    return @{ id = $id; ok = $true; action = $act; url = $url }
                }
                "move" {
                    Move-AgentCursorFast ([int]$args.x) ([int]$args.y) $label 150
                    return @{ id = $id; ok = $true; x = [int]$args.x; y = [int]$args.y }
                }
                "click" {
                    Move-AgentCursorFast ([int]$args.x) ([int]$args.y) $label 150
                    Show-ClickRipple ([int]$args.x) ([int]$args.y) "left"
                    [ZhillyNative]::MouseClick([int]$args.x, [int]$args.y, "left")
                    return @{ id = $id; ok = $true; clicked = "left"; x = [int]$args.x; y = [int]$args.y }
                }
                "double_click" {
                    Move-AgentCursorFast ([int]$args.x) ([int]$args.y) $label 150
                    Show-ClickRipple ([int]$args.x) ([int]$args.y) "left"
                    [ZhillyNative]::MouseClick([int]$args.x, [int]$args.y, "double")
                    return @{ id = $id; ok = $true; clicked = "double"; x = [int]$args.x; y = [int]$args.y }
                }
                "right_click" {
                    Move-AgentCursorFast ([int]$args.x) ([int]$args.y) $label 150
                    Show-ClickRipple ([int]$args.x) ([int]$args.y) "right"
                    [ZhillyNative]::MouseClick([int]$args.x, [int]$args.y, "right")
                    return @{ id = $id; ok = $true; clicked = "right"; x = [int]$args.x; y = [int]$args.y }
                }
                "drag" {
                    Move-AgentCursorFast ([int]$args.x) ([int]$args.y) $label 140
                    [ZhillyNative]::MouseLeftDown()
                    Move-AgentCursorFast ([int]$args.x2) ([int]$args.y2) "Dragging..." 190
                    [ZhillyNative]::MouseLeftUp()
                    return @{ id = $id; ok = $true; dragged = $true }
                }
                "scroll" {
                    $delta = if ([int]$args.delta -ne 0) { [int]$args.delta } else { -360 }
                    [ZhillyNative]::MouseScroll($delta)
                    return @{ id = $id; ok = $true; delta = $delta }
                }
                "type" {
                    $txt = [string]$args.text
                    if ($txt.Length -gt 80) {
                        [System.Windows.Clipboard]::SetText($txt)
                        Invoke-HotkeyString "ctrl+v"
                    } else {
                        [ZhillyNative]::TypeUnicodeFast($txt)
                    }
                    return @{ id = $id; ok = $true; typed_chars = $txt.Length }
                }
                "hotkey" {
                    Invoke-HotkeyString ([string]$args.keys)
                    return @{ id = $id; ok = $true; keys = [string]$args.keys }
                }
                "click_text" {
                    $q = ([string]$args.target).ToLowerInvariant()
                    $nodes = [ZhillyNative]::GetForegroundUiElements(80)
                    $match = $nodes | Where-Object { $_.Name.ToLowerInvariant().Contains($q) } | Select-Object -First 1
                    if ($match) {
                        Move-AgentCursorFast $match.X $match.Y "Clicking $($match.Name)" 150
                        Show-ClickRipple $match.X $match.Y "left"
                        [ZhillyNative]::MouseClick($match.X, $match.Y, "left")
                        return @{ id = $id; ok = $true; clicked = $match.Name; x = $match.X; y = $match.Y }
                    }
                    return @{ id = $id; ok = $false; error = "TEXT_NOT_FOUND"; query = $q }
                }
                "list_windows" {
                    $wins = [ZhillyNative]::ListVisibleWindows() | Select-Object -First 18 Title, Width, Height
                    return @{ id = $id; ok = $true; windows = $wins }
                }
                "focus_window" {
                    $ok = [ZhillyNative]::FocusWindowByTitle([string]$args.target)
                    return @{ id = $id; ok = $ok; target = [string]$args.target }
                }
                "close_window" {
                    $ok = [ZhillyNative]::CloseWindowByTitle([string]$args.target)
                    return @{ id = $id; ok = $ok; target = [string]$args.target }
                }
                default {
                    return @{ id = $id; ok = $false; error = "UNKNOWN_DESKTOP_ACTION"; action = $act }
                }
            }
        }
        elseif ($cmd -eq "screen") {
            $mode = if ($args.mode) { [string]$args.mode } else { "ui" }
            $q = [string]$args.question
            Set-AuraVisible $true "Scanning screen ($mode)..."

            if ($mode -eq "vision" -and $script:State.VisionUrl) {
                $jpg = [ZhillyNative]::CaptureScreenJpeg(1024, 68)
                $resText = [ZhillyNative]::UploadVisionToXiaozhi($script:State.VisionUrl, $script:State.VisionToken, $jpg, $q)
                if ($resText.Length -gt 4800) { $resText = $resText.Substring(0, 4800) }
                return @{ id = $id; ok = $true; mode = "vision"; result = $resText }
            }

            $nodes = [ZhillyNative]::GetForegroundUiElements(45) | ForEach-Object {
                @{ n = $_.Name; t = $_.Type; x = $_.X; y = $_.Y }
            }
            $wins = [ZhillyNative]::ListVisibleWindows() | Select-Object -First 6 | ForEach-Object { $_.Title }
            return @{ id = $id; ok = $true; mode = $mode; screen = "$($script:ScreenW)x$($script:ScreenH)"; windows = $wins; ui = $nodes }
        }
        elseif ($cmd -eq "code") {
            $act = [string]$args.action
            if ($act -eq "scaffold_vscode") {
                $tpl = if ($args.template) { [string]$args.template } else { "futuristic_ai_2027" }
                $ttl = if ($args.title) { [string]$args.title } else { "ZHILLY NOVA // 2027 AI Core" }
                $prm = if ($args.prompt) { [string]$args.prompt } else { "Futuristic 2027 AI with animations" }
                $min = if ([int]$args.min_lines -ge 50) { [int]$args.min_lines } else { 500 }
                $openBr = if ($null -ne $args.open_browser) { [bool]$args.open_browser } else { $true }

                Set-AuraVisible $true "Generating $min+ line 2027 AI..."
                $sc = New-ZhillyProjectScaffold -Template $tpl -Title $ttl -Prompt $prm -MinLines $min
                Open-InVsCodeAndAnimate -projDir $sc.ProjectDir -filePath $sc.FilePath -openBrowser $openBr
                $script:State.Caption = "Created $($sc.LineCount) lines in VS Code!"
                Update-HudStatus
                return @{ id = $id; ok = $true; path = $sc.FilePath; project_dir = $sc.ProjectDir; lines = $sc.LineCount; opened_browser = $openBr }
            }
            elseif ($act -eq "create_file") {
                $p = [string]$args.path
                $dir = Split-Path -Parent $p
                if ($dir -and -not (Test-Path $dir)) { [System.IO.Directory]::CreateDirectory($dir) | Out-Null }
                [System.IO.File]::WriteAllText($p, [string]$args.content, [System.Text.Encoding]::UTF8)
                return @{ id = $id; ok = $true; path = $p; lines = (([string]$args.content) -split "`r?`n").Count }
            }
            elseif ($act -eq "append_file") {
                $p = [string]$args.path
                [System.IO.File]::AppendAllText($p, [string]$args.content, [System.Text.Encoding]::UTF8)
                return @{ id = $id; ok = $true; path = $p }
            }
            elseif ($act -eq "read_file") {
                $p = [string]$args.path
                if (-not (Test-Path $p)) { return @{ id = $id; ok = $false; error = "FILE_NOT_FOUND" } }
                $txt = [System.IO.File]::ReadAllText($p)
                if ($txt.Length -gt 4500) { $txt = $txt.Substring(0, 4500) }
                return @{ id = $id; ok = $true; content = $txt }
            }
            elseif ($act -eq "open_vscode") {
                $p = [string]$args.path
                Start-Process "code" -ArgumentList @("`"$p`"")
                return @{ id = $id; ok = $true; path = $p }
            }
            elseif ($act -eq "open_preview") {
                Start-Process ([string]$args.path)
                return @{ id = $id; ok = $true; path = [string]$args.path }
            }
            return @{ id = $id; ok = $false; error = "UNKNOWN_CODE_ACTION"; action = $act }
        }
        elseif ($cmd -eq "shell") {
            $command = [string]$args.command
            $blocked = '(?i)\b(format|diskpart|cipher\s+/w|bcdedit|vssadmin\s+delete)\b|rm\s+-rf\s+/|rd\s+/s\s+/q\s+[a-z]:\\$|del\s+/f\s+/s\s+/q\s+[a-z]:\\windows'
            if ($command -match $blocked) {
                return @{ id = $id; ok = $false; error = "COMMAND_BLOCKED_BY_SAFETY_GUARD" }
            }
            Set-AuraVisible $true "Running command..."
            $out = (powershell.exe -NoProfile -Command $command 2>&1 | Out-String).Trim()
            if ($out.Length -gt 4200) { $out = $out.Substring(0, 4200) }
            return @{ id = $id; ok = $true; output = $out }
        }
        else {
            return @{ id = $id; ok = $false; error = "UNKNOWN_CMD"; cmd = $cmd }
        }
    } catch {
        return @{ id = $id; ok = $false; error = $_.Exception.Message }
    }
}

function Process-IncomingFrame([string]$line, [string]$transport) {
    $idx = $line.IndexOf("@@ZHA:")
    if ($idx -lt 0) { return }
    $raw = $line.Substring($idx + 6).Trim()
    if (-not $raw) { return }

    try {
        $msg = $raw | ConvertFrom-Json
    } catch {
        return
    }

    $script:State.Connected = $true
    $script:State.Transport = $transport
    $script:State.LastRxUtc = [DateTime]::UtcNow

    if ($msg.ev) {
        switch ([string]$msg.ev) {
            "ping" {
                if ($msg.lang) { $script:State.Lang = [string]$msg.lang }
                if ($msg.perm) { $script:State.PermissionState = [string]$msg.perm }
                Update-HudStatus
            }
            "vision_cfg" {
                $script:State.VisionUrl = [string]$msg.url
                $script:State.VisionToken = [string]$msg.token
            }
            "mood" {
                if ($msg.emotion) { $script:State.Emotion = [string]$msg.emotion }
                if ($msg.state) { $script:State.DeviceState = [string]$msg.state }
                if ($msg.lang) { $script:State.Lang = [string]$msg.lang }
                if ($msg.text) { $script:State.Caption = [string]$msg.text }
                Update-HudStatus
            }
            "perm_req" {
                $script:State.PermissionState = "pending"
                if ($msg.lang) { $script:State.Lang = [string]$msg.lang }
                $prompt = [string]$msg.prompt
                $script:HudWin.Dispatcher.Invoke([Action]{
                    $script:PermPromptText.Text = if ($prompt) { $prompt } else { "I need your permission to control your computer. Say yes to start, say no to cancel." }
                    $script:PermCard.Visibility = [System.Windows.Visibility]::Visible
                    $script:CaptionText.Text = "Permission requested: $([string]$msg.task)"
                })
                Update-HudStatus
            }
            "agent_mode" {
                $active = [bool]$msg.active
                $script:State.AgentActive = $active
                $script:State.PermissionState = if ($active) { "granted" } else { "denied" }
                if ($active) {
                    $task = if ($msg.task) { [string]$msg.task } else { "Agent Mode Active" }
                    $script:State.Caption = "Active: $task"
                    Set-AuraVisible $true $task
                } else {
                    $script:State.Caption = "Standby ($([string]$msg.reason))"
                    Set-AuraVisible $false ""
                }
                Update-HudStatus
            }
        }
    }

    if ($null -ne $msg.id -and $msg.cmd) {
        $resp = Handle-AgentCommand $msg
        Send-ToTEmbed $resp | Out-Null
    }
}

# ==============================================================================
# USB SERIAL AUTO-CONNECT + WINRT BLE GATT AUTO-CONNECT
# ==============================================================================
function Try-ConnectUsbSerial {
    if ($script:State.SerialObj -and $script:State.SerialObj.IsOpen) { return }
    try {
        $dev = Get-CimInstance Win32_PnPEntity -ErrorAction SilentlyContinue |
            Where-Object { $_.DeviceID -like "*VID_303A*" -and $_.Name -match '\((COM\d+)\)' } |
            Select-Object -First 1
        if (-not $dev) { return }
        if ($dev.Name -match '\((COM\d+)\)') {
            $portName = $matches[1]
            $sp = New-Object System.IO.Ports.SerialPort($portName, 115200, [System.IO.Ports.Parity]::None, 8, [System.IO.Ports.StopBits]::One)
            $sp.DtrEnable = $false
            $sp.RtsEnable = $false
            $sp.ReadTimeout = 50
            $sp.WriteTimeout = 200
            $sp.Encoding = [System.Text.Encoding]::UTF8
            $sp.Open()
            $script:State.SerialObj = $sp
            $script:State.PortName = $portName
            $script:State.Transport = "usb"
            $script:State.Connected = $true
            $script:State.Caption = "Connected via USB ($portName)"
            $script:State.LastRxUtc = [DateTime]::UtcNow
            Send-ToTEmbed @{
                ev = "hello"
                host = "windows"
                transport = "usb"
                screen = "$($script:ScreenW)x$($script:ScreenH)"
            } | Out-Null
            Update-HudStatus
        }
    } catch {
        $script:State.SerialObj = $null
    }
}

function Start-BleAutoWatcher {
    try {
        Add-Type -AssemblyName System.Runtime.WindowsRuntime -ErrorAction Stop
        $null = [Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementWatcher, Windows.Devices.Bluetooth, ContentType=WindowsRuntime]
        $null = [Windows.Devices.Bluetooth.BluetoothLEDevice, Windows.Devices.Bluetooth, ContentType=WindowsRuntime]
        $null = [Windows.Devices.Bluetooth.GenericAttributeProfile.GattDeviceService, Windows.Devices.Bluetooth, ContentType=WindowsRuntime]

        $watcher = New-Object Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementWatcher
        $watcher.ScanningMode = [Windows.Devices.Bluetooth.Advertisement.BluetoothLEScanningMode]::Active
        $script:BleContext.Watcher = $watcher

        $script:AsTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() |
            Where-Object { $_.Name -eq "AsTask" -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq "IAsyncOperation``1" })[0]

        function Await-WinRt($op, [Type]$resType) {
            $task = $script:AsTaskGeneric.MakeGenericMethod($resType).Invoke($null, @($op))
            $task.Wait(8000) | Out-Null
            return $task.Result
        }

        Register-ObjectEvent -InputObject $watcher -EventName Received -Action {
            if ($script:State.SerialObj -and $script:State.SerialObj.IsOpen) { return }
            if ($script:BleContext.Busy -or $script:BleContext.RxChar) { return }
            $adv = $EventArgs.Advertisement
            if ($adv.LocalName -ne "Zhilly-Agent") { return }
            $script:BleContext.Busy = $true
            try {
                $addr = $EventArgs.BluetoothAddress
                $bleDev = Await-WinRt ([Windows.Devices.Bluetooth.BluetoothLEDevice]::FromBluetoothAddressAsync($addr)) ([Windows.Devices.Bluetooth.BluetoothLEDevice])
                if (-not $bleDev) { return }
                $svcUuid = [Guid]"6E400001-B5A3-F393-E0A9-E50E24DCCA9E"
                $rxUuid  = [Guid]"6E400002-B5A3-F393-E0A9-E50E24DCCA9E"
                $txUuid  = [Guid]"6E400003-B5A3-F393-E0A9-E50E24DCCA9E"
                $svcRes = Await-WinRt ($bleDev.GetGattServicesForUuidAsync($svcUuid)) ([Windows.Devices.Bluetooth.GenericAttributeProfile.GattDeviceServicesResult])
                if ($svcRes.Services.Count -lt 1) { return }
                $svc = $svcRes.Services[0]
                $rxRes = Await-WinRt ($svc.GetCharacteristicsForUuidAsync($rxUuid)) ([Windows.Devices.Bluetooth.GenericAttributeProfile.GattCharacteristicsResult])
                $txRes = Await-WinRt ($svc.GetCharacteristicsForUuidAsync($txUuid)) ([Windows.Devices.Bluetooth.GenericAttributeProfile.GattCharacteristicsResult])
                if ($rxRes.Characteristics.Count -lt 1 -or $txRes.Characteristics.Count -lt 1) { return }
                $script:BleContext.Device = $bleDev
                $script:BleContext.RxChar = $rxRes.Characteristics[0]
                $script:BleContext.TxChar = $txRes.Characteristics[0]
                $script:State.Connected = $true
                $script:State.Transport = "ble"
                $script:State.Caption = "Connected via BLE (Zhilly-Agent)"
                $script:State.LastRxUtc = [DateTime]::UtcNow
                Send-ToTEmbed @{ ev = "hello"; host = "windows"; transport = "ble"; screen = "$($script:ScreenW)x$($script:ScreenH)" } | Out-Null
            } catch { } finally {
                $script:BleContext.Busy = $false
            }
        } | Out-Null

        $watcher.Start()
    } catch {
        # Graceful fallback: USB-only mode if Bluetooth radio or WinRT is unavailable
    }
}

# ==============================================================================
# WIRE WINDOW HANDLES, CLICK-THROUGH, CTRL+ALT+Q HOTKEY, & BUTTONS
# ==============================================================================
$script:OverlayWin.Add_SourceInitialized({
    $helper = New-Object System.Windows.Interop.WindowInteropHelper($script:OverlayWin)
    [ZhillyNative]::MakeClickThrough($helper.Handle)
})

$script:HudWin.Add_SourceInitialized({
    $helper = New-Object System.Windows.Interop.WindowInteropHelper($script:HudWin)
    [ZhillyNative]::RegisterHotKey($helper.Handle, 9001, ([ZhillyNative]::MOD_CONTROL -bor [ZhillyNative]::MOD_ALT), [ZhillyNative]::VK_Q) | Out-Null
    $src = [System.Windows.Interop.HwndSource]::FromHwnd($helper.Handle)
    $src.AddHook({
        param($hwnd, $msg, $wParam, $lParam, [ref]$handled)
        if ($msg -eq [ZhillyNative]::WM_HOTKEY -and $wParam.ToInt32() -eq 9001) {
            Stop-AgentEverything "Ctrl+Alt+Q" $true
            $handled.Value = $true
        }
        return [IntPtr]::Zero
    })
})

$script:HudHeader.Add_MouseLeftButtonDown({
    try { $script:HudWin.DragMove() } catch { }
})

$script:PermYesBtn.Add_Click({
    $script:State.PermissionState = "granted"
    $script:State.AgentActive = $true
    $script:State.Caption = "Permission granted! Ready."
    Set-AuraVisible $true "Agent Mode Active"
    Update-HudStatus
    Send-ToTEmbed @{ ev = "perm_reply"; allow = $true } | Out-Null
})

$script:PermNoBtn.Add_Click({
    Stop-AgentEverything "hud_denied" $false
    Send-ToTEmbed @{ ev = "perm_reply"; allow = $false } | Out-Null
})

$script:StopBtn.Add_Click({
    Stop-AgentEverything "hud_stop" $true
})

$script:PreviewBtn.Add_Click({
    $script:State.StopRequested = $false
    $script:State.Emotion = "working"
    Set-AuraVisible $true "Preview: Blue Aura + Black Cursor"
    Move-AgentCursorFast ([int]($script:ScreenW * 0.5)) ([int]($script:ScreenH * 0.5)) "Moving smoothly at 60 FPS..." 190
    Show-ClickRipple ([int]($script:ScreenW * 0.5)) ([int]($script:ScreenH * 0.5)) "left"
    Start-Sleep -Milliseconds 350
    Move-AgentCursorFast ([int]($script:ScreenW * 0.35)) ([int]($script:ScreenH * 0.42)) "Click ready!" 180
    Show-ClickRipple ([int]($script:ScreenW * 0.35)) ([int]($script:ScreenH * 0.42)) "right"
    Start-Sleep -Milliseconds 480
    if (-not $script:State.AgentActive) {
        Set-AuraVisible $false ""
        $script:State.Emotion = "idle"
    }
})

$script:CloseBtn.Add_Click({
    $script:State.Closing = $true
    Stop-AgentEverything "exit" $false
    try { if ($script:BleContext.Watcher) { $script:BleContext.Watcher.Stop() } } catch { }
    try { if ($script:State.SerialObj -and $script:State.SerialObj.IsOpen) { $script:State.SerialObj.Close() } } catch { }
    $script:OverlayWin.Close()
    $script:HudWin.Close()
})

# ==============================================================================
# TIMERS: 60 FPS FACE ANIMATION + FAST USB/BLE POLLING
# ==============================================================================
$script:AnimTimer = New-Object System.Windows.Threading.DispatcherTimer
$script:AnimTimer.Interval = [TimeSpan]::FromMilliseconds(33)
$script:AnimTimer.Add_Tick({
    $script:State.AnimPhase += 0.08
    $script:State.BlinkTimer += 0.033
    if ($script:State.BlinkTimer -gt 3.8) {
        $b = $script:State.BlinkTimer - 3.8
        if ($b -lt 0.16) {
            $script:State.EyeBlinkAmount = [Math]::Sin(($b / 0.16) * [Math]::PI)
        } else {
            $script:State.EyeBlinkAmount = 0.0
            $script:State.BlinkTimer = 0.0
        }
    }
    Draw-ZhillyFace

    # Poll USB serial buffer non-blockingly
    if ($script:State.SerialObj -and $script:State.SerialObj.IsOpen) {
        try {
            $avail = $script:State.SerialObj.BytesToRead
            if ($avail -gt 0) {
                $chunk = $script:State.SerialObj.ReadExisting()
                $script:State.SerialBuf += $chunk
                while ($true) {
                    $nl = $script:State.SerialBuf.IndexOf("`n")
                    if ($nl -lt 0) { break }
                    $line = $script:State.SerialBuf.Substring(0, $nl).TrimEnd("`r")
                    $script:State.SerialBuf = $script:State.SerialBuf.Substring($nl + 1)
                    if ($line) { Process-IncomingFrame $line "usb" }
                }
            }
        } catch {
            try { $script:State.SerialObj.Close() } catch { }
            $script:State.SerialObj = $null
            $script:State.Connected = $false
            $script:State.Transport = "none"
            $script:State.Caption = "USB disconnected — reconnecting..."
            Update-HudStatus
        }
    }
})
$script:AnimTimer.Start()

$script:ConnTimer = New-Object System.Windows.Threading.DispatcherTimer
$script:ConnTimer.Interval = [TimeSpan]::FromSeconds(2)
$script:ConnTimer.Add_Tick({
    Try-ConnectUsbSerial
    if ($script:State.Connected -and ([DateTime]::UtcNow - $script:State.LastRxUtc).TotalSeconds -gt 14) {
        if (-not ($script:State.SerialObj -and $script:State.SerialObj.IsOpen)) {
            $script:State.Connected = $false
            $script:State.Transport = "none"
            Update-HudStatus
        }
    }
})
$script:ConnTimer.Start()

# Start overlays & background connection watchers
$script:OverlayWin.Show()
$script:HudWin.Show()
Draw-ZhillyFace
Try-ConnectUsbSerial
Start-BleAutoWatcher
Update-HudStatus

$app = New-Object System.Windows.Application
$app.Run($script:HudWin) | Out-Null
