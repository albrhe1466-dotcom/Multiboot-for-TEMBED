using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace ZhillyNative
{
    public static class Program
    {
        private static NativeOverlayWindow _overlay;
        private static AgentStateMachine _sm;
        private static SerialBridge _bridge;
        private static AgentLogger _logger;
        private static CoordinateEngine.ConsoleCtrlDelegate _ctrlHandler;

        [STAThread]
        public static int Main(string[] args)
        {
            string dpiMode = CoordinateEngine.EnablePerMonitorDpiAwareness();

            string verifyLog = null;
            string forcedExitMarker = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--verify-all" && i + 1 < args.Length) verifyLog = args[++i];
                else if (args[i] == "--test-forced-exit" && i + 1 < args.Length) forcedExitMarker = args[++i];
            }

            _logger = new AgentLogger(verifyLog);
            _sm = new AgentStateMachine(_logger);
            var coord = new CoordinateEngine(_logger);
            var watcher = new ErrorWatcher(_logger);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            _overlay = new NativeOverlayWindow();
            _bridge = new SerialBridge(_logger, _sm, coord, watcher);

            // Wire state machine -> overlay visibility (HIDDEN in IDLE/ARMED/DONE/ABORTED!)
            _sm.OnStateChanged += (prev, next, reason) =>
            {
                if (app.Dispatcher != null && !app.Dispatcher.HasShutdownStarted)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (_overlay != null) _overlay.ApplyState(next, reason);
                    }));
                }
                if (_bridge != null && string.IsNullOrEmpty(verifyLog))
                {
                    _bridge.SendStateSync(next, reason);
                }
            };

            coord.OnVisualCursorEvent += (px, py, label, isClick) =>
            {
                if (app.Dispatcher != null && !app.Dispatcher.HasShutdownStarted)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (_overlay != null) _overlay.MoveCursorPhysical(px, py, label, isClick);
                    }));
                }
            };

            _overlay.StopHotkeyPressed += () =>
            {
                _sm.CancelAndAbort("hotkey_ctrl_alt_q");
                if (_bridge != null) _bridge.SendStop();
            };

            // Guaranteed cleanup on SIGINT/SIGTERM/Ctrl+C/Crash/Exit
            _ctrlHandler = ctrlType =>
            {
                SafeTeardown("console_ctrl_" + ctrlType);
                return false;
            };
            CoordinateEngine.SetConsoleCtrlHandler(_ctrlHandler, true);
            AppDomain.CurrentDomain.ProcessExit += (s, e) => SafeTeardown("process_exit");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => SafeTeardown("unhandled_exception");
            app.DispatcherUnhandledException += (s, e) =>
            {
                SafeTeardown("dispatcher_unhandled_exception");
                e.Handled = true;
                app.Shutdown(1);
            };

            if (!string.IsNullOrEmpty(forcedExitMarker))
            {
                try
                {
                    _sm.Transition(AgentState.ACTING, "forced_exit_test");
                    _overlay.ApplyState(AgentState.ACTING, "forced_exit_test");
                    if (!_overlay.IsOverlayCurrentlyVisible) return 2;
                    // Simulate forced exit path — finally MUST tear down cleanly
                    throw new InvalidOperationException("Simulated crash for lifecycle teardown test");
                }
                catch
                {
                    return 0;
                }
                finally
                {
                    SafeTeardown("finally_block");
                    File.WriteAllText(forcedExitMarker, "TEARDOWN_OK overlayVisible=" + _overlay.IsOverlayCurrentlyVisible);
                }
            }

            if (!string.IsNullOrEmpty(verifyLog))
            {
                int exitCode = 1;
                try
                {
                    exitCode = VerificationSuite.RunAll(verifyLog, _overlay, _sm, coord, watcher, _logger);
                }
                finally
                {
                    SafeTeardown("verify_complete");
                }
                return exitCode;
            }

            // Normal runtime: strictly IDLE (overlay & cursor 100% hidden!), ZERO open ports, ZERO browser!
            _logger.Log("STARTUP", "ZhillyNative v1.1.9 started in IDLE (overlay=HIDDEN, ports=0, web=NONE, dpi=" + dpiMode + ")");
            bool createdNew;
            using (var mutex = new Mutex(true, "Global\\ZhillyNativeV119Mutex", out createdNew))
            {
                if (!createdNew) return 0;
                try
                {
                    _bridge.Start();
                    app.Run();
                }
                finally
                {
                    SafeTeardown("main_finally");
                }
            }
            return 0;
        }

        private static void SafeTeardown(string reason)
        {
            try { if (_bridge != null) _bridge.Stop(); } catch { }
            try { if (_sm != null && _sm.IsOverlayActiveState) _sm.CancelAndAbort(reason); } catch { }
            try { if (_overlay != null) _overlay.TeardownImmediate(); } catch { }
        }
    }
}
