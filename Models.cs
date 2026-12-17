using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace SwivoraWin
{
    public class StreakRing
    {
        public string Name { get; set; }
        public string IconKey { get; set; }
        public int Count { get; set; }
        public int BestCount { get; set; }
        public int Goal { get; set; }
        public int Freezes { get; set; }
        public string ColorHex { get; set; }
        public string LastCheckedDate { get; set; }
        public string PrevCheckedDate { get; set; }
        public int PrevCount { get; set; }
        public bool UsedFreezeToday { get; set; }

        public StreakRing() { IconKey = "study"; Goal = 7; Freezes = 1; ColorHex = "#FF8A3D"; LastCheckedDate = ""; PrevCheckedDate = ""; }
        public StreakRing(string name, string iconKey, int count, int goal, string colorHex)
        {
            Name = name;
            IconKey = iconKey;
            Count = count;
            BestCount = count;
            Goal = goal;
            Freezes = 1;
            ColorHex = colorHex;
            LastCheckedDate = "";
            PrevCheckedDate = "";
            PrevCount = count;
        }
    }

    public class ClipItem
    {
        public string Text { get; set; }
        public bool Pinned { get; set; }
        public string SavedAt { get; set; }

        public ClipItem() { }
        public ClipItem(string text, bool pinned = false)
        {
            Text = text;
            Pinned = pinned;
            SavedAt = DateTime.Now.ToString("h:mm tt");
        }
    }

    public class FolderBookmark
    {
        public string Name { get; set; }
        public string Path { get; set; }

        public FolderBookmark() { }
        public FolderBookmark(string name, string path) { Name = name; Path = path; }
    }

    public class WorkspacePreset
    {
        public string Name { get; set; }
        public List<string> Targets { get; set; }

        public WorkspacePreset() { Targets = new List<string>(); }
        public WorkspacePreset(string name, params string[] targets)
        {
            Name = name;
            Targets = new List<string>(targets);
        }
    }

    public class TaskItem
    {
        public string Title { get; set; }
        public string TimeLabel { get; set; }
        public bool Done { get; set; }

        public TaskItem() { }
        public TaskItem(string title, string timeLabel)
        {
            Title = title;
            TimeLabel = timeLabel;
            Done = false;
        }
    }

    public class SwivoraState
    {
        public bool LeftPinned { get; set; }
        public bool RightPinned { get; set; }
        public bool SuppressInFullscreen { get; set; }
        public string LeftTab { get; set; }
        public string DotsMode { get; set; }
        public string Scratchpad { get; set; }
        public int PomodoroSessionsToday { get; set; }
        public string PomodoroLastDate { get; set; }
        public List<StreakRing> Streaks { get; set; }
        public List<string> DroppedFiles { get; set; }
        public List<ClipItem> Clips { get; set; }
        public List<FolderBookmark> Folders { get; set; }
        public List<WorkspacePreset> Workspaces { get; set; }
        public List<TaskItem> Tasks { get; set; }
        public List<string> RightSectionOrder { get; set; }
        public List<string> HiddenSections { get; set; }
        public string WallpaperFolder { get; set; }

        public SwivoraState()
        {
            LeftPinned = false;
            RightPinned = false;
            SuppressInFullscreen = true;
            LeftTab = "Drop";
            DotsMode = "YEAR";
            Scratchpad = "";
            PomodoroSessionsToday = 0;
            PomodoroLastDate = DateTime.Today.ToString("yyyy-MM-dd");
            Streaks = new List<StreakRing>();
            DroppedFiles = new List<string>();
            Clips = new List<ClipItem>();
            Folders = new List<FolderBookmark>();
            Workspaces = new List<WorkspacePreset>();
            Tasks = new List<TaskItem>();
            RightSectionOrder = new List<string>(LayoutLogic.DefaultSections);
            HiddenSections = new List<string>();
            WallpaperFolder = WallpaperManager.DefaultFolder;
        }
    }

    public static class AppLogger
    {
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwivoraWin", "swivora.log");

        public static void Log(string context, Exception ex)
        {
            try
            {
                string dir = Path.GetDirectoryName(LogPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 256 * 1024)
                    File.WriteAllText(LogPath, "");
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}: {2}{3}",
                    DateTime.Now, context, ex != null ? ex.ToString() : "null", Environment.NewLine);
                File.AppendAllText(LogPath, line);
            }
            catch { }
        }
    }

    public static class SwivoraStore
    {
        public static readonly string DefaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwivoraWin");
        public static readonly string DefaultFilePath = Path.Combine(DefaultDir, "state.json");
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        public static SwivoraState Load(string customPath = null)
        {
            string path = customPath ?? DefaultFilePath;
            SwivoraState state = null;
            try
            {
                if (File.Exists(path))
                    state = Serializer.Deserialize<SwivoraState>(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                AppLogger.Log("SwivoraStore.Load", ex);
                state = null;
            }

            if (state == null) state = new SwivoraState();
            NormalizeState(state);
            return state;
        }

        public static void NormalizeState(SwivoraState state)
        {
            if (string.IsNullOrEmpty(state.LeftTab)) state.LeftTab = "Drop";
            if (state.DotsMode != "MONTH") state.DotsMode = "YEAR";
            if (state.Scratchpad == null) state.Scratchpad = "";
            if (state.DroppedFiles == null) state.DroppedFiles = new List<string>();
            if (state.Clips == null) state.Clips = new List<ClipItem>();

            if (state.Streaks == null || state.Streaks.Count == 0)
            {
                string yesterday = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
                state.Streaks = new List<StreakRing>
                {
                    new StreakRing("Study", "study", 1, 7, "#FF8A3D") { LastCheckedDate = yesterday, BestCount = 1 },
                    new StreakRing("Code", "code", 1, 7, "#38BDF8") { LastCheckedDate = yesterday, BestCount = 1 },
                    new StreakRing("Gym", "dumbbell", 0, 7, "#4ADE80"),
                    new StreakRing("Read", "book", 0, 7, "#A855F7"),
                    new StreakRing("Focus", "flame", 0, 7, "#FACC15")
                };
            }
            else
            {
                string[] fallbackIcons = { "study", "code", "dumbbell", "book", "flame" };
                for (int i = 0; i < state.Streaks.Count; i++)
                {
                    var s = state.Streaks[i];
                    if (string.IsNullOrWhiteSpace(s.IconKey))
                        s.IconKey = fallbackIcons[i % fallbackIcons.Length];
                    if (s.Goal < 1) s.Goal = 7;
                    if (s.BestCount < s.Count) s.BestCount = s.Count;
                    if (string.IsNullOrWhiteSpace(s.ColorHex)) s.ColorHex = "#38BDF8";
                    if (s.LastCheckedDate == null) s.LastCheckedDate = "";
                    if (s.PrevCheckedDate == null) s.PrevCheckedDate = "";
                    StreakLogic.RefreshExpired(s, DateTime.Today);
                }
            }

            if (state.Folders == null || state.Folders.Count == 0)
            {
                string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                state.Folders = new List<FolderBookmark>();
                AddIfExists(state.Folders, "Desktop", Path.Combine(user, "Desktop"));
                AddIfExists(state.Folders, "Downloads", Path.Combine(user, "Downloads"));
                AddIfExists(state.Folders, "Workspace (eee)", Path.Combine(user, @"Desktop\eee"));
                AddIfExists(state.Folders, "FolderIcons", Path.Combine(user, @"OneDrive\Pictures\FolderIcons"));
                AddIfExists(state.Folders, "Pictures", Path.Combine(user, "Pictures"));
            }

            if (state.Workspaces == null || state.Workspaces.Count == 0)
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string codeExe = Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe");
                string wtExe = Path.Combine(local, @"Microsoft\WindowsApps\wt.exe");
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string braveExe = Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe");
                state.Workspaces = new List<WorkspacePreset>
                {
                    new WorkspacePreset("Coding Mode", codeExe, wtExe),
                    new WorkspacePreset("Focus Browse", braveExe)
                };
            }

            if (state.Tasks == null || state.Tasks.Count == 0)
            {
                state.Tasks = new List<TaskItem>
                {
                    new TaskItem("Deep Work Sprint", "25m Focus"),
                    new TaskItem("Review Daily Goals", "Evening")
                };
            }

            if (state.PomodoroLastDate != DateTime.Today.ToString("yyyy-MM-dd"))
            {
                state.PomodoroSessionsToday = 0;
                state.PomodoroLastDate = DateTime.Today.ToString("yyyy-MM-dd");
            }

            state.RightSectionOrder = LayoutLogic.NormalizeOrder(state.RightSectionOrder);
            if (state.HiddenSections == null) state.HiddenSections = new List<string>();
            if (string.IsNullOrWhiteSpace(state.WallpaperFolder))
                state.WallpaperFolder = WallpaperManager.DefaultFolder;
        }

        private static void AddIfExists(List<FolderBookmark> list, string name, string path)
        {
            if (Directory.Exists(path)) list.Add(new FolderBookmark(name, path));
        }

        public static void Save(SwivoraState state, string customPath = null)
        {
            string path = customPath ?? DefaultFilePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, Serializer.Serialize(state));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                AppLogger.Log("SwivoraStore.Save", ex);
            }
        }
    }

    public static class StreakLogic
    {
        public static bool TryParseDate(string iso, out DateTime dt)
        {
            return DateTime.TryParseExact(iso ?? "", "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out dt);
        }

        public static string EvaluateStatus(StreakRing ring, DateTime today)
        {
            if (ring == null) return "idle";
            DateTime last;
            if (!TryParseDate(ring.LastCheckedDate, out last)) return "idle";
            int gap = (today.Date - last.Date).Days;
            if (gap <= 0) return "done";
            if (gap == 1) return "pending";
            if (gap == 2 && ring.Freezes > 0 && ring.Count > 0) return "freeze_ready";
            return "broken";
        }

        public static void RefreshExpired(StreakRing ring, DateTime today)
        {
            if (ring == null) return;
            if (EvaluateStatus(ring, today) == "broken" && ring.Count > 0)
            {
                ring.Count = 0;
            }
        }

        public static bool ToggleCheckIn(StreakRing ring, DateTime today)
        {
            if (ring == null) return false;
            string iso = today.ToString("yyyy-MM-dd");

            if (ring.LastCheckedDate == iso)
            {
                ring.Count = Math.Max(0, ring.PrevCount);
                ring.LastCheckedDate = ring.PrevCheckedDate ?? "";
                if (ring.UsedFreezeToday)
                {
                    ring.Freezes = Math.Min(2, ring.Freezes + 1);
                    ring.UsedFreezeToday = false;
                }
                return false;
            }

            ring.PrevCheckedDate = ring.LastCheckedDate ?? "";
            ring.PrevCount = ring.Count;
            ring.UsedFreezeToday = false;

            DateTime last;
            if (TryParseDate(ring.LastCheckedDate, out last))
            {
                int gap = (today.Date - last.Date).Days;
                if (gap == 1)
                {
                    ring.Count++;
                }
                else if (gap == 2 && ring.Freezes > 0 && ring.Count > 0)
                {
                    ring.Freezes--;
                    ring.UsedFreezeToday = true;
                    ring.Count++;
                }
                else
                {
                    ring.Count = 1;
                }
            }
            else
            {
                ring.Count = 1;
            }

            ring.LastCheckedDate = iso;
            if (ring.Count > ring.BestCount) ring.BestCount = ring.Count;
            if (ring.Count > 0 && ring.Count % 7 == 0 && ring.Freezes < 2) ring.Freezes++;
            return true;
        }

        public static double GetProgressRatio(StreakRing ring)
        {
            if (ring == null || ring.Count <= 0) return 0.0;
            int goal = Math.Max(1, ring.Goal);
            int rem = ring.Count % goal;
            if (rem == 0) return 1.0;
            return Math.Max(0.0, Math.Min(1.0, (double)rem / goal));
        }
    }

    public static class FullscreenDetector
    {
        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        public static bool IsFullscreenActive()
        {
            try
            {
                int state;
                if (SHQueryUserNotificationState(out state) == 0)
                {
                    return state == 2 || state == 3 || state == 4;
                }
            }
            catch { }
            return false;
        }
    }

    public static class LayoutLogic
    {
        public static readonly string[] DefaultSections = { "vitals", "streaks", "dots", "calendar", "media", "wallpapers" };

        public static string SectionTitle(string key)
        {
            switch ((key ?? "").ToLowerInvariant())
            {
                case "vitals": return "System Vitals (CPU/RAM)";
                case "streaks": return "Duolingo Streaks";
                case "dots": return "Year / Month Dots";
                case "calendar": return "Date, Pomodoro & Tasks";
                case "media": return "Now Playing Media";
                case "wallpapers": return "Wallpaper Carousel";
                default: return key ?? "";
            }
        }

        public static List<string> NormalizeOrder(List<string> saved)
        {
            var result = new List<string>();
            if (saved != null)
            {
                foreach (var k in saved)
                {
                    if (DefaultSections.Contains(k) && !result.Contains(k)) result.Add(k);
                }
            }
            foreach (var k in DefaultSections)
            {
                if (!result.Contains(k)) result.Add(k);
            }
            return result;
        }

        public static bool MoveItem<T>(List<T> list, int index, int delta)
        {
            if (list == null) return false;
            int target = index + delta;
            if (index < 0 || index >= list.Count || target < 0 || target >= list.Count) return false;
            T tmp = list[index];
            list[index] = list[target];
            list[target] = tmp;
            return true;
        }

        public static bool ToggleHidden(List<string> hidden, string sectionKey)
        {
            if (hidden == null || string.IsNullOrEmpty(sectionKey)) return false;
            if (hidden.Contains(sectionKey))
            {
                hidden.Remove(sectionKey);
                return false;
            }
            hidden.Add(sectionKey);
            return true;
        }

        public static bool IsInsidePeekPill(double mouseX, double mouseY, double workLeft, double workRight, double pillCenterY, double pillHeight, bool isLeft)
        {
            bool nearEdge = isLeft ? (mouseX <= workLeft + 10.0) : (mouseX >= workRight - 10.0);
            if (!nearEdge) return false;
            double half = (pillHeight / 2.0) + 4.0;
            return mouseY >= pillCenterY - half && mouseY <= pillCenterY + half;
        }
    }

    public static class WallpaperManager
    {
        public static readonly string DefaultFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @"OneDrive\Pictures\Wallpapers");

        private static readonly HashSet<string> ValidExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".webp" };

        private const int SPI_SETDESKWALLPAPER = 0x0014;
        private const int SPIF_UPDATEINIFILE = 0x01;
        private const int SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

        public static List<string> ListWallpapers(string folder)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return list;
            try
            {
                foreach (var file in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(file);
                    if (!ValidExts.Contains(ext)) continue;
                    try
                    {
                        if (new FileInfo(file).Length > 0) list.Add(file);
                    }
                    catch { }
                }
                list.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) { AppLogger.Log("WallpaperManager.ListWallpapers", ex); }
            return list;
        }

        public static bool SetWallpaper(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath)) return false;
            try
            {
                return SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, imagePath, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
            catch (Exception ex)
            {
                AppLogger.Log("WallpaperManager.SetWallpaper", ex);
                return false;
            }
        }
    }

    public static class DotsLogic
    {
        public static void Compute(DateTime date, bool isMonth, out int current, out int total, out int cells, out int filled)
        {
            if (isMonth)
            {
                total = DateTime.DaysInMonth(date.Year, date.Month);
                current = date.Day;
                cells = total;
                filled = current;
            }
            else
            {
                total = DateTime.IsLeapYear(date.Year) ? 366 : 365;
                current = date.DayOfYear;
                cells = 112;
                filled = Math.Max(1, Math.Min(cells, (int)Math.Round((double)current / total * cells)));
            }
        }
    }

    public static class ClipboardLogic
    {
        public const int MaxUnpinned = 25;

        public static bool AddClip(List<ClipItem> list, string rawText, bool pinned = false)
        {
            if (list == null || string.IsNullOrWhiteSpace(rawText)) return false;
            string clean = rawText.Trim();
            if (clean.Length > 4000) clean = clean.Substring(0, 4000);

            var existing = list.FirstOrDefault(c => c.Text == clean);
            if (existing != null)
            {
                if (pinned) existing.Pinned = true;
                list.Remove(existing);
                existing.SavedAt = DateTime.Now.ToString("h:mm tt");
                list.Insert(0, existing);
            }
            else
            {
                list.Insert(0, new ClipItem(clean, pinned));
            }

            int unpinned = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].Pinned)
                {
                    unpinned++;
                    if (unpinned > MaxUnpinned)
                    {
                        list.RemoveAt(i);
                        i--;
                    }
                }
            }
            return true;
        }

        public static bool AddDroppedFile(List<string> dropped, string path)
        {
            if (dropped == null || string.IsNullOrWhiteSpace(path)) return false;
            if (dropped.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase))) return false;
            dropped.Insert(0, path);
            if (dropped.Count > 30) dropped.RemoveAt(dropped.Count - 1);
            return true;
        }
    }

    public static class QuickCalc
    {
        public static bool TryEvaluate(string expr, out double result)
        {
            result = 0;
            if (string.IsNullOrWhiteSpace(expr)) return false;
            string s = expr.Trim();
            bool hasOp = false;
            foreach (char c in s)
            {
                if (c == '+' || c == '-' || c == '*' || c == '/' || c == '%' || c == '^') hasOp = true;
                else if (!char.IsDigit(c) && c != '.' && c != '(' && c != ')' && !char.IsWhiteSpace(c))
                    return false;
            }
            if (!hasOp) return false;

            try
            {
                int pos = 0;
                double val = ParseExpr(s, ref pos);
                SkipWs(s, ref pos);
                if (pos != s.Length || double.IsNaN(val) || double.IsInfinity(val)) return false;
                result = val;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void SkipWs(string s, ref int pos)
        {
            while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
        }

        private static double ParseExpr(string s, ref int pos)
        {
            double left = ParseTerm(s, ref pos);
            while (true)
            {
                SkipWs(s, ref pos);
                if (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
                {
                    char op = s[pos++];
                    double right = ParseTerm(s, ref pos);
                    left = op == '+' ? left + right : left - right;
                }
                else break;
            }
            return left;
        }

        private static double ParseTerm(string s, ref int pos)
        {
            double left = ParsePower(s, ref pos);
            while (true)
            {
                SkipWs(s, ref pos);
                if (pos < s.Length && (s[pos] == '*' || s[pos] == '/' || s[pos] == '%'))
                {
                    char op = s[pos++];
                    double right = ParsePower(s, ref pos);
                    if (op == '*') left *= right;
                    else if (op == '/')
                    {
                        if (Math.Abs(right) < 1e-12) throw new DivideByZeroException();
                        left /= right;
                    }
                    else
                    {
                        if (Math.Abs(right) < 1e-12) throw new DivideByZeroException();
                        left %= right;
                    }
                }
                else break;
            }
            return left;
        }

        private static double ParsePower(string s, ref int pos)
        {
            double left = ParseUnary(s, ref pos);
            SkipWs(s, ref pos);
            if (pos < s.Length && s[pos] == '^')
            {
                pos++;
                double right = ParsePower(s, ref pos);
                return Math.Pow(left, right);
            }
            return left;
        }

        private static double ParseUnary(string s, ref int pos)
        {
            SkipWs(s, ref pos);
            if (pos < s.Length && s[pos] == '+') { pos++; return ParseUnary(s, ref pos); }
            if (pos < s.Length && s[pos] == '-') { pos++; return -ParseUnary(s, ref pos); }
            if (pos < s.Length && s[pos] == '(')
            {
                pos++;
                double v = ParseExpr(s, ref pos);
                SkipWs(s, ref pos);
                if (pos >= s.Length || s[pos] != ')') throw new FormatException();
                pos++;
                return v;
            }
            int start = pos;
            bool dot = false;
            while (pos < s.Length && (char.IsDigit(s[pos]) || (!dot && s[pos] == '.')))
            {
                if (s[pos] == '.') dot = true;
                pos++;
            }
            if (pos == start) throw new FormatException();
            return double.Parse(s.Substring(start, pos - start), System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public static class DominantColorLogic
    {
        public static void PickTintedGradient(byte[] bgraPixels, out byte r1, out byte g1, out byte b1, out byte r2, out byte g2, out byte b2)
        {
            r1 = 42; g1 = 16; b1 = 15;
            r2 = 102; g2 = 28; b2 = 20;
            if (bgraPixels == null || bgraPixels.Length < 4) return;

            double sumR = 0, sumG = 0, sumB = 0, weightSum = 0;
            for (int i = 0; i + 3 < bgraPixels.Length; i += 4)
            {
                byte b = bgraPixels[i];
                byte g = bgraPixels[i + 1];
                byte r = bgraPixels[i + 2];
                int max = Math.Max(r, Math.Max(g, b));
                int min = Math.Min(r, Math.Min(g, b));
                int sat = max - min;
                if (max < 25 || (max > 235 && sat < 20)) continue;
                double w = 0.25 + (sat / 255.0) * 2.5;
                sumR += r * w;
                sumG += g * w;
                sumB += b * w;
                weightSum += w;
            }
            if (weightSum < 0.01) return;

            double avgR = sumR / weightSum;
            double avgG = sumG / weightSum;
            double avgB = sumB / weightSum;

            r1 = ClampByte(avgR * 0.26 + 10);
            g1 = ClampByte(avgG * 0.26 + 10);
            b1 = ClampByte(avgB * 0.26 + 12);
            r2 = ClampByte(avgR * 0.58 + 14);
            g2 = ClampByte(avgG * 0.58 + 14);
            b2 = ClampByte(avgB * 0.58 + 16);
        }

        private static byte ClampByte(double v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)v;
        }
    }

    public class SystemVitalsSampler
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME { public uint Low; public uint High; }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

        private ulong _prevIdle, _prevKernel, _prevUser;
        private bool _hasPrev;

        private static ulong ToUInt64(FILETIME ft) { return ((ulong)ft.High << 32) | ft.Low; }

        public void Sample(out int cpuPercent, out double freeRamGb, out int batteryPercent, out bool charging)
        {
            cpuPercent = 0;
            freeRamGb = 0;
            batteryPercent = 100;
            charging = false;

            try
            {
                FILETIME idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    ulong i = ToUInt64(idle), k = ToUInt64(kernel), u = ToUInt64(user);
                    if (_hasPrev)
                    {
                        ulong dI = i - _prevIdle;
                        ulong dT = (k - _prevKernel) + (u - _prevUser);
                        if (dT > 0) cpuPercent = (int)Math.Max(0, Math.Min(100, Math.Round((1.0 - (double)dI / dT) * 100.0)));
                    }
                    _prevIdle = i; _prevKernel = k; _prevUser = u; _hasPrev = true;
                }
            }
            catch { }

            try
            {
                var mem = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(mem))
                    freeRamGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
            }
            catch { }

            try
            {
                var ps = System.Windows.Forms.SystemInformation.PowerStatus;
                batteryPercent = (int)Math.Max(0, Math.Min(100, Math.Round(ps.BatteryLifePercent * 100.0)));
                charging = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            }
            catch { }
        }
    }

    public static class SystemTools
    {
        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint esFlags);

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);

        public static bool KeepAwakeEnabled { get; private set; }

        public static bool ToggleKeepAwake()
        {
            KeepAwakeEnabled = !KeepAwakeEnabled;
            try
            {
                SetThreadExecutionState(KeepAwakeEnabled ? (ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED) : ES_CONTINUOUS);
            }
            catch { }
            return KeepAwakeEnabled;
        }

        public static void DisableKeepAwake()
        {
            if (KeepAwakeEnabled)
            {
                KeepAwakeEnabled = false;
                try { SetThreadExecutionState(ES_CONTINUOUS); } catch { }
            }
        }

        public static void TrimMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static void OpenFolderPreferred(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return;
            try
            {
                string rusty = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"rustyfiles\current\rustyfiles.exe");
                if (File.Exists(rusty))
                    Process.Start(new ProcessStartInfo(rusty, "\"" + folderPath + "\"") { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folderPath + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { AppLogger.Log("OpenFolderPreferred", ex); }
        }

        public static void LaunchSnippingTool()
        {
            try { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }
            catch (Exception ex) { AppLogger.Log("LaunchSnippingTool", ex); }
        }
    }

    public static class MicMuteController
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        public static bool TryGetMuted(out bool muted)
        {
            muted = false;
            return WithMicEndpoint(vol =>
            {
                bool m;
                vol.GetMute(out m);
                return m;
            }, out muted);
        }

        public static bool TryToggleMute(out bool newMuted)
        {
            newMuted = false;
            return WithMicEndpoint(vol =>
            {
                bool cur;
                vol.GetMute(out cur);
                Guid ctx = Guid.Empty;
                vol.SetMute(!cur, ref ctx);
                return !cur;
            }, out newMuted);
        }

        private static bool WithMicEndpoint(Func<IAudioEndpointVolume, bool> action, out bool result)
        {
            result = false;
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume vol = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                int hr = enumerator.GetDefaultAudioEndpoint(1, 0, out device);
                if (hr != 0 || device == null) return false;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object obj;
                hr = device.Activate(ref iid, 23, IntPtr.Zero, out obj);
                if (hr != 0 || obj == null) return false;
                vol = (IAudioEndpointVolume)obj;
                result = action(vol);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (vol != null) try { Marshal.ReleaseComObject(vol); } catch { }
                if (device != null) try { Marshal.ReleaseComObject(device); } catch { }
                if (enumerator != null) try { Marshal.ReleaseComObject(enumerator); } catch { }
            }
        }
    }

    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string ValueName = "SwivoraWin";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        public static bool SetEnabled(bool enable, string exePath = null)
        {
            try
            {
                string target = exePath ?? Process.GetCurrentProcess().MainModule.FileName;
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    if (enable) key.SetValue(ValueName, "\"" + target + "\"");
                    else key.DeleteValue(ValueName, false);
                }
                if (enable)
                {
                    using (var appKey = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                    {
                        if (appKey != null) appKey.DeleteValue(ValueName, false);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Log("StartupManager.SetEnabled", ex);
                return false;
            }
        }
    }
}
