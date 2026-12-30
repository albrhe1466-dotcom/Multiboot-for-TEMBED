using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace ZhillyNative
{
    public sealed class DetectedError
    {
        public string Kind; // "modal_dialog" or "inline_banner"
        public string Fingerprint;
        public string Title;
        public string Text;
        public PixelRect ContainerBox;
        public AutomationElement ActionButton;
        public string ActionButtonLabel;
        public PixelRect ActionButtonBox;
        public IntPtr WindowHwnd;
    }

    public sealed class ErrorRecoveryOutcome
    {
        public bool ErrorFound;
        public bool Cleared;
        public bool AbortedDueToRetryCap;
        public int Attempt;
        public DetectedError Error;
    }

    public sealed class ErrorWatcher
    {
        private readonly AgentLogger _logger;
        private readonly HashSet<IntPtr> _ignoredHwnds = new HashSet<IntPtr>();
        private readonly Dictionary<string, int> _retryCounts = new Dictionary<string, int>();
        private static readonly uint _ownPid = (uint)Process.GetCurrentProcess().Id;

        private static readonly string[] ModalTitleTokens = new[]
        {
            "error", "warning", "alert", "crash", "exception", "failed", "failure",
            "not responding", "cannot ", "unable to", "fatal", "unexpected", " خطأ", "تحذير", "hata", "uyarı"
        };

        private static readonly string[] InlinePrefixes = new[]
        {
            "error:", "warning:", "alert:", "failed:", "fatal:", "crash:", "err:"
        };

        private static readonly string[] ActionButtonPriority = new[]
        {
            "retry", "try again", "dismiss", "ok", "close", "continue", "ignore", "details", "yes"
        };

        public bool AllowOwnProcessTestDialogs { get; set; }

        public ErrorWatcher(AgentLogger logger)
        {
            _logger = logger;
        }

        public void IgnoreWindow(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero) _ignoredHwnds.Add(hwnd);
        }

        public void ResetRetryCounts()
        {
            _retryCounts.Clear();
        }

        public DetectedError ScanForError()
        {
            // 1) Scan top-level modal error/alert/crash dialogs first (highest priority)
            DetectedError found = null;
            CoordinateEngine.EnumWindows((hWnd, lp) =>
            {
                if (!CoordinateEngine.IsWindowVisible(hWnd) || _ignoredHwnds.Contains(hWnd)) return true;

                uint pid;
                CoordinateEngine.GetWindowThreadProcessId(hWnd, out pid);
                if (pid == _ownPid && !AllowOwnProcessTestDialogs) return true;

                string cls = CoordinateEngine.ReadWindowClass(hWnd);
                string title = CoordinateEngine.ReadWindowTitle(hWnd);
                if (string.IsNullOrEmpty(title)) return true;
                if (title.StartsWith("ZhillyNativeOverlay")) return true;

                CoordinateEngine.RECT wr;
                CoordinateEngine.GetWindowRect(hWnd, out wr);
                int w = wr.Right - wr.Left, h = wr.Bottom - wr.Top;
                if (w < 120 || h < 80) return true;

                string tLow = title.ToLowerInvariant();
                bool isStdDialog = (cls == "#32770");
                bool titleLooksError = ContainsAny(tLow, ModalTitleTokens);
                bool dialogSized = (w <= 820 && h <= 520);

                if (!(isStdDialog || (dialogSized && titleLooksError))) return true;

                try
                {
                    var el = AutomationElement.FromHandle(hWnd);
                    if (el == null) return true;

                    bool isModal = isStdDialog;
                    object wp;
                    if (!isModal && el.TryGetCurrentPattern(WindowPattern.Pattern, out wp))
                    {
                        isModal = ((WindowPattern)wp).Current.IsModal;
                    }
                    if (!isModal && !titleLooksError) return true;

                    var btn = FindBestActionButton(el);
                    if (btn == null) return true; // Require actionable button to avoid false positives

                    string bodyText = CollectShortDialogText(el);
                    if (!titleLooksError && !ContainsAny(bodyText.ToLowerInvariant(), ModalTitleTokens))
                        return true;

                    var bBox = CoordinateEngine.RectToPixelRect(btn.Current.BoundingRectangle);
                    if (bBox.W <= 0 || bBox.H <= 0) return true;

                    found = new DetectedError
                    {
                        Kind = "modal_dialog",
                        Fingerprint = (title + "|" + bodyText).ToLowerInvariant(),
                        Title = title,
                        Text = string.IsNullOrEmpty(bodyText) ? title : bodyText,
                        ContainerBox = new PixelRect { X = wr.Left, Y = wr.Top, W = w, H = h },
                        ActionButton = btn,
                        ActionButtonLabel = (btn.Current.Name ?? "").Trim(),
                        ActionButtonBox = bBox,
                        WindowHwnd = hWnd
                    };
                    return false;
                }
                catch { return true; }
            }, IntPtr.Zero);

            if (found != null) return found;

            // 2) Scan foreground window for explicit inline error banners / warning badges + retry/dismiss button
            //    Strictly ignores Document/Edit controls so source code text never causes false positives!
            IntPtr fg = CoordinateEngine.GetForegroundWindow();
            if (fg != IntPtr.Zero && !_ignoredHwnds.Contains(fg))
            {
                uint pid;
                CoordinateEngine.GetWindowThreadProcessId(fg, out pid);
                if (pid != _ownPid || AllowOwnProcessTestDialogs)
                {
                    found = ScanInlineErrorsInWindow(fg);
                }
            }
            return found;
        }

        private DetectedError ScanInlineErrorsInWindow(IntPtr hwnd)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) return null;
                string winTitle = CoordinateEngine.ReadWindowTitle(hwnd);
                if (winTitle.StartsWith("ZhillyNativeOverlay")) return null;

                var cond = new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.StatusBar),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Pane),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group)
                );

                var els = root.FindAll(TreeScope.Descendants, cond);
                foreach (AutomationElement el in els)
                {
                    try
                    {
                        string aid = (el.Current.AutomationId ?? "").ToLowerInvariant();
                        string name = (el.Current.Name ?? "").Trim();
                        string nLow = name.ToLowerInvariant();

                        bool isErrorBanner = aid.Contains("errorbanner") || aid.Contains("errormessage")
                                          || aid.Contains("warningbanner") || aid.Contains("alertbanner")
                                          || StartsWithAny(nLow, InlinePrefixes);
                        if (!isErrorBanner) continue;
                        if (string.IsNullOrEmpty(name)) continue;

                        var rect = CoordinateEngine.RectToPixelRect(el.Current.BoundingRectangle);
                        if (rect.W <= 0 || rect.H <= 0) continue;

                        // Look for Retry/Dismiss/OK/Close button near this banner (parent or window)
                        AutomationElement btn = null;
                        var parent = TreeWalker.ControlViewWalker.GetParent(el);
                        if (parent != null) btn = FindBestActionButton(parent);
                        if (btn == null) btn = FindNearbyActionButton(root, rect);
                        if (btn == null) continue;

                        var bBox = CoordinateEngine.RectToPixelRect(btn.Current.BoundingRectangle);
                        if (bBox.W <= 0 || bBox.H <= 0) continue;

                        return new DetectedError
                        {
                            Kind = "inline_banner",
                            Fingerprint = ("inline|" + winTitle + "|" + name).ToLowerInvariant(),
                            Title = winTitle,
                            Text = name,
                            ContainerBox = rect,
                            ActionButton = btn,
                            ActionButtonLabel = (btn.Current.Name ?? "").Trim(),
                            ActionButtonBox = bBox,
                            WindowHwnd = hwnd
                        };
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        private static AutomationElement FindBestActionButton(AutomationElement scope)
        {
            try
            {
                var btns = scope.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                AutomationElement best = null;
                int bestRank = int.MaxValue;
                foreach (AutomationElement b in btns)
                {
                    try
                    {
                        if (!b.Current.IsEnabled) continue;
                        string n = (b.Current.Name ?? "").Trim().ToLowerInvariant();
                        if (string.IsNullOrEmpty(n)) continue;
                        var r = b.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;
                        for (int i = 0; i < ActionButtonPriority.Length; i++)
                        {
                            if (n == ActionButtonPriority[i] || n.Contains(ActionButtonPriority[i]))
                            {
                                if (i < bestRank) { bestRank = i; best = b; }
                                break;
                            }
                        }
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        private static AutomationElement FindNearbyActionButton(AutomationElement root, PixelRect bannerBox)
        {
            try
            {
                var btns = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                foreach (AutomationElement b in btns)
                {
                    try
                    {
                        if (!b.Current.IsEnabled) continue;
                        string n = (b.Current.Name ?? "").Trim().ToLowerInvariant();
                        if (!ContainsAny(n, ActionButtonPriority)) continue;
                        var br = CoordinateEngine.RectToPixelRect(b.Current.BoundingRectangle);
                        if (Math.Abs(br.CenterY - bannerBox.CenterY) < 75) return b;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        private static string CollectShortDialogText(AutomationElement root)
        {
            try
            {
                var texts = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text));
                var parts = new List<string>();
                foreach (AutomationElement t in texts)
                {
                    try
                    {
                        string s = (t.Current.Name ?? "").Trim();
                        if (!string.IsNullOrEmpty(s) && s.Length < 160)
                        {
                            parts.Add(s);
                            if (parts.Count >= 3) break;
                        }
                    }
                    catch { }
                }
                return string.Join(" | ", parts);
            }
            catch { return ""; }
        }

        public ErrorRecoveryOutcome CheckAndRecover(AgentStateMachine sm, CoordinateEngine coord, CancellationToken ct, int maxRetries = 3)
        {
            var outcome = new ErrorRecoveryOutcome();
            if (ct.IsCancellationRequested) return outcome;

            var err = ScanForError();
            if (err == null) return outcome;

            outcome.ErrorFound = true;
            outcome.Error = err;

            int attempt = 0;
            if (_retryCounts.ContainsKey(err.Fingerprint)) attempt = _retryCounts[err.Fingerprint];
            attempt++;
            _retryCounts[err.Fingerprint] = attempt;
            outcome.Attempt = attempt;

            sm.Transition(AgentState.RECOVERING, string.Format("{0}:{1} (attempt {2}/{3})", err.Kind, err.ActionButtonLabel, attempt, maxRetries));
            _logger.Log("ERROR_DETECTED", string.Format(
                "kind={0} title='{1}' text='{2}' containerBbox={3} button='{4}' btnBbox={5} attempt={6}/{7}",
                err.Kind, err.Title, err.Text, err.ContainerBox, err.ActionButtonLabel, err.ActionButtonBox, attempt, maxRetries));

            var clickRes = coord.VerifiedClickElement(err.ActionButton, "left", 380, true);

            // Re-scan to verify error actually cleared
            bool cleared = false;
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 650)
            {
                if (ct.IsCancellationRequested) break;
                Thread.Sleep(90);
                var still = ScanForError();
                if (still == null || still.Fingerprint != err.Fingerprint)
                {
                    cleared = true;
                    break;
                }
            }

            outcome.Cleared = cleared;
            _logger.Log("ERROR_CLEARED", string.Format("kind={0} cleared={1} clickOk={2} attempt={3}/{4}", err.Kind, cleared, clickRes.Ok, attempt, maxRetries));

            if (cleared)
            {
                _retryCounts.Remove(err.Fingerprint);
                sm.Transition(AgentState.ACTING, "error_cleared_resume");
                return outcome;
            }

            if (attempt >= maxRetries)
            {
                outcome.AbortedDueToRetryCap = true;
                _logger.Log("ERROR_UNRECOVERABLE", string.Format("Persistent error hit retry cap {0}/{1}: '{2}' -> ABORTED", attempt, maxRetries, err.Text));
                sm.CancelAndAbort("error_retry_cap_exceeded");
                return outcome;
            }

            // Stay ready for next retry inside RECOVERING/ACTING
            sm.Transition(AgentState.ACTING, "retry_pending");
            return outcome;
        }

        private static bool ContainsAny(string haystack, string[] needles)
        {
            foreach (var n in needles) if (haystack.Contains(n)) return true;
            return false;
        }

        private static bool StartsWithAny(string haystack, string[] prefixes)
        {
            foreach (var p in prefixes) if (haystack.StartsWith(p)) return true;
            return false;
        }
    }
}
