using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace ZhillyNative
{
    public sealed class SerialBridge : IDisposable
    {
        private readonly AgentLogger _logger;
        private readonly AgentStateMachine _sm;
        private readonly CoordinateEngine _coord;
        private readonly ErrorWatcher _watcher;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };

        private SerialPort _port;
        private Thread _worker;
        private volatile bool _running;
        private string _activePortName = "";

        public SerialBridge(AgentLogger logger, AgentStateMachine sm, CoordinateEngine coord, ErrorWatcher watcher)
        {
            _logger = logger;
            _sm = sm;
            _coord = coord;
            _watcher = watcher;
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            _worker = new Thread(RunLoop) { IsBackground = true, Name = "ZhillySerialLoop" };
            _worker.Start();
        }

        public void Stop()
        {
            _running = false;
            ClosePort();
        }

        public void Dispose() { Stop(); }

        public void SendStateSync(AgentState state, string reason)
        {
            SendFrame(new Dictionary<string, object>
            {
                { "ev", "state_sync" },
                { "state", state.ToString() },
                { "reason", reason ?? "" }
            });
        }

        public void SendStop()
        {
            SendFrame(new Dictionary<string, object> { { "ev", "stop" } });
        }

        private void SendFrame(Dictionary<string, object> payload)
        {
            var p = _port;
            if (p == null || !p.IsOpen) return;
            try
            {
                string line = "@@ZHP:" + _json.Serialize(payload) + "\n";
                byte[] bytes = Encoding.UTF8.GetBytes(line);
                p.Write(bytes, 0, bytes.Length);
            }
            catch { }
        }

        private void ClosePort()
        {
            var p = _port;
            _port = null;
            if (p != null)
            {
                try { if (p.IsOpen) p.Close(); } catch { }
                try { p.Dispose(); } catch { }
            }
            _activePortName = "";
        }

        private void RunLoop()
        {
            var lineBuf = new StringBuilder(512);
            int lastHelloTick = 0;

            while (_running)
            {
                if (_port == null || !_port.IsOpen)
                {
                    TryOpenEspPort();
                    if (_port == null || !_port.IsOpen)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }
                    SendHello();
                    lastHelloTick = Environment.TickCount;
                }

                try
                {
                    if (unchecked(Environment.TickCount - lastHelloTick) > 6000)
                    {
                        SendHello();
                        lastHelloTick = Environment.TickCount;
                    }

                    string chunk = _port.ReadExisting();
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        foreach (char c in chunk)
                        {
                            if (c == '\r') continue;
                            if (c == '\n')
                            {
                                string line = lineBuf.ToString();
                                lineBuf.Clear();
                                int idx = line.IndexOf("@@ZHA:", StringComparison.Ordinal);
                                if (idx >= 0) HandleDeviceFrame(line.Substring(idx + 6));
                            }
                            else if (lineBuf.Length < 8192)
                            {
                                lineBuf.Append(c);
                            }
                        }
                    }
                    else
                    {
                        Thread.Sleep(20);
                    }
                }
                catch
                {
                    _logger.Log("SERIAL", "Disconnected from " + _activePortName);
                    ClosePort();
                    Thread.Sleep(1000);
                }
            }
        }

        private void TryOpenEspPort()
        {
            string[] names;
            try { names = SerialPort.GetPortNames(); } catch { return; }
            foreach (var name in names)
            {
                if (!_running) return;
                try
                {
                    var p = new SerialPort(name, 115200, Parity.None, 8, StopBits.One)
                    {
                        DtrEnable = false, // NEVER reset T-Embed when attaching!
                        RtsEnable = false,
                        ReadTimeout = 200,
                        WriteTimeout = 500,
                        Encoding = Encoding.UTF8
                    };
                    p.Open();
                    _port = p;
                    _activePortName = name;
                    _logger.Log("SERIAL", "Connected zero-web USB-Serial bridge on " + name);
                    return;
                }
                catch { }
            }
        }

        private void SendHello()
        {
            var vd = _coord.GetVirtualDesktopRect();
            uint dpi = _coord.GetDpiAtPoint(vd.CenterX, vd.CenterY);
            SendFrame(new Dictionary<string, object>
            {
                { "ev", "hello" },
                { "host", Environment.MachineName },
                { "screen", vd.W + "x" + vd.H },
                { "dpi", dpi + "(" + Math.Round(dpi / 96.0, 2) + "x)" }
            });
        }

        private void HandleDeviceFrame(string jsonBody)
        {
            Dictionary<string, object> doc;
            try { doc = _json.Deserialize<Dictionary<string, object>>(jsonBody); } catch { return; }
            if (doc == null || !doc.ContainsKey("ev")) return;

            string ev = Convert.ToString(doc["ev"]);
            if (ev == "state")
            {
                string st = doc.ContainsKey("state") ? Convert.ToString(doc["state"]) : "IDLE";
                string reason = doc.ContainsKey("reason") ? Convert.ToString(doc["reason"]) : "device";
                AgentState parsed;
                if (Enum.TryParse(st, true, out parsed))
                {
                    if (parsed == AgentState.ABORTED) _sm.CancelAndAbort(reason);
                    else _sm.Transition(parsed, reason);
                }
            }
            else if (ev == "rpc")
            {
                int id = doc.ContainsKey("id") ? Convert.ToInt32(doc["id"]) : 0;
                string cmd = doc.ContainsKey("cmd") ? Convert.ToString(doc["cmd"]) : "";
                var args = doc.ContainsKey("args") ? (doc["args"] as Dictionary<string, object>) : new Dictionary<string, object>();
                ThreadPool.QueueUserWorkItem(_ => HandleRpc(id, cmd, args ?? new Dictionary<string, object>()));
            }
        }

        private void HandleRpc(int id, string cmd, Dictionary<string, object> args)
        {
            bool keepActing = (cmd == "desktop" || cmd == "screen" || cmd == "code");
            try
            {
                _sm.Transition(AgentState.ACTING, cmd);
                var ct = _sm.CurrentToken;
                var rec = _watcher.CheckAndRecover(_sm, _coord, ct, 3);
                if (rec.AbortedDueToRetryCap)
                {
                    SendReply(id, false, null, "UNRECOVERABLE_ERROR_RETRY_CAP");
                    return;
                }

                object result = null;
                if (cmd == "screen") result = ExecuteScreen(args);
                else if (cmd == "desktop") result = ExecuteDesktop(args, ct);
                else if (cmd == "workflow")
                {
                    result = ExecutePersistentWorkflow(args, ct);
                    keepActing = false;
                }
                else if (cmd == "code") result = ExecuteCode(args);
                else throw new InvalidOperationException("Unknown cmd: " + cmd);

                SendReply(id, true, result, null);
                if (!keepActing && _sm.CurrentState == AgentState.ACTING)
                {
                    _sm.Transition(AgentState.DONE, cmd + "_completed");
                }
            }
            catch (OperationCanceledException)
            {
                _sm.CancelAndAbort("cancelled");
                SendReply(id, false, null, "ABORTED");
            }
            catch (Exception ex)
            {
                _logger.Log("RPC_ERROR", cmd + ": " + ex.Message);
                _sm.CancelAndAbort("exception:" + ex.Message);
                SendReply(id, false, null, ex.Message);
            }
        }

        private void SendReply(int id, bool ok, object data, string err)
        {
            var obj = new Dictionary<string, object> { { "ev", "reply" }, { "id", id }, { "ok", ok } };
            if (data != null) obj["result"] = data;
            if (!string.IsNullOrEmpty(err)) obj["error"] = err;
            SendFrame(obj);
        }

        private object ExecuteScreen(Dictionary<string, object> args)
        {
            string mode = GetStr(args, "mode");
            if (mode == "check_errors")
            {
                var r = _watcher.CheckAndRecover(_sm, _coord, _sm.CurrentToken, 3);
                return new Dictionary<string, object>
                {
                    { "error_found", r.ErrorFound },
                    { "cleared", r.Cleared },
                    { "aborted", r.AbortedDueToRetryCap },
                    { "attempt", r.Attempt }
                };
            }
            var vd = _coord.GetVirtualDesktopRect();
            IntPtr fg = CoordinateEngine.GetForegroundWindow();
            var m = _coord.GetWindowMetrics(fg);
            return new Dictionary<string, object>
            {
                { "virtual_desktop", vd.ToString() },
                { "foreground_title", m.Title },
                { "client_rect", m.ClientScreenRect.ToString() },
                { "titlebar_height", m.TitlebarHeight },
                { "dpi", m.MonitorDpi },
                { "scale", m.MonitorScale },
                { "windows", CoordinateEngine.ListVisibleWindows() }
            };
        }

        private object ExecuteDesktop(Dictionary<string, object> args, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            string action = GetStr(args, "action").ToLowerInvariant();
            string target = GetStr(args, "target");
            string text = GetStr(args, "text");
            string keys = GetStr(args, "keys");
            string label = GetStr(args, "label");
            int x = GetInt(args, "x", -1), y = GetInt(args, "y", -1);

            if (action == "open_app")
            {
                string path = ResolveApp(target);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return new Dictionary<string, object> { { "ok", true }, { "app", path } };
            }
            if (action == "click_target")
            {
                IntPtr fg = CoordinateEngine.GetForegroundWindow();
                var el = CoordinateEngine.FindElementInWindow(fg, string.IsNullOrEmpty(target) ? text : target);
                if (el == null) return new Dictionary<string, object> { { "ok", false }, { "error", "TARGET_NOT_FOUND" } };
                var cr = _coord.VerifiedClickElement(el, "left", 350, true);
                return new Dictionary<string, object>
                {
                    { "ok", cr.Ok },
                    { "inside_box", cr.InsideBoundingBox },
                    { "responded", cr.PostClickResponded },
                    { "detail", cr.PostClickReason },
                    { "phys", cr.PhysicalX + "," + cr.PhysicalY }
                };
            }
            if (action == "click" || action == "double_click" || action == "right_click")
            {
                string btn = action == "right_click" ? "right" : (action == "double_click" ? "double" : "left");
                var cr = _coord.ClickScreenPoint(x, y, false, label, btn);
                return new Dictionary<string, object> { { "ok", cr.Ok }, { "inside_box", cr.InsideBoundingBox }, { "responded", cr.PostClickResponded } };
            }
            if (action == "move")
            {
                _coord.MoveAbsolutePhysical(x, y, label, true);
                return new Dictionary<string, object> { { "ok", true } };
            }
            if (action == "type")
            {
                CoordinateEngine.TypeUnicode(text);
                return new Dictionary<string, object> { { "ok", true }, { "typed", text.Length } };
            }
            if (action == "hotkey")
            {
                return new Dictionary<string, object> { { "ok", CoordinateEngine.SendHotkey(string.IsNullOrEmpty(keys) ? target : keys) } };
            }
            if (action == "list_windows")
            {
                return new Dictionary<string, object> { { "windows", CoordinateEngine.ListVisibleWindows() } };
            }
            if (action == "focus_window")
            {
                var wins = CoordinateEngine.ListVisibleWindows();
                string q = target.ToLowerInvariant();
                foreach (var w in wins)
                {
                    if (Convert.ToString(w["title"]).ToLowerInvariant().Contains(q))
                    {
                        IntPtr h = new IntPtr(Convert.ToInt64(w["hwnd"]));
                        CoordinateEngine.ShowWindow(h, CoordinateEngine.SW_RESTORE);
                        CoordinateEngine.SetForegroundWindow(h);
                        return new Dictionary<string, object> { { "ok", true }, { "title", w["title"] } };
                    }
                }
                return new Dictionary<string, object> { { "ok", false }, { "error", "WINDOW_NOT_FOUND" } };
            }
            return new Dictionary<string, object> { { "ok", false }, { "error", "UNKNOWN_ACTION" } };
        }

        private object ExecutePersistentWorkflow(Dictionary<string, object> args, CancellationToken ct)
        {
            string stepsJson = GetStr(args, "steps_json");
            int timeoutMs = GetInt(args, "timeout_ms", 45000);
            var steps = _json.Deserialize<ArrayList>(stepsJson);
            if (steps == null || steps.Count == 0) return new Dictionary<string, object> { { "ok", false }, { "error", "EMPTY_WORKFLOW" } };

            var sw = Stopwatch.StartNew();
            int completed = 0, errorsRecovered = 0;
            try
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Workflow timed out at step " + (i + 1));

                    var pre = _watcher.CheckAndRecover(_sm, _coord, ct, 3);
                    if (pre.ErrorFound && pre.Cleared) errorsRecovered++;
                    if (pre.AbortedDueToRetryCap) return new Dictionary<string, object> { { "ok", false }, { "completed", completed }, { "aborted", true } };

                    var stepMap = steps[i] as Dictionary<string, object>;
                    if (stepMap == null) continue;
                    ExecuteDesktop(stepMap, ct);
                    completed++;

                    var post = _watcher.CheckAndRecover(_sm, _coord, ct, 3);
                    if (post.ErrorFound && post.Cleared) errorsRecovered++;
                    if (post.AbortedDueToRetryCap) return new Dictionary<string, object> { { "ok", false }, { "completed", completed }, { "aborted", true } };
                }
                return new Dictionary<string, object> { { "ok", true }, { "completed", completed }, { "total", steps.Count }, { "errors_recovered", errorsRecovered } };
            }
            finally
            {
                if (_sm.CurrentState == AgentState.ACTING || _sm.CurrentState == AgentState.RECOVERING)
                    _sm.Transition(AgentState.DONE, "workflow_finished");
            }
        }

        private object ExecuteCode(Dictionary<string, object> args)
        {
            string action = GetStr(args, "action").ToLowerInvariant();
            string path = GetStr(args, "path");
            string content = GetStr(args, "content");
            string title = GetStr(args, "title");
            if (action == "create_file" && !string.IsNullOrEmpty(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, content ?? "", Encoding.UTF8);
                return new Dictionary<string, object> { { "ok", true }, { "path", path } };
            }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string codeExe = Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe");
            if (File.Exists(codeExe)) Process.Start(new ProcessStartInfo(codeExe, string.IsNullOrEmpty(path) ? "" : ("\"" + path + "\"")) { UseShellExecute = true });
            return new Dictionary<string, object> { { "ok", true }, { "title", title }, { "vscode_found", File.Exists(codeExe) } };
        }

        private static string ResolveApp(string target)
        {
            string l = (target ?? "").Trim().ToLowerInvariant();
            if (l == "vscode" || l == "vs code" || l == "code" || l == "visual studio code")
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\Code.exe");
                if (File.Exists(p)) return p;
                return "code";
            }
            if (l == "notepad") return "notepad.exe";
            if (l == "calc" || l == "calculator") return "calc.exe";
            if (l == "explorer" || l == "files") return "explorer.exe";
            return target;
        }

        private static string GetStr(Dictionary<string, object> d, string k)
        {
            return (d != null && d.ContainsKey(k) && d[k] != null) ? Convert.ToString(d[k]) : "";
        }

        private static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            try { return Convert.ToInt32(d[k]); } catch { return def; }
        }
    }
}
