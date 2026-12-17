using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

namespace SwivoraWin
{
    public static class SwivoraTests
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool cond, string name)
        {
            if (cond) { _passed++; }
            else
            {
                _failed++;
                Console.Error.WriteLine("FAIL: " + name);
            }
        }

        private static void AssertNear(double actual, double expected, string name)
        {
            Assert(Math.Abs(actual - expected) < 1e-6, string.Format("{0} (got {1}, want {2})", name, actual, expected));
        }

        public static int Main()
        {
            TestQuickCalc();
            TestStreaks();
            TestDots();
            TestClipboardAndDrop();
            TestDominantColor();
            TestAtomicStoreAndCorruptionRecovery();
            TestVitalsAndStartup();
            TestFileConverterLogic();
            TestFileConverterEndToEnd();
            TestLayoutLogic();

            Console.WriteLine(string.Format("SwivoraTests: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void TestQuickCalc()
        {
            double v;
            Assert(QuickCalc.TryEvaluate("24*60", out v), "calc 24*60 ok");
            AssertNear(v, 1440, "calc 24*60 val");

            Assert(QuickCalc.TryEvaluate("2 + 3 * 4", out v), "calc precedence ok");
            AssertNear(v, 14, "calc precedence val");

            Assert(QuickCalc.TryEvaluate("(10.5 - 0.5) / 4", out v), "calc parens ok");
            AssertNear(v, 2.5, "calc parens val");

            Assert(QuickCalc.TryEvaluate("2^10", out v), "calc pow ok");
            AssertNear(v, 1024, "calc pow val");

            Assert(QuickCalc.TryEvaluate("-5 + 12", out v), "calc unary ok");
            AssertNear(v, 7, "calc unary val");

            Assert(!QuickCalc.TryEvaluate("10 / 0", out v), "calc div0 rejected");
            Assert(!QuickCalc.TryEvaluate("chrome", out v), "calc plain text rejected");
            Assert(!QuickCalc.TryEvaluate("12345", out v), "calc number-only rejected");
            Assert(!QuickCalc.TryEvaluate("2 + ", out v), "calc malformed rejected");
        }

        private static void TestStreaks()
        {
            var day1 = new DateTime(2026, 12, 10);
            var day2 = new DateTime(2026, 12, 11);
            var day4 = new DateTime(2026, 12, 13);
            var day7 = new DateTime(2026, 12, 16);

            var r = new StreakRing("Study", "study", 0, 7, "#FF8A3D") { Freezes = 1 };
            Assert(StreakLogic.EvaluateStatus(r, day1) == "idle", "streak idle initially");

            bool on1 = StreakLogic.ToggleCheckIn(r, day1);
            Assert(on1 && r.Count == 1 && r.BestCount == 1 && r.LastCheckedDate == "2026-12-10", "streak day 1 check-in");
            Assert(StreakLogic.EvaluateStatus(r, day1) == "done", "streak status done same day");
            Assert(StreakLogic.EvaluateStatus(r, day2) == "pending", "streak status pending next day");

            bool on2 = StreakLogic.ToggleCheckIn(r, day2);
            Assert(on2 && r.Count == 2 && r.BestCount == 2, "streak consecutive day grows");

            bool off2 = StreakLogic.ToggleCheckIn(r, day2);
            Assert(!off2 && r.Count == 1 && r.LastCheckedDate == "2026-12-10", "streak same-day undo restores previous date & count");

            StreakLogic.ToggleCheckIn(r, day2);
            Assert(StreakLogic.EvaluateStatus(r, day4) == "freeze_ready", "streak 1-day miss triggers freeze_ready");
            StreakLogic.ToggleCheckIn(r, day4);
            Assert(r.Count == 3 && r.Freezes == 0 && r.UsedFreezeToday, "streak freeze saves streak on 1-day miss");

            StreakLogic.ToggleCheckIn(r, day4);
            Assert(r.Count == 2 && r.Freezes == 1 && !r.UsedFreezeToday, "streak undo restores freeze");

            Assert(StreakLogic.EvaluateStatus(r, day7) == "broken", "streak multi-day miss is broken");
            StreakLogic.RefreshExpired(r, day7);
            Assert(r.Count == 0 && r.BestCount == 3, "streak broken resets count but preserves BestCount");

            var milestone = new StreakRing("Study", "study", 6, 7, "#FF8A3D") { LastCheckedDate = "2026-12-15", Freezes = 0 };
            StreakLogic.ToggleCheckIn(milestone, new DateTime(2026, 12, 16));
            Assert(milestone.Count == 7 && milestone.Freezes == 1, "streak 7-day milestone awards freeze");
            AssertNear(StreakLogic.GetProgressRatio(milestone), 1.0, "streak milestone ratio is 1.0");
        }

        private static void TestDots()
        {
            int cur, tot, cells, filled;
            DotsLogic.Compute(new DateTime(2024, 12, 31), false, out cur, out tot, out cells, out filled);
            Assert(cur == 366 && tot == 366 && cells == 112 && filled == 112, "dots leap year end");

            DotsLogic.Compute(new DateTime(2024, 2, 15), true, out cur, out tot, out cells, out filled);
            Assert(cur == 15 && tot == 29 && cells == 29 && filled == 15, "dots leap Feb month mode");

            DotsLogic.Compute(new DateTime(2026, 12, 16), false, out cur, out tot, out cells, out filled);
            Assert(cur == 350 && tot == 365 && cells == 112 && filled > 100 && filled <= 112, "dots 2026 Dec 16");
        }

        private static void TestClipboardAndDrop()
        {
            var clips = new List<ClipItem>();
            Assert(!ClipboardLogic.AddClip(clips, "   "), "clip whitespace ignored");
            Assert(ClipboardLogic.AddClip(clips, "pinned-1", true), "clip add pinned");

            for (int i = 0; i < 35; i++)
                ClipboardLogic.AddClip(clips, "item-" + i, false);

            int pinnedCount = 0, unpinnedCount = 0;
            foreach (var c in clips) { if (c.Pinned) pinnedCount++; else unpinnedCount++; }
            Assert(pinnedCount == 1, "clip pinned never evicted");
            Assert(unpinnedCount == ClipboardLogic.MaxUnpinned, "clip unpinned capped at 25");

            ClipboardLogic.AddClip(clips, "item-20", false);
            Assert(clips[0].Text == "item-20", "clip duplicate promoted to top");

            var dropped = new List<string>();
            Assert(ClipboardLogic.AddDroppedFile(dropped, @"C:\Temp\A.png"), "drop adds file");
            Assert(!ClipboardLogic.AddDroppedFile(dropped, @"c:\temp\a.png"), "drop dedups case-insensitive");
        }

        private static void TestDominantColor()
        {
            byte r1, g1, b1, r2, g2, b2;
            DominantColorLogic.PickTintedGradient(null, out r1, out g1, out b1, out r2, out g2, out b2);
            Assert(r2 == 102 && g2 == 28 && b2 == 20, "color null fallback");

            byte[] bluePx = new byte[4 * 16];
            for (int i = 0; i < bluePx.Length; i += 4)
            {
                bluePx[i] = 240;
                bluePx[i + 1] = 80;
                bluePx[i + 2] = 20;
                bluePx[i + 3] = 255;
            }
            DominantColorLogic.PickTintedGradient(bluePx, out r1, out g1, out b1, out r2, out g2, out b2);
            Assert(b2 > r2 && b2 > g2, "color blue thumbnail shifts gradient blue");
        }

        private static void TestAtomicStoreAndCorruptionRecovery()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "SwivoraTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string file = Path.Combine(tempDir, "state.json");
            try
            {
                var st = new SwivoraState { Scratchpad = "hello world", DotsMode = "MONTH" };
                st.Streaks.Add(new StreakRing("Guitar", "music", 9, 14, "#F472B6"));
                SwivoraStore.Save(st, file);
                Assert(File.Exists(file) && !File.Exists(file + ".tmp"), "store atomic move leaves no .tmp");

                var reloaded = SwivoraStore.Load(file);
                Assert(reloaded.Scratchpad == "hello world" && reloaded.DotsMode == "MONTH", "store reload fields");
                Assert(reloaded.Streaks.Count == 1 && reloaded.Streaks[0].IconKey == "music", "store reload streak icon");

                File.WriteAllText(file, "{corrupt json!!!");
                var recovered = SwivoraStore.Load(file);
                Assert(recovered != null && recovered.Streaks.Count == 5, "store recovers cleanly from corrupt JSON");
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void TestVitalsAndStartup()
        {
            var sampler = new SystemVitalsSampler();
            int cpu, bat;
            double freeRam;
            bool charging;
            sampler.Sample(out cpu, out freeRam, out bat, out charging);
            Assert(freeRam > 0.05 && bat >= 0 && bat <= 100 && cpu >= 0 && cpu <= 100, "vitals sampler bounds");

            bool enabled = StartupManager.IsEnabled();
            Assert(enabled || !enabled, "startup manager query safe");

            bool fs = FullscreenDetector.IsFullscreenActive();
            Assert(fs || !fs, "fullscreen detector query safe");
        }

        private static void TestFileConverterLogic()
        {
            Assert(FileConverterLogic.DetectCategory("heic") == "image", "conv heic is image");
            Assert(FileConverterLogic.DetectCategory("mp4") == "video", "conv mp4 is video");
            Assert(FileConverterLogic.DetectCategory("pdf") == "pdf", "conv pdf is pdf");
            Assert(FileConverterLogic.DetectCategory("xlsx") == "sheet", "conv xlsx is sheet");

            var heicTargets = FileConverterLogic.GetQuickTargets(new[] { @"C:\photo.heic" });
            Assert(heicTargets.Count == 9 && heicTargets[0].Format == "jpg", "conv heic quick targets include jpg");
            Assert(!heicTargets.Exists(t => t.Format == "heic"), "conv heic excludes self");

            var jpgTargets = FileConverterLogic.GetQuickTargets(new[] { @"C:\photo.jpeg" });
            Assert(!jpgTargets.Exists(t => t.Format == "jpg"), "conv jpeg excludes jpg");

            string argsWithQ = FileConverterLogic.BuildConvertArguments(new[] { @"C:\a b.png" }, "webp", 80);
            Assert(argsWithQ.Contains("--to webp") && argsWithQ.Contains("--quality 80") && argsWithQ.Contains("--json"), "conv args include quality for webp");

            string argsNoQ = FileConverterLogic.BuildConvertArguments(new[] { @"C:\a.png" }, "pdf", 80);
            Assert(!argsNoQ.Contains("--quality"), "conv args omit quality for pdf");

            double frac;
            Assert(FileConverterLogic.TryParseProgressEvent("{\"event\":\"progress\",\"fraction\":0.45}", out frac), "conv progress parsed");
            AssertNear(frac, 0.45, "conv progress value");
            Assert(!FileConverterLogic.TryParseProgressEvent("not json", out frac), "conv bad progress ignored");

            var formats = FileConverterLogic.ParseFormatsJson("{\"targets\":[\"jpg\",\"webp\",\"pdf\"]}");
            Assert(formats.Count == 3 && formats[1] == "webp", "conv formats json parsed");
        }

        private static void TestFileConverterEndToEnd()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "SwivoraConvTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string pngPath = Path.Combine(tmp, "test_img.png");
                using (var bmp = new Bitmap(24, 24))
                {
                    bmp.Save(pngPath, ImageFormat.Png);
                }

                var engine = new FileConverterEngine();
                var zipOut = engine.ConvertAsync(new[] { pngPath }, "zip", 90, null, CancellationToken.None).GetAwaiter().GetResult();
                Assert(zipOut.Success && zipOut.Outputs.Count == 1 && File.Exists(zipOut.Outputs[0]), "e2e native zip conversion");

                var compOut = engine.CompressUnder1MbAsync(new[] { pngPath }, null, CancellationToken.None).GetAwaiter().GetResult();
                Assert(compOut.Success && compOut.Outputs.Count == 1 && new FileInfo(compOut.Outputs[0]).Length < 1024 * 1024, "e2e compress <1MB produces valid file");

                string icoPath = Path.Combine(tmp, "test_out.ico");
                using (var src = new Bitmap(pngPath)) FileConverterEngine.WriteMultiSizeIco(src, icoPath);
                byte[] icoBytes = File.ReadAllBytes(icoPath);
                Assert(icoBytes.Length > 64 && icoBytes[0] == 0 && icoBytes[1] == 0 && icoBytes[2] == 1 && icoBytes[3] == 0 && icoBytes[4] == 4, "e2e multi-size ICO header valid (4 frames)");

                if (FileConverterEngine.FindFileeCli() != null)
                {
                    double maxProg = 0;
                    var jpgOut = engine.ConvertAsync(new[] { pngPath }, "jpg", 85, (p, m) => { if (p > maxProg) maxProg = p; }, CancellationToken.None).GetAwaiter().GetResult();
                    Assert(jpgOut.Success && jpgOut.Outputs.Count == 1 && File.Exists(jpgOut.Outputs[0]), "e2e filee-cli png->jpg conversion");
                    Assert(maxProg >= 0.3, "e2e filee-cli progress callback fired");

                    var targets = engine.QueryAllTargetsAsync("png").GetAwaiter().GetResult();
                    Assert(targets.Contains("webp") && targets.Contains("pdf"), "e2e filee-cli dynamic formats query");
                }
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        private static void TestLayoutLogic()
        {
            var norm = LayoutLogic.NormalizeOrder(new List<string> { "media", "unknown_x", "media" });
            Assert(norm.Count == 6 && norm[0] == "media" && norm.Contains("wallpapers") && !norm.Contains("unknown_x"), "layout normalize dedups, keeps valid, fills missing");

            Assert(!LayoutLogic.MoveItem(norm, 0, -1), "layout move above 0 rejected");
            Assert(!LayoutLogic.MoveItem(norm, 5, 1), "layout move past end rejected");
            Assert(LayoutLogic.MoveItem(norm, 0, 1) && norm[1] == "media", "layout move down swaps cleanly");

            var hidden = new List<string>();
            Assert(LayoutLogic.ToggleHidden(hidden, "dots") && hidden.Contains("dots"), "layout toggle hides section");
            Assert(!LayoutLogic.ToggleHidden(hidden, "dots") && !hidden.Contains("dots"), "layout toggle restores section");

            Assert(LayoutLogic.IsInsidePeekPill(3, 500, 0, 1920, 500, 84, true), "pill hit center left");
            Assert(!LayoutLogic.IsInsidePeekPill(3, 400, 0, 1920, 500, 84, true), "pill ignores above left pill");
            Assert(!LayoutLogic.IsInsidePeekPill(3, 600, 0, 1920, 500, 84, true), "pill ignores below left pill");
            Assert(LayoutLogic.IsInsidePeekPill(1916, 520, 0, 1920, 500, 84, false), "pill hit right pill");
            Assert(!LayoutLogic.IsInsidePeekPill(1916, 300, 0, 1920, 500, 84, false), "pill ignores above right pill");
            Assert(!LayoutLogic.IsInsidePeekPill(1916, 700, 0, 1920, 500, 84, false), "pill ignores below right pill");

            string tmp = Path.Combine(Path.GetTempPath(), "SwivoraWpTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                File.WriteAllBytes(Path.Combine(tmp, "empty.jpg"), new byte[0]);
                File.WriteAllBytes(Path.Combine(tmp, "good.png"), new byte[] { 1, 2, 3 });
                File.WriteAllText(Path.Combine(tmp, "ignore.txt"), "hi");
                var wps = WallpaperManager.ListWallpapers(tmp);
                Assert(wps.Count == 1 && wps[0].EndsWith("good.png"), "wallpaper manager skips 0-byte and non-image files");
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }
    }
}
