using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace SwivoraWin
{
    public enum NotchSide { Left, Right }

    public static class SwivoraIcons
    {
        public static readonly string[] AllKeys =
        {
            "study", "code", "dumbbell", "book", "flame",
            "drop", "heart", "bolt", "music", "moon", "star"
        };

        public static readonly string[] PaletteHex =
        {
            "#FF8A3D", "#4ADE80", "#38BDF8", "#A855F7",
            "#60A5FA", "#F472B6", "#FACC15", "#2DD4BF"
        };

        private static readonly Dictionary<string, string> RawPaths = new Dictionary<string, string>
        {
            { "study",    "M2,9 L12,4 L22,9 L12,14 Z M6,11.5 L6,16.5 C6,18.2 8.7,19.5 12,19.5 C15.3,19.5 18,18.2 18,16.5 L18,11.5 M21,9.5 L21,16" },
            { "code",     "M8,6 L3,12 L8,18 M16,6 L21,12 L16,18 M14,4 L10,20" },
            { "dumbbell", "M3,9 L5,9 L5,15 L3,15 Z M6,7 L8,7 L8,17 L6,17 Z M8,11 L16,11 L16,13 L8,13 Z M16,7 L18,7 L18,17 L16,17 Z M19,9 L21,9 L21,15 L19,15 Z" },
            { "book",     "M4,5 C7,5 10,6 12,8 C14,6 17,5 20,5 L20,18 C17,18 14,19 12,21 C10,19 7,18 4,18 Z M12,8 L12,21" },
            { "flame",    "M12,3 C12,3 17,8 17,13 C17,16.5 14.8,19.5 12,20.5 C9.2,19.5 7,16.5 7,13 C7,10.5 8.5,8.5 9.5,7.5 C9.5,9.5 10.5,10.5 11.5,10.5 C10.8,8.2 12,3 12,3 Z" },
            { "drop",     "M12,3 C12,3 6,10.5 6,14.5 C6,17.8 8.7,20.5 12,20.5 C15.3,20.5 18,17.8 18,14.5 C18,10.5 12,3 12,3 Z" },
            { "heart",    "M12,20 C12,20 4,14.8 4,9.2 C4,6.5 6.1,4.5 8.6,4.5 C10.2,4.5 11.4,5.4 12,6.6 C12.6,5.4 13.8,4.5 15.4,4.5 C17.9,4.5 20,6.5 20,9.2 C20,14.8 12,20 12,20 Z" },
            { "bolt",     "M13,2 L5,13 L11,13 L10,22 L19,10 L13,10 Z" },
            { "music",    "M9,18 A2.5,2.5 0 1 1 9,13 A2.5,2.5 0 1 1 9,18 Z M11,15 L11,5 L19,3.5 L19,13 M17,16 A2.5,2.5 0 1 1 17,11 A2.5,2.5 0 1 1 17,16 Z" },
            { "moon",     "M19,14.5 A7.5,7.5 0 1 1 10.5,4.5 A6,6 0 0 0 19,14.5 Z" },
            { "star",     "M12,3 L14.7,8.7 L21,9.5 L16.3,13.9 L17.5,20.2 L12,17.1 L6.5,20.2 L7.7,13.9 L3,9.5 L9.3,8.7 Z" },
            { "upload",   "M12,15 L12,4 M8,8 L12,4 L16,8 M4,16 L4,19 C4,20 5,20 6,20 L18,20 C19,20 20,20 20,19 L20,16" },
            { "folder",   "M3,6 C3,5 4,4 5,4 L9.5,4 L11.5,6.5 L19,6.5 C20,6.5 21,7.5 21,8.5 L21,18 C21,19 20,20 19,20 L5,20 C4,20 3,19 3,18 Z" },
            { "file",     "M6,3 L14,3 L19,8 L19,20 C19,20.6 18.5,21 18,21 L6,21 C5.5,21 5,20.6 5,20 L5,4 C5,3.4 5.5,3 6,3 Z M14,3 L14,8 L19,8" },
            { "image",    "M4,5 L20,5 L20,19 L4,19 Z M8.5,9.5 A1.5,1.5 0 1 1 8.5,9.4 Z M4,16 L9,11.5 L13,15 L16,12.5 L20,16" },
            { "sun",      "M12,8 A4,4 0 1 1 11.9,8 Z M12,2 L12,5 M12,19 L12,22 M2,12 L5,12 M19,12 L22,12 M4.9,4.9 L7,7 M17,17 L19.1,19.1 M19.1,4.9 L17,7 M7,17 L4.9,19.1" },
            { "mic",      "M12,3 C10.3,3 9,4.3 9,6 L9,12 C9,13.7 10.3,15 12,15 C13.7,15 15,13.7 15,12 L15,6 C15,4.3 13.7,3 12,3 Z M6,11 C6,14.3 8.7,17 12,17 C15.3,17 18,14.3 18,11 M12,17 L12,21 M9,21 L15,21" },
            { "micoff",   "M9,6 L9,12 C9,13.7 10.3,15 12,15 M15,11 L15,6 C15,4.3 13.7,3 12,3 M6,11 C6,14.3 8.7,17 12,17 M12,17 L12,21 M3,3 L21,21" },
            { "snip",     "M6,8 A2.5,2.5 0 1 1 6,3 A2.5,2.5 0 1 1 6,8 Z M6,21 A2.5,2.5 0 1 1 6,16 A2.5,2.5 0 1 1 6,21 Z M8,7 L19,17 M8,17 L19,7" },
            { "scan",     "M4,8 L4,5 C4,4.5 4.5,4 5,4 L8,4 M16,4 L19,4 C19.5,4 20,4.5 20,5 L20,8 M20,16 L20,19 C20,19.5 19.5,20 19,20 L16,20 M8,20 L5,20 C4.5,20 4,19.5 4,19 L4,16 M7,12 L17,12" },
            { "cpu",      "M7,7 L17,7 L17,17 L7,17 Z M9,3 L9,7 M15,3 L15,7 M9,17 L9,21 M15,17 L15,21 M3,9 L7,9 M3,15 L7,15 M17,9 L21,9 M17,15 L21,15" },
            { "ram",      "M3,8 L21,8 L21,16 L3,16 Z M7,11 L7,13 M11,11 L11,13 M15,11 L15,13 M17,16 L17,18 M7,16 L7,18" },
            { "battery",  "M3,8 L19,8 L19,16 L3,16 Z M19,10.5 L21.5,10.5 L21.5,13.5 L19,13.5 Z M6,10.5 L14,10.5 L14,13.5 L6,13.5 Z" },
            { "clip",     "M8,4 L16,4 L16,7 L8,7 Z M6,5.5 L4.5,5.5 L4.5,20 L19.5,20 L19.5,5.5 L18,5.5" },
            { "note",     "M5,4 L19,4 L19,16 L15,20 L5,20 Z M15,20 L15,16 L19,16 M8,9 L16,9 M8,13 L13,13" }
        };

        private static readonly Dictionary<string, Geometry> Cache = new Dictionary<string, Geometry>();
        private static readonly SolidColorBrush StickerInk = new SolidColorBrush(Color.FromRgb(20, 20, 26));

        static SwivoraIcons()
        {
            StickerInk.Freeze();
        }

        public static string PastelForHex(string hex)
        {
            switch ((hex ?? "").ToUpperInvariant())
            {
                case "#FF8A3D": return "#FFA585";
                case "#4ADE80": return "#86EFAC";
                case "#38BDF8": return "#7DD3FC";
                case "#A855F7": return "#C4B5FD";
                case "#60A5FA": return "#93C5FD";
                case "#F472B6": return "#F9A8D4";
                case "#FACC15": return "#FDE047";
                case "#2DD4BF": return "#5EEAD4";
                case "#FB7185": return "#FDA4AF";
                case "#C084FC": return "#D8B4FE";
                default: return string.IsNullOrWhiteSpace(hex) ? "#7DD3FC" : hex;
            }
        }

        private static Geometry GetGeometry(string key, out bool strokeOnly)
        {
            string k = (key ?? "star").ToLowerInvariant();
            if (!RawPaths.ContainsKey(k)) k = "star";

            Geometry geom;
            if (!Cache.TryGetValue(k, out geom))
            {
                geom = Geometry.Parse(RawPaths[k]);
                geom.Freeze();
                Cache[k] = geom;
            }

            strokeOnly = (k == "code" || k == "book" || k == "music" || k == "study" ||
                          k == "upload" || k == "file" || k == "image" || k == "sun" ||
                          k == "mic" || k == "micoff" || k == "snip" || k == "scan" ||
                          k == "cpu" || k == "ram" || k == "battery" || k == "clip" || k == "note");
            return geom;
        }

        public static UIElement Build(string key, Brush brush, double size = 15)
        {
            bool strokeOnly;
            var geom = GetGeometry(key, out strokeOnly);
            return new Path
            {
                Data = geom,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                Fill = strokeOnly ? Brushes.Transparent : brush,
                Stroke = brush,
                StrokeThickness = strokeOnly ? 1.85 : 0.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        public static UIElement BuildSticker(string key, string colorHex, double size = 24, double tiltDeg = -8.0)
        {
            bool strokeOnly;
            var geom = GetGeometry(key, out strokeOnly);
            var pastel = SwivoraTheme.FromHex(PastelForHex(colorHex));

            var canvas = new Canvas { Width = 32, Height = 32 };
            var offset = new TranslateTransform(4, 4);
            offset.Freeze();

            var halo = new Path
            {
                Data = geom,
                RenderTransform = offset,
                Fill = pastel,
                Stroke = pastel,
                StrokeThickness = 8.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };

            var ink = new Path
            {
                Data = geom,
                RenderTransform = offset,
                Fill = strokeOnly ? Brushes.Transparent : StickerInk,
                Stroke = StickerInk,
                StrokeThickness = strokeOnly ? 2.15 : 1.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };

            canvas.Children.Add(halo);
            canvas.Children.Add(ink);

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(tiltDeg),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        public static Border BuildBadge(string key, string colorHex, double boxSize = 26, double iconSize = 22)
        {
            return new Border
            {
                Width = boxSize,
                Height = boxSize,
                Background = Brushes.Transparent,
                Child = BuildSticker(key, colorHex, iconSize, -7.0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }

    public static class SwivoraTheme
    {
        public static readonly SolidColorBrush PureBlack = Freeze(Color.FromArgb(246, 8, 8, 11));
        public static readonly SolidColorBrush CardDark = Freeze(Color.FromArgb(255, 22, 22, 27));
        public static readonly SolidColorBrush CardHover = Freeze(Color.FromArgb(255, 34, 34, 42));
        public static readonly SolidColorBrush PillIdle = Freeze(Color.FromArgb(255, 28, 28, 34));
        public static readonly SolidColorBrush PillActive = Freeze(Color.FromArgb(255, 244, 244, 248));
        public static readonly SolidColorBrush BorderSubtle = Freeze(Color.FromArgb(48, 255, 255, 255));
        public static readonly SolidColorBrush TextPrimary = Freeze(Color.FromRgb(245, 245, 248));
        public static readonly SolidColorBrush TextSecondary = Freeze(Color.FromRgb(148, 148, 160));
        public static readonly SolidColorBrush TextMuted = Freeze(Color.FromRgb(92, 92, 104));
        public static readonly SolidColorBrush DotActive = Freeze(Color.FromRgb(245, 245, 248));
        public static readonly SolidColorBrush DotEmpty = Freeze(Color.FromRgb(42, 42, 50));

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI, Arial");

        public static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static SolidColorBrush FromHex(string hex)
        {
            try { return Freeze((Color)ColorConverter.ConvertFromString(hex)); }
            catch { return Freeze(Colors.White); }
        }

        public static Button MakePillButton(string text, bool active = false, double fontSize = 11, double padX = 10, double padY = 4)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = UiFont,
                FontSize = fontSize,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? PureBlack : TextSecondary,
                Background = active ? PillActive : PillIdle,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(padX, padY, padX, padY),
                Cursor = Cursors.Hand
            };

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            return btn;
        }

        public static Button MakeCircleIconButton(string glyph, double size = 28, double fontSize = 13)
        {
            var btn = new Button
            {
                Content = glyph,
                Width = size,
                Height = size,
                FontFamily = UiFont,
                FontSize = fontSize,
                Foreground = TextSecondary,
                Background = PillIdle,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(size / 2.0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.MouseEnter += (s, e) => { btn.Background = CardHover; btn.Foreground = TextPrimary; };
            btn.MouseLeave += (s, e) => { btn.Background = PillIdle; btn.Foreground = TextSecondary; };
            return btn;
        }
    }

    public abstract class EdgeNotchWindow : Window
    {
        public NotchSide Side { get; private set; }
        public bool IsExpanded { get { return _expanded; } }
        protected Grid ContentHost { get; private set; }
        protected bool IsPinned { get; private set; }
        protected bool SuppressAutoCollapse { get; set; }
        public Func<bool> SuppressHoverCheck { get; set; }

        private readonly double _panelWidth;
        private readonly double _panelHeight;
        private readonly double _flare = 22.0;
        private readonly double _peekWidth = 10.0;
        private readonly double _peekHeight = 84.0;
        private readonly double _expandedTop;
        private readonly double _expandedHeight;
        private readonly TranslateTransform _slideTransform = new TranslateTransform();
        private readonly Grid _notchContainer;
        private readonly Border _peekPill;
        private readonly DispatcherTimer _hoverPoll;
        private readonly Action<bool> _onPinChanged;

        private bool _expanded;
        private DateTime _lastInsideUtc = DateTime.UtcNow;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        protected EdgeNotchWindow(NotchSide side, double panelWidth, double panelHeight, bool initiallyPinned, Action<bool> onPinChanged)
        {
            Side = side;
            _panelWidth = panelWidth;
            _panelHeight = panelHeight;
            IsPinned = initiallyPinned;
            _onPinChanged = onPinChanged;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            AllowDrop = true;
            _expandedHeight = panelHeight + (_flare * 2);

            var work = SystemParameters.WorkArea;
            _expandedTop = Math.Max(work.Top + 14, work.Top + (work.Height - _expandedHeight) / 2.0);
            Height = _expandedHeight;
            Top = _expandedTop;

            var outer = new Grid { Background = Brushes.Transparent, ClipToBounds = true };

            _peekPill = new Border
            {
                Width = 6,
                Height = _peekHeight,
                CornerRadius = side == NotchSide.Left ? new CornerRadius(0, 6, 6, 0) : new CornerRadius(6, 0, 0, 6),
                Background = new SolidColorBrush(Color.FromArgb(225, 12, 12, 16)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(135, 255, 255, 255)),
                BorderThickness = side == NotchSide.Left ? new Thickness(0, 1, 1, 1) : new Thickness(1, 1, 0, 1),
                HorizontalAlignment = side == NotchSide.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            _notchContainer = new Grid
            {
                Width = _panelWidth,
                Height = _expandedHeight,
                HorizontalAlignment = side == NotchSide.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                RenderTransform = _slideTransform
            };

            var notchPath = new Path
            {
                Fill = SwivoraTheme.PureBlack,
                Stroke = SwivoraTheme.BorderSubtle,
                StrokeThickness = 1,
                Data = BuildNotchGeometry(side, _panelWidth, _panelHeight, _flare, 22.0)
            };

            ContentHost = new Grid
            {
                Margin = new Thickness(13, _flare + 12, 13, _flare + 12)
            };

            _notchContainer.Children.Add(notchPath);
            _notchContainer.Children.Add(ContentHost);

            outer.Children.Add(_notchContainer);
            outer.Children.Add(_peekPill);
            Content = outer;

            PreviewDragEnter += (s, e) =>
            {
                _lastInsideUtc = DateTime.UtcNow;
                Expand();
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0) OnFileDragEnter(files);
                }
            };
            PreviewDragOver += (s, e) => { _lastInsideUtc = DateTime.UtcNow; };
            PreviewDragLeave += (s, e) => { OnFileDragLeave(); };

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
                OnNativeHandleReady(hwnd);
            };

            if (IsPinned)
            {
                _expanded = true;
                ApplyExpandedBounds();
                _slideTransform.X = 0;
                _peekPill.Visibility = Visibility.Collapsed;
            }
            else
            {
                _expanded = false;
                ApplyCollapsedBounds();
                _slideTransform.X = Side == NotchSide.Left ? -_panelWidth : _panelWidth;
                _peekPill.Visibility = Visibility.Visible;
            }

            _hoverPoll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
            _hoverPoll.Tick += OnHoverPoll;
            _hoverPoll.Start();
        }

        protected virtual void OnNativeHandleReady(IntPtr hwnd) { }
        protected virtual void OnExpandedChanged(bool expanded) { }
        protected virtual void OnFileDragEnter(string[] files) { }
        protected virtual void OnFileDragLeave() { }

        private void ApplyExpandedBounds()
        {
            var work = SystemParameters.WorkArea;
            double w = _panelWidth + 4;
            Height = _expandedHeight;
            Top = _expandedTop;
            Width = w;
            Left = Side == NotchSide.Left ? work.Left : (work.Right - w);
        }

        private void ApplyCollapsedBounds()
        {
            var work = SystemParameters.WorkArea;
            double centerY = _expandedTop + (_expandedHeight / 2.0);
            double h = _peekHeight + 8.0;
            Height = h;
            Top = centerY - (h / 2.0);
            Width = _peekWidth;
            Left = Side == NotchSide.Left ? work.Left : (work.Right - _peekWidth);
        }

        private void OnHoverPoll(object sender, EventArgs e)
        {
            if (IsPinned || SuppressAutoCollapse || Visibility != Visibility.Visible) return;

            POINT pt;
            if (!GetCursorPos(out pt)) return;

            double dpiX = 1.0, dpiY = 1.0;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                dpiX = src.CompositionTarget.TransformFromDevice.M11;
                dpiY = src.CompositionTarget.TransformFromDevice.M22;
            }

            double mx = pt.X * dpiX;
            double my = pt.Y * dpiY;
            var work = SystemParameters.WorkArea;

            if (!_expanded)
            {
                if (SuppressHoverCheck != null && SuppressHoverCheck()) return;
                double centerY = _expandedTop + (_expandedHeight / 2.0);
                if (LayoutLogic.IsInsidePeekPill(mx, my, work.Left, work.Right, centerY, _peekHeight, Side == NotchSide.Left))
                {
                    _lastInsideUtc = DateTime.UtcNow;
                    Expand();
                }
            }
            else
            {
                bool insidePanelX = Side == NotchSide.Left ? (mx <= work.Left + _panelWidth + 14) : (mx >= work.Right - _panelWidth - 14);
                bool insidePanelY = my >= _expandedTop - 12 && my <= _expandedTop + _expandedHeight + 12;

                if ((insidePanelX && insidePanelY) || IsKeyboardFocusWithin)
                {
                    _lastInsideUtc = DateTime.UtcNow;
                }
                else if ((DateTime.UtcNow - _lastInsideUtc).TotalMilliseconds > 340)
                {
                    Collapse();
                }
            }
        }

        public void SetPinned(bool pinned)
        {
            IsPinned = pinned;
            if (_onPinChanged != null) _onPinChanged(pinned);
            if (pinned) Expand();
            else
            {
                _lastInsideUtc = DateTime.UtcNow.AddSeconds(-1);
                Collapse();
            }
        }

        public void ToggleExpand()
        {
            if (_expanded) Collapse();
            else
            {
                _lastInsideUtc = DateTime.UtcNow.AddSeconds(2);
                Expand();
            }
        }

        public void Expand()
        {
            if (_expanded) return;
            _expanded = true;
            _peekPill.Visibility = Visibility.Collapsed;
            ApplyExpandedBounds();
            _slideTransform.BeginAnimation(TranslateTransform.XProperty, null);
            _slideTransform.X = Side == NotchSide.Left ? -_panelWidth : _panelWidth;

            var anim = new DoubleAnimation
            {
                To = 0,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            _slideTransform.BeginAnimation(TranslateTransform.XProperty, anim);
            OnExpandedChanged(true);
        }

        public void Collapse()
        {
            if (!_expanded) return;
            _expanded = false;
            double target = Side == NotchSide.Left ? -_panelWidth : _panelWidth;

            var anim = new DoubleAnimation
            {
                To = target,
                Duration = TimeSpan.FromMilliseconds(175),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            anim.Completed += (s, e) =>
            {
                if (!_expanded)
                {
                    ApplyCollapsedBounds();
                    _peekPill.Visibility = Visibility.Visible;
                    OnExpandedChanged(false);
                }
            };
            _slideTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        }

        private static Geometry BuildNotchGeometry(NotchSide side, double w, double bodyH, double f, double r)
        {
            double totalH = bodyH + 2 * f;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                if (side == NotchSide.Left)
                {
                    ctx.BeginFigure(new Point(0, 0), true, true);
                    ctx.QuadraticBezierTo(new Point(0, f), new Point(f, f), true, true);
                    ctx.LineTo(new Point(w - r, f), true, true);
                    ctx.QuadraticBezierTo(new Point(w, f), new Point(w, f + r), true, true);
                    ctx.LineTo(new Point(w, totalH - f - r), true, true);
                    ctx.QuadraticBezierTo(new Point(w, totalH - f), new Point(w - r, totalH - f), true, true);
                    ctx.LineTo(new Point(f, totalH - f), true, true);
                    ctx.QuadraticBezierTo(new Point(0, totalH - f), new Point(0, totalH), true, true);
                    ctx.LineTo(new Point(0, 0), true, true);
                }
                else
                {
                    ctx.BeginFigure(new Point(w, 0), true, true);
                    ctx.QuadraticBezierTo(new Point(w, f), new Point(w - f, f), true, true);
                    ctx.LineTo(new Point(r, f), true, true);
                    ctx.QuadraticBezierTo(new Point(0, f), new Point(0, f + r), true, true);
                    ctx.LineTo(new Point(0, totalH - f - r), true, true);
                    ctx.QuadraticBezierTo(new Point(0, totalH - f), new Point(r, totalH - f), true, true);
                    ctx.LineTo(new Point(w - f, totalH - f), true, true);
                    ctx.QuadraticBezierTo(new Point(w, totalH - f), new Point(w, totalH), true, true);
                    ctx.LineTo(new Point(w, 0), true, true);
                }
            }
            g.Freeze();
            return g;
        }
    }
}
