using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SwivoraWin
{
    public class LeftNotchWindow : EdgeNotchWindow
    {
        private readonly SwivoraState _state;
        private readonly Action _save;

        private readonly TextBox _searchBox;
        private readonly TextBlock _searchHint;
        private readonly Border _calcBanner;
        private readonly TextBlock _calcResultText;
        private readonly Dictionary<string, Button> _tabBtns = new Dictionary<string, Button>();
        private readonly Grid _bodyArea;
        private readonly TextBlock _toastText;
        private readonly Button _awakeBtn;
        private readonly Button _micBtn;
        private readonly Button _pinPill;

        private readonly DispatcherTimer _noteSaveTimer;
        private readonly DispatcherTimer _toastTimer;
        private TextBox _notesBox;
        private Grid _inlineAddRow;
        private TextBox _inlineAddBox;

        private IntPtr _hwnd;
        private bool _ignoreNextClip;
        private Point _dragStartPt;
        private string _lastCalcValue = "";
        private readonly Dictionary<string, BitmapImage> _thumbCache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);

        private const int WM_CLIPBOARDUPDATE = 0x031D;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        public LeftNotchWindow(SwivoraState state, Action save)
            : base(NotchSide.Left, 282, 488, state.LeftPinned, p => { state.LeftPinned = p; save(); })
        {
            _state = state;
            _save = save;

            _noteSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _noteSaveTimer.Tick += (s, e) => { _noteSaveTimer.Stop(); _save(); };

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toastText.Visibility = Visibility.Collapsed; };

            var dock = new DockPanel();

            var topStack = new StackPanel();
            var searchBorder = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(14),
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 6, 11, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var sg = new Grid();
            _searchHint = new TextBlock
            {
                Text = "Search or calc (e.g. 24*60)...",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                Foreground = SwivoraTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _searchBox = new TextBox
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                Foreground = SwivoraTheme.TextPrimary,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CaretBrush = SwivoraTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += OnSearchChanged;
            sg.Children.Add(_searchHint);
            sg.Children.Add(_searchBox);
            searchBorder.Child = sg;
            topStack.Children.Add(searchBorder);

            _calcBanner = new Border
            {
                Background = SwivoraTheme.FromHex("#132A30"),
                BorderBrush = SwivoraTheme.FromHex("#2DD4BF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed
            };
            _calcResultText = new TextBlock
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.FromHex("#5EEAD4")
            };
            _calcBanner.Child = _calcResultText;
            _calcBanner.MouseLeftButtonUp += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_lastCalcValue))
                {
                    CopyToClipboardSafe(_lastCalcValue);
                    ShowToast("Copied " + _lastCalcValue);
                }
            };
            topStack.Children.Add(_calcBanner);

            var tabs = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var tabName in new[] { "Drop", "Clips", "Notes", "Folders" })
            {
                string t = tabName;
                var btn = SwivoraTheme.MakePillButton(t, t == _state.LeftTab, 10.5, 6, 4);
                btn.Margin = new Thickness(2, 0, 2, 0);
                btn.Click += (s, e) => SelectTab(t);
                _tabBtns[t] = btn;
                tabs.Children.Add(btn);
            }
            topStack.Children.Add(tabs);

            _toastText = new TextBlock
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.FromHex("#4ADE80"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6),
                Visibility = Visibility.Collapsed
            };
            topStack.Children.Add(_toastText);

            DockPanel.SetDock(topStack, Dock.Top);
            dock.Children.Add(topStack);

            var bottomStack = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };

            var utilGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
            _awakeBtn = MakeColorIconPill("sun", "#FACC15", "Awake");
            _awakeBtn.Margin = new Thickness(0, 0, 3, 0);
            _awakeBtn.ToolTip = "Keep display & laptop awake (Caffeine)";
            _awakeBtn.Click += (s, e) =>
            {
                bool on = SystemTools.ToggleKeepAwake();
                UpdateAwakeBtn(on);
                ShowToast(on ? "Keep Awake ON" : "Keep Awake OFF");
            };

            _micBtn = MakeColorIconPill("mic", "#4ADE80", "Mic");
            _micBtn.Margin = new Thickness(2, 0, 2, 0);
            _micBtn.ToolTip = "Toggle default microphone mute";
            _micBtn.Click += (s, e) =>
            {
                bool muted;
                if (MicMuteController.TryToggleMute(out muted))
                {
                    UpdateMicBtn(muted);
                    ShowToast(muted ? "Mic Muted" : "Mic Live");
                }
                else ShowToast("No mic device");
            };

            var snipBtn = MakeColorIconPill("snip", "#C084FC", "Snip");
            snipBtn.Margin = new Thickness(3, 0, 0, 0);
            snipBtn.ToolTip = "Capture screenshot (Snipping Tool)";
            snipBtn.Click += (s, e) =>
            {
                if (!IsPinned) Collapse();
                SystemTools.LaunchSnippingTool();
            };

            utilGrid.Children.Add(_awakeBtn);
            utilGrid.Children.Add(_micBtn);
            utilGrid.Children.Add(snipBtn);
            bottomStack.Children.Add(utilGrid);

            var bottomBar = new Grid();
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var clearBtn = SwivoraTheme.MakeCircleIconButton("⌫", 28, 12);
            clearBtn.ToolTip = "Clear unpinned items in current tab";
            clearBtn.Click += (s, e) => ClearCurrentTab();
            Grid.SetColumn(clearBtn, 0);

            _pinPill = SwivoraTheme.MakePillButton(IsPinned ? "Pinned" : "Auto-Hide", false, 10.5, 14, 5);
            _pinPill.HorizontalAlignment = HorizontalAlignment.Center;
            _pinPill.Click += (s, e) =>
            {
                SetPinned(!IsPinned);
                _pinPill.Content = IsPinned ? "Pinned" : "Auto-Hide";
            };
            Grid.SetColumn(_pinPill, 1);

            var addBtn = SwivoraTheme.MakeCircleIconButton("+", 28, 15);
            addBtn.ToolTip = "Add item to current tab";
            addBtn.Click += (s, e) => AddForCurrentTab();
            Grid.SetColumn(addBtn, 2);

            bottomBar.Children.Add(clearBtn);
            bottomBar.Children.Add(_pinPill);
            bottomBar.Children.Add(addBtn);
            bottomStack.Children.Add(bottomBar);

            DockPanel.SetDock(bottomStack, Dock.Bottom);
            dock.Children.Add(bottomStack);

            _bodyArea = new Grid();
            dock.Children.Add(_bodyArea);

            ContentHost.Children.Add(dock);

            Drop += OnFilesDropped;
            DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effects = DragDropEffects.Copy;
                else
                    e.Effects = DragDropEffects.None;
                e.Handled = true;
            };

            Closed += (s, e) =>
            {
                if (_hwnd != IntPtr.Zero)
                    try { RemoveClipboardFormatListener(_hwnd); } catch { }
            };

            SyncMicState();
            RenderTab();
        }

        protected override void OnNativeHandleReady(IntPtr hwnd)
        {
            _hwnd = hwnd;
            try
            {
                AddClipboardFormatListener(hwnd);
                var src = HwndSource.FromHwnd(hwnd);
                if (src != null) src.AddHook(ClipboardWndProc);
            }
            catch (Exception ex) { AppLogger.Log("AddClipboardFormatListener", ex); }
        }

        protected override void OnExpandedChanged(bool expanded)
        {
            if (expanded) SyncMicState();
            else SystemTools.TrimMemory();
        }

        public void ToggleForSearch()
        {
            if (IsExpanded && !IsPinned) { Collapse(); return; }
            Expand();
            Activate();
            _searchBox.Focus();
            _searchBox.SelectAll();
        }

        public void OpenToClipsTab()
        {
            SelectTab("Clips");
            Expand();
            Activate();
        }

        public bool ToggleMicFromHotkey()
        {
            bool muted;
            if (MicMuteController.TryToggleMute(out muted))
            {
                UpdateMicBtn(muted);
                ShowToast(muted ? "Mic Muted" : "Mic Live");
                return muted;
            }
            return false;
        }

        private IntPtr ClipboardWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_CLIPBOARDUPDATE)
            {
                if (_ignoreNextClip)
                {
                    _ignoreNextClip = false;
                    return IntPtr.Zero;
                }
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string txt = Clipboard.GetText();
                        if (ClipboardLogic.AddClip(_state.Clips, txt, false))
                        {
                            _save();
                            if (_state.LeftTab == "Clips") RenderTab();
                        }
                    }
                }
                catch { }
            }
            return IntPtr.Zero;
        }

        private void OnSearchChanged(object sender, TextChangedEventArgs e)
        {
            string q = _searchBox.Text ?? "";
            _searchHint.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

            double val;
            if (QuickCalc.TryEvaluate(q, out val))
            {
                _lastCalcValue = Math.Abs(val - Math.Round(val)) < 1e-9
                    ? ((long)Math.Round(val)).ToString()
                    : val.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
                _calcResultText.Text = "= " + _lastCalcValue + "   (click to copy)";
                _calcBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _lastCalcValue = "";
                _calcBanner.Visibility = Visibility.Collapsed;
            }

            if (_state.LeftTab == "Clips" || _state.LeftTab == "Folders" || _state.LeftTab == "Drop")
                RenderTab();
        }

        private void SelectTab(string tab)
        {
            _state.LeftTab = tab;
            foreach (var kv in _tabBtns)
            {
                bool act = kv.Key == tab;
                kv.Value.Background = act ? SwivoraTheme.PillActive : SwivoraTheme.PillIdle;
                kv.Value.Foreground = act ? SwivoraTheme.PureBlack : SwivoraTheme.TextSecondary;
                kv.Value.FontWeight = act ? FontWeights.SemiBold : FontWeights.Normal;
            }
            _save();
            RenderTab();
        }

        private void OnFilesDropped(object sender, DragEventArgs e)
        {
            try
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;

                int added = 0;
                foreach (var f in files)
                {
                    if (ClipboardLogic.AddDroppedFile(_state.DroppedFiles, f)) added++;
                }
                if (added > 0)
                {
                    _save();
                    SelectTab("Drop");
                    ShowToast(string.Format("Parked {0} item{1}", added, added == 1 ? "" : "s"));
                }
            }
            catch (Exception ex) { AppLogger.Log("OnFilesDropped", ex); }
        }

        private void RenderTab()
        {
            _bodyArea.Children.Clear();
            string q = (_searchBox.Text ?? "").Trim().ToLowerInvariant();
            if (_state.LeftTab == "Drop") _bodyArea.Children.Add(BuildDropTab(q));
            else if (_state.LeftTab == "Clips") _bodyArea.Children.Add(BuildClipsTab(q));
            else if (_state.LeftTab == "Notes") _bodyArea.Children.Add(BuildNotesTab());
            else _bodyArea.Children.Add(BuildFoldersTab(q));
        }

        private UIElement BuildDropTab(string q)
        {
            var dock = new DockPanel();

            var dropZoneHost = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            var dropFill = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(12)
            };
            var dottedRect = new System.Windows.Shapes.Rectangle
            {
                RadiusX = 12,
                RadiusY = 12,
                Stroke = new SolidColorBrush(Color.FromArgb(185, 255, 255, 255)),
                StrokeThickness = 1.4,
                StrokeDashArray = new DoubleCollection { 4, 3 },
                IsHitTestVisible = false
            };
            var dzStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(10, 10, 10, 10)
            };
            var uploadBadge = SwivoraIcons.BuildBadge("upload", "#38BDF8", 28, 15);
            uploadBadge.HorizontalAlignment = HorizontalAlignment.Center;
            uploadBadge.Margin = new Thickness(0, 0, 0, 5);
            dzStack.Children.Add(uploadBadge);
            dzStack.Children.Add(new TextBlock
            {
                Text = "Drag files onto left edge",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            dzStack.Children.Add(new TextBlock
            {
                Text = "Park here, then drag out to any app",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 9.5,
                Foreground = SwivoraTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
            dropZoneHost.Children.Add(dropFill);
            dropZoneHost.Children.Add(dottedRect);
            dropZoneHost.Children.Add(dzStack);
            DockPanel.SetDock(dropZoneHost, Dock.Top);
            dock.Children.Add(dropZoneHost);

            var validFiles = _state.DroppedFiles.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (validFiles.Count != _state.DroppedFiles.Count)
            {
                _state.DroppedFiles = validFiles;
                _save();
            }

            if (validFiles.Count > 1)
            {
                var dragAllBtn = SwivoraTheme.MakePillButton(string.Format("Drag All ({0} items)", validFiles.Count), true, 10.5, 10, 5);
                dragAllBtn.Margin = new Thickness(0, 0, 0, 8);
                dragAllBtn.PreviewMouseLeftButtonDown += (s, e) => { _dragStartPt = e.GetPosition(this); };
                dragAllBtn.MouseMove += (s, e) =>
                {
                    if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - _dragStartPt).Length > 6)
                        BeginFileDragOut(validFiles.ToArray());
                };
                DockPanel.SetDock(dragAllBtn, Dock.Top);
                dock.Children.Add(dragAllBtn);
            }

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            var list = new StackPanel();

            foreach (var path in validFiles)
            {
                string p = path;
                string name = Path.GetFileName(p);
                if (string.IsNullOrEmpty(name)) name = p;
                if (!string.IsNullOrEmpty(q) && !name.ToLowerInvariant().Contains(q)) continue;

                string sub = Directory.Exists(p) ? "Folder" : FormatFileSize(p);

                var card = new Border
                {
                    Background = SwivoraTheme.CardDark,
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9, 7, 7, 7),
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                bool isDir = Directory.Exists(p);
                string ext = FileConverterLogic.NormalizeExtension(p);
                string cat = FileConverterLogic.DetectCategory(ext);
                UIElement leadingIcon;
                BitmapImage thumb = (!isDir && cat == "image") ? GetDropThumbnail(p) : null;
                if (thumb != null)
                {
                    leadingIcon = new Border
                    {
                        Width = 28,
                        Height = 28,
                        CornerRadius = new CornerRadius(7),
                        ClipToBounds = true,
                        BorderBrush = SwivoraTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        Margin = new Thickness(0, 0, 8, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new Image { Source = thumb, Stretch = Stretch.UniformToFill }
                    };
                }
                else
                {
                    string iconKey = isDir ? "folder" : (cat == "image" ? "image" : (cat == "audio" ? "music" : "file"));
                    string iconHex = isDir ? "#FACC15" : FileConverterLogic.ColorForFormat(ext);
                    var b = SwivoraIcons.BuildBadge(iconKey, iconHex, 28, 14);
                    b.Margin = new Thickness(0, 0, 8, 0);
                    leadingIcon = b;
                }
                Grid.SetColumn(leadingIcon, 0);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = name,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = SwivoraTheme.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = sub + "  ·  Drag out or double-click",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 9.5,
                    Foreground = SwivoraTheme.TextMuted
                });
                Grid.SetColumn(info, 1);

                var rm = MakeMiniIconBtn("×", SwivoraTheme.TextMuted);
                rm.Click += (s, e) =>
                {
                    _state.DroppedFiles.Remove(p);
                    _thumbCache.Remove(p);
                    _save();
                    RenderTab();
                };
                Grid.SetColumn(rm, 2);

                g.Children.Add(leadingIcon);
                g.Children.Add(info);
                g.Children.Add(rm);
                card.Child = g;

                card.MouseEnter += (s, e) => card.Background = SwivoraTheme.CardHover;
                card.MouseLeave += (s, e) => card.Background = SwivoraTheme.CardDark;
                card.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    _dragStartPt = e.GetPosition(this);
                    if (e.ClickCount == 2)
                    {
                        try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
                    }
                };
                card.MouseMove += (s, e) =>
                {
                    if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - _dragStartPt).Length > 6)
                        BeginFileDragOut(new[] { p });
                };

                list.Children.Add(card);
            }

            if (list.Children.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "Shelf is empty — drop files here or click +",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11,
                    Foreground = SwivoraTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 18, 0, 0)
                });
            }

            scroll.Content = list;
            dock.Children.Add(scroll);
            return dock;
        }

        private void BeginFileDragOut(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            SuppressAutoCollapse = true;
            try
            {
                var data = new DataObject();
                var sc = new StringCollection();
                sc.AddRange(paths);
                data.SetFileDropList(sc);
                DragDrop.DoDragDrop(this, data, DragDropEffects.Copy | DragDropEffects.Move);
            }
            catch (Exception ex) { AppLogger.Log("BeginFileDragOut", ex); }
            finally { SuppressAutoCollapse = false; }
        }

        private UIElement BuildClipsTab(string q)
        {
            var dock = new DockPanel();

            _inlineAddRow = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 8) };
            _inlineAddRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _inlineAddRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _inlineAddBox = new TextBox
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11,
                Foreground = SwivoraTheme.TextPrimary,
                Background = SwivoraTheme.CardDark,
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 4, 0)
            };
            _inlineAddBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) CommitPinnedSnippet(); };
            var ok = SwivoraTheme.MakePillButton("Pin", true, 10, 9, 4);
            ok.Click += (s, e) => CommitPinnedSnippet();
            Grid.SetColumn(_inlineAddBox, 0);
            Grid.SetColumn(ok, 1);
            _inlineAddRow.Children.Add(_inlineAddBox);
            _inlineAddRow.Children.Add(ok);
            DockPanel.SetDock(_inlineAddRow, Dock.Top);
            dock.Children.Add(_inlineAddRow);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            var list = new StackPanel();

            var ordered = _state.Clips.OrderByDescending(c => c.Pinned).ToList();
            foreach (var item in ordered)
            {
                var clip = item;
                if (!string.IsNullOrEmpty(q) && !(clip.Text ?? "").ToLowerInvariant().Contains(q)) continue;

                var card = new Border
                {
                    Background = SwivoraTheme.CardDark,
                    BorderBrush = clip.Pinned ? SwivoraTheme.FromHex("#F59E0B") : Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9, 7, 6, 7),
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                string preview = (clip.Text ?? "").Replace("\r\n", " ").Replace("\n", " ");
                if (preview.Length > 90) preview = preview.Substring(0, 90) + "...";

                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = preview,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11,
                    Foreground = SwivoraTheme.TextPrimary,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 32
                });
                sp.Children.Add(new TextBlock
                {
                    Text = (clip.Pinned ? "Pinned · " : "") + (clip.SavedAt ?? ""),
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 9,
                    Foreground = SwivoraTheme.TextMuted,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(sp, 0);

                var pinBtn = MakeMiniIconBtn("★", clip.Pinned ? SwivoraTheme.FromHex("#FACC15") : SwivoraTheme.TextMuted);
                pinBtn.ToolTip = clip.Pinned ? "Unpin" : "Pin snippet";
                pinBtn.Click += (s, e) =>
                {
                    e.Handled = true;
                    clip.Pinned = !clip.Pinned;
                    _save();
                    RenderTab();
                };
                Grid.SetColumn(pinBtn, 1);

                var delBtn = MakeMiniIconBtn("×", SwivoraTheme.TextMuted);
                delBtn.Click += (s, e) =>
                {
                    e.Handled = true;
                    _state.Clips.Remove(clip);
                    _save();
                    RenderTab();
                };
                Grid.SetColumn(delBtn, 2);

                g.Children.Add(sp);
                g.Children.Add(pinBtn);
                g.Children.Add(delBtn);
                card.Child = g;

                card.MouseEnter += (s, e) => card.Background = SwivoraTheme.CardHover;
                card.MouseLeave += (s, e) => card.Background = SwivoraTheme.CardDark;
                card.MouseLeftButtonUp += (s, e) =>
                {
                    CopyToClipboardSafe(clip.Text);
                    ShowToast("Copied to clipboard");
                };

                list.Children.Add(card);
            }

            if (list.Children.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "Copy any text — it appears here automatically",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11,
                    Foreground = SwivoraTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(8, 22, 8, 0)
                });
            }

            scroll.Content = list;
            dock.Children.Add(scroll);
            return dock;
        }

        private void CommitPinnedSnippet()
        {
            string t = (_inlineAddBox.Text ?? "").Trim();
            if (t.Length == 0) return;
            ClipboardLogic.AddClip(_state.Clips, t, true);
            _inlineAddBox.Text = "";
            _inlineAddRow.Visibility = Visibility.Collapsed;
            _save();
            RenderTab();
            ShowToast("Snippet pinned");
        }

        private UIElement BuildNotesTab()
        {
            var dock = new DockPanel();

            var hdr = new Grid { Margin = new Thickness(2, 0, 2, 6) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var countLbl = new TextBlock
            {
                Text = string.Format("Scratchpad · {0} chars", (_state.Scratchpad ?? "").Length),
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                Foreground = SwivoraTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            var copyAll = SwivoraTheme.MakePillButton("Copy", false, 9.5, 9, 2);
            copyAll.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_state.Scratchpad))
                {
                    CopyToClipboardSafe(_state.Scratchpad);
                    ShowToast("Note copied");
                }
            };
            Grid.SetColumn(countLbl, 0);
            Grid.SetColumn(copyAll, 1);
            hdr.Children.Add(countLbl);
            hdr.Children.Add(copyAll);
            DockPanel.SetDock(hdr, Dock.Top);
            dock.Children.Add(hdr);

            var border = new Border
            {
                Background = SwivoraTheme.CardDark,
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8)
            };
            _notesBox = new TextBox
            {
                Text = _state.Scratchpad ?? "",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 12,
                Foreground = SwivoraTheme.TextPrimary,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CaretBrush = SwivoraTheme.TextPrimary,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _notesBox.TextChanged += (s, e) =>
            {
                _state.Scratchpad = _notesBox.Text;
                countLbl.Text = string.Format("Scratchpad · {0} chars", _state.Scratchpad.Length);
                _noteSaveTimer.Stop();
                _noteSaveTimer.Start();
            };
            border.Child = _notesBox;
            dock.Children.Add(border);
            return dock;
        }

        private UIElement BuildFoldersTab(string q)
        {
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            var stack = new StackPanel();

            stack.Children.Add(new TextBlock
            {
                Text = "Quick Folders (opens in RustyFiles)",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextMuted,
                Margin = new Thickness(4, 0, 0, 6)
            });

            foreach (var fb in _state.Folders.ToList())
            {
                var folder = fb;
                if (!string.IsNullOrEmpty(q) && !folder.Name.ToLowerInvariant().Contains(q)) continue;

                var row = new Border
                {
                    Background = SwivoraTheme.CardDark,
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9, 7, 6, 7),
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var fBadge = SwivoraIcons.BuildBadge("folder", "#FACC15", 24, 13);
                fBadge.Margin = new Thickness(0, 0, 8, 0);
                Grid.SetColumn(fBadge, 0);

                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock
                {
                    Text = folder.Name,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = SwivoraTheme.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(new TextBlock
                {
                    Text = folder.Path,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 9,
                    Foreground = SwivoraTheme.TextMuted,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                Grid.SetColumn(sp, 1);

                var rm = MakeMiniIconBtn("×", SwivoraTheme.TextMuted);
                rm.Click += (s, e) =>
                {
                    e.Handled = true;
                    _state.Folders.Remove(folder);
                    _save();
                    RenderTab();
                };
                Grid.SetColumn(rm, 2);

                g.Children.Add(fBadge);
                g.Children.Add(sp);
                g.Children.Add(rm);
                row.Child = g;
                row.MouseEnter += (s, e) => row.Background = SwivoraTheme.CardHover;
                row.MouseLeave += (s, e) => row.Background = SwivoraTheme.CardDark;
                row.MouseLeftButtonUp += (s, e) => SystemTools.OpenFolderPreferred(folder.Path);
                stack.Children.Add(row);
            }

            stack.Children.Add(new TextBlock
            {
                Text = "Workspace Presets",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextMuted,
                Margin = new Thickness(4, 10, 0, 6)
            });

            foreach (var ws in _state.Workspaces)
            {
                var preset = ws;
                if (!string.IsNullOrEmpty(q) && !preset.Name.ToLowerInvariant().Contains(q)) continue;

                var btn = MakeColorIconPill("bolt", "#FF8A3D", preset.Name);
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                btn.Margin = new Thickness(0, 0, 0, 5);
                btn.Click += (s, e) =>
                {
                    int launched = 0;
                    foreach (var target in preset.Targets)
                    {
                        try
                        {
                            if (File.Exists(target) || target.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            {
                                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                                launched++;
                            }
                        }
                        catch { }
                    }
                    ShowToast(string.Format("Launched {0} ({1})", preset.Name, launched));
                };
                stack.Children.Add(btn);
            }

            scroll.Content = stack;
            return scroll;
        }

        private void AddForCurrentTab()
        {
            if (_state.LeftTab == "Drop")
            {
                SuppressAutoCollapse = true;
                try
                {
                    var dlg = new OpenFileDialog { Title = "Add files to Drop Shelf", Multiselect = true };
                    if (dlg.ShowDialog() == true)
                    {
                        foreach (var f in dlg.FileNames) ClipboardLogic.AddDroppedFile(_state.DroppedFiles, f);
                        _save();
                        RenderTab();
                    }
                }
                finally { SuppressAutoCollapse = false; }
            }
            else if (_state.LeftTab == "Clips" && _inlineAddRow != null)
            {
                _inlineAddRow.Visibility = _inlineAddRow.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                if (_inlineAddRow.Visibility == Visibility.Visible) _inlineAddBox.Focus();
            }
            else if (_state.LeftTab == "Folders")
            {
                SuppressAutoCollapse = true;
                try
                {
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Bookmark a folder in Swivora" })
                    {
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && Directory.Exists(dlg.SelectedPath))
                        {
                            string name = Path.GetFileName(dlg.SelectedPath);
                            if (string.IsNullOrEmpty(name)) name = dlg.SelectedPath;
                            _state.Folders.Insert(0, new FolderBookmark(name, dlg.SelectedPath));
                            _save();
                            RenderTab();
                            ShowToast("Folder pinned");
                        }
                    }
                }
                finally { SuppressAutoCollapse = false; }
            }
            else if (_state.LeftTab == "Notes" && _notesBox != null)
            {
                _notesBox.Focus();
            }
        }

        private void ClearCurrentTab()
        {
            if (_state.LeftTab == "Drop")
            {
                _state.DroppedFiles.Clear();
                _save();
                RenderTab();
                ShowToast("Drop shelf cleared");
            }
            else if (_state.LeftTab == "Clips")
            {
                _state.Clips.RemoveAll(c => !c.Pinned);
                _save();
                RenderTab();
                ShowToast("Cleared unpinned clips");
            }
            else if (_state.LeftTab == "Notes")
            {
                _state.Scratchpad = "";
                _save();
                RenderTab();
                ShowToast("Scratchpad cleared");
            }
        }

        private void CopyToClipboardSafe(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                _ignoreNextClip = true;
                Clipboard.SetText(text);
            }
            catch { _ignoreNextClip = false; }
        }

        private void ShowToast(string msg)
        {
            _toastText.Text = msg;
            _toastText.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void SyncMicState()
        {
            bool muted;
            if (MicMuteController.TryGetMuted(out muted)) UpdateMicBtn(muted);
        }

        private static Button MakeColorIconPill(string iconKey, string hex, string label)
        {
            var btn = SwivoraTheme.MakePillButton("", false, 10, 6, 5);
            SetColorIconContent(btn, iconKey, hex, label, SwivoraTheme.TextSecondary);
            return btn;
        }

        private static void SetColorIconContent(Button btn, string iconKey, string hex, string label, Brush textFg)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var ic = SwivoraIcons.BuildSticker(iconKey, hex, 16, -6.0);
            sp.Children.Add(ic);
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = textFg,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            btn.Content = sp;
        }

        private void UpdateAwakeBtn(bool on)
        {
            _awakeBtn.Background = on ? SwivoraTheme.FromHex("#422A0E") : SwivoraTheme.PillIdle;
            SetColorIconContent(_awakeBtn, "sun", "#FACC15", on ? "ON" : "Awake", on ? SwivoraTheme.FromHex("#FACC15") : SwivoraTheme.TextSecondary);
        }

        private void UpdateMicBtn(bool muted)
        {
            _micBtn.Background = muted ? SwivoraTheme.FromHex("#3B1519") : SwivoraTheme.PillIdle;
            SetColorIconContent(_micBtn, muted ? "micoff" : "mic", muted ? "#FB7185" : "#4ADE80", muted ? "Muted" : "Mic", muted ? SwivoraTheme.FromHex("#FB7185") : SwivoraTheme.TextSecondary);
        }

        private static Button MakeMiniIconBtn(string text, Brush fg)
        {
            var b = new Button
            {
                Content = text,
                Width = 22,
                Height = 22,
                FontSize = 11,
                Foreground = fg,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            var tpl = new ControlTemplate(typeof(Button));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            tpl.VisualTree = cp;
            b.Template = tpl;
            return b;
        }

        private BitmapImage GetDropThumbnail(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            BitmapImage cached;
            if (_thumbCache.TryGetValue(filePath, out cached)) return cached;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 56;
                bmp.UriSource = new Uri(filePath);
                bmp.EndInit();
                bmp.Freeze();
                if (_thumbCache.Count > 30) _thumbCache.Clear();
                _thumbCache[filePath] = bmp;
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private static string FormatFileSize(string path)
        {
            try
            {
                long len = new FileInfo(path).Length;
                if (len < 1024) return len + " B";
                if (len < 1024 * 1024) return (len / 1024.0).ToString("0.#") + " KB";
                return (len / (1024.0 * 1024.0)).ToString("0.#") + " MB";
            }
            catch { return "File"; }
        }
    }
}
