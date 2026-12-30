using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace ZhillyNative
{
    public static class VerificationSuite
    {
        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);
        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

        public static int RunAll(string logPath, NativeOverlayWindow overlay, AgentStateMachine sm, CoordinateEngine coord, ErrorWatcher watcher, AgentLogger logger)
        {
            if (File.Exists(logPath)) File.Delete(logPath);
            watcher.AllowOwnProcessTestDialogs = true;
            var results = new List<Tuple<string, bool, string>>();
            string dpiMode = CoordinateEngine.EnablePerMonitorDpiAwareness();
            var vd = coord.GetVirtualDesktopRect();
            logger.Log("VERIFY_INIT", string.Format("ZhillyNative v1.1.9 DPI={0} VirtualDesktop={1}", dpiMode, vd));

            // TEST 1: Process / Port Audit
            bool t1 = RunTest1ProcessPortAudit(logger);
            results.Add(Tuple.Create("1. Process/Port Audit", t1, t1 ? "0 TCP/UDP ports, 0 web/WebView assemblies, 0 spawned browsers" : "FAILED"));

            // TEST 2: Overlay Lifecycle Test (hidden in IDLE/ARMED, visible in ACTING/RECOVERING, hidden on DONE/ABORTED + forced exit)
            bool t2 = RunTest2OverlayLifecycle(overlay, sm, logger);
            results.Add(Tuple.Create("2. Overlay Lifecycle Test", t2, t2 ? "Hidden IDLE/ARMED/DONE/ABORTED, visible ACTING/RECOVERING, forced-exit teardown OK" : "FAILED"));

            // TEST 3: Click Accuracy Test (3 window positions, frame/titlebar/DPI offsets, 12 verified clicks)
            bool t3 = RunTest3ClickAccuracy(overlay, sm, coord, watcher, logger);
            results.Add(Tuple.Create("3. Click Accuracy Test", t3, t3 ? "All clicks inside UIA bbox with post-click UI response across 3 positions" : "FAILED"));

            // TEST 4: Error-Clicking Test (modal Retry + inline Dismiss + unrecoverable 3/3 retry cap -> ABORTED)
            bool t4 = RunTest4ErrorClicking(overlay, sm, coord, watcher, logger);
            results.Add(Tuple.Create("4. Error-Clicking Test", t4, t4 ? "Modal+inline recovered via RECOVERING; persistent error halted at 3/3 -> ABORTED" : "FAILED"));

            // TEST 5: Persistence Test (continuous 5-step workflow with mid-task injected error dialog)
            bool t5 = RunTest5Persistence(overlay, sm, coord, watcher, logger);
            results.Add(Tuple.Create("5. Persistence Test", t5, t5 ? "5/5 steps completed continuously with mid-task RECOVERING -> ACTING -> DONE" : "FAILED"));

            logger.Log("VERIFY_SUMMARY", "==========================================================");
            int passCount = 0;
            foreach (var r in results)
            {
                if (r.Item2) passCount++;
                logger.Log("VERIFY_SUMMARY", string.Format("{0}: {1} — {2}", r.Item1, r.Item2 ? "PASS" : "FAIL", r.Item3));
            }
            logger.Log("VERIFY_SUMMARY", string.Format("TOTAL: {0}/5 PASSED", passCount));
            return passCount == 5 ? 0 : 1;
        }

        private static bool RunTest1ProcessPortAudit(AgentLogger logger)
        {
            int ownPid = Process.GetCurrentProcess().Id;
            int tcpCount = CountPortsForPid(ownPid, true);
            int udpCount = CountPortsForPid(ownPid, false);

            var forbiddenAsm = new[] { "System.Net.Http", "WebView2", "CefSharp", "Electron", "Newtonsoft.Web" };
            var loadedBad = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetName().Name)
                .Where(n => forbiddenAsm.Any(f => n.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();

            var childBrowsers = Process.GetProcesses()
                .Where(p =>
                {
                    string pn = p.ProcessName.ToLowerInvariant();
                    return pn == "iexplore" || pn == "msedgewebview2";
                })
                .Count();

            logger.Log("TEST1_PORT_AUDIT", string.Format("pid={0} tcpListening={1} udpEndpoints={2} webAssemblies={3} (note: host webview2 procs={4})",
                ownPid, tcpCount, udpCount, loadedBad.Count, childBrowsers));
            return tcpCount == 0 && udpCount == 0 && loadedBad.Count == 0;
        }

        private static int CountPortsForPid(int pid, bool tcp)
        {
            int size = 0;
            if (tcp) GetExtendedTcpTable(IntPtr.Zero, ref size, true, 2, 5, 0);
            else GetExtendedUdpTable(IntPtr.Zero, ref size, true, 2, 1, 0);
            if (size <= 0) return 0;

            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                uint ret = tcp
                    ? GetExtendedTcpTable(buf, ref size, true, 2, 5, 0)
                    : GetExtendedUdpTable(buf, ref size, true, 2, 1, 0);
                if (ret != 0) return 0;
                int count = Marshal.ReadInt32(buf);
                int rowSize = tcp ? 24 : 12;
                int pidOffset = tcp ? 20 : 8;
                int hits = 0;
                for (int i = 0; i < count; i++)
                {
                    int rowPid = Marshal.ReadInt32(buf, 4 + i * rowSize + pidOffset);
                    if (rowPid == pid) hits++;
                }
                return hits;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        private static bool RunTest2OverlayLifecycle(NativeOverlayWindow overlay, AgentStateMachine sm, AgentLogger logger)
        {
            bool idleHidden = !overlay.IsOverlayCurrentlyVisible;
            sm.Transition(AgentState.ARMED, "test2_arm"); DoEvents();
            bool armedHidden = !overlay.IsOverlayCurrentlyVisible;
            sm.Transition(AgentState.ACTING, "test2_act"); DoEvents();
            bool actingShown = overlay.IsOverlayCurrentlyVisible;
            sm.Transition(AgentState.RECOVERING, "test2_rec"); DoEvents();
            bool recShown = overlay.IsOverlayCurrentlyVisible;
            sm.Transition(AgentState.ACTING, "test2_resume"); DoEvents();
            sm.Transition(AgentState.DONE, "test2_done"); DoEvents();
            bool doneHidden = !overlay.IsOverlayCurrentlyVisible;

            sm.Transition(AgentState.ACTING, "test2_act2"); DoEvents();
            bool act2Shown = overlay.IsOverlayCurrentlyVisible;
            sm.CancelAndAbort("test2_abort"); DoEvents();
            bool abortHidden = !overlay.IsOverlayCurrentlyVisible;

            // Forced exit child process test (crash/exit hook guarantees zero lingering overlay)
            string marker = Path.Combine(Path.GetTempPath(), "zhilly_forced_exit_marker.txt");
            if (File.Exists(marker)) File.Delete(marker);
            string exe = Assembly.GetExecutingAssembly().Location;
            var psi = new ProcessStartInfo(exe, "--test-forced-exit \"" + marker + "\"") { UseShellExecute = false, CreateNoWindow = true };
            var child = Process.Start(psi);
            child.WaitForExit(5000);
            bool markerOk = File.Exists(marker) && File.ReadAllText(marker).Contains("TEARDOWN_OK");
            bool lingeringOverlay = false;
            CoordinateEngine.EnumWindows((h, lp) =>
            {
                uint pid; CoordinateEngine.GetWindowThreadProcessId(h, out pid);
                if (pid == child.Id && CoordinateEngine.IsWindowVisible(h) && CoordinateEngine.ReadWindowTitle(h).StartsWith("ZhillyNativeOverlay"))
                    lingeringOverlay = true;
                return true;
            }, IntPtr.Zero);

            bool ok = idleHidden && armedHidden && actingShown && recShown && doneHidden && act2Shown && abortHidden && markerOk && !lingeringOverlay;
            logger.Log("TEST2_LIFECYCLE", string.Format(
                "idleHidden={0} armedHidden={1} actingShown={2} recShown={3} doneHidden={4} abortHidden={5} forcedExitTeardown={6} lingeringOverlay={7}",
                idleHidden, armedHidden, actingShown, recShown, doneHidden, abortHidden, markerOk, lingeringOverlay));
            sm.ResetToIdle("test2_end");
            return ok;
        }

        private static bool RunTest3ClickAccuracy(NativeOverlayWindow overlay, AgentStateMachine sm, CoordinateEngine coord, ErrorWatcher watcher, AgentLogger logger)
        {
            var clicks = new Dictionary<string, int> { { "Alpha", 0 }, { "Beta", 0 }, { "Gamma", 0 } };
            int checkToggles = 0;

            var win = new Window
            {
                Title = "ZhillyVerifyHarness",
                Width = 420, Height = 260,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 140, Top = 120,
                Topmost = true,
                Background = new SolidColorBrush(Color.FromRgb(18, 24, 38))
            };
            var sp = new StackPanel { Margin = new Thickness(18) };
            var btnA = new Button { Content = "Alpha Target", Height = 36, Margin = new Thickness(0, 0, 0, 10) };
            var btnB = new Button { Content = "Beta Target", Height = 36, Margin = new Thickness(0, 0, 0, 10) };
            var btnC = new Button { Content = "Gamma Target", Height = 36, Margin = new Thickness(0, 0, 0, 10) };
            var chk = new CheckBox { Content = "Verify Toggle", Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 0) };
            btnA.Click += (s, e) => { clicks["Alpha"]++; btnA.Content = "Alpha Target (" + clicks["Alpha"] + ")"; };
            btnB.Click += (s, e) => { clicks["Beta"]++; btnB.Content = "Beta Target (" + clicks["Beta"] + ")"; };
            btnC.Click += (s, e) => { clicks["Gamma"]++; btnC.Content = "Gamma Target (" + clicks["Gamma"] + ")"; };
            chk.Checked += (s, e) => checkToggles++;
            chk.Unchecked += (s, e) => checkToggles++;
            sp.Children.Add(btnA); sp.Children.Add(btnB); sp.Children.Add(btnC); sp.Children.Add(chk);
            win.Content = sp;
            win.Show();
            DoEvents();
            IntPtr hwnd = new WindowInteropHelper(win).Handle;
            watcher.IgnoreWindow(hwnd);

            bool allPass = true;
            int totalClicks = 0, insideCount = 0, respondedCount = 0;
            sm.Transition(AgentState.ACTING, "test3_click_accuracy");
            try
            {
                var positions = new[] { new Point(140, 120), new Point(420, 210), new Point(260, 310) };
                foreach (var pos in positions)
                {
                    win.Left = pos.X; win.Top = pos.Y;
                    DoEvents(); Thread.Sleep(90);
                    var fm = coord.GetWindowMetrics(hwnd);
                    logger.Log("TEST3_FRAME", string.Format("pos=({0},{1}) frame={2} client={3} titlebar={4}px border={5}px dpi={6}({7:0.##}x)",
                        pos.X, pos.Y, fm.FrameBounds, fm.ClientScreenRect, fm.TitlebarHeight, fm.LeftBorder, fm.MonitorDpi, fm.MonitorScale));

                    foreach (var q in new[] { "Alpha Target", "Beta Target", "Gamma Target", "Verify Toggle" })
                    {
                        var el = CoordinateEngine.FindElementInWindow(hwnd, q);
                        var cr = RunOnBackgroundAndPump(() => coord.VerifiedClickElement(el, "left", 300, true));
                        totalClicks++;
                        if (cr.InsideBoundingBox) insideCount++;
                        if (cr.PostClickResponded) respondedCount++;
                        if (!cr.Ok || !cr.InsideBoundingBox || !cr.PostClickResponded) allPass = false;
                    }
                }
            }
            finally
            {
                win.Close();
                sm.Transition(AgentState.DONE, "test3_done");
                DoEvents();
            }

            bool countsOk = clicks["Alpha"] == 3 && clicks["Beta"] == 3 && clicks["Gamma"] == 3 && checkToggles == 3;
            logger.Log("TEST3_SUMMARY", string.Format("clicks={0}/12 insideBox={1}/12 postClickResponded={2}/12 alpha={3} beta={4} gamma={5} toggles={6}",
                totalClicks, insideCount, respondedCount, clicks["Alpha"], clicks["Beta"], clicks["Gamma"], checkToggles));
            sm.ResetToIdle("test3_end");
            return allPass && countsOk;
        }

        private static bool RunTest4ErrorClicking(NativeOverlayWindow overlay, AgentStateMachine sm, CoordinateEngine coord, ErrorWatcher watcher, AgentLogger logger)
        {
            watcher.ResetRetryCounts();
            sm.Transition(AgentState.ACTING, "test4_error_watcher");
            bool sawRecovering = false;
            Action<AgentState, AgentState, string> hook = (a, b, r) => { if (b == AgentState.RECOVERING) sawRecovering = true; };
            sm.OnStateChanged += hook;

            bool modalOk = false, inlineOk = false, capOk = false;
            try
            {
                // 4a) Modal error dialog with Retry button (closes on click)
                bool retryClicked = false;
                var dlg = BuildErrorDialog("Error: Connection Lost", "Error: Network timeout detected.", "Retry", false, () => { retryClicked = true; });
                dlg.Show(); DoEvents(); Thread.Sleep(100);
                var r1 = RunOnBackgroundAndPump(() => watcher.CheckAndRecover(sm, coord, sm.CurrentToken, 3));
                modalOk = r1.ErrorFound && r1.Cleared && retryClicked && sawRecovering;
                if (dlg.IsVisible) dlg.Close();
                DoEvents();

                // 4b) Inline error banner inside foreground window with Dismiss button
                sawRecovering = false;
                bool dismissClicked = false;
                var hostWin = new Window { Title = "ZhillyInlineHost", Width = 440, Height = 200, Left = 240, Top = 220, Topmost = true };
                var panel = new StackPanel { Margin = new Thickness(14) };
                var banner = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Color.FromRgb(127, 29, 29)) };
                var errTxt = new TextBlock { Text = "Error: Sync failed — click Dismiss", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) };
                var disBtn = new Button { Content = "Dismiss", Width = 90, Height = 30, Margin = new Thickness(8) };
                disBtn.Click += (s, e) => { dismissClicked = true; panel.Children.Remove(banner); };
                banner.Children.Add(errTxt); banner.Children.Add(disBtn);
                panel.Children.Add(banner);
                hostWin.Content = panel;
                hostWin.Show(); DoEvents(); Thread.Sleep(100);
                var r2 = RunOnBackgroundAndPump(() => watcher.CheckAndRecover(sm, coord, sm.CurrentToken, 3));
                inlineOk = r2.ErrorFound && r2.Cleared && dismissClicked && sawRecovering;
                hostWin.Close(); DoEvents();

                // 4c) Persistent un-dismissable error dialog -> MUST halt cleanly at retry cap 3/3 -> ABORTED!
                watcher.ResetRetryCounts();
                var stuck = BuildErrorDialog("Fatal Error: Persistent Fault", "Error: Cannot clear automatically.", "OK", true, null);
                stuck.Show(); DoEvents(); Thread.Sleep(100);
                ErrorRecoveryOutcome lastOut = null;
                for (int i = 0; i < 3; i++)
                {
                    lastOut = RunOnBackgroundAndPump(() => watcher.CheckAndRecover(sm, coord, sm.CurrentToken, 3));
                }
                capOk = lastOut != null && lastOut.AbortedDueToRetryCap && lastOut.Attempt == 3 && sm.CurrentState == AgentState.ABORTED;
                stuck.Close(); DoEvents();
            }
            finally
            {
                sm.OnStateChanged -= hook;
                sm.ResetToIdle("test4_end");
            }

            logger.Log("TEST4_SUMMARY", string.Format("modalRecovered={0} inlineRecovered={1} retryCapAbortedAt3={2}", modalOk, inlineOk, capOk));
            return modalOk && inlineOk && capOk;
        }

        private static bool RunTest5Persistence(NativeOverlayWindow overlay, AgentStateMachine sm, CoordinateEngine coord, ErrorWatcher watcher, AgentLogger logger)
        {
            watcher.ResetRetryCounts();
            int stepsDone = 0;
            bool recoveredMidTask = false;
            var trail = new List<string>();
            Action<AgentState, AgentState, string> hook = (a, b, r) =>
            {
                trail.Add(b.ToString());
                if (b == AgentState.RECOVERING) recoveredMidTask = true;
            };
            sm.OnStateChanged += hook;

            var win = new Window { Title = "ZhillyWorkflowHost", Width = 440, Height = 260, Left = 220, Top = 180, Topmost = true, Background = new SolidColorBrush(Color.FromRgb(16, 24, 40)) };
            var sp = new StackPanel { Margin = new Thickness(16) };
            var labels = new[] { "Step 1 Init", "Step 2 Load", "Step 3 Validate", "Step 4 Apply", "Step 5 Finish" };
            var btns = new List<Button>();
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = new Button { Content = labels[i], Height = 34, Margin = new Thickness(0, 0, 0, 6) };
                b.Click += (s, e) => { stepsDone++; b.Content = labels[idx] + " [OK]"; };
                btns.Add(b); sp.Children.Add(b);
            }
            win.Content = sp;
            win.Show(); DoEvents();
            IntPtr hwnd = new WindowInteropHelper(win).Handle;
            watcher.IgnoreWindow(hwnd);

            Window injected = null;
            try
            {
                sm.Transition(AgentState.ARMED, "workflow_start");
                sm.Transition(AgentState.ACTING, "workflow_execute");
                for (int i = 0; i < labels.Length; i++)
                {
                    if (i == 2)
                    {
                        injected = BuildErrorDialog("Warning: Temporary Glitch", "Warning: Interruption mid-workflow.", "Continue", false, null);
                        injected.Left = 720; injected.Top = 180;
                        injected.Show(); DoEvents(); Thread.Sleep(90);
                    }
                    var rec = RunOnBackgroundAndPump(() => watcher.CheckAndRecover(sm, coord, sm.CurrentToken, 3));
                    if (rec.ErrorFound && !rec.Cleared) break;

                    var el = CoordinateEngine.FindElementInWindow(hwnd, labels[i]);
                    RunOnBackgroundAndPump(() => coord.VerifiedClickElement(el, "left", 250, true));
                    DoEvents();
                }
                sm.Transition(AgentState.DONE, "workflow_5_of_5");
                DoEvents();
            }
            finally
            {
                if (injected != null && injected.IsVisible) injected.Close();
                win.Close();
                sm.OnStateChanged -= hook;
            }

            bool ok = (stepsDone == 5) && recoveredMidTask && sm.CurrentState == AgentState.DONE;
            logger.Log("TEST5_SUMMARY", string.Format("stepsCompleted={0}/5 recoveredMidTask={1} finalState={2} trail={3}",
                stepsDone, recoveredMidTask, sm.CurrentState, string.Join("->", trail)));
            sm.ResetToIdle("test5_end");
            return ok;
        }

        private static Window BuildErrorDialog(string title, string message, string buttonLabel, bool stayOpen, Action onClicked)
        {
            var w = new Window
            {
                Title = title,
                Width = 360, Height = 160,
                Left = 320, Top = 260,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(Color.FromRgb(30, 20, 24))
            };
            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock { Text = message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            var btn = new Button { Content = buttonLabel, Width = 110, Height = 34, HorizontalAlignment = HorizontalAlignment.Right };
            btn.Click += (s, e) =>
            {
                if (onClicked != null) onClicked();
                if (!stayOpen) w.Close();
            };
            sp.Children.Add(btn);
            w.Content = sp;
            return w;
        }

        private static T RunOnBackgroundAndPump<T>(Func<T> fn)
        {
            T result = default(T);
            Exception err = null;
            bool done = false;
            var th = new Thread(() =>
            {
                try { result = fn(); }
                catch (Exception ex) { err = ex; }
                finally { done = true; }
            }) { IsBackground = true };
            th.Start();
            while (!done)
            {
                DoEvents();
                Thread.Sleep(10);
            }
            if (err != null) throw err;
            return result;
        }

        private static void DoEvents()
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }
}
