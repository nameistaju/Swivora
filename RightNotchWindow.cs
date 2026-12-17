using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace SwivoraWin
{
    public class RightNotchWindow : EdgeNotchWindow
    {
        private readonly SwivoraState _state;
        private readonly Action _save;
        private readonly MediaController _media = new MediaController();
        private readonly SystemVitalsSampler _vitals = new SystemVitalsSampler();
        private readonly FileConverterEngine _converter = new FileConverterEngine();

        private readonly DockPanel _overviewDock;
        private readonly DockPanel _convertOverlay;
        private readonly DockPanel _customizeOverlay;
        private readonly StackPanel _overviewBody;
        private readonly Dictionary<string, UIElement> _sectionElements = new Dictionary<string, UIElement>();

        private readonly TextBlock _clockText;
        private readonly TextBlock _cpuPill;
        private readonly TextBlock _ramPill;
        private readonly TextBlock _batPill;
        private readonly UniformGrid _ringsGrid;
        private readonly Grid _dotsGrid;
        private readonly TextBlock _dateBig;
        private readonly TextBlock _dateSub;
        private readonly TextBlock _pomoReadout;
        private readonly Button _pomoStartBtn;
        private readonly Grid _midRightHost;
        private readonly StackPanel _tasksPanel;
        private readonly Grid _quickAddRow;
        private readonly TextBox _quickAddBox;
        private readonly StackPanel _tasksList;
        private readonly Grid _miniCalendarGrid;

        private readonly Border _mediaCard;
        private readonly StackPanel _wallpaperStrip;
        private readonly TextBlock _wallpaperCountText;
        private readonly ScrollViewer _wallpaperScroll;
        private bool _wallpapersLoaded = false;
        private string _activeWallpaperPath = "";
        private readonly Random _wpRng = new Random();
        private readonly Image _artImg;
        private readonly Border _artFallback;
        private readonly TextBlock _trackTitle;
        private readonly TextBlock _trackArtist;
        private readonly Button _playBtn;
        private readonly Border _mediaFill;
        private readonly TextBlock _posText;
        private readonly TextBlock _remText;
        private readonly Button _pinPill;

        private readonly TextBlock _convHeaderSub;
        private readonly StackPanel _convBody;
        private readonly UniformGrid _convTilesGrid;
        private readonly UniformGrid _convSmartRow;
        private readonly Grid _convSearchWrap;
        private readonly TextBox _convSearchBox;
        private readonly TextBlock _convSearchHint;
        private readonly WrapPanel _convAllFormatsWrap;
        private readonly ScrollViewer _convAllFormatsScroll;
        private readonly StackPanel _convProgressPanel;
        private readonly TextBlock _convStatusText;
        private readonly Border _convProgressFill;
        private readonly StackPanel _convResultPanel;
        private readonly Dictionary<int, Button> _qualityBtns = new Dictionary<int, Button>();

        private readonly Grid _custContentHost;
        private readonly Button _custTabStreaks;
        private readonly Button _custTabLayout;
        private string _custActiveTab = "Streaks";
        private bool _inCustomizeMode = false;

        private readonly DispatcherTimer _pomoTimer;
        private readonly DispatcherTimer _clockTimer;
        private readonly DispatcherTimer _mediaTimer;
        private readonly DispatcherTimer _vitalsTimer;
        private readonly DispatcherTimer _dragLeaveGuard;

        private int _pomoTotal = 25 * 60;
        private int _pomoRemain = 25 * 60;
        private bool _pomoRunning = false;
        private bool _pomoBreak = false;
        private bool _showMiniCal = false;
        private int _editingStreakIdx = 0;
        private string _lastTintKey = "";

        private string[] _stagedFiles;
        private List<string> _allAvailableFormats = new List<string>();
        private int _selectedQuality = 90;
        private bool _inConvertMode = false;
        private bool _isConverting = false;
        private bool _filesLockedInConvert = false;
        private CancellationTokenSource _convertCts;
        private Point _resultDragStart;

        public RightNotchWindow(SwivoraState state, Action save)
            : base(NotchSide.Right, 294, 520, state.RightPinned, p => { state.RightPinned = p; save(); })
        {
            _state = state;
            _save = save;

            _overviewDock = new DockPanel();
            _convertOverlay = new DockPanel { Visibility = Visibility.Collapsed };
            _customizeOverlay = new DockPanel { Visibility = Visibility.Collapsed };

            var header = new Grid { Margin = new Thickness(2, 0, 2, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = "Overview",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            _clockText = new TextBlock
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = SwivoraTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            var editHeaderBtn = SwivoraTheme.MakeCircleIconButton("✎", 24, 11);
            editHeaderBtn.ToolTip = "Customize Streak Icons & Rearrange Layout";
            editHeaderBtn.Click += (s, e) => EnterCustomizeMode("Streaks", 0);

            Grid.SetColumn(title, 0);
            Grid.SetColumn(_clockText, 1);
            Grid.SetColumn(editHeaderBtn, 2);
            header.Children.Add(title);
            header.Children.Add(_clockText);
            header.Children.Add(editHeaderBtn);
            DockPanel.SetDock(header, Dock.Top);
            _overviewDock.Children.Add(header);

            var vitalsBar = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 9) };
            Border bCpu, bRam, bBat;
            _cpuPill = MakeVitalPill("cpu", "#38BDF8", "--%", out bCpu);
            _ramPill = MakeVitalPill("ram", "#4ADE80", "--G", out bRam);
            _batPill = MakeVitalPill("battery", "#FACC15", "--%", out bBat);
            bCpu.Margin = new Thickness(0, 0, 3, 0);
            bRam.Margin = new Thickness(2, 0, 2, 0);
            bBat.Margin = new Thickness(3, 0, 0, 0);
            vitalsBar.Children.Add(bCpu);
            vitalsBar.Children.Add(bRam);
            vitalsBar.Children.Add(bBat);
            _sectionElements["vitals"] = vitalsBar;

            var bottomBar = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var modeBtn = SwivoraTheme.MakeCircleIconButton("⏱", 28, 12);
            modeBtn.ToolTip = "Switch 25m Focus / 5m Break";
            modeBtn.Click += (s, e) =>
            {
                _pomoRunning = false;
                _pomoTimer.Stop();
                _pomoBreak = !_pomoBreak;
                _pomoTotal = _pomoBreak ? 5 * 60 : 25 * 60;
                _pomoRemain = _pomoTotal;
                UpdatePomodoroUi();
            };
            Grid.SetColumn(modeBtn, 0);

            _pinPill = SwivoraTheme.MakePillButton(IsPinned ? "Pinned" : "Auto-Hide", false, 10.5, 14, 5);
            _pinPill.HorizontalAlignment = HorizontalAlignment.Center;
            _pinPill.Click += (s, e) =>
            {
                SetPinned(!IsPinned);
                _pinPill.Content = IsPinned ? "Pinned" : "Auto-Hide";
            };
            Grid.SetColumn(_pinPill, 1);

            var addBtn = SwivoraTheme.MakeCircleIconButton("+", 28, 15);
            addBtn.ToolTip = "Add upcoming task";
            addBtn.Click += (s, e) =>
            {
                _showMiniCal = false;
                UpdateMidRightVisibility();
                _quickAddRow.Visibility = _quickAddRow.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                if (_quickAddRow.Visibility == Visibility.Visible) _quickAddBox.Focus();
            };
            Grid.SetColumn(addBtn, 2);

            bottomBar.Children.Add(modeBtn);
            bottomBar.Children.Add(_pinPill);
            bottomBar.Children.Add(addBtn);
            DockPanel.SetDock(bottomBar, Dock.Bottom);
            _overviewDock.Children.Add(bottomBar);

            var bodyScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _overviewBody = new StackPanel();
            bodyScroll.Content = _overviewBody;

            _ringsGrid = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 9) };
            _sectionElements["streaks"] = _ringsGrid;

            _dotsGrid = new Grid { Margin = new Thickness(2, 0, 2, 10), Cursor = Cursors.Hand, ToolTip = "Click to toggle Year / Month dots" };
            _dotsGrid.MouseLeftButtonUp += (s, e) =>
            {
                _state.DotsMode = _state.DotsMode == "MONTH" ? "YEAR" : "MONTH";
                _save();
                RenderDots();
            };
            _sectionElements["dots"] = _dotsGrid;

            var midCard = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(16),
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9),
                Margin = new Thickness(0, 0, 0, 9)
            };

            var midGrid = new Grid();
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dateGrad = new LinearGradientBrush(
                Color.FromRgb(18, 78, 84),
                Color.FromRgb(16, 152, 124),
                new Point(0, 1), new Point(1, 0));
            dateGrad.Freeze();

            var dateTile = new Border
            {
                Background = dateGrad,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(9, 8, 9, 8),
                Margin = new Thickness(0, 0, 10, 0)
            };
            var dateStack = new StackPanel { VerticalAlignment = VerticalAlignment.Stretch };
            var dateClickArea = new StackPanel { Cursor = Cursors.Hand, ToolTip = "Click to toggle Mini Calendar" };
            _dateBig = new TextBlock
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            _dateSub = new TextBlock
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 235, 255, 250)),
                Margin = new Thickness(0, 2, 0, 7)
            };
            dateClickArea.Children.Add(_dateBig);
            dateClickArea.Children.Add(_dateSub);
            dateClickArea.MouseLeftButtonUp += (s, e) =>
            {
                _showMiniCal = !_showMiniCal;
                UpdateMidRightVisibility();
            };

            _pomoReadout = new TextBlock
            {
                Text = "25:00",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            var pomoBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _pomoStartBtn = SwivoraTheme.MakePillButton("▶", true, 9.5, 8, 2);
            _pomoStartBtn.Margin = new Thickness(0, 0, 4, 0);
            _pomoStartBtn.Click += (s, e) => TogglePomodoro();
            var pomoResetBtn = SwivoraTheme.MakePillButton("↻", false, 9.5, 7, 2);
            pomoResetBtn.Click += (s, e) =>
            {
                _pomoRunning = false;
                _pomoTimer.Stop();
                _pomoRemain = _pomoTotal;
                UpdatePomodoroUi();
            };
            pomoBtns.Children.Add(_pomoStartBtn);
            pomoBtns.Children.Add(pomoResetBtn);

            dateStack.Children.Add(dateClickArea);
            dateStack.Children.Add(_pomoReadout);
            dateStack.Children.Add(pomoBtns);
            dateTile.Child = dateStack;
            Grid.SetColumn(dateTile, 0);

            _midRightHost = new Grid();
            _tasksPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            _tasksPanel.Children.Add(new TextBlock
            {
                Text = "Upcoming",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 6)
            });

            _quickAddRow = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 6) };
            _quickAddRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _quickAddRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _quickAddBox = new TextBox
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11,
                Foreground = SwivoraTheme.TextPrimary,
                Background = SwivoraTheme.PureBlack,
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 2, 5, 2),
                Margin = new Thickness(0, 0, 4, 0)
            };
            _quickAddBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) AddQuickTask(); };
            var okTask = SwivoraTheme.MakePillButton("Add", true, 9.5, 7, 2);
            okTask.Click += (s, e) => AddQuickTask();
            Grid.SetColumn(_quickAddBox, 0);
            Grid.SetColumn(okTask, 1);
            _quickAddRow.Children.Add(_quickAddBox);
            _quickAddRow.Children.Add(okTask);
            _tasksPanel.Children.Add(_quickAddRow);

            _tasksList = new StackPanel();
            _tasksPanel.Children.Add(_tasksList);

            _miniCalendarGrid = new Grid { Visibility = Visibility.Collapsed };
            _midRightHost.Children.Add(_tasksPanel);
            _midRightHost.Children.Add(_miniCalendarGrid);
            Grid.SetColumn(_midRightHost, 1);

            midGrid.Children.Add(dateTile);
            midGrid.Children.Add(_midRightHost);
            midCard.Child = midGrid;
            _sectionElements["calendar"] = midCard;

            _mediaCard = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 9, 10, 9)
            };
            ApplyMediaGradient(Color.FromRgb(42, 16, 15), Color.FromRgb(102, 28, 20));

            var mediaStack = new StackPanel();
            var mediaTop = new Grid();
            mediaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mediaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mediaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var artHost = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)),
                Margin = new Thickness(0, 0, 9, 0)
            };
            var artInner = new Grid();
            _artFallback = new Border
            {
                Child = new TextBlock
                {
                    Text = "♫",
                    FontSize = 16,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _artImg = new Image { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
            artInner.Children.Add(_artFallback);
            artInner.Children.Add(_artImg);
            artHost.Child = artInner;
            Grid.SetColumn(artHost, 0);

            var trackCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            _trackTitle = new TextBlock
            {
                Text = "Not Playing",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _trackArtist = new TextBlock
            {
                Text = "Spotify / Browser",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromArgb(195, 255, 235, 230)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            trackCol.Children.Add(_trackTitle);
            trackCol.Children.Add(_trackArtist);
            Grid.SetColumn(trackCol, 1);

            var mediaCtrls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var prevBtn = MakeMediaBtn("⏮");
            prevBtn.Click += async (s, e) => { await _media.PreviousAsync(); await PollMedia(); };
            _playBtn = MakeMediaBtn("▶");
            _playBtn.Click += async (s, e) => { await _media.TogglePlayPauseAsync(); await PollMedia(); };
            var nextBtn = MakeMediaBtn("⏭");
            nextBtn.Click += async (s, e) => { await _media.NextAsync(); await PollMedia(); };
            mediaCtrls.Children.Add(prevBtn);
            mediaCtrls.Children.Add(_playBtn);
            mediaCtrls.Children.Add(nextBtn);
            Grid.SetColumn(mediaCtrls, 2);

            mediaTop.Children.Add(artHost);
            mediaTop.Children.Add(trackCol);
            mediaTop.Children.Add(mediaCtrls);
            mediaStack.Children.Add(mediaTop);

            var barGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _posText = new TextBlock { Text = "0:00", FontSize = 9, Foreground = new SolidColorBrush(Color.FromArgb(185, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center };
            var progTrack = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)),
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _mediaFill = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            progTrack.Child = _mediaFill;
            _remText = new TextBlock { Text = "-0:00", FontSize = 9, Foreground = new SolidColorBrush(Color.FromArgb(185, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center };

            Grid.SetColumn(_posText, 0);
            Grid.SetColumn(progTrack, 1);
            Grid.SetColumn(_remText, 2);
            barGrid.Children.Add(_posText);
            barGrid.Children.Add(progTrack);
            barGrid.Children.Add(_remText);
            mediaStack.Children.Add(barGrid);

            _mediaCard.Child = mediaStack;
            _mediaCard.Margin = new Thickness(0, 0, 0, 9);
            _sectionElements["media"] = _mediaCard;

            var wpCard = BuildWallpaperSection(out _wallpaperStrip, out _wallpaperCountText, out _wallpaperScroll);
            _sectionElements["wallpapers"] = wpCard;

            _overviewDock.Children.Add(bodyScroll);
            RebuildOverviewSections();

            BuildCustomizeOverlay(out _custTabStreaks, out _custTabLayout, out _custContentHost);

            BuildConvertOverlay(
                out _convHeaderSub,
                out _convBody,
                out _convTilesGrid,
                out _convSmartRow,
                out _convSearchWrap,
                out _convSearchBox,
                out _convSearchHint,
                out _convAllFormatsWrap,
                out _convAllFormatsScroll,
                out _convProgressPanel,
                out _convStatusText,
                out _convProgressFill,
                out _convResultPanel);

            ContentHost.Children.Add(_overviewDock);
            ContentHost.Children.Add(_convertOverlay);
            ContentHost.Children.Add(_customizeOverlay);

            DragOver += (s, e) =>
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effects = DragDropEffects.Copy;
                else
                    e.Effects = DragDropEffects.None;
                e.Handled = true;
            };
            Drop += OnGeneralConvertDrop;

            _pomoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _pomoTimer.Tick += (s, e) => OnPomodoroTick();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _clockTimer.Tick += (s, e) => UpdateClock();

            _mediaTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _mediaTimer.Tick += async (s, e) => await PollMedia();

            _vitalsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _vitalsTimer.Tick += (s, e) => SampleVitals();

            _dragLeaveGuard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _dragLeaveGuard.Tick += (s, e) =>
            {
                _dragLeaveGuard.Stop();
                if (_inConvertMode && !_filesLockedInConvert && !_isConverting && !IsMouseOver)
                {
                    ExitConvertMode();
                }
            };

            UpdateClock();
            SampleVitals();
            RenderRings();
            RenderDots();
            RenderTasks();
            RenderMiniCalendar();
            UpdatePomodoroUi();

            if (IsExpanded) StartLiveTimers();
            Loaded += async (s, e) => { if (IsExpanded) await PollMedia(); };
        }

        private void BuildConvertOverlay(
            out TextBlock headerSub,
            out StackPanel convBody,
            out UniformGrid tilesGrid,
            out UniformGrid smartRow,
            out Grid searchWrap,
            out TextBox searchBox,
            out TextBlock searchHint,
            out WrapPanel allWrap,
            out ScrollViewer allScroll,
            out StackPanel progressPanel,
            out TextBlock statusText,
            out Border progressFill,
            out StackPanel resultPanel)
        {
            var hdr = new Grid { Margin = new Thickness(2, 0, 2, 8) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var hdrLeft = new StackPanel();
            hdrLeft.Children.Add(new TextBlock
            {
                Text = "Quick Convert",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.FromHex("#38BDF8")
            });
            headerSub = new TextBlock
            {
                Text = "Drop onto a format tile",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10,
                Foreground = SwivoraTheme.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            hdrLeft.Children.Add(headerSub);
            Grid.SetColumn(hdrLeft, 0);

            var backBtn = SwivoraTheme.MakePillButton("← Overview", false, 10, 9, 4);
            backBtn.Click += (s, e) => ExitConvertMode();
            Grid.SetColumn(backBtn, 1);

            hdr.Children.Add(hdrLeft);
            hdr.Children.Add(backBtn);
            DockPanel.SetDock(hdr, Dock.Top);
            _convertOverlay.Children.Add(hdr);

            var qualRow = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) };
            var presets = new[] { Tuple.Create("High 90%", 90), Tuple.Create("Med 75%", 75), Tuple.Create("Small 55%", 55) };
            foreach (var pr in presets)
            {
                int qVal = pr.Item2;
                var b = SwivoraTheme.MakePillButton(pr.Item1, qVal == _selectedQuality, 9.5, 4, 4);
                b.Margin = new Thickness(2, 0, 2, 0);
                b.Click += (s, e) => SelectQuality(qVal);
                _qualityBtns[qVal] = b;
                qualRow.Children.Add(b);
            }
            DockPanel.SetDock(qualRow, Dock.Bottom);
            _convertOverlay.Children.Add(qualRow);

            convBody = new StackPanel();

            tilesGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
            convBody.Children.Add(tilesGrid);

            smartRow = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 9) };
            smartRow.Children.Add(BuildSmartActionTile("OCR Text", "#38BDF8", "ocr"));
            smartRow.Children.Add(BuildSmartActionTile("< 1 MB", "#4ADE80", "compress1mb"));
            smartRow.Children.Add(BuildSmartActionTile("Make .ICO", "#FACC15", "makeico"));
            convBody.Children.Add(smartRow);

            var searchBorder = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(12),
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 0, 8)
            };
            searchWrap = new Grid();
            searchHint = new TextBlock
            {
                Text = "Drop here or search 300+ formats...",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 10.5,
                Foreground = SwivoraTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            searchBox = new TextBox
            {
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11,
                Foreground = SwivoraTheme.TextPrimary,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CaretBrush = SwivoraTheme.TextPrimary
            };
            searchBox.TextChanged += (s, e) =>
            {
                _convSearchHint.Visibility = string.IsNullOrEmpty(_convSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                RenderAllFormatsPills();
            };
            searchWrap.Children.Add(searchHint);
            searchWrap.Children.Add(searchBox);
            searchBorder.Child = searchWrap;
            convBody.Children.Add(searchBorder);

            allWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            allScroll = new ScrollViewer
            {
                MaxHeight = 148,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Content = allWrap,
                Visibility = Visibility.Collapsed
            };
            convBody.Children.Add(allScroll);

            progressPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 14, 0, 10) };
            statusText = new TextBlock
            {
                Text = "Converting...",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };
            var progTrack = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = SwivoraTheme.DotEmpty,
                Margin = new Thickness(4, 0, 4, 12)
            };
            progressFill = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = SwivoraTheme.FromHex("#38BDF8"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 18
            };
            progTrack.Child = progressFill;
            var cancelBtn = SwivoraTheme.MakePillButton("Cancel", false, 10.5, 16, 5);
            cancelBtn.Foreground = SwivoraTheme.FromHex("#FB7185");
            cancelBtn.HorizontalAlignment = HorizontalAlignment.Center;
            cancelBtn.Click += (s, e) =>
            {
                if (_convertCts != null) try { _convertCts.Cancel(); } catch { }
            };
            progressPanel.Children.Add(statusText);
            progressPanel.Children.Add(progTrack);
            progressPanel.Children.Add(cancelBtn);
            convBody.Children.Add(progressPanel);

            resultPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
            convBody.Children.Add(resultPanel);

            _convertOverlay.Children.Add(convBody);
        }

        private void SelectQuality(int qVal)
        {
            _selectedQuality = qVal;
            foreach (var kv in _qualityBtns)
            {
                bool act = kv.Key == qVal;
                kv.Value.Background = act ? SwivoraTheme.PillActive : SwivoraTheme.PillIdle;
                kv.Value.Foreground = act ? SwivoraTheme.PureBlack : SwivoraTheme.TextSecondary;
                kv.Value.FontWeight = act ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        protected override void OnFileDragEnter(string[] files)
        {
            if (_isConverting || files == null || files.Length == 0) return;
            _dragLeaveGuard.Stop();
            _stagedFiles = files;
            _filesLockedInConvert = false;
            EnterConvertMode(files, false);
        }

        protected override void OnFileDragLeave()
        {
            if (_inConvertMode && !_filesLockedInConvert && !_isConverting)
            {
                _dragLeaveGuard.Stop();
                _dragLeaveGuard.Start();
            }
        }

        private void OnGeneralConvertDrop(object sender, DragEventArgs e)
        {
            if (_isConverting) return;
            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            e.Handled = true;
            _dragLeaveGuard.Stop();
            _stagedFiles = files;
            _filesLockedInConvert = true;
            SuppressAutoCollapse = true;
            EnterConvertMode(files, true);
        }

        private async void EnterConvertMode(string[] files, bool showAllCatalog)
        {
            _inConvertMode = true;
            _inCustomizeMode = false;
            _customizeOverlay.Visibility = Visibility.Collapsed;
            _overviewDock.Visibility = Visibility.Collapsed;
            _convertOverlay.Visibility = Visibility.Visible;
            _convProgressPanel.Visibility = Visibility.Collapsed;
            _convResultPanel.Visibility = Visibility.Collapsed;
            _convTilesGrid.Visibility = Visibility.Visible;
            _convSmartRow.Visibility = Visibility.Visible;

            string firstName = System.IO.Path.GetFileName(files[0].TrimEnd('\\'));
            string ext = FileConverterLogic.NormalizeExtension(files[0]);
            _convHeaderSub.Text = files.Length == 1
                ? string.Format("{0}  ({1})", firstName, ext.ToUpperInvariant())
                : string.Format("{0} files · drop on any target", files.Length);

            RenderQuickFormatTiles(files);

            if (showAllCatalog)
            {
                _convAllFormatsScroll.Visibility = Visibility.Visible;
                _convAllFormatsWrap.Children.Clear();
                _convAllFormatsWrap.Children.Add(new TextBlock
                {
                    Text = "Loading all compatible formats...",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 10,
                    Foreground = SwivoraTheme.TextMuted
                });
                _allAvailableFormats = await _converter.QueryAllTargetsAsync(ext);
                RenderAllFormatsPills();
            }
            else
            {
                _convAllFormatsScroll.Visibility = Visibility.Collapsed;
            }
        }

        private void RenderQuickFormatTiles(string[] files)
        {
            _convTilesGrid.Children.Clear();
            var specs = FileConverterLogic.GetQuickTargets(files);
            foreach (var sp in specs)
            {
                var spec = sp;
                var accent = SwivoraTheme.FromHex(spec.ColorHex);
                var tile = new Border
                {
                    Height = 62,
                    Background = SwivoraTheme.CardDark,
                    BorderBrush = SwivoraTheme.BorderSubtle,
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(13),
                    Margin = new Thickness(3),
                    Cursor = Cursors.Hand,
                    AllowDrop = true
                };

                var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var dot = new Border
                {
                    Width = 8,
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Background = accent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 5)
                };
                var lbl = new TextBlock
                {
                    Text = spec.Label,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = SwivoraTheme.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stack.Children.Add(dot);
                stack.Children.Add(lbl);
                tile.Child = stack;

                Action highlightOn = () =>
                {
                    tile.Background = SwivoraTheme.CardHover;
                    tile.BorderBrush = accent;
                    lbl.Foreground = accent;
                };
                Action highlightOff = () =>
                {
                    tile.Background = SwivoraTheme.CardDark;
                    tile.BorderBrush = SwivoraTheme.BorderSubtle;
                    lbl.Foreground = SwivoraTheme.TextPrimary;
                };

                tile.MouseEnter += (s, e) => highlightOn();
                tile.MouseLeave += (s, e) => highlightOff();
                tile.DragEnter += (s, e) =>
                {
                    _dragLeaveGuard.Stop();
                    highlightOn();
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                };
                tile.DragOver += (s, e) =>
                {
                    _dragLeaveGuard.Stop();
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                };
                tile.DragLeave += (s, e) => highlightOff();
                tile.Drop += async (s, e) =>
                {
                    highlightOff();
                    if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                    {
                        var dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                        if (dropped != null && dropped.Length > 0)
                        {
                            e.Handled = true;
                            await StartConversionAsync(dropped, spec.Format);
                        }
                    }
                };
                tile.MouseLeftButtonUp += async (s, e) =>
                {
                    if (_stagedFiles != null && _stagedFiles.Length > 0)
                        await StartConversionAsync(_stagedFiles, spec.Format);
                };

                _convTilesGrid.Children.Add(tile);
            }
        }

        private void RenderAllFormatsPills()
        {
            _convAllFormatsWrap.Children.Clear();
            string q = (_convSearchBox.Text ?? "").Trim().ToLowerInvariant();
            var shown = _allAvailableFormats
                .Where(f => string.IsNullOrEmpty(q) || f.Contains(q))
                .Take(36)
                .ToList();

            foreach (var fmt in shown)
            {
                string target = fmt;
                var pill = SwivoraTheme.MakePillButton(target.ToUpperInvariant(), false, 9.5, 8, 4);
                pill.Margin = new Thickness(0, 0, 4, 4);
                pill.Foreground = SwivoraTheme.FromHex(FileConverterLogic.ColorForFormat(target));
                pill.Click += async (s, e) =>
                {
                    if (_stagedFiles != null && _stagedFiles.Length > 0)
                        await StartConversionAsync(_stagedFiles, target);
                };
                _convAllFormatsWrap.Children.Add(pill);
            }

            if (shown.Count == 0 && !string.IsNullOrEmpty(q))
            {
                var customBtn = SwivoraTheme.MakePillButton("Try convert to " + q.ToUpperInvariant(), true, 10, 10, 4);
                customBtn.Click += async (s, e) =>
                {
                    if (_stagedFiles != null && _stagedFiles.Length > 0)
                        await StartConversionAsync(_stagedFiles, q);
                };
                _convAllFormatsWrap.Children.Add(customBtn);
            }
        }

        private Border BuildSmartActionTile(string label, string colorHex, string actionKey)
        {
            var accent = SwivoraTheme.FromHex(colorHex);
            var tile = new Border
            {
                Height = 32,
                Background = SwivoraTheme.CardDark,
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                AllowDrop = true
            };
            var lblStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            string actIcon = actionKey == "ocr" ? "scan" : (actionKey == "compress1mb" ? "bolt" : "star");
            lblStack.Children.Add(SwivoraIcons.BuildSticker(actIcon, colorHex, 16, -6.0));
            lblStack.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 9.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            tile.Child = lblStack;

            tile.MouseEnter += (s, e) => tile.Background = SwivoraTheme.CardHover;
            tile.MouseLeave += (s, e) => tile.Background = SwivoraTheme.CardDark;
            tile.DragEnter += (s, e) => { _dragLeaveGuard.Stop(); tile.Background = SwivoraTheme.CardHover; e.Effects = DragDropEffects.Copy; e.Handled = true; };
            tile.DragOver += (s, e) => { _dragLeaveGuard.Stop(); e.Effects = DragDropEffects.Copy; e.Handled = true; };
            tile.DragLeave += (s, e) => tile.Background = SwivoraTheme.CardDark;
            tile.Drop += async (s, e) =>
            {
                tile.Background = SwivoraTheme.CardDark;
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (dropped != null && dropped.Length > 0)
                    {
                        e.Handled = true;
                        await StartSmartActionAsync(dropped, actionKey);
                    }
                }
            };
            tile.MouseLeftButtonUp += async (s, e) =>
            {
                if (_stagedFiles != null && _stagedFiles.Length > 0)
                    await StartSmartActionAsync(_stagedFiles, actionKey);
            };
            return tile;
        }

        private async Task StartSmartActionAsync(string[] files, string actionKey)
        {
            if (_isConverting) return;
            _isConverting = true;
            _filesLockedInConvert = true;
            SuppressAutoCollapse = true;
            _dragLeaveGuard.Stop();

            _convTilesGrid.Visibility = Visibility.Collapsed;
            _convSmartRow.Visibility = Visibility.Collapsed;
            _convAllFormatsScroll.Visibility = Visibility.Collapsed;
            _convResultPanel.Visibility = Visibility.Collapsed;
            _convProgressPanel.Visibility = Visibility.Visible;
            _convProgressFill.Width = 26;

            Action<double, string> prog = (frac, msg) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _convStatusText.Text = msg;
                    _convProgressFill.Width = Math.Max(14, Math.Min(1.0, frac) * 252.0);
                }));
            };

            _convertCts = new CancellationTokenSource();
            ConversionOutcome outcome;
            string label;
            if (actionKey == "ocr")
            {
                label = "OCR TEXT";
                outcome = await _converter.OcrImageAsync(files, prog);
            }
            else if (actionKey == "compress1mb")
            {
                label = "< 1 MB JPG";
                outcome = await _converter.CompressUnder1MbAsync(files, prog, _convertCts.Token);
            }
            else
            {
                label = "FOLDER .ICO";
                outcome = await _converter.MakeIconAsync(files, prog, _convertCts.Token);
            }

            _isConverting = false;
            _convProgressPanel.Visibility = Visibility.Collapsed;
            ShowConversionResult(outcome, label);
        }

        private async Task StartConversionAsync(string[] files, string targetFormat)
        {
            if (_isConverting) return;
            _isConverting = true;
            _filesLockedInConvert = true;
            SuppressAutoCollapse = true;
            _dragLeaveGuard.Stop();

            _convTilesGrid.Visibility = Visibility.Collapsed;
            _convSmartRow.Visibility = Visibility.Collapsed;
            _convAllFormatsScroll.Visibility = Visibility.Collapsed;
            _convResultPanel.Visibility = Visibility.Collapsed;
            _convProgressPanel.Visibility = Visibility.Visible;
            _convStatusText.Text = string.Format("Converting to {0}...", targetFormat.ToUpperInvariant());
            _convProgressFill.Width = 22;

            _convertCts = new CancellationTokenSource();
            var outcome = await _converter.ConvertAsync(
                files,
                targetFormat,
                _selectedQuality,
                (frac, msg) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _convStatusText.Text = msg;
                        _convProgressFill.Width = Math.Max(14, Math.Min(1.0, frac) * 252.0);
                    }));
                },
                _convertCts.Token);

            _isConverting = false;
            _convProgressPanel.Visibility = Visibility.Collapsed;
            ShowConversionResult(outcome, targetFormat);
        }

        private void ShowConversionResult(ConversionOutcome outcome, string targetFormat)
        {
            _convResultPanel.Children.Clear();
            _convResultPanel.Visibility = Visibility.Visible;

            if (outcome.Success && !string.IsNullOrEmpty(outcome.ExtractedText))
            {
                try { Clipboard.SetText(outcome.ExtractedText); } catch { }
                try { SystemSounds.Asterisk.Play(); } catch { }
                _convResultPanel.Children.Add(new TextBlock
                {
                    Text = "✓ OCR Copied to Clipboard",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SwivoraTheme.FromHex("#38BDF8"),
                    Margin = new Thickness(2, 0, 2, 8)
                });
                var ocrBox = new TextBox
                {
                    Text = outcome.ExtractedText,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11,
                    Foreground = SwivoraTheme.TextPrimary,
                    Background = SwivoraTheme.CardDark,
                    BorderBrush = SwivoraTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8),
                    Height = 150,
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                _convResultPanel.Children.Add(ocrBox);

                var ocrBtns = new UniformGrid { Columns = 2 };
                var copyAgain = SwivoraTheme.MakePillButton("Copy Text", true, 10.5, 8, 6);
                copyAgain.Margin = new Thickness(0, 0, 4, 0);
                copyAgain.Click += (s, e) => { try { Clipboard.SetText(outcome.ExtractedText); } catch { } };
                var doneOcr = SwivoraTheme.MakePillButton("Done", false, 10.5, 8, 6);
                doneOcr.Margin = new Thickness(4, 0, 0, 0);
                doneOcr.Click += (s, e) => ExitConvertMode();
                ocrBtns.Children.Add(copyAgain);
                ocrBtns.Children.Add(doneOcr);
                _convResultPanel.Children.Add(ocrBtns);
            }
            else if (outcome.Success)
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
                _convResultPanel.Children.Add(new TextBlock
                {
                    Text = string.Format("✓ Converted {0} file{1} to {2}", outcome.Outputs.Count, outcome.Outputs.Count == 1 ? "" : "s", targetFormat.ToUpperInvariant()),
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SwivoraTheme.FromHex("#4ADE80"),
                    Margin = new Thickness(2, 0, 2, 8)
                });

                foreach (var outPath in outcome.Outputs.Take(4))
                {
                    string p = outPath;
                    var card = new Border
                    {
                        Background = SwivoraTheme.CardDark,
                        BorderBrush = SwivoraTheme.FromHex("#4ADE80"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(9, 7, 9, 7),
                        Margin = new Thickness(0, 0, 0, 6),
                        Cursor = Cursors.Hand,
                        ToolTip = "Drag out to any app, or double-click to open"
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(new TextBlock
                    {
                        Text = "📄 " + System.IO.Path.GetFileName(p),
                        FontFamily = SwivoraTheme.UiFont,
                        FontSize = 11.5,
                        FontWeight = FontWeights.Medium,
                        Foreground = SwivoraTheme.TextPrimary,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = "Drag out to Chrome / WhatsApp  ·  Double-click open",
                        FontFamily = SwivoraTheme.UiFont,
                        FontSize = 9,
                        Foreground = SwivoraTheme.TextSecondary
                    });
                    card.Child = sp;

                    card.PreviewMouseLeftButtonDown += (s, e) =>
                    {
                        _resultDragStart = e.GetPosition(this);
                        if (e.ClickCount == 2 && File.Exists(p))
                        {
                            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
                        }
                    };
                    card.MouseMove += (s, e) =>
                    {
                        if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - _resultDragStart).Length > 6 && File.Exists(p))
                        {
                            try
                            {
                                var data = new DataObject();
                                var sc = new StringCollection();
                                sc.Add(p);
                                data.SetFileDropList(sc);
                                DragDrop.DoDragDrop(this, data, DragDropEffects.Copy | DragDropEffects.Move);
                            }
                            catch { }
                        }
                    };
                    _convResultPanel.Children.Add(card);
                }

                var actions = new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, 0, 0) };
                var openBtn = SwivoraTheme.MakePillButton("Open Folder", true, 10.5, 8, 6);
                openBtn.Margin = new Thickness(0, 0, 4, 0);
                openBtn.Click += (s, e) =>
                {
                    if (outcome.Outputs.Count > 0)
                    {
                        string first = outcome.Outputs[0];
                        try { Process.Start("explorer.exe", "/select,\"" + first + "\""); } catch { }
                    }
                };
                var doneBtn = SwivoraTheme.MakePillButton("Done", false, 10.5, 8, 6);
                doneBtn.Margin = new Thickness(4, 0, 0, 0);
                doneBtn.Click += (s, e) => ExitConvertMode();
                actions.Children.Add(openBtn);
                actions.Children.Add(doneBtn);
                _convResultPanel.Children.Add(actions);
            }
            else
            {
                _convResultPanel.Children.Add(new TextBlock
                {
                    Text = "Conversion Failed",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SwivoraTheme.FromHex("#FB7185"),
                    Margin = new Thickness(2, 4, 2, 6)
                });
                _convResultPanel.Children.Add(new TextBlock
                {
                    Text = outcome.ErrorMessage ?? "Unknown error",
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 10.5,
                    Foreground = SwivoraTheme.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 0, 2, 12)
                });
                var retryBtn = SwivoraTheme.MakePillButton("Try Another Format", true, 10.5, 12, 5);
                retryBtn.Click += (s, e) =>
                {
                    if (_stagedFiles != null) EnterConvertMode(_stagedFiles, true);
                    else ExitConvertMode();
                };
                _convResultPanel.Children.Add(retryBtn);
            }
        }

        private void ExitConvertMode()
        {
            if (_convertCts != null) try { _convertCts.Cancel(); } catch { }
            _inConvertMode = false;
            _isConverting = false;
            _filesLockedInConvert = false;
            SuppressAutoCollapse = false;
            _convSearchBox.Text = "";
            _convertOverlay.Visibility = Visibility.Collapsed;
            _overviewDock.Visibility = Visibility.Visible;
        }

        protected override async void OnExpandedChanged(bool expanded)
        {
            if (expanded)
            {
                UpdateClock();
                SampleVitals();
                StartLiveTimers();
                if (!_wallpapersLoaded) LoadWallpapersAsync();
                await PollMedia();
            }
            else
            {
                StopLiveTimers();
                if (_inCustomizeMode) ExitCustomizeMode();
                if (!_isConverting) ExitConvertMode();
                SystemTools.TrimMemory();
            }
        }

        private void StartLiveTimers()
        {
            if (!_clockTimer.IsEnabled) _clockTimer.Start();
            if (!_mediaTimer.IsEnabled) _mediaTimer.Start();
            if (!_vitalsTimer.IsEnabled) _vitalsTimer.Start();
        }

        private void StopLiveTimers()
        {
            _clockTimer.Stop();
            _mediaTimer.Stop();
            _vitalsTimer.Stop();
        }

        private static TextBlock MakeVitalPill(string iconKey, string iconHex, string initial, out Border host)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(SwivoraIcons.BuildSticker(iconKey, iconHex, 15, -6.0));
            var tb = new TextBlock
            {
                Text = initial,
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextSecondary,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(tb);
            host = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(5, 3, 5, 3),
                Child = sp
            };
            return tb;
        }

        private void SampleVitals()
        {
            int cpu, bat;
            double freeRam;
            bool charging;
            _vitals.Sample(out cpu, out freeRam, out bat, out charging);

            _cpuPill.Text = string.Format("{0}%", cpu);
            _cpuPill.Foreground = cpu > 80 ? SwivoraTheme.FromHex("#FB7185") : SwivoraTheme.TextPrimary;

            _ramPill.Text = string.Format("{0:0.0}G", freeRam);
            _ramPill.Foreground = freeRam < 1.5 ? SwivoraTheme.FromHex("#FACC15") : SwivoraTheme.FromHex("#4ADE80");

            _batPill.Text = string.Format("{0}%{1}", bat, charging ? "+" : "");
            _batPill.Foreground = bat < 20 && !charging ? SwivoraTheme.FromHex("#FB7185") : SwivoraTheme.TextPrimary;
        }

        private void ApplyMediaGradient(Color c1, Color c2)
        {
            string key = string.Format("{0},{1},{2}|{3},{4},{5}", c1.R, c1.G, c1.B, c2.R, c2.G, c2.B);
            if (key == _lastTintKey) return;
            _lastTintKey = key;
            var grad = new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(1, 1));
            grad.Freeze();
            _mediaCard.Background = grad;
        }

        private static Button MakeMediaBtn(string glyph)
        {
            var b = new Button
            {
                Content = glyph,
                Width = 24,
                Height = 24,
                FontSize = 11,
                Foreground = Brushes.White,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            b.MouseEnter += (s, e) => b.Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            return b;
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            _clockText.Text = now.ToString("ddd h:mm tt");
            _dateBig.Text = now.ToString("MMM dd");
            _dateSub.Text = string.Format("{0} · {1}★", now.ToString("ddd"), _state.PomodoroSessionsToday);
        }

        private void RenderRings()
        {
            _ringsGrid.Children.Clear();
            var today = DateTime.Today;
            int count = Math.Min(5, _state.Streaks.Count);

            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var st = _state.Streaks[idx];
                StreakLogic.RefreshExpired(st, today);
                string status = StreakLogic.EvaluateStatus(st, today);
                bool checkedToday = status == "done";
                bool freezeReady = status == "freeze_ready";
                bool pendingToday = status == "pending";
                double pct = StreakLogic.GetProgressRatio(st);
                var accent = freezeReady ? SwivoraTheme.FromHex("#38BDF8") : SwivoraTheme.FromHex(st.ColorHex);

                string tipHint = checkedToday
                    ? "Checked in today! Click to undo"
                    : freezeReady
                        ? "Missed yesterday — click today to save with Streak Freeze!"
                        : pendingToday
                            ? "Keep your streak alive! Click to check in today"
                            : "Click to start Day 1 today!";

                var col = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    ToolTip = string.Format("{0} · {1}d streak (Best: {2}d · Freezes: {3})\n{4}\nRight-click to edit icon/name/goal",
                        st.Name, st.Count, st.BestCount, st.Freezes, tipHint)
                };

                var ringHost = new Grid { Width = 40, Height = 40 };
                ringHost.Children.Add(new Ellipse
                {
                    Width = 38,
                    Height = 38,
                    Stroke = pendingToday ? SwivoraTheme.FromHex("#4A3A20") : SwivoraTheme.DotEmpty,
                    StrokeThickness = 3.2
                });

                if (pct > 0.01)
                    ringHost.Children.Add(BuildArcPath(38, 3.2, pct, accent));

                ringHost.Children.Add(SwivoraIcons.BuildSticker(st.IconKey, st.ColorHex, 21, -7.0));

                if (checkedToday || freezeReady)
                {
                    var badge = new Border
                    {
                        Width = 13,
                        Height = 13,
                        CornerRadius = new CornerRadius(6.5),
                        Background = accent,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Child = new TextBlock
                        {
                            Text = checkedToday ? "✓" : "❄",
                            FontSize = 8,
                            FontWeight = FontWeights.Bold,
                            Foreground = SwivoraTheme.PureBlack,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };
                    ringHost.Children.Add(badge);
                }

                col.Children.Add(ringHost);
                var countRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 3, 0, 0)
                };
                var flameBrush = checkedToday
                    ? SwivoraTheme.FromHex("#FF8A3D")
                    : (freezeReady ? SwivoraTheme.FromHex("#38BDF8") : (pendingToday ? SwivoraTheme.FromHex("#FACC15") : SwivoraTheme.TextMuted));
                countRow.Children.Add(SwivoraIcons.Build("flame", flameBrush, 10));
                countRow.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}d", st.Count),
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 9.5,
                    FontWeight = checkedToday ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = checkedToday ? accent : (pendingToday ? SwivoraTheme.FromHex("#FACC15") : SwivoraTheme.TextSecondary),
                    Margin = new Thickness(2, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                col.Children.Add(countRow);

                col.MouseLeftButtonUp += (s, e) =>
                {
                    bool checkedOn = StreakLogic.ToggleCheckIn(st, DateTime.Today);
                    if (checkedOn) try { SystemSounds.Asterisk.Play(); } catch { }
                    _save();
                    RenderRings();
                };
                col.MouseRightButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    OpenStreakEditor(idx);
                };

                _ringsGrid.Children.Add(col);
            }

            if (count < 5)
            {
                var addCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand, ToolTip = "Add new streak ring" };
                var addCircle = SwivoraTheme.MakeCircleIconButton("+", 36, 16);
                addCircle.Click += (s, e) =>
                {
                    _state.Streaks.Add(new StreakRing("New", "star", 0, 7, SwivoraIcons.PaletteHex[_state.Streaks.Count % SwivoraIcons.PaletteHex.Length]));
                    _save();
                    RenderRings();
                    OpenStreakEditor(_state.Streaks.Count - 1);
                };
                addCol.Children.Add(addCircle);
                addCol.Children.Add(new TextBlock { Text = "Add", FontSize = 9, Foreground = SwivoraTheme.TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                _ringsGrid.Children.Add(addCol);
            }
        }

        private Border BuildWallpaperSection(out StackPanel strip, out TextBlock countText, out ScrollViewer scroll)
        {
            var card = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(14),
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 7, 9, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var sp = new StackPanel();
            var hdr = new Grid { Margin = new Thickness(1, 0, 1, 6) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(SwivoraIcons.BuildSticker("image", "#A855F7", 17, -6.0));
            titleStack.Children.Add(new TextBlock
            {
                Text = "Wallpapers",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                Margin = new Thickness(5, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            countText = new TextBlock
            {
                Text = "",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 9.5,
                Foreground = SwivoraTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(countText);
            Grid.SetColumn(titleStack, 0);

            var shuffleBtn = SwivoraTheme.MakePillButton("Shuffle", false, 9, 8, 2);
            shuffleBtn.Foreground = SwivoraTheme.FromHex("#38BDF8");
            shuffleBtn.ToolTip = "Set a random wallpaper";
            shuffleBtn.Click += (s, e) =>
            {
                var all = WallpaperManager.ListWallpapers(_state.WallpaperFolder);
                if (all.Count > 0)
                {
                    string pick = all[_wpRng.Next(all.Count)];
                    ApplyWallpaperSelection(pick);
                }
            };
            Grid.SetColumn(shuffleBtn, 2);

            hdr.Children.Add(titleStack);
            hdr.Children.Add(shuffleBtn);
            sp.Children.Add(hdr);

            strip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(6, 2, 6, 2)
            };

            var sv = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Height = 68,
                Content = strip
            };
            sv.PreviewMouseWheel += (s, e) =>
            {
                sv.ScrollToHorizontalOffset(sv.HorizontalOffset - (e.Delta * 0.6));
                e.Handled = true;
            };
            scroll = sv;

            sp.Children.Add(sv);
            card.Child = sp;
            return card;
        }

        private async void LoadWallpapersAsync()
        {
            _wallpapersLoaded = true;
            var files = await Task.Run(() => WallpaperManager.ListWallpapers(_state.WallpaperFolder));
            _wallpaperCountText.Text = string.Format("{0} pics", files.Count);
            _wallpaperStrip.Children.Clear();

            if (files.Count == 0)
            {
                _wallpaperStrip.Children.Add(new TextBlock
                {
                    Text = "No images in Wallpapers folder",
                    FontSize = 10,
                    Foreground = SwivoraTheme.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                });
                return;
            }

            foreach (var file in files)
            {
                string path = file;
                string niceName = System.IO.Path.GetFileNameWithoutExtension(path);

                var thumbImg = new Image { Stretch = Stretch.UniformToFill };
                var card = new Border
                {
                    Width = 46,
                    Height = 60,
                    CornerRadius = new CornerRadius(8),
                    ClipToBounds = true,
                    Background = SwivoraTheme.PureBlack,
                    BorderBrush = SwivoraTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 6, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = niceName + "\nClick to set wallpaper",
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new SkewTransform(-10, 0),
                    Tag = path,
                    Child = thumbImg
                };

                card.MouseEnter += (s, e) =>
                {
                    card.BorderBrush = SwivoraTheme.FromHex("#38BDF8");
                    card.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation
                    {
                        To = 106,
                        Duration = TimeSpan.FromMilliseconds(150),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
                };
                card.MouseLeave += (s, e) =>
                {
                    bool isActive = string.Equals(_activeWallpaperPath, path, StringComparison.OrdinalIgnoreCase);
                    card.BorderBrush = isActive ? SwivoraTheme.FromHex("#4ADE80") : SwivoraTheme.BorderSubtle;
                    card.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation
                    {
                        To = 46,
                        Duration = TimeSpan.FromMilliseconds(150),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
                };
                card.MouseLeftButtonUp += (s, e) => ApplyWallpaperSelection(path);

                _wallpaperStrip.Children.Add(card);

                var bmp = await Task.Run(() => LoadTinyWallpaperThumb(path));
                if (bmp != null) thumbImg.Source = bmp;
            }
        }

        private void ApplyWallpaperSelection(string path)
        {
            if (WallpaperManager.SetWallpaper(path))
            {
                _activeWallpaperPath = path;
                foreach (UIElement el in _wallpaperStrip.Children)
                {
                    var b = el as Border;
                    if (b == null) continue;
                    bool isAct = string.Equals(b.Tag as string, path, StringComparison.OrdinalIgnoreCase);
                    b.BorderBrush = isAct ? SwivoraTheme.FromHex("#4ADE80") : SwivoraTheme.BorderSubtle;
                    b.BorderThickness = new Thickness(isAct ? 1.8 : 1);
                }
            }
        }

        private static BitmapImage LoadTinyWallpaperThumb(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 140;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void RebuildOverviewSections()
        {
            _overviewBody.Children.Clear();
            var order = LayoutLogic.NormalizeOrder(_state.RightSectionOrder);
            _state.RightSectionOrder = order;
            foreach (var key in order)
            {
                if (_state.HiddenSections != null && _state.HiddenSections.Contains(key)) continue;
                UIElement el;
                if (_sectionElements.TryGetValue(key, out el))
                    _overviewBody.Children.Add(el);
            }
        }

        private void BuildCustomizeOverlay(out Button tabStreaks, out Button tabLayout, out Grid contentHost)
        {
            var hdr = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            hdr.Children.Add(new TextBlock
            {
                Text = "Customize",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            var doneBtn = SwivoraTheme.MakePillButton("✓ Done", true, 10.5, 12, 4);
            doneBtn.Click += (s, e) => ExitCustomizeMode();
            Grid.SetColumn(doneBtn, 1);
            hdr.Children.Add(doneBtn);
            DockPanel.SetDock(hdr, Dock.Top);
            _customizeOverlay.Children.Add(hdr);

            var tabs = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 10) };
            tabStreaks = SwivoraTheme.MakePillButton("Streaks & Icons", true, 10.5, 6, 5);
            tabStreaks.Margin = new Thickness(0, 0, 4, 0);
            tabStreaks.Click += (s, e) => SwitchCustomizeTab("Streaks");

            tabLayout = SwivoraTheme.MakePillButton("Layout Order", false, 10.5, 6, 5);
            tabLayout.Margin = new Thickness(4, 0, 0, 0);
            tabLayout.Click += (s, e) => SwitchCustomizeTab("Layout");

            tabs.Children.Add(tabStreaks);
            tabs.Children.Add(tabLayout);
            DockPanel.SetDock(tabs, Dock.Top);
            _customizeOverlay.Children.Add(tabs);

            contentHost = new Grid();
            _customizeOverlay.Children.Add(contentHost);
        }

        private void EnterCustomizeMode(string tab, int streakIdx)
        {
            _inCustomizeMode = true;
            SuppressAutoCollapse = true;
            if (streakIdx >= 0 && streakIdx < _state.Streaks.Count) _editingStreakIdx = streakIdx;
            else if (_editingStreakIdx < 0 || _editingStreakIdx >= _state.Streaks.Count) _editingStreakIdx = 0;

            _overviewDock.Visibility = Visibility.Collapsed;
            _convertOverlay.Visibility = Visibility.Collapsed;
            _customizeOverlay.Visibility = Visibility.Visible;
            SwitchCustomizeTab(tab);
        }

        private void ExitCustomizeMode()
        {
            _inCustomizeMode = false;
            SuppressAutoCollapse = false;
            _customizeOverlay.Visibility = Visibility.Collapsed;
            _overviewDock.Visibility = Visibility.Visible;
            RebuildOverviewSections();
            RenderRings();
        }

        private void SwitchCustomizeTab(string tab)
        {
            _custActiveTab = tab;
            bool isSt = tab == "Streaks";
            _custTabStreaks.Background = isSt ? SwivoraTheme.PillActive : SwivoraTheme.PillIdle;
            _custTabStreaks.Foreground = isSt ? SwivoraTheme.PureBlack : SwivoraTheme.TextSecondary;
            _custTabStreaks.FontWeight = isSt ? FontWeights.SemiBold : FontWeights.Normal;

            _custTabLayout.Background = !isSt ? SwivoraTheme.PillActive : SwivoraTheme.PillIdle;
            _custTabLayout.Foreground = !isSt ? SwivoraTheme.PureBlack : SwivoraTheme.TextSecondary;
            _custTabLayout.FontWeight = !isSt ? FontWeights.SemiBold : FontWeights.Normal;

            RenderCustomizeContent();
        }

        private void RenderCustomizeContent()
        {
            _custContentHost.Children.Clear();
            if (_custActiveTab == "Streaks") _custContentHost.Children.Add(BuildStreaksCustomizeView());
            else _custContentHost.Children.Add(BuildLayoutCustomizeView());
        }

        private UIElement BuildStreaksCustomizeView()
        {
            if (_state.Streaks.Count == 0)
                _state.Streaks.Add(new StreakRing("Study", "study", 0, 7, "#FF8A3D"));
            if (_editingStreakIdx < 0 || _editingStreakIdx >= _state.Streaks.Count) _editingStreakIdx = 0;

            var st = _state.Streaks[_editingStreakIdx];
            var accent = SwivoraTheme.FromHex(st.ColorHex);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            var sp = new StackPanel();

            var chipsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < _state.Streaks.Count; i++)
            {
                int idx = i;
                var item = _state.Streaks[idx];
                bool selected = idx == _editingStreakIdx;
                var chip = SwivoraTheme.MakePillButton(item.Name, selected, 10, 9, 4);
                chip.Margin = new Thickness(0, 0, 4, 4);
                if (!selected) chip.Foreground = SwivoraTheme.FromHex(item.ColorHex);
                chip.Click += (s, e) => { _editingStreakIdx = idx; RenderCustomizeContent(); };
                chipsWrap.Children.Add(chip);
            }
            if (_state.Streaks.Count < 5)
            {
                var addChip = SwivoraTheme.MakePillButton("+ New", false, 10, 9, 4);
                addChip.Margin = new Thickness(0, 0, 4, 4);
                addChip.Foreground = SwivoraTheme.FromHex("#4ADE80");
                addChip.Click += (s, e) =>
                {
                    _state.Streaks.Add(new StreakRing("Habit", "star", 0, 7, SwivoraIcons.PaletteHex[_state.Streaks.Count % SwivoraIcons.PaletteHex.Length]));
                    _editingStreakIdx = _state.Streaks.Count - 1;
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                };
                chipsWrap.Children.Add(addChip);
            }
            sp.Children.Add(chipsWrap);

            var previewCard = new Border
            {
                Background = SwivoraTheme.CardDark,
                CornerRadius = new CornerRadius(12),
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var prevGrid = new Grid();
            prevGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            prevGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            prevGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var ringBox = new Grid { Width = 38, Height = 38, Margin = new Thickness(0, 0, 10, 0) };
            ringBox.Children.Add(new Ellipse { Width = 36, Height = 36, Stroke = accent, StrokeThickness = 3 });
            ringBox.Children.Add(SwivoraIcons.Build(st.IconKey, accent, 16));
            Grid.SetColumn(ringBox, 0);

            var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = st.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SwivoraTheme.TextPrimary });
            meta.Children.Add(new TextBlock { Text = string.Format("🔥 {0}d  ·  Best {1}d  ·  ❄ {2}", st.Count, st.BestCount, st.Freezes), FontSize = 9.5, Foreground = SwivoraTheme.TextSecondary });
            Grid.SetColumn(meta, 1);

            var movePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var leftBtn = SwivoraTheme.MakeCircleIconButton("◀", 24, 9);
            leftBtn.Margin = new Thickness(0, 0, 3, 0);
            leftBtn.ToolTip = "Move streak left";
            leftBtn.Click += (s, e) =>
            {
                if (LayoutLogic.MoveItem(_state.Streaks, _editingStreakIdx, -1))
                {
                    _editingStreakIdx--;
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                }
            };
            var rightBtn = SwivoraTheme.MakeCircleIconButton("▶", 24, 9);
            rightBtn.ToolTip = "Move streak right";
            rightBtn.Click += (s, e) =>
            {
                if (LayoutLogic.MoveItem(_state.Streaks, _editingStreakIdx, 1))
                {
                    _editingStreakIdx++;
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                }
            };
            movePanel.Children.Add(leftBtn);
            movePanel.Children.Add(rightBtn);
            Grid.SetColumn(movePanel, 2);

            prevGrid.Children.Add(ringBox);
            prevGrid.Children.Add(meta);
            prevGrid.Children.Add(movePanel);
            previewCard.Child = prevGrid;
            sp.Children.Add(previewCard);

            var fields = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });

            var nameBox = new TextBox
            {
                Text = st.Name,
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                Foreground = SwivoraTheme.TextPrimary,
                Background = SwivoraTheme.CardDark,
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 0, 6, 0)
            };
            nameBox.TextChanged += (s, e) =>
            {
                string nm = (nameBox.Text ?? "").Trim();
                if (nm.Length > 0) { st.Name = nm; _save(); RenderRings(); }
            };

            var goalBox = new TextBox
            {
                Text = st.Goal.ToString(),
                ToolTip = "Ring milestone days (e.g. 7)",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11.5,
                Foreground = SwivoraTheme.TextPrimary,
                Background = SwivoraTheme.CardDark,
                BorderBrush = SwivoraTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 5, 7, 5)
            };
            goalBox.TextChanged += (s, e) =>
            {
                int g;
                if (int.TryParse(goalBox.Text, out g) && g >= 1 && g <= 365) { st.Goal = g; _save(); RenderRings(); }
            };

            Grid.SetColumn(nameBox, 0);
            Grid.SetColumn(goalBox, 1);
            fields.Children.Add(nameBox);
            fields.Children.Add(goalBox);
            sp.Children.Add(fields);

            sp.Children.Add(new TextBlock
            {
                Text = "Pick Icon",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextSecondary,
                Margin = new Thickness(2, 0, 0, 5)
            });

            var iconGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var ik in SwivoraIcons.AllKeys)
            {
                string key = ik;
                bool active = string.Equals(st.IconKey, key, StringComparison.OrdinalIgnoreCase);
                string label = char.ToUpper(key[0]) + key.Substring(1);
                var btn = new Button
                {
                    Height = 46,
                    Margin = new Thickness(2),
                    Background = active ? SwivoraTheme.CardHover : SwivoraTheme.CardDark,
                    BorderBrush = active ? accent : SwivoraTheme.BorderSubtle,
                    BorderThickness = new Thickness(active ? 1.5 : 1),
                    Cursor = Cursors.Hand
                };
                var tpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
                bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
                bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                bd.AppendChild(cp);
                tpl.VisualTree = bd;
                btn.Template = tpl;

                var tileStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                tileStack.Children.Add(SwivoraIcons.BuildSticker(key, st.ColorHex, 20, -6.0));
                tileStack.Children.Add(new TextBlock
                {
                    Text = label,
                    FontSize = 8.5,
                    Foreground = active ? accent : SwivoraTheme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                btn.Content = tileStack;
                btn.Click += (s, e) =>
                {
                    st.IconKey = key;
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                };
                iconGrid.Children.Add(btn);
            }
            sp.Children.Add(iconGrid);

            sp.Children.Add(new TextBlock
            {
                Text = "Pick Accent Color",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextSecondary,
                Margin = new Thickness(2, 0, 0, 6)
            });

            var colorRow = new UniformGrid { Columns = 8, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var hex in SwivoraIcons.PaletteHex)
            {
                string h = hex;
                bool active = string.Equals(st.ColorHex, h, StringComparison.OrdinalIgnoreCase);
                var cbtn = new Button
                {
                    Width = 24,
                    Height = 24,
                    Background = SwivoraTheme.FromHex(h),
                    BorderBrush = active ? Brushes.White : Brushes.Transparent,
                    BorderThickness = new Thickness(2),
                    Cursor = Cursors.Hand
                };
                var tpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
                bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
                bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
                tpl.VisualTree = bd;
                cbtn.Template = tpl;
                cbtn.Click += (s, e) =>
                {
                    st.ColorHex = h;
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                };
                colorRow.Children.Add(cbtn);
            }
            sp.Children.Add(colorRow);

            if (_state.Streaks.Count > 1)
            {
                var delBtn = SwivoraTheme.MakePillButton("Delete \"" + st.Name + "\"", false, 10, 12, 5);
                delBtn.Foreground = SwivoraTheme.FromHex("#FB7185");
                delBtn.HorizontalAlignment = HorizontalAlignment.Center;
                delBtn.Click += (s, e) =>
                {
                    _state.Streaks.RemoveAt(_editingStreakIdx);
                    _editingStreakIdx = Math.Max(0, _editingStreakIdx - 1);
                    _save();
                    RenderRings();
                    RenderCustomizeContent();
                };
                sp.Children.Add(delBtn);
            }

            scroll.Content = sp;
            return scroll;
        }

        private UIElement BuildLayoutCustomizeView()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "Reorder or hide sections on your Right Notch",
                FontSize = 10.5,
                Foreground = SwivoraTheme.TextSecondary,
                Margin = new Thickness(2, 0, 2, 10)
            });

            var order = LayoutLogic.NormalizeOrder(_state.RightSectionOrder);
            _state.RightSectionOrder = order;

            for (int i = 0; i < order.Count; i++)
            {
                int idx = i;
                string key = order[idx];
                bool isHidden = _state.HiddenSections != null && _state.HiddenSections.Contains(key);

                var card = new Border
                {
                    Background = SwivoraTheme.CardDark,
                    BorderBrush = isHidden ? Brushes.Transparent : SwivoraTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(10, 8, 8, 8),
                    Margin = new Thickness(0, 0, 0, 7)
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var lbl = new TextBlock
                {
                    Text = LayoutLogic.SectionTitle(key),
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = isHidden ? SwivoraTheme.TextMuted : SwivoraTheme.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(lbl, 0);

                var upBtn = SwivoraTheme.MakeCircleIconButton("▲", 24, 9);
                upBtn.Margin = new Thickness(4, 0, 2, 0);
                upBtn.IsEnabled = idx > 0;
                upBtn.Opacity = idx > 0 ? 1.0 : 0.35;
                upBtn.Click += (s, e) =>
                {
                    if (LayoutLogic.MoveItem(_state.RightSectionOrder, idx, -1))
                    {
                        _save();
                        RebuildOverviewSections();
                        RenderCustomizeContent();
                    }
                };
                Grid.SetColumn(upBtn, 1);

                var dnBtn = SwivoraTheme.MakeCircleIconButton("▼", 24, 9);
                dnBtn.Margin = new Thickness(2, 0, 6, 0);
                dnBtn.IsEnabled = idx < order.Count - 1;
                dnBtn.Opacity = idx < order.Count - 1 ? 1.0 : 0.35;
                dnBtn.Click += (s, e) =>
                {
                    if (LayoutLogic.MoveItem(_state.RightSectionOrder, idx, 1))
                    {
                        _save();
                        RebuildOverviewSections();
                        RenderCustomizeContent();
                    }
                };
                Grid.SetColumn(dnBtn, 2);

                var visBtn = SwivoraTheme.MakePillButton(isHidden ? "OFF" : "ON", !isHidden, 9.5, 8, 3);
                visBtn.Click += (s, e) =>
                {
                    LayoutLogic.ToggleHidden(_state.HiddenSections, key);
                    _save();
                    RebuildOverviewSections();
                    RenderCustomizeContent();
                };
                Grid.SetColumn(visBtn, 3);

                g.Children.Add(lbl);
                g.Children.Add(upBtn);
                g.Children.Add(dnBtn);
                g.Children.Add(visBtn);
                card.Child = g;
                sp.Children.Add(card);
            }

            var resetBtn = SwivoraTheme.MakePillButton("Reset Default Layout", false, 10.5, 14, 5);
            resetBtn.HorizontalAlignment = HorizontalAlignment.Center;
            resetBtn.Margin = new Thickness(0, 8, 0, 0);
            resetBtn.Click += (s, e) =>
            {
                _state.RightSectionOrder = new List<string>(LayoutLogic.DefaultSections);
                _state.HiddenSections.Clear();
                _save();
                RebuildOverviewSections();
                RenderCustomizeContent();
            };
            sp.Children.Add(resetBtn);
            return sp;
        }

        private void OpenStreakEditor(int idx)
        {
            EnterCustomizeMode("Streaks", idx);
        }

        private static System.Windows.Shapes.Path BuildArcPath(double diameter, double stroke, double fraction, SolidColorBrush brush)
        {
            double r = (diameter - stroke) / 2.0;
            double cx = diameter / 2.0;
            double cy = diameter / 2.0;
            double angle = Math.Min(0.999, fraction) * 360.0;
            double rad = (angle - 90.0) * Math.PI / 180.0;

            var start = new Point(cx, cy - r);
            var end = new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
            bool isLarge = angle > 180.0;

            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, isLarge, SweepDirection.Clockwise, true));
            var geom = new PathGeometry();
            geom.Figures.Add(fig);
            geom.Freeze();

            return new System.Windows.Shapes.Path
            {
                Data = geom,
                Stroke = brush,
                StrokeThickness = stroke,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = diameter,
                Height = diameter
            };
        }

        private void RenderDots()
        {
            _dotsGrid.Children.Clear();
            _dotsGrid.RowDefinitions.Clear();
            _dotsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _dotsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var today = DateTime.Today;
            bool isMonth = _state.DotsMode == "MONTH";
            int current, total, cells, filled;
            DotsLogic.Compute(today, isMonth, out current, out total, out cells, out filled);

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            double dotSize = isMonth ? 14 : 6;
            double gap = isMonth ? 4.5 : 3.2;

            for (int i = 1; i <= cells; i++)
            {
                SolidColorBrush fill = i < filled ? SwivoraTheme.DotActive : (i == filled ? SwivoraTheme.FromHex("#38BDF8") : SwivoraTheme.DotEmpty);
                wrap.Children.Add(new Border
                {
                    Width = dotSize,
                    Height = dotSize,
                    CornerRadius = new CornerRadius(isMonth ? 3.5 : 1.5),
                    Background = fill,
                    Margin = new Thickness(0, 0, gap, gap)
                });
            }
            Grid.SetRow(wrap, 0);
            _dotsGrid.Children.Add(wrap);

            var footer = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftLabel = new TextBlock
            {
                Text = isMonth ? today.ToString("MMMM yyyy").ToUpperInvariant() + "  (click: Year)" : "Jan   Mar   May   Jul   Sep   Nov   Dec",
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 8.5,
                Foreground = SwivoraTheme.TextMuted
            };
            var pctText = new TextBlock
            {
                Text = string.Format("{0:0}%", (double)current / total * 100.0),
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextSecondary
            };
            Grid.SetColumn(leftLabel, 0);
            Grid.SetColumn(pctText, 1);
            footer.Children.Add(leftLabel);
            footer.Children.Add(pctText);
            Grid.SetRow(footer, 1);
            _dotsGrid.Children.Add(footer);
        }

        private void UpdateMidRightVisibility()
        {
            _tasksPanel.Visibility = _showMiniCal ? Visibility.Collapsed : Visibility.Visible;
            _miniCalendarGrid.Visibility = _showMiniCal ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RenderMiniCalendar()
        {
            _miniCalendarGrid.Children.Clear();
            var today = DateTime.Today;
            var first = new DateTime(today.Year, today.Month, 1);
            int days = DateTime.DaysInMonth(today.Year, today.Month);
            int offset = (int)first.DayOfWeek;

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = today.ToString("MMMM yyyy"),
                FontFamily = SwivoraTheme.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = SwivoraTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var grid = new UniformGrid { Columns = 7 };
            foreach (var h in new[] { "S", "M", "T", "W", "T", "F", "S" })
            {
                grid.Children.Add(new TextBlock
                {
                    Text = h,
                    FontSize = 8.5,
                    Foreground = SwivoraTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            for (int i = 0; i < offset; i++) grid.Children.Add(new Border());
            for (int d = 1; d <= days; d++)
            {
                bool isToday = d == today.Day;
                grid.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Background = isToday ? SwivoraTheme.FromHex("#10987C") : Brushes.Transparent,
                    Padding = new Thickness(1),
                    Child = new TextBlock
                    {
                        Text = d.ToString(),
                        FontSize = 9,
                        FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                        Foreground = isToday ? Brushes.White : SwivoraTheme.TextSecondary,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });
            }
            sp.Children.Add(grid);
            _miniCalendarGrid.Children.Add(sp);
        }

        private void AddQuickTask()
        {
            string t = (_quickAddBox.Text ?? "").Trim();
            if (t.Length == 0) return;
            _state.Tasks.Insert(0, new TaskItem(t, DateTime.Now.ToString("h:mm tt")));
            if (_state.Tasks.Count > 5) _state.Tasks.RemoveAt(_state.Tasks.Count - 1);
            _quickAddBox.Text = "";
            _quickAddRow.Visibility = Visibility.Collapsed;
            _save();
            RenderTasks();
        }

        private void RenderTasks()
        {
            _tasksList.Children.Clear();
            for (int i = 0; i < Math.Min(3, _state.Tasks.Count); i++)
            {
                int idx = i;
                var t = _state.Tasks[idx];
                var row = new Grid { Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var bar = new Border
                {
                    Width = 2.5,
                    CornerRadius = new CornerRadius(1.2),
                    Background = t.Done ? SwivoraTheme.TextMuted : SwivoraTheme.FromHex(idx % 2 == 0 ? "#38BDF8" : "#A855F7"),
                    Margin = new Thickness(0, 1, 7, 1)
                };
                Grid.SetColumn(bar, 0);

                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = t.Title,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = t.Done ? SwivoraTheme.TextMuted : SwivoraTheme.TextPrimary,
                    TextDecorations = t.Done ? TextDecorations.Strikethrough : null,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(new TextBlock
                {
                    Text = t.TimeLabel,
                    FontFamily = SwivoraTheme.UiFont,
                    FontSize = 9,
                    Foreground = SwivoraTheme.TextMuted
                });
                Grid.SetColumn(sp, 1);

                var delBtn = new Button
                {
                    Content = "×",
                    Width = 18,
                    Height = 18,
                    FontSize = 11,
                    Foreground = SwivoraTheme.TextMuted,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Visibility = Visibility.Collapsed,
                    Cursor = Cursors.Hand
                };
                delBtn.Click += (s, e) =>
                {
                    e.Handled = true;
                    _state.Tasks.Remove(t);
                    _save();
                    RenderTasks();
                };
                Grid.SetColumn(delBtn, 2);

                row.Children.Add(bar);
                row.Children.Add(sp);
                row.Children.Add(delBtn);

                row.MouseEnter += (s, e) => delBtn.Visibility = Visibility.Visible;
                row.MouseLeave += (s, e) => delBtn.Visibility = Visibility.Collapsed;
                sp.MouseLeftButtonUp += (s, e) =>
                {
                    t.Done = !t.Done;
                    _save();
                    RenderTasks();
                };
                _tasksList.Children.Add(row);
            }
        }

        private void TogglePomodoro()
        {
            _pomoRunning = !_pomoRunning;
            if (_pomoRunning) _pomoTimer.Start(); else _pomoTimer.Stop();
            UpdatePomodoroUi();
        }

        private void OnPomodoroTick()
        {
            if (_pomoRemain > 0)
            {
                _pomoRemain--;
                UpdatePomodoroUi();
            }
            if (_pomoRemain == 0)
            {
                _pomoRunning = false;
                _pomoTimer.Stop();
                if (!_pomoBreak)
                {
                    _state.PomodoroSessionsToday++;
                    _state.PomodoroLastDate = DateTime.Today.ToString("yyyy-MM-dd");
                    _save();
                }
                try { SystemSounds.Asterisk.Play(); } catch { }
                UpdatePomodoroUi();
                UpdateClock();
            }
        }

        private void UpdatePomodoroUi()
        {
            _pomoReadout.Text = string.Format("{0:00}:{1:00}", _pomoRemain / 60, _pomoRemain % 60);
            _pomoStartBtn.Content = _pomoRunning ? "⏸" : "▶";
        }

        private async Task PollMedia()
        {
            var snap = await _media.PollAsync();
            ApplyMediaGradient(snap.TintStart, snap.TintEnd);

            if (!snap.HasSession)
            {
                _trackTitle.Text = "Not Playing";
                _trackArtist.Text = "Spotify / Browser";
                _playBtn.Content = "▶";
                _artImg.Visibility = Visibility.Collapsed;
                _artFallback.Visibility = Visibility.Visible;
                _mediaFill.Width = 0;
                _posText.Text = "0:00";
                _remText.Text = "-0:00";
                return;
            }

            _trackTitle.Text = snap.Title;
            _trackArtist.Text = snap.Artist;
            _playBtn.Content = snap.IsPlaying ? "⏸" : "▶";
            _posText.Text = snap.PositionText ?? "0:00";
            _remText.Text = snap.RemainingText ?? "-0:00";
            _mediaFill.Width = Math.Max(0, Math.Min(1.0, snap.ProgressRatio) * 176.0);

            if (snap.Thumbnail != null)
            {
                _artImg.Source = snap.Thumbnail;
                _artImg.Visibility = Visibility.Visible;
                _artFallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                _artImg.Visibility = Visibility.Collapsed;
                _artFallback.Visibility = Visibility.Visible;
            }
        }
    }
}
