using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ZhillyAgent
{
    public class AuraOverlayWindow : Window
    {
        private readonly Canvas _canvas;
        private Border _innerFrame;
        private readonly List<FrameworkElement> _auraElements = new List<FrameworkElement>();
        private readonly Border _topPill;
        private readonly TextBlock _topPillText;
        private readonly Grid _cursorGroup;
        private readonly Border _cursorPill;
        private readonly TextBlock _cursorPillText;
        private readonly DispatcherTimer _animTimer;

        private bool _active;
        private double _phase;
        private double _curX = 640, _curY = 360;
        private double _startX = 640, _startY = 360;
        private double _targetX = 640, _targetY = 360;
        private long _moveStartTick;
        private double _moveDurationMs = 170;
        private bool _moving;

        private readonly List<RippleItem> _ripples = new List<RippleItem>();
        private double _screenW;
        private double _screenH;

        private class RippleItem
        {
            public Ellipse Shape;
            public double X, Y;
            public long StartTick;
            public double DurationMs;
        }

        public AuraOverlayWindow()
        {
            var sz = NativeDesktop.GetPrimaryScreenSize();
            _screenW = sz.Width;
            _screenH = sz.Height;
            // Convert physical pixels to WPF DIPs cleanly
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Focusable = false;
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            _screenW = Width;
            _screenH = Height;

            _canvas = new Canvas { IsHitTestVisible = false, Background = Brushes.Transparent };
            Content = _canvas;

            BuildAuraFrame();
            _topPill = BuildTopPill(out _topPillText);
            _canvas.Children.Add(_topPill);

            _cursorGroup = BuildBlackRoundedCursor();
            _canvas.Children.Add(_cursorGroup);

            _cursorPill = BuildCursorPill(out _cursorPillText);
            _canvas.Children.Add(_cursorPill);
            PositionCursorPill(_curX, _curY);

            _animTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _animTimer.Tick += OnAnimTick;

            SetOverlayActive(false, "Ready");
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeDesktop.ApplyClickThrough(hwnd);
        }

        private void BuildAuraFrame()
        {
            double w = _screenW;
            double h = _screenH;
            double band = 34;

            // 4 glowing edge bands matching Brief/LOCALLY screenshot
            var topBand = MakeRect(0, 0, w, band, new LinearGradientBrush(
                Color.FromArgb(145, 59, 130, 246), Color.FromArgb(0, 37, 99, 235), new Point(0.5, 0), new Point(0.5, 1)));
            var botBand = MakeRect(0, h - band, w, band, new LinearGradientBrush(
                Color.FromArgb(0, 37, 99, 235), Color.FromArgb(145, 59, 130, 246), new Point(0.5, 0), new Point(0.5, 1)));
            var leftBand = MakeRect(0, 0, band, h, new LinearGradientBrush(
                Color.FromArgb(145, 59, 130, 246), Color.FromArgb(0, 37, 99, 235), new Point(0, 0.5), new Point(1, 0.5)));
            var rightBand = MakeRect(w - band, 0, band, h, new LinearGradientBrush(
                Color.FromArgb(0, 37, 99, 235), Color.FromArgb(145, 59, 130, 246), new Point(0, 0.5), new Point(1, 0.5)));

            // 4 bright radial-gradient corner aura blooms (TL, TR, BL, BR)
            double cs = 260;
            var tlBloom = MakeCornerBloom(0, 0, cs, new Point(0, 0));
            var trBloom = MakeCornerBloom(w - cs, 0, cs, new Point(1, 0));
            var blBloom = MakeCornerBloom(0, h - cs, cs, new Point(0, 1));
            var brBloom = MakeCornerBloom(w - cs, h - cs, cs, new Point(1, 1));

            // Crisp glowing outer frame line
            _innerFrame = new Border
            {
                Width = w,
                Height = h,
                BorderThickness = new Thickness(2.5),
                BorderBrush = new SolidColorBrush(Color.FromArgb(205, 96, 165, 250)),
                CornerRadius = new CornerRadius(10),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(59, 130, 246),
                    BlurRadius = 18,
                    ShadowDepth = 0,
                    Opacity = 0.85
                }
            };

            // 4 crisp corner brackets (#93C5FD)
            var tl = MakeCornerBracket("M 4,38 L 4,12 Q 4,4 12,4 L 38,4");
            var tr = MakeCornerBracket(string.Format("M {0},4 L {1},4 Q {2},4 {2},12 L {2},38", w - 38, w - 12, w - 4));
            var bl = MakeCornerBracket(string.Format("M 4,{0} L 4,{1} Q 4,{2} 12,{2} L 38,{2}", h - 38, h - 12, h - 4));
            var br = MakeCornerBracket(string.Format("M {0},{3} L {1},{3} Q {2},{3} {2},{4} L {2},{5}", w - 38, w - 12, w - 4, h - 4, h - 12, h - 38));

            var all = new FrameworkElement[] { topBand, botBand, leftBand, rightBand, tlBloom, trBloom, blBloom, brBloom, _innerFrame, tl, tr, bl, br };
            foreach (var el in all)
            {
                _auraElements.Add(el);
                _canvas.Children.Add(el);
            }
        }

        private Rectangle MakeRect(double x, double y, double w, double h, Brush fill)
        {
            var r = new Rectangle { Width = w, Height = h, Fill = fill, IsHitTestVisible = false };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            return r;
        }

        private Rectangle MakeCornerBloom(double x, double y, double size, Point origin)
        {
            var rb = new RadialGradientBrush
            {
                Center = origin,
                GradientOrigin = origin,
                RadiusX = 0.95,
                RadiusY = 0.95
            };
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(185, 59, 130, 246), 0.0));
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(90, 37, 99, 235), 0.42));
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 78, 216), 1.0));
            return MakeRect(x, y, size, size, rb);
        }

        private Path MakeCornerBracket(string pathData)
        {
            return new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(Color.FromArgb(240, 147, 197, 253)),
                StrokeThickness = 3.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Color.FromRgb(56, 189, 248), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.95 }
            };
        }

        private Border BuildTopPill(out TextBlock textOut)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Ellipse
            {
                Width = 8, Height = 8,
                Fill = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
                Margin = new Thickness(0, 0, 8, 0),
                Effect = new DropShadowEffect { Color = Color.FromRgb(56, 189, 248), BlurRadius = 8, ShadowDepth = 0 }
            });
            textOut = new TextBlock
            {
                Text = "ZHILLY · Ready · Ctrl+Alt+Q to Stop",
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            sp.Children.Add(textOut);

            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(232, 11, 18, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, 96, 165, 250)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(15, 7, 15, 7),
                Child = sp,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Color.FromRgb(59, 130, 246), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.7 }
            };
            Canvas.SetTop(pill, 12);
            CenterTopPill(pill);
            return pill;
        }

        private void CenterTopPill(Border pill)
        {
            pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double pw = pill.DesiredSize.Width;
            if (pw <= 0) pw = 290;
            Canvas.SetLeft(pill, Math.Max(16, (_screenW - pw) / 2.0));
        }

        private Grid BuildBlackRoundedCursor()
        {
            // Exact solid-black rounded pointer matching icons8 reference silhouette (media_1798459974595_2daff107.png)
            var g = new Grid { Width = 34, Height = 38, IsHitTestVisible = false };
            var pointer = new Path
            {
                Data = Geometry.Parse("M 2,2 L 2,26 Q 2,29 5,27.5 L 11,22 Q 13,20.5 16,20.5 L 24,21.5 Q 27.5,21.5 25.5,18.5 L 6,1.5 Q 2,-0.5 2,2 Z"),
                Fill = Brushes.Black,
                Stroke = Brushes.White,
                StrokeThickness = 2.0,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(0, 0, 0),
                    BlurRadius = 7,
                    ShadowDepth = 2,
                    Opacity = 0.65
                }
            };
            g.Children.Add(pointer);
            Canvas.SetLeft(g, _curX);
            Canvas.SetTop(g, _curY);
            return g;
        }

        private Border BuildCursorPill(out TextBlock textOut)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Ellipse
            {
                Width = 7, Height = 7,
                Fill = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                Margin = new Thickness(0, 0, 6, 0)
            });
            textOut = new TextBlock
            {
                Text = "Ready",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                MaxWidth = 240,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(textOut);

            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(230, 11, 18, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(215, 96, 165, 250)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4, 11, 4),
                Child = sp,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Color.FromRgb(59, 130, 246), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.5 }
            };
            return pill;
        }

        private void PositionCursorPill(double x, double y)
        {
            double px = x + 22;
            double py = y + 20;
            if (px + 220 > _screenW) px = x - 210;
            if (py + 34 > _screenH) py = y - 34;
            Canvas.SetLeft(_cursorPill, Math.Max(8, px));
            Canvas.SetTop(_cursorPill, Math.Max(8, py));
        }

        public void SetOverlayActive(bool active, string statusText)
        {
            _active = active;
            var vis = active ? Visibility.Visible : Visibility.Collapsed;
            foreach (var el in _auraElements) el.Visibility = vis;
            _topPill.Visibility = vis;
            _cursorGroup.Visibility = vis;
            _cursorPill.Visibility = vis;

            if (!string.IsNullOrWhiteSpace(statusText))
            {
                _topPillText.Text = "ZHILLY · " + statusText + " · Ctrl+Alt+Q to Stop";
                _cursorPillText.Text = statusText;
                CenterTopPill(_topPill);
            }

            if (active)
            {
                if (!IsVisible) Show();
                if (!_animTimer.IsEnabled) _animTimer.Start();
            }
            else
            {
                if (_animTimer.IsEnabled && _ripples.Count == 0) _animTimer.Stop();
            }
        }

        public void UpdateStepText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (text.Length > 54) text = text.Substring(0, 54) + "...";
            _topPillText.Text = "ZHILLY · " + text + " · Ctrl+Alt+Q to Stop";
            _cursorPillText.Text = text;
            CenterTopPill(_topPill);
        }

        public void MoveCursorTo(double dipX, double dipY, string label, int durationMs, bool moveRealMouse)
        {
            if (!_active) SetOverlayActive(true, label ?? "Working...");
            if (!string.IsNullOrWhiteSpace(label)) UpdateStepText(label);

            _startX = _curX;
            _startY = _curY;
            _targetX = Math.Max(2, Math.Min(_screenW - 8, dipX));
            _targetY = Math.Max(2, Math.Min(_screenH - 8, dipY));
            _moveDurationMs = Math.Max(60, durationMs);
            _moveStartTick = Environment.TickCount;
            _moving = true;
            if (!_animTimer.IsEnabled) _animTimer.Start();

            if (moveRealMouse)
            {
                double sx = NativeDesktop.GetPrimaryScreenSize().Width / Math.Max(1.0, _screenW);
                double sy = NativeDesktop.GetPrimaryScreenSize().Height / Math.Max(1.0, _screenH);
                NativeDesktop.SetCursorPos((int)Math.Round(_targetX * sx), (int)Math.Round(_targetY * sy));
            }
        }

        public void SpawnRipple(double dipX, double dipY, bool rightClick)
        {
            if (!_active) return;
            var color = rightClick ? Color.FromRgb(245, 158, 11) : Color.FromRgb(96, 165, 250);
            var ell = new Ellipse
            {
                Width = 10, Height = 10,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 2.6,
                Fill = new SolidColorBrush(Color.FromArgb(65, color.R, color.G, color.B)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(ell, dipX - 5);
            Canvas.SetTop(ell, dipY - 5);
            _canvas.Children.Add(ell);
            _ripples.Add(new RippleItem { Shape = ell, X = dipX, Y = dipY, StartTick = Environment.TickCount, DurationMs = 380 });
            if (!_animTimer.IsEnabled) _animTimer.Start();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            // Breathing blue aura glow
            if (_active)
            {
                _phase += 0.06;
                double op = 0.80 + 0.20 * Math.Sin(_phase);
                for (int i = 0; i < _auraElements.Count; i++)
                {
                    _auraElements[i].Opacity = op;
                }
            }

            // Smooth fast cubic ease-out cursor glide
            if (_moving)
            {
                double elapsed = unchecked(Environment.TickCount - (int)_moveStartTick);
                double t = Math.Max(0, Math.Min(1.0, elapsed / _moveDurationMs));
                double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                _curX = _startX + (_targetX - _startX) * ease;
                _curY = _startY + (_targetY - _startY) * ease;
                Canvas.SetLeft(_cursorGroup, _curX - 2);
                Canvas.SetTop(_cursorGroup, _curY - 2);
                PositionCursorPill(_curX, _curY);
                if (t >= 1.0) _moving = false;
            }

            // Expanding click ripples
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                var r = _ripples[i];
                double k = unchecked(Environment.TickCount - (int)r.StartTick) / r.DurationMs;
                if (k >= 1.0)
                {
                    _canvas.Children.Remove(r.Shape);
                    _ripples.RemoveAt(i);
                }
                else
                {
                    double sz = 10 + k * 54;
                    r.Shape.Width = sz;
                    r.Shape.Height = sz;
                    r.Shape.Opacity = 1.0 - k;
                    Canvas.SetLeft(r.Shape, r.X - sz / 2.0);
                    Canvas.SetTop(r.Shape, r.Y - sz / 2.0);
                }
            }

            if (!_active && _ripples.Count == 0)
            {
                _animTimer.Stop();
            }
        }
    }

    public class ZhillyHudWindow : Window
    {
        public event Action<bool> PermissionClicked;
        public event Action StopClicked;
        public event Action PreviewAuraClicked;

        private readonly Ellipse _connDot;
        private readonly TextBlock _connText;
        private readonly TextBlock _langBadge;
        private readonly TextBlock _stepText;
        private readonly Border _permCard;
        private readonly TextBlock _permPromptText;
        private readonly TextBlock _permTaskText;
        private readonly Button _previewBtn;
        private readonly Canvas _faceCanvas;
        private readonly Ellipse _leftEye;
        private readonly Ellipse _rightEye;
        private readonly Rectangle _leftLid;
        private readonly Rectangle _rightLid;
        private readonly TextBlock _heartGlyph;
        private readonly DispatcherTimer _faceTimer;
        private readonly List<Rectangle> _eqBars = new List<Rectangle>();

        private string _emotion = "idle";
        private double _t;
        private bool _previewActive;
        private const int HOTKEY_ID = 9001;

        public ZhillyHudWindow()
        {
            Title = "Zhilly AI v1.1.7";
            Width = 294;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Left = Math.Max(12, SystemParameters.PrimaryScreenWidth - 310);
            Top = 20;

            var root = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(242, 10, 16, 30)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(225, 59, 130, 246)),
                BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(12),
                Effect = new DropShadowEffect { Color = Color.FromRgb(37, 99, 235), BlurRadius = 20, ShadowDepth = 2, Opacity = 0.55 }
            };

            var stack = new StackPanel();
            root.Child = stack;

            // Header bar (draggable)
            var header = new Grid { Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.SizeAll };
            header.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _connDot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(251, 191, 36)), Margin = new Thickness(0, 0, 6, 0) };
            titleStack.Children.Add(_connDot);
            titleStack.Children.Add(new TextBlock
            {
                Text = "ZHILLY AI v1.1.7",
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.Bold
            });
            header.Children.Add(titleStack);

            _langBadge = new TextBlock
            {
                Text = "EN",
                Foreground = new SolidColorBrush(Color.FromRgb(147, 197, 253)),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_langBadge, 1);
            header.Children.Add(_langBadge);

            var closeBtn = new Button
            {
                Content = "×",
                Width = 22, Height = 22,
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                BorderThickness = new Thickness(0),
                FontSize = 15,
                Cursor = Cursors.Hand,
                Padding = new Thickness(0)
            };
            closeBtn.Click += (s, e) => Application.Current.Shutdown();
            Grid.SetColumn(closeBtn, 2);
            header.Children.Add(closeBtn);
            stack.Children.Add(header);

            // Animated Zhilly eyes/face canvas
            var faceWrap = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(4, 9, 20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 96, 165, 250)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Height = 76,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _faceCanvas = new Canvas { Width = 266, Height = 74, ClipToBounds = true };
            faceWrap.Child = _faceCanvas;

            var eyeGlow = new DropShadowEffect { Color = Color.FromRgb(56, 189, 248), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            _leftEye = new Ellipse { Width = 28, Height = 36, Fill = new SolidColorBrush(Color.FromRgb(56, 189, 248)), Effect = eyeGlow };
            _rightEye = new Ellipse { Width = 28, Height = 36, Fill = new SolidColorBrush(Color.FromRgb(56, 189, 248)), Effect = eyeGlow };
            Canvas.SetLeft(_leftEye, 82); Canvas.SetTop(_leftEye, 19);
            Canvas.SetLeft(_rightEye, 156); Canvas.SetTop(_rightEye, 19);

            _leftLid = new Rectangle { Width = 34, Height = 2, Fill = new SolidColorBrush(Color.FromRgb(4, 9, 20)), Visibility = Visibility.Collapsed };
            _rightLid = new Rectangle { Width = 34, Height = 2, Fill = new SolidColorBrush(Color.FromRgb(4, 9, 20)), Visibility = Visibility.Collapsed };
            Canvas.SetLeft(_leftLid, 79); Canvas.SetTop(_leftLid, 16);
            Canvas.SetLeft(_rightLid, 153); Canvas.SetTop(_rightLid, 16);

            _heartGlyph = new TextBlock
            {
                Text = "♥   ♥",
                Foreground = new SolidColorBrush(Color.FromRgb(244, 114, 182)),
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Color.FromRgb(244, 114, 182), BlurRadius = 12, ShadowDepth = 0 }
            };
            Canvas.SetLeft(_heartGlyph, 86);
            Canvas.SetTop(_heartGlyph, 20);

            _faceCanvas.Children.Add(_leftEye);
            _faceCanvas.Children.Add(_rightEye);
            _faceCanvas.Children.Add(_leftLid);
            _faceCanvas.Children.Add(_rightLid);
            _faceCanvas.Children.Add(_heartGlyph);

            for (int i = 0; i < 7; i++)
            {
                var bar = new Rectangle
                {
                    Width = 5, Height = 6, RadiusX = 2.5, RadiusY = 2.5,
                    Fill = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                    Visibility = Visibility.Collapsed
                };
                Canvas.SetLeft(bar, 101 + i * 10);
                Canvas.SetTop(bar, 60);
                _eqBars.Add(bar);
                _faceCanvas.Children.Add(bar);
            }
            stack.Children.Add(faceWrap);

            // Connection status line
            _connText = new TextBlock
            {
                Text = "Searching for T-Embed on Wi-Fi...",
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                FontSize = 10.5,
                Margin = new Thickness(2, 0, 2, 6),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            stack.Children.Add(_connText);

            // Live Step box
            var stepBox = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(180, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, 96, 165, 250)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 7, 9, 7),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _stepText = new TextBlock
            {
                Text = "Ready — zero PowerShell, instant native control.",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap
            };
            stepBox.Child = _stepText;
            stack.Children.Add(stepBox);

            // Collapsible Localized Permission Card
            _permCard = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 23, 37, 84)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            var pStack = new StackPanel();
            _permTaskText = new TextBlock
            {
                Text = "Permission Requested",
                Foreground = new SolidColorBrush(Color.FromRgb(147, 197, 253)),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 3)
            };
            _permPromptText = new TextBlock
            {
                Text = "I need your permission to control your computer. Say yes to start, say no to cancel.",
                Foreground = Brushes.White,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 7)
            };
            var pBtns = new Grid();
            pBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var yesBtn = MakeFlatButton("✓ YES / START", Color.FromRgb(16, 185, 129), Brushes.Black);
            yesBtn.Click += (s, e) => { HidePermissionCard(); if (PermissionClicked != null) PermissionClicked(true); };
            var noBtn = MakeFlatButton("✕ NO", Color.FromRgb(51, 65, 85), Brushes.White);
            noBtn.Click += (s, e) => { HidePermissionCard(); if (PermissionClicked != null) PermissionClicked(false); };
            Grid.SetColumn(noBtn, 2);
            pBtns.Children.Add(yesBtn);
            pBtns.Children.Add(noBtn);
            pStack.Children.Add(_permTaskText);
            pStack.Children.Add(_permPromptText);
            pStack.Children.Add(pBtns);
            _permCard.Child = pStack;
            stack.Children.Add(_permCard);

            // Bottom Action Row: Aura Preview + Red STOP button
            var botRow = new Grid();
            botRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            botRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            botRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _previewBtn = MakeFlatButton("✦ Aura Preview", Color.FromRgb(30, 41, 59), new SolidColorBrush(Color.FromRgb(191, 219, 254)));
            _previewBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(140, 96, 165, 250));
            _previewBtn.BorderThickness = new Thickness(1);
            _previewBtn.Click += (s, e) => { if (PreviewAuraClicked != null) PreviewAuraClicked(); };

            var stopBtn = MakeFlatButton("■ STOP", Color.FromRgb(220, 38, 38), Brushes.White);
            stopBtn.ToolTip = "Emergency Stop (Ctrl+Alt+Q)";
            stopBtn.Click += (s, e) => { HidePermissionCard(); if (StopClicked != null) StopClicked(); };
            Grid.SetColumn(stopBtn, 2);

            botRow.Children.Add(_previewBtn);
            botRow.Children.Add(stopBtn);
            stack.Children.Add(botRow);

            Content = root;

            _faceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _faceTimer.Tick += OnFaceTick;
            _faceTimer.Start();
        }

        private Button MakeFlatButton(string text, Color bg, Brush fg)
        {
            return new Button
            {
                Content = text,
                Background = new SolidColorBrush(bg),
                Foreground = fg,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 7, 8, 7),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            var src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);
            NativeDesktop.RegisterHotKey(hwnd, HOTKEY_ID, NativeDesktop.MOD_CONTROL | NativeDesktop.MOD_ALT, NativeDesktop.VK_Q);
        }

        protected override void OnClosed(EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeDesktop.UnregisterHotKey(hwnd, HOTKEY_ID);
            _faceTimer.Stop();
            base.OnClosed(e);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeDesktop.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                handled = true;
                HidePermissionCard();
                if (StopClicked != null) StopClicked();
            }
            return IntPtr.Zero;
        }

        public void SetConnection(bool connected, string info, string lang)
        {
            _connDot.Fill = new SolidColorBrush(connected ? Color.FromRgb(52, 211, 153) : Color.FromRgb(251, 191, 36));
            _connText.Text = info;
            if (!string.IsNullOrWhiteSpace(lang))
            {
                _langBadge.Text = lang.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "AR"
                                : lang.StartsWith("tr", StringComparison.OrdinalIgnoreCase) ? "TR" : "EN";
            }
        }

        public void SetStep(string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) _stepText.Text = text;
        }

        public void SetEmotion(string emotion)
        {
            _emotion = string.IsNullOrWhiteSpace(emotion) ? "idle" : emotion.ToLowerInvariant();
        }

        public void SetPreviewState(bool active)
        {
            _previewActive = active;
            _previewBtn.Content = active ? "✦ Hide Aura" : "✦ Aura Preview";
            _previewBtn.Background = new SolidColorBrush(active ? Color.FromRgb(37, 99, 235) : Color.FromRgb(30, 41, 59));
        }

        public void ShowPermissionCard(string task, string prompt)
        {
            _permTaskText.Text = string.IsNullOrWhiteSpace(task) ? "Permission Requested" : ("Task: " + task);
            _permPromptText.Text = string.IsNullOrWhiteSpace(prompt)
                ? "I need your permission to control your computer. Say yes to start, say no to cancel."
                : prompt;
            _permCard.Visibility = Visibility.Visible;
            SetEmotion("thinking");
        }

        public void HidePermissionCard()
        {
            _permCard.Visibility = Visibility.Collapsed;
        }

        private void OnFaceTick(object sender, EventArgs e)
        {
            _t += 0.055;
            bool isLove = _emotion.Contains("love");
            bool isListen = _emotion.Contains("listen");
            bool isThink = _emotion.Contains("think");
            bool isWork = _emotion.Contains("work") || _emotion.Contains("act") || _previewActive;
            bool isAngry = _emotion.Contains("angry");
            bool isSad = _emotion.Contains("sad");
            bool isHappy = _emotion.Contains("happy");

            _heartGlyph.Visibility = isLove ? Visibility.Visible : Visibility.Collapsed;
            _leftEye.Visibility = isLove ? Visibility.Collapsed : Visibility.Visible;
            _rightEye.Visibility = isLove ? Visibility.Collapsed : Visibility.Visible;

            Color eyeColor = isAngry ? Color.FromRgb(248, 113, 113)
                           : isWork  ? Color.FromRgb(96, 165, 250)
                           : isHappy ? Color.FromRgb(52, 211, 153)
                           : isSad   ? Color.FromRgb(125, 211, 252)
                           : Color.FromRgb(56, 189, 248);
            _leftEye.Fill = new SolidColorBrush(eyeColor);
            _rightEye.Fill = new SolidColorBrush(eyeColor);

            double blinkCycle = Math.Sin(_t * 0.85);
            double eyeH = (blinkCycle > 0.965 && !isWork) ? 4 : (isHappy ? 22 : (isSad ? 26 : 36));
            double eyeW = isWork ? 30 : 28;
            double offX = isThink ? Math.Sin(_t * 2.2) * 14 : (isWork ? Math.Sin(_t * 3.1) * 8 : 0);
            double offY = isHappy ? -3 : (isSad ? 6 : 0);

            _leftEye.Width = eyeW; _leftEye.Height = eyeH;
            _rightEye.Width = eyeW; _rightEye.Height = eyeH;
            Canvas.SetLeft(_leftEye, 82 + offX);
            Canvas.SetLeft(_rightEye, 156 + offX);
            Canvas.SetTop(_leftEye, 37 - eyeH / 2 + offY);
            Canvas.SetTop(_rightEye, 37 - eyeH / 2 + offY);

            foreach (var bar in _eqBars) bar.Visibility = isListen ? Visibility.Visible : Visibility.Collapsed;
            if (isListen)
            {
                for (int i = 0; i < _eqBars.Count; i++)
                {
                    double h = 5 + Math.Abs(Math.Sin(_t * 4.5 + i * 0.8)) * 18;
                    _eqBars[i].Height = h;
                    Canvas.SetTop(_eqBars[i], 68 - h);
                }
            }
        }
    }
}
