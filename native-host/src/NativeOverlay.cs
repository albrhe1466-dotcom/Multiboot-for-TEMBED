using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ZhillyNative
{
    public sealed class NativeOverlayWindow : Window
    {
        private readonly Canvas _canvas;
        private readonly List<FrameworkElement> _auraEls = new List<FrameworkElement>();
        private readonly Border _innerFrame;
        private readonly Border _topPill;
        private readonly TextBlock _topPillText;
        private readonly Ellipse _topDot;
        private readonly Grid _cursorGroup;
        private readonly Border _cursorPill;
        private readonly TextBlock _cursorPillText;
        private readonly DispatcherTimer _animTimer;
        private readonly List<RippleItem> _ripples = new List<RippleItem>();

        private const int HOTKEY_STOP_ID = 9119;
        public event Action StopHotkeyPressed;

        private bool _overlayShown;
        private bool _tornDown;
        private double _phase;
        private double _curX = 320, _curY = 240;
        private double _startX = 320, _startY = 240;
        private double _targetX = 320, _targetY = 240;
        private int _moveStartTick;
        private double _moveDurMs = 140;
        private bool _moving;
        private double _screenW;
        private double _screenH;
        private double _vLeftDip, _vTopDip;
        private double _scaleX = 1.0, _scaleY = 1.0;

        private class RippleItem
        {
            public Ellipse Shape;
            public double X, Y;
            public int StartTick;
            public double DurationMs;
        }

        public bool IsOverlayCurrentlyVisible
        {
            get { return !_tornDown && _overlayShown && Visibility == Visibility.Visible; }
        }

        public NativeOverlayWindow()
        {
            Title = "ZhillyNativeOverlay_v119";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Focusable = false;
            ShowActivated = false;

            // Cover primary monitor accurately in WPF DIPs (converted later when source initializes)
            _screenW = Math.Max(640, SystemParameters.VirtualScreenWidth);
            _screenH = Math.Max(480, SystemParameters.VirtualScreenHeight);
            _vLeftDip = SystemParameters.VirtualScreenLeft;
            _vTopDip = SystemParameters.VirtualScreenTop;
            Left = _vLeftDip;
            Top = _vTopDip;
            Width = _screenW;
            Height = _screenH;

            _canvas = new Canvas { IsHitTestVisible = false, Background = Brushes.Transparent };
            Content = _canvas;

            _innerFrame = BuildAuraElements();
            _topPill = BuildTopPill(out _topDot, out _topPillText);
            _canvas.Children.Add(_topPill);

            _cursorGroup = BuildExactBlackRoundedCursor();
            _canvas.Children.Add(_cursorGroup);

            _cursorPill = BuildCursorPill(out _cursorPillText);
            _canvas.Children.Add(_cursorPill);
            PositionCursorPill(_curX, _curY);

            _animTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            _animTimer.Tick += OnAnimTick;

            // STRICTLY HIDDEN BY DEFAULT ON STARTUP (IDLE state = 0% animation CPU, 0 visible pixels!)
            Visibility = Visibility.Hidden;
            _overlayShown = false;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            int ex = CoordinateEngine.GetWindowLong(hwnd, CoordinateEngine.GWL_EXSTYLE);
            ex |= CoordinateEngine.WS_EX_LAYERED | CoordinateEngine.WS_EX_TRANSPARENT |
                  CoordinateEngine.WS_EX_TOPMOST | CoordinateEngine.WS_EX_TOOLWINDOW |
                  CoordinateEngine.WS_EX_NOACTIVATE;
            CoordinateEngine.SetWindowLong(hwnd, CoordinateEngine.GWL_EXSTYLE, ex);

            var src = HwndSource.FromHwnd(hwnd);
            if (src != null)
            {
                src.AddHook(WndProc);
                if (src.CompositionTarget != null)
                {
                    var m = src.CompositionTarget.TransformFromDevice;
                    _scaleX = m.M11;
                    _scaleY = m.M22;
                }
            }
            CoordinateEngine.RegisterHotKey(hwnd, HOTKEY_STOP_ID,
                CoordinateEngine.MOD_CONTROL | CoordinateEngine.MOD_ALT, CoordinateEngine.VK_Q);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == CoordinateEngine.WM_HOTKEY && wParam.ToInt32() == HOTKEY_STOP_ID)
            {
                handled = true;
                var cb = StopHotkeyPressed;
                if (cb != null) cb();
            }
            return IntPtr.Zero;
        }

        private Border BuildAuraElements()
        {
            double w = _screenW, h = _screenH, band = 28;
            var top = MakeRect(0, 0, w, band, new LinearGradientBrush(Color.FromArgb(145, 59, 130, 246), Color.FromArgb(0, 37, 99, 235), new Point(0.5, 0), new Point(0.5, 1)));
            var bot = MakeRect(0, h - band, w, band, new LinearGradientBrush(Color.FromArgb(0, 37, 99, 235), Color.FromArgb(145, 59, 130, 246), new Point(0.5, 0), new Point(0.5, 1)));
            var lft = MakeRect(0, 0, band, h, new LinearGradientBrush(Color.FromArgb(145, 59, 130, 246), Color.FromArgb(0, 37, 99, 235), new Point(0, 0.5), new Point(1, 0.5)));
            var rgt = MakeRect(w - band, 0, band, h, new LinearGradientBrush(Color.FromArgb(0, 37, 99, 235), Color.FromArgb(145, 59, 130, 246), new Point(0, 0.5), new Point(1, 0.5)));

            double cs = 220;
            var tl = MakeCornerBloom(0, 0, cs, new Point(0, 0));
            var tr = MakeCornerBloom(w - cs, 0, cs, new Point(1, 0));
            var bl = MakeCornerBloom(0, h - cs, cs, new Point(0, 1));
            var br = MakeCornerBloom(w - cs, h - cs, cs, new Point(1, 1));

            var frame = new Border
            {
                Width = w, Height = h,
                BorderThickness = new Thickness(2.5),
                BorderBrush = new SolidColorBrush(Color.FromArgb(205, 96, 165, 250)),
                CornerRadius = new CornerRadius(8),
                IsHitTestVisible = false
            };

            foreach (var el in new FrameworkElement[] { top, bot, lft, rgt, tl, tr, bl, br, frame })
            {
                _auraEls.Add(el);
                _canvas.Children.Add(el);
            }
            return frame;
        }

        private static Rectangle MakeRect(double x, double y, double w, double h, Brush fill)
        {
            var r = new Rectangle { Width = w, Height = h, Fill = fill, IsHitTestVisible = false };
            Canvas.SetLeft(r, x); Canvas.SetTop(r, y);
            return r;
        }

        private static Rectangle MakeCornerBloom(double x, double y, double size, Point origin)
        {
            var rb = new RadialGradientBrush { Center = origin, GradientOrigin = origin, RadiusX = 0.95, RadiusY = 0.95 };
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(175, 59, 130, 246), 0.0));
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(80, 37, 99, 235), 0.45));
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 78, 216), 1.0));
            return MakeRect(x, y, size, size, rb);
        }

        private Border BuildTopPill(out Ellipse dotOut, out TextBlock textOut)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            dotOut = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(56, 189, 248)), Margin = new Thickness(0, 0, 8, 0) };
            sp.Children.Add(dotOut);
            textOut = new TextBlock { Text = "ZHILLY v1.1.9 · ACTING · Ctrl+Alt+Q to Stop", Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 12, FontWeight = FontWeights.SemiBold };
            sp.Children.Add(textOut);

            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(232, 11, 18, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, 96, 165, 250)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(14, 6, 14, 6),
                Child = sp,
                IsHitTestVisible = false
            };
            Canvas.SetTop(pill, 12);
            CenterTopPill(pill);
            return pill;
        }

        private void CenterTopPill(Border pill)
        {
            pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double pw = pill.DesiredSize.Width > 0 ? pill.DesiredSize.Width : 300;
            Canvas.SetLeft(pill, Math.Max(16, (SystemParameters.PrimaryScreenWidth - pw) / 2.0 - _vLeftDip));
        }

        private Grid BuildExactBlackRoundedCursor()
        {
            // Exact chunky rounded solid-black pointer silhouette matching user's reference image
            var g = new Grid { Width = 34, Height = 38, IsHitTestVisible = false };
            var ptr = new Path
            {
                Data = Geometry.Parse("M 3,2 Q 2,1 2,3 L 2,27 Q 2,30 5,28 L 12,22 Q 13.5,21 15.5,20.7 L 25,19.2 Q 28,18.7 26,16.2 L 5,1.8 Q 3.8,1 3,2 Z"),
                Fill = Brushes.Black,
                Stroke = Brushes.White,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 2, Opacity = 0.65 }
            };
            g.Children.Add(ptr);
            Canvas.SetLeft(g, _curX);
            Canvas.SetTop(g, _curY);
            return g;
        }

        private Border BuildCursorPill(out TextBlock textOut)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(96, 165, 250)), Margin = new Thickness(0, 0, 6, 0) });
            textOut = new TextBlock { Text = "ACTING", Foreground = Brushes.White, FontSize = 10.5, FontWeight = FontWeights.SemiBold, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            sp.Children.Add(textOut);
            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(230, 11, 18, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(200, 96, 165, 250)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(9, 3, 10, 3),
                Child = sp,
                IsHitTestVisible = false
            };
        }

        private void PositionCursorPill(double x, double y)
        {
            double px = x + 22, py = y + 20;
            if (px + 200 > _screenW) px = x - 190;
            if (py + 30 > _screenH) py = y - 30;
            Canvas.SetLeft(_cursorPill, Math.Max(4, px));
            Canvas.SetTop(_cursorPill, Math.Max(4, py));
        }

        public void ApplyState(AgentState state, string reason)
        {
            if (_tornDown) return;
            bool shouldShow = (state == AgentState.ACTING || state == AgentState.RECOVERING);
            if (shouldShow)
            {
                bool recovering = (state == AgentState.RECOVERING);
                var accent = recovering ? Color.FromRgb(251, 191, 36) : Color.FromRgb(96, 165, 250);
                _innerFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(215, accent.R, accent.G, accent.B));
                _topPill.BorderBrush = new SolidColorBrush(accent);
                _topDot.Fill = new SolidColorBrush(accent);
                string label = string.Format("ZHILLY v1.1.9 · {0} · {1} · Ctrl+Alt+Q to Stop", state, Short(reason, 40));
                _topPillText.Text = label;
                _cursorPillText.Text = state + ": " + Short(reason, 28);
                CenterTopPill(_topPill);

                _overlayShown = true;
                Visibility = Visibility.Visible;
                if (!IsVisible) Show();
                if (!_animTimer.IsEnabled) _animTimer.Start();
            }
            else
            {
                HideImmediately();
            }
        }

        public void MoveCursorPhysical(int physX, int physY, string label, bool isClick)
        {
            if (_tornDown || !_overlayShown) return;
            double dx = physX * _scaleX - _vLeftDip;
            double dy = physY * _scaleY - _vTopDip;
            _startX = _curX; _startY = _curY;
            _targetX = dx; _targetY = dy;
            _moveStartTick = Environment.TickCount;
            _moveDurMs = 110;
            _moving = true;
            if (!string.IsNullOrEmpty(label))
            {
                _cursorPillText.Text = Short(label, 34);
                _topPillText.Text = "ZHILLY v1.1.9 · " + Short(label, 44) + " · Ctrl+Alt+Q to Stop";
                CenterTopPill(_topPill);
            }
            if (isClick) SpawnRipple(dx, dy);
        }

        private void SpawnRipple(double x, double y)
        {
            var ell = new Ellipse
            {
                Width = 10, Height = 10,
                Stroke = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                StrokeThickness = 2.4,
                Fill = new SolidColorBrush(Color.FromArgb(65, 59, 130, 246)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(ell, x - 5);
            Canvas.SetTop(ell, y - 5);
            _canvas.Children.Add(ell);
            _ripples.Add(new RippleItem { Shape = ell, X = x, Y = y, StartTick = Environment.TickCount, DurationMs = 340 });
        }

        public void HideImmediately()
        {
            _overlayShown = false;
            _moving = false;
            if (_animTimer.IsEnabled) _animTimer.Stop();
            foreach (var r in _ripples) _canvas.Children.Remove(r.Shape);
            _ripples.Clear();
            Visibility = Visibility.Hidden;
        }

        public void TeardownImmediate()
        {
            if (_tornDown) return;
            _tornDown = true;
            try { HideImmediately(); } catch { }
            try
            {
                var helper = new WindowInteropHelper(this);
                if (helper.Handle != IntPtr.Zero)
                    CoordinateEngine.UnregisterHotKey(helper.Handle, HOTKEY_STOP_ID);
            }
            catch { }
            try { Close(); } catch { }
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (_tornDown || !_overlayShown) { _animTimer.Stop(); return; }
            _phase += 0.06;
            double op = 0.80 + 0.20 * Math.Sin(_phase);
            for (int i = 0; i < _auraEls.Count; i++) _auraEls[i].Opacity = op;

            if (_moving)
            {
                double t = Math.Max(0, Math.Min(1.0, unchecked(Environment.TickCount - _moveStartTick) / _moveDurMs));
                double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                _curX = _startX + (_targetX - _startX) * ease;
                _curY = _startY + (_targetY - _startY) * ease;
                Canvas.SetLeft(_cursorGroup, _curX - 2);
                Canvas.SetTop(_cursorGroup, _curY - 2);
                PositionCursorPill(_curX, _curY);
                if (t >= 1.0) _moving = false;
            }

            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                var r = _ripples[i];
                double k = unchecked(Environment.TickCount - r.StartTick) / r.DurationMs;
                if (k >= 1.0) { _canvas.Children.Remove(r.Shape); _ripples.RemoveAt(i); }
                else
                {
                    double sz = 10 + k * 48;
                    r.Shape.Width = sz; r.Shape.Height = sz; r.Shape.Opacity = 1.0 - k;
                    Canvas.SetLeft(r.Shape, r.X - sz / 2.0); Canvas.SetTop(r.Shape, r.Y - sz / 2.0);
                }
            }
        }

        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "...";
        }
    }
}
