using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;

namespace ZhillyAgent
{
    public static class Program
    {
        private const int UDP_PORT = 47779;
        private static Mutex _singleMutex;
        private static volatile bool _running = true;
        private static volatile string _deviceUrl = "";
        private static volatile string _visionUrl = "";
        private static volatile string _visionToken = "";
        private static volatile bool _agentActive = false;
        private static volatile bool _previewOn = false;
        private static volatile int _lastContactTick = 0;
        private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        private static AuraOverlayWindow _overlay;
        private static ZhillyHudWindow _hud;
        private static readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        private static string GetSavedUrlPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Zhilly");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "device_url.txt");
        }

        [STAThread]
        public static int Main(string[] args)
        {
            NativeDesktop.SetProcessDPIAware();

            bool smokeTest = false;
            string manualUrl = "";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--smoke-test") smokeTest = true;
                else if (args[i] == "--url" && i + 1 < args.Length) manualUrl = args[++i].TrimEnd('/');
            }

            if (smokeTest)
            {
                return RunSmokeTest();
            }

            bool createdNew;
            _singleMutex = new Mutex(true, "Global\\ZhillyAgentV117Mutex", out createdNew);
            if (!createdNew) return 0;

            if (!string.IsNullOrWhiteSpace(manualUrl))
            {
                _deviceUrl = manualUrl;
            }
            else
            {
                try
                {
                    string path = GetSavedUrlPath();
                    if (File.Exists(path))
                    {
                        string saved = File.ReadAllText(path).Trim().TrimEnd('/');
                        if (saved.StartsWith("http://")) _deviceUrl = saved;
                    }
                }
                catch { }
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            _overlay = new AuraOverlayWindow();
            _hud = new ZhillyHudWindow();

            _hud.PermissionClicked += allow =>
            {
                if (allow)
                {
                    _agentActive = true;
                    _overlay.SetOverlayActive(true, "Starting Agent Mode...");
                    _hud.SetEmotion("working");
                    _hud.SetStep("Permission granted — ready!");
                }
                else
                {
                    _agentActive = false;
                    _previewOn = false;
                    _overlay.SetOverlayActive(false, "Stopped");
                    _hud.SetPreviewState(false);
                    _hud.SetEmotion("idle");
                    _hud.SetStep("Permission denied.");
                }
                PostEventAsync(new Dictionary<string, object> { { "ev", "perm_reply" }, { "allow", allow } });
            };

            _hud.StopClicked += () =>
            {
                _agentActive = false;
                _previewOn = false;
                _overlay.SetOverlayActive(false, "Stopped");
                _hud.SetPreviewState(false);
                _hud.SetEmotion("idle");
                _hud.SetStep("Stopped (Ctrl+Alt+Q).");
                PostEventAsync(new Dictionary<string, object> { { "ev", "stop" } });
            };

            _hud.PreviewAuraClicked += () =>
            {
                _previewOn = !_previewOn;
                _hud.SetPreviewState(_previewOn);
                if (_previewOn)
                {
                    _overlay.SetOverlayActive(true, "Aura & Cursor Preview Active");
                    _hud.SetEmotion("working");
                    _hud.SetStep("Showing blue corner aura + black rounded cursor.");
                    double cx = SystemParameters.PrimaryScreenWidth * 0.52;
                    double cy = SystemParameters.PrimaryScreenHeight * 0.45;
                    _overlay.MoveCursorTo(cx, cy, "Zhilly Cursor Ready", 280, false);
                    _overlay.SpawnRipple(cx, cy, false);
                }
                else if (!_agentActive)
                {
                    _overlay.SetOverlayActive(false, "Ready");
                    _hud.SetEmotion("idle");
                    _hud.SetStep("Preview closed. Waiting for voice command.");
                }
            };

            _hud.Show();

            var udpThread = new Thread(UdpDiscoveryLoop) { IsBackground = true };
            udpThread.Start();

            var pollThread = new Thread(PollLoop) { IsBackground = true };
            pollThread.Start();

            app.Exit += (s, e) => { _running = false; };
            app.Run();
            _running = false;
            try { _singleMutex.ReleaseMutex(); } catch { }
            return 0;
        }

        private static int RunSmokeTest()
        {
            string outFile = Path.Combine(Path.GetTempPath(), "zhilly_smoke.txt");
            try
            {
                var app = new Application();
                var ov = new AuraOverlayWindow();
                var hud = new ZhillyHudWindow();
                ov.SetOverlayActive(true, "Smoke Test");
                ov.MoveCursorTo(400, 300, "Smoke Move", 80, false);
                ov.SpawnRipple(400, 300, false);
                ov.SetOverlayActive(false, "Done");
                ov.Close();
                hud.Close();

                string fileName;
                int lines;
                string code = NativeDesktop.GenerateProjectCode("futuristic_ai_2027", "Zhilly Test 2027", "Animated AI", 500, out fileName, out lines);
                bool hasCode = !string.IsNullOrEmpty(code) && lines >= 500 && fileName == "index.html";
                int wins = NativeDesktop.ListWindows().Count;
                bool ok = hasCode;
                string msg = string.Format("SMOKE_TEST_{0} lines={1} file={2} windows={3} vscode={4}",
                    ok ? "OK" : "FAIL", lines, fileName, wins, NativeDesktop.FindVsCodePath() != null ? "found" : "missing");
                File.WriteAllText(outFile, msg + Environment.NewLine, Encoding.UTF8);
                return ok ? 0 : 2;
            }
            catch (Exception ex)
            {
                File.WriteAllText(outFile, "SMOKE_TEST_FAIL error=" + ex.ToString(), Encoding.UTF8);
                return 3;
            }
        }

        private static void UdpDiscoveryLoop()
        {
            while (_running)
            {
                try
                {
                    using (var udp = new UdpClient())
                    {
                        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        udp.Client.Bind(new IPEndPoint(IPAddress.Any, UDP_PORT));
                        udp.Client.ReceiveTimeout = 2000;
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        while (_running)
                        {
                            try
                            {
                                byte[] data = udp.Receive(ref ep);
                                string txt = Encoding.UTF8.GetString(data);
                                var map = _json.Deserialize<Dictionary<string, object>>(txt);
                                if (map != null && map.ContainsKey("zhilly") && map.ContainsKey("ip"))
                                {
                                    string ip = Convert.ToString(map["ip"]);
                                    int port = map.ContainsKey("port") ? Convert.ToInt32(map["port"]) : 8765;
                                    string lang = map.ContainsKey("lang") ? Convert.ToString(map["lang"]) : "en-US";
                                    if (!string.IsNullOrWhiteSpace(ip))
                                    {
                                        string nextUrl = "http://" + ip + ":" + port;
                                        if (_deviceUrl != nextUrl)
                                        {
                                            _deviceUrl = nextUrl;
                                            try { File.WriteAllText(GetSavedUrlPath(), nextUrl); } catch { }
                                            SendHello(lang);
                                        }
                                        else if (unchecked(Environment.TickCount - _lastContactTick) > 6000)
                                        {
                                            SendHello(lang);
                                        }
                                    }
                                }
                            }
                            catch (SocketException) { }
                        }
                    }
                }
                catch
                {
                    Thread.Sleep(1500);
                }
            }
        }

        private static void SendHello(string lang)
        {
            var sz = NativeDesktop.GetPrimaryScreenSize();
            PostEventAsync(new Dictionary<string, object>
            {
                { "ev", "hello" },
                { "host", Environment.MachineName },
                { "screen", sz.Width + "x" + sz.Height },
                { "version", "1.1.7" },
                { "lang", lang ?? "en-US" }
            });
        }

        private static void PostEventAsync(Dictionary<string, object> payload)
        {
            string url = _deviceUrl;
            if (string.IsNullOrWhiteSpace(url)) return;
            Task.Run(() =>
            {
                try
                {
                    string body = _json.Serialize(payload);
                    var content = new StringContent(body, Encoding.UTF8, "application/json");
                    _http.PostAsync(url + "/event", content).Wait(2500);
                }
                catch { }
            });
        }

        private static void PostReply(int id, bool ok, object data, string error)
        {
            string url = _deviceUrl;
            if (string.IsNullOrWhiteSpace(url)) return;
            try
            {
                var obj = new Dictionary<string, object> { { "id", id }, { "ok", ok } };
                if (data != null) obj["result"] = data;
                if (!string.IsNullOrEmpty(error)) obj["error"] = error;
                string body = _json.Serialize(obj);
                if (body.Length > 6000) body = body.Substring(0, 5990) + "\"}";
                var content = new StringContent(body, Encoding.UTF8, "application/json");
                _http.PostAsync(url + "/reply", content).Wait(4000);
            }
            catch { }
        }

        private static void PollLoop()
        {
            bool helloSentForUrl = false;
            string lastHelloUrl = "";
            while (_running)
            {
                string url = _deviceUrl;
                if (string.IsNullOrWhiteSpace(url))
                {
                    DispatchUi(() => _hud.SetConnection(false, "Searching for T-Embed on Wi-Fi...", null));
                    Thread.Sleep(500);
                    continue;
                }

                try
                {
                    var resp = _http.GetAsync(url + "/poll").Result;
                    if (!resp.IsSuccessStatusCode) throw new Exception("HTTP " + (int)resp.StatusCode);
                    string body = resp.Content.ReadAsStringAsync().Result;
                    _lastContactTick = Environment.TickCount;

                    if (lastHelloUrl != url || !helloSentForUrl)
                    {
                        lastHelloUrl = url;
                        helloSentForUrl = true;
                        SendHello(null);
                    }

                    var ipOnly = url.Replace("http://", "");
                    DispatchUi(() => _hud.SetConnection(true, "Connected · " + ipOnly, null));

                    var doc = _json.Deserialize<Dictionary<string, object>>(body);
                    if (doc != null)
                    {
                        if (doc.ContainsKey("events") && doc["events"] is System.Collections.ArrayList)
                        {
                            var evs = (System.Collections.ArrayList)doc["events"];
                            foreach (var item in evs)
                            {
                                var evMap = item as Dictionary<string, object>;
                                if (evMap != null) HandleDeviceEvent(evMap);
                            }
                        }
                        if (doc.ContainsKey("rpc") && doc["rpc"] is Dictionary<string, object>)
                        {
                            var rpc = (Dictionary<string, object>)doc["rpc"];
                            Task.Run(() => HandleRpc(rpc));
                        }
                    }
                    Thread.Sleep(_agentActive ? 120 : 320);
                }
                catch
                {
                    helloSentForUrl = false;
                    DispatchUi(() => _hud.SetConnection(false, "Waiting for T-Embed (" + url.Replace("http://", "") + ")...", null));
                    Thread.Sleep(900);
                }
            }
        }

        private static void HandleDeviceEvent(Dictionary<string, object> ev)
        {
            string name = GetStr(ev, "ev");
            string lang = GetStr(ev, "lang");
            if (name == "vision_cfg")
            {
                _visionUrl = GetStr(ev, "url");
                _visionToken = GetStr(ev, "token");
            }
            else if (name == "mood")
            {
                string emotion = GetStr(ev, "emotion");
                string text = GetStr(ev, "text");
                DispatchUi(() =>
                {
                    _hud.SetEmotion(emotion);
                    _hud.SetConnection(true, "Connected · " + _deviceUrl.Replace("http://", ""), lang);
                    if (!string.IsNullOrWhiteSpace(text)) _hud.SetStep(text);
                });
            }
            else if (name == "perm_req")
            {
                string task = GetStr(ev, "task");
                string prompt = GetStr(ev, "prompt");
                DispatchUi(() =>
                {
                    _hud.SetConnection(true, "Connected · " + _deviceUrl.Replace("http://", ""), lang);
                    _hud.ShowPermissionCard(task, prompt);
                    _hud.SetStep("Awaiting your permission (Yes / No)...");
                });
            }
            else if (name == "agent_mode")
            {
                bool active = ev.ContainsKey("active") && Convert.ToBoolean(ev["active"]);
                string task = GetStr(ev, "task");
                _agentActive = active;
                DispatchUi(() =>
                {
                    _hud.HidePermissionCard();
                    if (active)
                    {
                        _overlay.SetOverlayActive(true, string.IsNullOrWhiteSpace(task) ? "Agent Mode Active" : task);
                        _hud.SetEmotion("working");
                        _hud.SetStep(string.IsNullOrWhiteSpace(task) ? "Agent Mode active!" : task);
                    }
                    else if (!_previewOn)
                    {
                        _overlay.SetOverlayActive(false, "Stopped");
                        _hud.SetPreviewState(false);
                        _hud.SetEmotion("idle");
                        _hud.SetStep("Agent Mode stopped.");
                    }
                });
            }
        }

        private static void HandleRpc(Dictionary<string, object> rpc)
        {
            int id = rpc.ContainsKey("id") ? Convert.ToInt32(rpc["id"]) : 0;
            string cmd = GetStr(rpc, "cmd");
            var args = rpc.ContainsKey("args") ? (rpc["args"] as Dictionary<string, object>) : new Dictionary<string, object>();
            if (args == null) args = new Dictionary<string, object>();

            try
            {
                if (cmd == "desktop")
                {
                    var res = ExecuteDesktop(args);
                    PostReply(id, true, res, null);
                }
                else if (cmd == "screen")
                {
                    var res = ExecuteScreen(args);
                    PostReply(id, true, res, null);
                }
                else if (cmd == "code")
                {
                    var res = ExecuteCode(args);
                    PostReply(id, true, res, null);
                }
                else if (cmd == "shell")
                {
                    string c = GetStr(args, "command");
                    DispatchUi(() => { _overlay.SetOverlayActive(true, "CLI: " + c); _hud.SetStep("CLI: " + c); });
                    string output = NativeDesktop.RunSafeShell(c);
                    PostReply(id, true, new Dictionary<string, object> { { "output", output } }, null);
                }
                else
                {
                    PostReply(id, false, null, "Unknown command: " + cmd);
                }
            }
            catch (Exception ex)
            {
                PostReply(id, false, null, ex.Message);
            }
        }

        private static object ExecuteDesktop(Dictionary<string, object> args)
        {
            string action = GetStr(args, "action").ToLowerInvariant();
            string target = GetStr(args, "target");
            string text = GetStr(args, "text");
            string keys = GetStr(args, "keys");
            string label = GetStr(args, "label");
            int x = GetInt(args, "x", -1);
            int y = GetInt(args, "y", -1);
            int x2 = GetInt(args, "x2", -1);
            int y2 = GetInt(args, "y2", -1);
            int delta = GetInt(args, "delta", -360);

            double sx = SystemParameters.PrimaryScreenWidth / Math.Max(1.0, NativeDesktop.GetPrimaryScreenSize().Width);
            double sy = SystemParameters.PrimaryScreenHeight / Math.Max(1.0, NativeDesktop.GetPrimaryScreenSize().Height);

            string pill = !string.IsNullOrWhiteSpace(label) ? label : (action + (string.IsNullOrWhiteSpace(target) ? "" : " " + target));
            DispatchUi(() => { _overlay.SetOverlayActive(true, pill); _hud.SetEmotion("working"); _hud.SetStep(pill); });

            if (action == "open_app")
            {
                string info;
                bool ok = NativeDesktop.OpenApp(target, out info);
                return new Dictionary<string, object> { { "ok", ok }, { "app", info } };
            }
            if (action == "open_url")
            {
                string info;
                bool ok = NativeDesktop.OpenUrl(string.IsNullOrWhiteSpace(target) ? text : target, out info);
                return new Dictionary<string, object> { { "ok", ok }, { "url", info } };
            }
            if (action == "move")
            {
                DispatchUi(() => _overlay.MoveCursorTo(x * sx, y * sy, pill, 160, true));
                Thread.Sleep(180);
                return new Dictionary<string, object> { { "x", x }, { "y", y } };
            }
            if (action == "click" || action == "double_click" || action == "right_click")
            {
                if (x >= 0 && y >= 0)
                {
                    DispatchUi(() => _overlay.MoveCursorTo(x * sx, y * sy, pill, 170, true));
                    Thread.Sleep(190);
                    DispatchUi(() => _overlay.SpawnRipple(x * sx, y * sy, action == "right_click"));
                }
                if (action == "right_click") NativeDesktop.RightClick();
                else if (action == "double_click") NativeDesktop.DoubleClick();
                else NativeDesktop.LeftClick();
                return new Dictionary<string, object> { { "action", action }, { "x", x }, { "y", y } };
            }
            if (action == "click_text")
            {
                int fx, fy; string matched;
                if (!NativeDesktop.FindElementByText(string.IsNullOrWhiteSpace(target) ? text : target, out fx, out fy, out matched))
                    return new Dictionary<string, object> { { "ok", false }, { "error", "TEXT_NOT_FOUND" } };
                DispatchUi(() => _overlay.MoveCursorTo(fx * sx, fy * sy, "Clicking " + matched, 180, true));
                Thread.Sleep(200);
                DispatchUi(() => _overlay.SpawnRipple(fx * sx, fy * sy, false));
                NativeDesktop.LeftClick();
                return new Dictionary<string, object> { { "ok", true }, { "matched", matched }, { "x", fx }, { "y", fy } };
            }
            if (action == "drag")
            {
                DispatchUi(() => _overlay.MoveCursorTo(x * sx, y * sy, "Dragging...", 150, true));
                Thread.Sleep(170);
                NativeDesktop.MouseDownLeft();
                DispatchUi(() => _overlay.MoveCursorTo(x2 * sx, y2 * sy, "Releasing...", 220, true));
                Thread.Sleep(240);
                NativeDesktop.MouseUpLeft();
                return new Dictionary<string, object> { { "ok", true } };
            }
            if (action == "scroll")
            {
                if (x >= 0 && y >= 0)
                {
                    DispatchUi(() => _overlay.MoveCursorTo(x * sx, y * sy, "Scrolling", 120, true));
                    Thread.Sleep(130);
                }
                NativeDesktop.ScrollWheel(delta);
                return new Dictionary<string, object> { { "delta", delta } };
            }
            if (action == "type")
            {
                NativeDesktop.TypeUnicode(text);
                return new Dictionary<string, object> { { "typed", text.Length } };
            }
            if (action == "hotkey")
            {
                bool ok = NativeDesktop.SendHotkey(string.IsNullOrWhiteSpace(keys) ? target : keys);
                return new Dictionary<string, object> { { "ok", ok }, { "keys", keys } };
            }
            if (action == "focus_window")
            {
                bool ok = NativeDesktop.FocusWindow(target);
                return new Dictionary<string, object> { { "ok", ok }, { "target", target } };
            }
            if (action == "list_windows")
            {
                return new Dictionary<string, object> { { "windows", NativeDesktop.ListWindows() } };
            }
            if (action == "close_window")
            {
                return new Dictionary<string, object> { { "ok", NativeDesktop.CloseWindow(target) } };
            }
            return new Dictionary<string, object> { { "ok", false }, { "error", "UNKNOWN_ACTION" } };
        }

        private static object ExecuteScreen(Dictionary<string, object> args)
        {
            string mode = GetStr(args, "mode").ToLowerInvariant();
            string question = GetStr(args, "question");
            DispatchUi(() => _hud.SetStep("Inspecting screen (" + (string.IsNullOrEmpty(mode) ? "ui" : mode) + ")..."));

            if (mode == "vision")
            {
                byte[] jpeg = NativeDesktop.CaptureScreenJpeg(1280, 72L);
                string reply = NativeDesktop.AskXiaoZhiVision(_visionUrl, _visionToken, question, jpeg);
                return new Dictionary<string, object> { { "vision", reply } };
            }
            var els = NativeDesktop.ListUiElements(45);
            return new Dictionary<string, object> { { "elements", els }, { "count", els.Count } };
        }

        private static object ExecuteCode(Dictionary<string, object> args)
        {
            string action = GetStr(args, "action").ToLowerInvariant();
            string path = GetStr(args, "path");
            string content = GetStr(args, "content");
            string template = GetStr(args, "template");
            string title = GetStr(args, "title");
            string prompt = GetStr(args, "prompt");
            int minLines = GetInt(args, "min_lines", 500);
            bool openBrowser = !args.ContainsKey("open_browser") || Convert.ToBoolean(args["open_browser"]);

            if (action == "create_file")
            {
                if (string.IsNullOrWhiteSpace(path)) path = Path.Combine(NativeDesktop.GetProjectsRoot(), "index.html");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, content ?? "", Encoding.UTF8);
                return new Dictionary<string, object> { { "ok", true }, { "path", path }, { "bytes", (content ?? "").Length } };
            }
            if (action == "append_file")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllText(path, content ?? "", Encoding.UTF8);
                return new Dictionary<string, object> { { "ok", true }, { "path", path } };
            }
            if (action == "read_file")
            {
                string data = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "";
                if (data.Length > 3500) data = data.Substring(0, 3500);
                return new Dictionary<string, object> { { "ok", File.Exists(path) }, { "content", data } };
            }
            if (action == "open_preview")
            {
                string info;
                bool ok = NativeDesktop.OpenUrl(path, out info);
                return new Dictionary<string, object> { { "ok", ok }, { "preview", info } };
            }
            if (action == "open_vscode")
            {
                string codeExe = NativeDesktop.FindVsCodePath();
                if (codeExe != null)
                    Process.Start(new ProcessStartInfo(codeExe, string.IsNullOrWhiteSpace(path) ? "" : ("\"" + path + "\"")) { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo("code", string.IsNullOrWhiteSpace(path) ? "" : ("\"" + path + "\"")) { UseShellExecute = true });
                return new Dictionary<string, object> { { "ok", true }, { "vscode", codeExe ?? "code" } };
            }

            // Default: scaffold_vscode — fast native 520+ line futuristic 2027 app + VS Code + live browser!
            DispatchUi(() =>
            {
                _overlay.SetOverlayActive(true, "Building 500+ line 2027 AI app...");
                _hud.SetEmotion("working");
                _hud.SetStep("Generating futuristic 2027 project files...");
            });

            string slug = NativeDesktop.Slugify(string.IsNullOrWhiteSpace(title) ? prompt : title);
            string projectDir = Path.Combine(NativeDesktop.GetProjectsRoot(), slug);
            Directory.CreateDirectory(projectDir);

            string fileName;
            int lineCount;
            string code = NativeDesktop.GenerateProjectCode(template, title, prompt, minLines, out fileName, out lineCount);
            string mainFile = Path.Combine(projectDir, fileName);
            File.WriteAllText(mainFile, code, Encoding.UTF8);
            File.WriteAllText(Path.Combine(projectDir, "README.md"),
                "# " + (string.IsNullOrWhiteSpace(title) ? "Zhilly AI 2027" : title) + "\n\nGenerated autonomously by **Zhilly AI v1.1.7** (" + lineCount + " lines).\n",
                Encoding.UTF8);

            // Launch Visual Studio Code directly (ZERO PowerShell / ZERO terminal!)
            DispatchUi(() => _overlay.UpdateStepText("Opening Visual Studio Code..."));
            string codeExePath = NativeDesktop.FindVsCodePath();
            if (codeExePath != null)
            {
                Process.Start(new ProcessStartInfo(codeExePath, "--new-window \"" + projectDir + "\" \"" + mainFile + "\"") { UseShellExecute = true });
            }
            else
            {
                try { Process.Start(new ProcessStartInfo("code", "--new-window \"" + projectDir + "\" \"" + mainFile + "\"") { UseShellExecute = true }); } catch { }
            }

            Thread.Sleep(600);
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            DispatchUi(() => _overlay.MoveCursorTo(sw * 0.48, sh * 0.44, "Writing " + lineCount + " lines in " + fileName, 260, true));
            Thread.Sleep(300);
            DispatchUi(() => _overlay.SpawnRipple(sw * 0.48, sh * 0.44, false));
            NativeDesktop.FocusWindow("Visual Studio Code");
            NativeDesktop.SendHotkey("ctrl+s");

            if (openBrowser && fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            {
                DispatchUi(() => _overlay.UpdateStepText("Launching live preview..."));
                Process.Start(new ProcessStartInfo(mainFile) { UseShellExecute = true });
            }

            DispatchUi(() =>
            {
                _overlay.UpdateStepText("Done! " + lineCount + " lines created.");
                _hud.SetEmotion("happy");
                _hud.SetStep("Done! Created " + fileName + " (" + lineCount + " lines).");
            });

            return new Dictionary<string, object>
            {
                { "ok", true },
                { "project_dir", projectDir },
                { "file", mainFile },
                { "lines", lineCount },
                { "opened_browser", openBrowser && fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase) }
            };
        }

        private static string GetStr(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return "";
            return Convert.ToString(d[k]);
        }

        private static int GetInt(Dictionary<string, object> d, string k, int fallback)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return fallback;
            try { return Convert.ToInt32(d[k]); } catch { return fallback; }
        }

        private static void DispatchUi(Action act)
        {
            var app = Application.Current;
            if (app != null && app.Dispatcher != null)
            {
                app.Dispatcher.BeginInvoke(act);
            }
        }
    }
}
