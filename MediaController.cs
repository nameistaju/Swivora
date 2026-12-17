using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace SwivoraWin
{
    public class MediaSnapshot
    {
        public bool HasSession { get; set; }
        public bool IsPlaying { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public BitmapImage Thumbnail { get; set; }
        public Color TintStart { get; set; }
        public Color TintEnd { get; set; }
        public double ProgressRatio { get; set; }
        public string PositionText { get; set; }
        public string RemainingText { get; set; }
    }

    public class MediaController
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private string _lastTrackKey = "";
        private BitmapImage _cachedThumb;
        private Color _tintStart = Color.FromRgb(42, 16, 15);
        private Color _tintEnd = Color.FromRgb(102, 28, 20);

        private static Task<T> AwaitOp<T>(IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            op.Completed = (info, status) =>
            {
                if (status == AsyncStatus.Completed)
                {
                    try { tcs.TrySetResult(info.GetResults()); }
                    catch (Exception ex) { tcs.TrySetException(ex); }
                }
                else if (status == AsyncStatus.Canceled) tcs.TrySetCanceled();
                else tcs.TrySetException(info.ErrorCode ?? new Exception("WinRT async error"));
            };
            return tcs.Task;
        }

        public async Task<MediaSnapshot> PollAsync()
        {
            try
            {
                if (_manager == null)
                    _manager = await AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());

                var session = _manager.GetCurrentSession();
                if (session == null)
                {
                    _lastTrackKey = "";
                    _cachedThumb = null;
                    _tintStart = Color.FromRgb(42, 16, 15);
                    _tintEnd = Color.FromRgb(102, 28, 20);
                    return new MediaSnapshot { HasSession = false, TintStart = _tintStart, TintEnd = _tintEnd };
                }

                var info = session.GetPlaybackInfo();
                var props = await AwaitOp(session.TryGetMediaPropertiesAsync());
                var timeline = session.GetTimelineProperties();

                string title = string.IsNullOrWhiteSpace(props.Title) ? "Unknown Track" : props.Title.Trim();
                string artist = string.IsNullOrWhiteSpace(props.Artist) ? "Unknown Artist" : props.Artist.Trim();
                string key = title + "|" + artist;

                if (key != _lastTrackKey)
                {
                    _lastTrackKey = key;
                    _cachedThumb = await LoadThumbnailAsync(props);
                    ExtractColors(_cachedThumb);
                }

                double ratio = 0.0;
                string posText = "0:00";
                string remText = "-0:00";
                if (timeline != null && timeline.EndTime > TimeSpan.Zero)
                {
                    var total = timeline.EndTime.TotalSeconds;
                    var pos = Math.Max(0, Math.Min(total, timeline.Position.TotalSeconds));
                    ratio = total > 0 ? pos / total : 0;
                    posText = FormatTs(TimeSpan.FromSeconds(pos));
                    remText = "-" + FormatTs(TimeSpan.FromSeconds(Math.Max(0, total - pos)));
                }

                return new MediaSnapshot
                {
                    HasSession = true,
                    IsPlaying = info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    Title = title,
                    Artist = artist,
                    Thumbnail = _cachedThumb,
                    TintStart = _tintStart,
                    TintEnd = _tintEnd,
                    ProgressRatio = ratio,
                    PositionText = posText,
                    RemainingText = remText
                };
            }
            catch
            {
                return new MediaSnapshot
                {
                    HasSession = false,
                    TintStart = Color.FromRgb(42, 16, 15),
                    TintEnd = Color.FromRgb(102, 28, 20)
                };
            }
        }

        private void ExtractColors(BitmapImage img)
        {
            _tintStart = Color.FromRgb(42, 16, 15);
            _tintEnd = Color.FromRgb(102, 28, 20);
            if (img == null) return;
            try
            {
                var fmt = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
                int w = fmt.PixelWidth;
                int h = fmt.PixelHeight;
                if (w <= 0 || h <= 0) return;
                byte[] px = new byte[w * h * 4];
                fmt.CopyPixels(px, w * 4, 0);
                byte r1, g1, b1, r2, g2, b2;
                DominantColorLogic.PickTintedGradient(px, out r1, out g1, out b1, out r2, out g2, out b2);
                _tintStart = Color.FromRgb(r1, g1, b1);
                _tintEnd = Color.FromRgb(r2, g2, b2);
            }
            catch { }
        }

        public async Task TogglePlayPauseAsync()
        {
            try
            {
                var s = await GetSessionAsync();
                if (s != null) await AwaitOp(s.TryTogglePlayPauseAsync());
            }
            catch { }
        }

        public async Task NextAsync()
        {
            try
            {
                var s = await GetSessionAsync();
                if (s != null) await AwaitOp(s.TrySkipNextAsync());
            }
            catch { }
        }

        public async Task PreviousAsync()
        {
            try
            {
                var s = await GetSessionAsync();
                if (s != null) await AwaitOp(s.TrySkipPreviousAsync());
            }
            catch { }
        }

        private async Task<GlobalSystemMediaTransportControlsSession> GetSessionAsync()
        {
            if (_manager == null)
                _manager = await AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            return _manager != null ? _manager.GetCurrentSession() : null;
        }

        private static string FormatTs(TimeSpan ts)
        {
            return string.Format("{0}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);
        }

        private static async Task<BitmapImage> LoadThumbnailAsync(GlobalSystemMediaTransportControlsSessionMediaProperties props)
        {
            try
            {
                if (props == null || props.Thumbnail == null) return null;
                using (var winStream = await AwaitOp(props.Thumbnail.OpenReadAsync()))
                {
                    uint size = (uint)Math.Min(winStream.Size, 5 * 1024 * 1024);
                    if (size == 0) return null;
                    using (var reader = new DataReader(winStream.GetInputStreamAt(0)))
                    {
                        uint loaded = await AwaitOp(reader.LoadAsync(size));
                        byte[] bytes = new byte[loaded];
                        reader.ReadBytes(bytes);
                        using (var ms = new MemoryStream(bytes))
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.DecodePixelWidth = 48;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();
                            return bmp;
                        }
                    }
                }
            }
            catch { return null; }
        }
    }
}
