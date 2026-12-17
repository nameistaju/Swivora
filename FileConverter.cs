using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;

namespace SwivoraWin
{
    public class FormatTileSpec
    {
        public string Format { get; set; }
        public string Label { get; set; }
        public string ColorHex { get; set; }

        public FormatTileSpec(string format, string colorHex)
        {
            Format = format.ToLowerInvariant();
            Label = format.ToUpperInvariant();
            ColorHex = colorHex;
        }
    }

    public class ConversionOutcome
    {
        public bool Success { get; set; }
        public int ConvertedCount { get; set; }
        public int FailedCount { get; set; }
        public List<string> Outputs { get; set; }
        public string ExtractedText { get; set; }
        public string ErrorMessage { get; set; }

        public ConversionOutcome() { Outputs = new List<string>(); }
    }

    public static class FileConverterLogic
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        private static readonly HashSet<string> ImageExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "jpg","jpeg","png","webp","heic","heif","bmp","gif","tiff","tif","ico","avif","svg","psd","jxl","tga","raw","cr2","nef","arw","dng" };

        private static readonly HashSet<string> VideoExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "mp4","mov","mkv","webm","avi","wmv","flv","m4v","mpg","mpeg","ts","3gp","ogv" };

        private static readonly HashSet<string> AudioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "mp3","wav","flac","m4a","aac","ogg","opus","wma","aiff","amr" };

        private static readonly HashSet<string> DocExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "docx","doc","rtf","odt","txt","md","html","htm","epub","hwp","hwpx","tex" };

        private static readonly HashSet<string> SheetExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "xlsx","xls","csv","tsv","ods" };

        private static readonly HashSet<string> SlideExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "pptx","ppt","odp" };

        private static readonly HashSet<string> DataExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "json","yaml","yml","xml","toml","ini","csv" };

        private static readonly HashSet<string> ArchiveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "zip","7z","rar","tar","gz","bz2","xz" };

        private static readonly HashSet<string> QualityFormats = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "jpg","jpeg","webp","avif","heic","jxl" };

        public static string NormalizeExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            if (Directory.Exists(path)) return "folder";
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return "";
            return ext.TrimStart('.').ToLowerInvariant();
        }

        public static string DetectCategory(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return "other";
            if (ext == "folder") return "folder";
            if (ext == "pdf") return "pdf";
            if (ImageExts.Contains(ext)) return "image";
            if (VideoExts.Contains(ext)) return "video";
            if (AudioExts.Contains(ext)) return "audio";
            if (SheetExts.Contains(ext)) return "sheet";
            if (SlideExts.Contains(ext)) return "slide";
            if (DocExts.Contains(ext)) return "doc";
            if (DataExts.Contains(ext)) return "data";
            if (ArchiveExts.Contains(ext)) return "archive";
            return "other";
        }

        public static string ColorForFormat(string fmt)
        {
            string f = (fmt ?? "").ToLowerInvariant();
            if (f == "pdf") return "#FB7185";
            if (f == "zip" || f == "7z" || f == "tar") return "#FACC15";
            if (ImageExts.Contains(f)) return "#38BDF8";
            if (VideoExts.Contains(f)) return "#A855F7";
            if (AudioExts.Contains(f)) return "#4ADE80";
            if (SheetExts.Contains(f)) return "#2DD4BF";
            if (DocExts.Contains(f) || SlideExts.Contains(f)) return "#60A5FA";
            if (DataExts.Contains(f)) return "#FF8A3D";
            return "#C084FC";
        }

        public static List<FormatTileSpec> GetQuickTargets(IEnumerable<string> paths)
        {
            var list = (paths ?? Enumerable.Empty<string>()).ToList();
            if (list.Count == 0)
                return BuildSpecs(new[] { "jpg", "png", "webp", "pdf", "mp3", "mp4", "docx", "csv", "zip" });

            var exts = list.Select(NormalizeExtension).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var cats = exts.Select(DetectCategory).Distinct().ToList();
            string singleExt = exts.Count == 1 ? exts[0] : "";

            string[] raw;
            if (cats.Count == 1)
            {
                switch (cats[0])
                {
                    case "image":
                        raw = new[] { "jpg", "png", "webp", "pdf", "avif", "ico", "gif", "bmp", "tiff", "zip" };
                        break;
                    case "pdf":
                        raw = new[] { "docx", "png", "jpg", "txt", "xlsx", "pptx", "md", "html", "epub", "zip" };
                        break;
                    case "video":
                        raw = new[] { "mp3", "gif", "mp4", "webm", "mov", "mkv", "wav", "jpg", "avi", "zip" };
                        break;
                    case "audio":
                        raw = new[] { "mp3", "wav", "flac", "m4a", "ogg", "opus", "aac", "aiff", "zip" };
                        break;
                    case "doc":
                        raw = new[] { "pdf", "docx", "txt", "md", "html", "rtf", "odt", "epub", "zip" };
                        break;
                    case "sheet":
                        raw = new[] { "csv", "xlsx", "pdf", "json", "html", "md", "xml", "ods", "zip" };
                        break;
                    case "slide":
                        raw = new[] { "pdf", "pptx", "png", "jpg", "html", "txt", "zip" };
                        break;
                    case "data":
                        raw = new[] { "json", "yaml", "xml", "csv", "xlsx", "html", "md", "txt", "zip" };
                        break;
                    case "archive":
                        raw = new[] { "zip", "7z", "tar", "gz" };
                        break;
                    case "folder":
                        raw = new[] { "zip", "jpg", "png", "webp", "pdf", "mp3", "mp4", "docx", "csv" };
                        break;
                    default:
                        raw = new[] { "zip", "pdf", "txt", "png", "jpg", "mp3", "mp4", "docx", "json" };
                        break;
                }
            }
            else if (cats.All(c => c == "image" || c == "pdf"))
            {
                raw = new[] { "pdf", "jpg", "png", "webp", "zip", "gif", "tiff", "bmp", "ico" };
            }
            else if (cats.All(c => c == "video" || c == "audio"))
            {
                raw = new[] { "mp3", "wav", "mp4", "m4a", "ogg", "flac", "webm", "gif", "zip" };
            }
            else
            {
                raw = new[] { "zip", "pdf", "txt", "jpg", "png", "mp3", "mp4", "html", "json" };
            }

            var filtered = new List<string>();
            foreach (var f in raw)
            {
                if (!string.IsNullOrEmpty(singleExt) &&
                    (f.Equals(singleExt, StringComparison.OrdinalIgnoreCase) ||
                     (singleExt == "jpeg" && f == "jpg")))
                    continue;
                if (!filtered.Contains(f)) filtered.Add(f);
                if (filtered.Count == 9) break;
            }
            return BuildSpecs(filtered);
        }

        private static List<FormatTileSpec> BuildSpecs(IEnumerable<string> formats)
        {
            return formats.Select(f => new FormatTileSpec(f, ColorForFormat(f))).ToList();
        }

        public static bool SupportsQuality(string targetFormat)
        {
            return QualityFormats.Contains(targetFormat ?? "");
        }

        public static string BuildConvertArguments(string[] paths, string targetFormat, int quality)
        {
            var sb = new StringBuilder();
            sb.Append("convert");
            foreach (var p in paths)
            {
                sb.Append(" \"");
                sb.Append(p.TrimEnd('\\'));
                sb.Append("\"");
            }
            sb.Append(" --to ");
            sb.Append(targetFormat.ToLowerInvariant());
            if (SupportsQuality(targetFormat) && quality >= 10 && quality <= 100)
            {
                sb.Append(" --quality ");
                sb.Append(quality.ToString(CultureInfo.InvariantCulture));
            }
            sb.Append(" --json");
            return sb.ToString();
        }

        public static bool TryParseProgressEvent(string line, out double fraction)
        {
            fraction = 0;
            if (string.IsNullOrWhiteSpace(line) || !line.TrimStart().StartsWith("{")) return false;
            try
            {
                var dict = Json.Deserialize<Dictionary<string, object>>(line);
                if (dict == null) return false;
                object ev;
                if (!dict.TryGetValue("event", out ev) || !string.Equals(Convert.ToString(ev), "progress", StringComparison.OrdinalIgnoreCase))
                    return false;
                object fracObj;
                if (!dict.TryGetValue("fraction", out fracObj) || fracObj == null) return false;
                double val = Convert.ToDouble(fracObj, CultureInfo.InvariantCulture);
                fraction = Math.Max(0.0, Math.Min(1.0, val));
                return true;
            }
            catch { return false; }
        }

        public static List<string> ParseFormatsJson(string jsonText)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(jsonText)) return result;
            try
            {
                var dict = Json.Deserialize<Dictionary<string, object>>(jsonText);
                if (dict == null) return result;
                object targetsObj;
                if (dict.TryGetValue("targets", out targetsObj) && targetsObj is System.Collections.IEnumerable && !(targetsObj is string))
                {
                    foreach (var item in (System.Collections.IEnumerable)targetsObj)
                    {
                        string s = Convert.ToString(item);
                        if (!string.IsNullOrWhiteSpace(s)) result.Add(s.Trim().ToLowerInvariant());
                    }
                }
            }
            catch { }
            return result;
        }

        public static ConversionOutcome ParseConvertResult(string stdoutJson, int exitCode, string stderrFallback)
        {
            var outcome = new ConversionOutcome();
            if (!string.IsNullOrWhiteSpace(stdoutJson))
            {
                try
                {
                    var dict = Json.Deserialize<Dictionary<string, object>>(stdoutJson);
                    if (dict != null)
                    {
                        object v;
                        if (dict.TryGetValue("converted", out v) && v != null) outcome.ConvertedCount = Convert.ToInt32(v);
                        if (dict.TryGetValue("failed", out v) && v != null) outcome.FailedCount = Convert.ToInt32(v);
                        if (dict.TryGetValue("files", out v) && v is System.Collections.IEnumerable && !(v is string))
                        {
                            foreach (var fObj in (System.Collections.IEnumerable)v)
                            {
                                var fDict = fObj as Dictionary<string, object>;
                                if (fDict == null) continue;
                                object outs;
                                if (fDict.TryGetValue("outputs", out outs) && outs is System.Collections.IEnumerable && !(outs is string))
                                {
                                    foreach (var o in (System.Collections.IEnumerable)outs)
                                    {
                                        string p = Convert.ToString(o);
                                        if (!string.IsNullOrWhiteSpace(p)) outcome.Outputs.Add(p);
                                    }
                                }
                                object err;
                                if (fDict.TryGetValue("error", out err) && err != null && string.IsNullOrEmpty(outcome.ErrorMessage))
                                    outcome.ErrorMessage = Convert.ToString(err);
                            }
                        }
                        outcome.Success = exitCode == 0 && outcome.FailedCount == 0 && outcome.Outputs.Count > 0;
                        if (!outcome.Success && string.IsNullOrEmpty(outcome.ErrorMessage))
                            outcome.ErrorMessage = outcome.ConvertedCount == 0 ? "Format conversion unsupported or skipped" : "Some files failed";
                        return outcome;
                    }
                }
                catch { }
            }

            outcome.Success = false;
            outcome.ErrorMessage = !string.IsNullOrWhiteSpace(stderrFallback)
                ? stderrFallback.Split('\n')[0].Trim()
                : "Conversion failed (exit " + exitCode + ")";
            return outcome;
        }

        public static string GetUniqueZipPath(string[] paths)
        {
            string first = paths[0].TrimEnd('\\');
            string dir = Path.GetDirectoryName(first);
            if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string baseName = paths.Length == 1
                ? Path.GetFileNameWithoutExtension(first)
                : Path.GetFileName(dir) + "_bundle";
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "archive";

            string candidate = Path.Combine(dir, baseName + ".zip");
            int n = 1;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(dir, string.Format("{0} ({1}).zip", baseName, n++));
            }
            return candidate;
        }
    }

    public class FileConverterEngine
    {
        private readonly Dictionary<string, List<string>> _formatCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public static string FindFileeCli()
        {
            string[] candidates =
            {
                @"C:\Program Files\Filee\filee-cli.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Filee\filee-cli.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Filee\filee-cli.exe")
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        public async Task<List<string>> QueryAllTargetsAsync(string ext)
        {
            if (string.IsNullOrWhiteSpace(ext) || ext == "folder") return new List<string>();
            lock (_formatCache)
            {
                List<string> cached;
                if (_formatCache.TryGetValue(ext, out cached)) return new List<string>(cached);
            }

            string cli = FindFileeCli();
            if (cli == null) return new List<string>();

            return await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = cli,
                        Arguments = "formats " + ext.ToLowerInvariant() + " --json",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    using (var p = Process.Start(psi))
                    {
                        string stdout = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(4000);
                        var parsed = FileConverterLogic.ParseFormatsJson(stdout);
                        lock (_formatCache)
                        {
                            if (_formatCache.Count > 40) _formatCache.Clear();
                            _formatCache[ext] = parsed;
                        }
                        return new List<string>(parsed);
                    }
                }
                catch
                {
                    return new List<string>();
                }
            });
        }

        public async Task<ConversionOutcome> ConvertAsync(string[] paths, string targetFormat, int quality, Action<double, string> onProgress, CancellationToken ct)
        {
            if (paths == null || paths.Length == 0 || string.IsNullOrWhiteSpace(targetFormat))
                return new ConversionOutcome { Success = false, ErrorMessage = "No files selected" };

            string fmt = targetFormat.Trim().ToLowerInvariant();
            if (fmt == "zip")
            {
                return await CreateZipNativeAsync(paths, onProgress, ct);
            }

            string cli = FindFileeCli();
            if (cli == null)
            {
                return new ConversionOutcome { Success = false, ErrorMessage = "filee-cli.exe not found in C:\\Program Files\\Filee" };
            }

            return await Task.Run(() =>
            {
                Process proc = null;
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = cli,
                        Arguments = FileConverterLogic.BuildConvertArguments(paths, fmt, quality),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    var stdoutBuf = new StringBuilder();
                    var stderrBuf = new StringBuilder();

                    proc = new Process { StartInfo = psi };
                    proc.OutputDataReceived += (s, e) => { if (e.Data != null) stdoutBuf.AppendLine(e.Data); };
                    proc.ErrorDataReceived += (s, e) =>
                    {
                        if (e.Data == null) return;
                        double frac;
                        if (FileConverterLogic.TryParseProgressEvent(e.Data, out frac))
                        {
                            if (onProgress != null) onProgress(frac, string.Format("Converting to {0}... {1:0}%", fmt.ToUpperInvariant(), frac * 100));
                        }
                        else
                        {
                            stderrBuf.AppendLine(e.Data);
                        }
                    };

                    if (onProgress != null) onProgress(0.08, "Starting " + fmt.ToUpperInvariant() + " conversion...");
                    proc.Start();
                    try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    while (!proc.WaitForExit(100))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            try { proc.Kill(); } catch { }
                            return new ConversionOutcome { Success = false, ErrorMessage = "Cancelled" };
                        }
                    }
                    proc.WaitForExit();
                    if (onProgress != null) onProgress(1.0, "Finalizing...");
                    return FileConverterLogic.ParseConvertResult(stdoutBuf.ToString(), proc.ExitCode, stderrBuf.ToString());
                }
                catch (Exception ex)
                {
                    AppLogger.Log("FileConverterEngine.ConvertAsync", ex);
                    return new ConversionOutcome { Success = false, ErrorMessage = ex.Message };
                }
                finally
                {
                    if (proc != null) try { proc.Dispose(); } catch { }
                }
            }, ct);
        }

        private static async Task<ConversionOutcome> CreateZipNativeAsync(string[] paths, Action<double, string> onProgress, CancellationToken ct)
        {
            return await Task.Run(() =>
            {
                try
                {
                    string outZip = FileConverterLogic.GetUniqueZipPath(paths);
                    if (onProgress != null) onProgress(0.15, "Creating ZIP archive...");
                    using (var archive = ZipFile.Open(outZip, ZipArchiveMode.Create))
                    {
                        int done = 0;
                        foreach (var p in paths)
                        {
                            if (ct.IsCancellationRequested) break;
                            if (File.Exists(p))
                            {
                                archive.CreateEntryFromFile(p, Path.GetFileName(p), CompressionLevel.Optimal);
                            }
                            else if (Directory.Exists(p))
                            {
                                string rootName = Path.GetFileName(p.TrimEnd('\\'));
                                foreach (var file in Directory.GetFiles(p, "*", SearchOption.AllDirectories))
                                {
                                    if (ct.IsCancellationRequested) break;
                                    string rel = file.Substring(p.TrimEnd('\\').Length + 1);
                                    archive.CreateEntryFromFile(file, Path.Combine(rootName, rel), CompressionLevel.Optimal);
                                }
                            }
                            done++;
                            if (onProgress != null) onProgress(0.15 + 0.8 * ((double)done / paths.Length), "Compressing...");
                        }
                    }
                    if (ct.IsCancellationRequested)
                    {
                        try { if (File.Exists(outZip)) File.Delete(outZip); } catch { }
                        return new ConversionOutcome { Success = false, ErrorMessage = "Cancelled" };
                    }
                    return new ConversionOutcome
                    {
                        Success = true,
                        ConvertedCount = paths.Length,
                        Outputs = new List<string> { outZip }
                    };
                }
                catch (Exception ex)
                {
                    AppLogger.Log("CreateZipNativeAsync", ex);
                    return new ConversionOutcome { Success = false, ErrorMessage = ex.Message };
                }
            }, ct);
        }

        private static Task<T> AwaitWinRt<T>(IAsyncOperation<T> op)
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
                else tcs.TrySetException(info.ErrorCode ?? new Exception("WinRT error"));
            };
            return tcs.Task;
        }

        public async Task<ConversionOutcome> OcrImageAsync(string[] paths, Action<double, string> onProgress)
        {
            if (paths == null || paths.Length == 0 || !File.Exists(paths[0]))
                return new ConversionOutcome { Success = false, ErrorMessage = "Drop an image file for OCR" };

            try
            {
                if (onProgress != null) onProgress(0.2, "Running offline Windows OCR...");
                var engine = OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null)
                    return new ConversionOutcome { Success = false, ErrorMessage = "No Windows OCR language pack available" };

                var sb = new StringBuilder();
                int idx = 0;
                foreach (var p in paths)
                {
                    if (!File.Exists(p)) continue;
                    var file = await AwaitWinRt(StorageFile.GetFileFromPathAsync(p));
                    using (var stream = await AwaitWinRt(file.OpenAsync(FileAccessMode.Read)))
                    {
                        var decoder = await AwaitWinRt(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));
                        using (var softBmp = await AwaitWinRt(decoder.GetSoftwareBitmapAsync()))
                        {
                            var ocrRes = await AwaitWinRt(engine.RecognizeAsync(softBmp));
                            if (ocrRes != null && !string.IsNullOrWhiteSpace(ocrRes.Text))
                            {
                                if (sb.Length > 0) sb.AppendLine().AppendLine("---");
                                foreach (var line in ocrRes.Lines) sb.AppendLine(line.Text);
                            }
                        }
                    }
                    idx++;
                    if (onProgress != null) onProgress(0.2 + 0.75 * ((double)idx / paths.Length), "Extracting text...");
                }

                string text = sb.ToString().Trim();
                if (string.IsNullOrEmpty(text))
                    return new ConversionOutcome { Success = false, ErrorMessage = "No readable text found in image" };

                return new ConversionOutcome { Success = true, ConvertedCount = idx, ExtractedText = text };
            }
            catch (Exception ex)
            {
                AppLogger.Log("OcrImageAsync", ex);
                return new ConversionOutcome { Success = false, ErrorMessage = "OCR failed: " + ex.Message };
            }
        }

        public async Task<ConversionOutcome> CompressUnder1MbAsync(string[] paths, Action<double, string> onProgress, CancellationToken ct)
        {
            if (paths == null || paths.Length == 0)
                return new ConversionOutcome { Success = false, ErrorMessage = "No images to compress" };

            return await Task.Run(() =>
            {
                const int targetBytes = 980 * 1024;
                var outputs = new List<string>();
                try
                {
                    var jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    if (jpegCodec == null)
                        return new ConversionOutcome { Success = false, ErrorMessage = "JPEG encoder unavailable" };

                    int done = 0;
                    foreach (var p in paths)
                    {
                        if (ct.IsCancellationRequested) break;
                        if (!File.Exists(p)) continue;
                        if (onProgress != null) onProgress(0.15 + 0.75 * ((double)done / paths.Length), "Compressing < 1 MB...");

                        using (var srcBmp = LoadBitmapSafe(p))
                        {
                            if (srcBmp == null) continue;
                            byte[] best = null;
                            int w = srcBmp.Width;
                            int h = srcBmp.Height;
                            int[] qualities = { 88, 76, 64, 52, 40 };

                            for (int scaleStep = 0; scaleStep < 5 && best == null; scaleStep++)
                            {
                                using (var resized = ResizeHighQuality(srcBmp, w, h))
                                {
                                    foreach (int q in qualities)
                                    {
                                        byte[] encoded = EncodeJpegBytes(resized, jpegCodec, q);
                                        if (encoded.Length <= targetBytes)
                                        {
                                            best = encoded;
                                            break;
                                        }
                                        best = null;
                                    }
                                    if (best == null && scaleStep == 4)
                                        best = EncodeJpegBytes(resized, jpegCodec, 35);
                                }
                                w = Math.Max(320, (int)(w * 0.78));
                                h = Math.Max(320, (int)(h * 0.78));
                            }

                            if (best != null)
                            {
                                string outPath = UniqueSiblingPath(p, "_compressed", ".jpg");
                                File.WriteAllBytes(outPath, best);
                                outputs.Add(outPath);
                            }
                        }
                        done++;
                    }
                    return new ConversionOutcome
                    {
                        Success = outputs.Count > 0,
                        ConvertedCount = outputs.Count,
                        Outputs = outputs,
                        ErrorMessage = outputs.Count == 0 ? "Could not decode image for compression" : null
                    };
                }
                catch (Exception ex)
                {
                    AppLogger.Log("CompressUnder1MbAsync", ex);
                    return new ConversionOutcome { Success = false, ErrorMessage = ex.Message };
                }
            }, ct);
        }

        public async Task<ConversionOutcome> MakeIconAsync(string[] paths, Action<double, string> onProgress, CancellationToken ct)
        {
            if (paths == null || paths.Length == 0)
                return new ConversionOutcome { Success = false, ErrorMessage = "No image provided" };

            return await Task.Run(() =>
            {
                var outputs = new List<string>();
                try
                {
                    string folderIcons = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"OneDrive\Pictures\FolderIcons");
                    bool useFolderIcons = Directory.Exists(folderIcons);
                    int done = 0;
                    foreach (var p in paths)
                    {
                        if (ct.IsCancellationRequested) break;
                        if (!File.Exists(p)) continue;
                        if (onProgress != null) onProgress(0.2 + 0.7 * ((double)done / paths.Length), "Generating multi-size .ICO...");
                        using (var srcBmp = LoadBitmapSafe(p))
                        {
                            if (srcBmp == null) continue;
                            string baseName = Path.GetFileNameWithoutExtension(p);
                            string dir = useFolderIcons ? folderIcons : Path.GetDirectoryName(p);
                            string outPath = Path.Combine(dir, baseName + ".ico");
                            int n = 1;
                            while (File.Exists(outPath))
                                outPath = Path.Combine(dir, string.Format("{0}_{1}.ico", baseName, n++));

                            WriteMultiSizeIco(srcBmp, outPath);
                            outputs.Add(outPath);
                        }
                        done++;
                    }
                    return new ConversionOutcome
                    {
                        Success = outputs.Count > 0,
                        ConvertedCount = outputs.Count,
                        Outputs = outputs,
                        ErrorMessage = outputs.Count == 0 ? "Unsupported image for .ICO creation" : null
                    };
                }
                catch (Exception ex)
                {
                    AppLogger.Log("MakeIconAsync", ex);
                    return new ConversionOutcome { Success = false, ErrorMessage = ex.Message };
                }
            }, ct);
        }

        public static void WriteMultiSizeIco(Bitmap src, string outPath)
        {
            int[] sizes = { 16, 32, 48, 256 };
            var frames = new List<byte[]>();
            foreach (int sz in sizes)
            {
                using (var sq = ResizeCenteredSquare(src, sz))
                using (var ms = new MemoryStream())
                {
                    sq.Save(ms, ImageFormat.Png);
                    frames.Add(ms.ToArray());
                }
            }

            using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int offset = 6 + (16 * sizes.Length);
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)frames[i].Length);
                    bw.Write((uint)offset);
                    offset += frames[i].Length;
                }
                foreach (var data in frames) bw.Write(data);
            }
        }

        private static Bitmap LoadBitmapSafe(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var img = Image.FromStream(fs))
                {
                    return new Bitmap(img);
                }
            }
            catch
            {
                try
                {
                    var uri = new Uri(path);
                    var dec = System.Windows.Media.Imaging.BitmapDecoder.Create(
                        uri,
                        System.Windows.Media.Imaging.BitmapCreateOptions.None,
                        System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(dec.Frames[0]);
                    using (var ms = new MemoryStream())
                    {
                        enc.Save(ms);
                        ms.Position = 0;
                        using (var img = Image.FromStream(ms))
                            return new Bitmap(img);
                    }
                }
                catch { return null; }
            }
        }

        private static Bitmap ResizeHighQuality(Bitmap src, int w, int h)
        {
            var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, 0, 0, w, h);
            }
            return dst;
        }

        private static Bitmap ResizeCenteredSquare(Bitmap src, int size)
        {
            var dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                double scale = Math.Min((double)size / src.Width, (double)size / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                int x = (size - w) / 2;
                int y = (size - h) / 2;
                g.DrawImage(src, x, y, w, h);
            }
            return dst;
        }

        private static byte[] EncodeJpegBytes(Bitmap bmp, ImageCodecInfo codec, int quality)
        {
            using (var ep = new EncoderParameters(1))
            using (var ms = new MemoryStream())
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                bmp.Save(ms, codec, ep);
                return ms.ToArray();
            }
        }

        private static string UniqueSiblingPath(string sourcePath, string suffix, string ext)
        {
            string dir = Path.GetDirectoryName(sourcePath);
            string baseName = Path.GetFileNameWithoutExtension(sourcePath);
            string candidate = Path.Combine(dir, baseName + suffix + ext);
            int n = 1;
            while (File.Exists(candidate))
                candidate = Path.Combine(dir, string.Format("{0}{1}_{2}{3}", baseName, suffix, n++, ext));
            return candidate;
        }
    }
}
