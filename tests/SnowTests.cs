using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal static class SnowTests
    {
        [STAThread]
        private static int Main()
        {
            NativeMethods.EnablePerMonitorDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                TestBoundedAccumulation();
                TestWindowTrackingAndOcclusion();
                TestSnowmanSpawnAndClickCrumble();
                TestLiveResizeSizeScalingAndCustomSnowman();
                TestWindowDragSheddingAndSnowmanPassThrough();
                TestOverlayRenderPerformance();
                TestSettingsFormLiveAndReset();
                TestSettingsClampAndRoundTrip();
                TestUpdaterParsingAndVersionCompare();
                TestLocalHttpUpdateDownloadSha256AndApply();
                TestGarlandLayoutAndPixelRender();
                Console.WriteLine("ALL TESTS PASSED");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("TEST FAILED: " + ex);
                return 1;
            }
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("Assertion failed: " + msg);
        }

        private static void TestBoundedAccumulation()
        {
            var monitors = new List<Rectangle> { new Rectangle(0, 0, 1920, 1080) };
            var settings = new SnowSettings
            {
                FlakeDensityPercent = 200,
                MaxWindowPileHeight = 14,
                MaxTaskbarPileHeight = 20
            };

            var sim = new SnowSimulation(monitors, settings);
            var snap = new WindowScanSnapshot();
            snap.Monitors.Add(new MonitorScanResult { MonitorIndex = 0, Bounds = monitors[0] });
            snap.Ledges.Add(new DetectedWindowLedge
            {
                Key = 101,
                Hwnd = new IntPtr(101),
                MonitorIndex = 0,
                Left = 200,
                Top = 320,
                Right = 1400,
                Bottom = 800,
                IsTaskbar = false,
                VisibleSpans = new List<LedgeSpan> { new LedgeSpan { X1 = 200, X2 = 1400 } }
            });
            snap.Ledges.Add(new DetectedWindowLedge
            {
                Key = -1000,
                Hwnd = IntPtr.Zero,
                MonitorIndex = 0,
                Left = 0,
                Top = 1040,
                Right = 1920,
                Bottom = 1080,
                IsTaskbar = true,
                VisibleSpans = new List<LedgeSpan> { new LedgeSpan { X1 = 0, X2 = 1920 } }
            });
            sim.ApplyWindowSnapshot(snap);

            for (int i = 0; i < 4000; i++)
                sim.Step(1f / 30f);

            SurfaceState winSurface = sim.FindSurfaceByKey(101);
            SurfaceState tbSurface = sim.FindSurfaceByKey(-1000);
            Assert(winSurface != null && tbSurface != null, "Surfaces missing");

            float winMax = 0f, winSum = 0f;
            foreach (float h in winSurface.Columns)
            {
                Assert(!float.IsNaN(h) && h >= 0f, "Invalid height on window");
                Assert(h <= settings.MaxWindowPileHeight + 0.01f, "Window pile exceeded cap: " + h);
                if (h > winMax) winMax = h;
                winSum += h;
            }

            float tbMax = 0f;
            foreach (float h in tbSurface.Columns)
            {
                Assert(!float.IsNaN(h) && h >= 0f, "Invalid height on taskbar");
                Assert(h <= settings.MaxTaskbarPileHeight + 0.01f, "Taskbar pile exceeded cap: " + h);
                if (h > tbMax) tbMax = h;
            }

            Assert(winMax > 2.0f && winSum > 50f, "Snow did not accumulate meaningfully on window: winMax=" + winMax);
            Assert(tbMax > 2.0f, "Snow did not accumulate meaningfully on taskbar: tbMax=" + tbMax);

            for (int i = 0; i < 2000; i++)
                sim.Step(1f / 30f);

            foreach (float h in winSurface.Columns)
                Assert(h <= settings.MaxWindowPileHeight + 0.01f, "Window pile grew past cap in steady state: " + h);

            Console.WriteLine("[PASS] TestBoundedAccumulation: winMax={0:F2}px (cap {1}), tbMax={2:F2}px (cap {3})",
                winMax, settings.MaxWindowPileHeight, tbMax, settings.MaxTaskbarPileHeight);
        }

        private static void TestWindowTrackingAndOcclusion()
        {
            Rectangle mb = Screen.PrimaryScreen.Bounds;
            var backForm = new Form
            {
                Text = "BackTestWindow",
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(mb.Left + 150, mb.Top + 260, 700, 420)
            };
            var frontForm = new Form
            {
                Text = "FrontTestWindow",
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(mb.Left + 380, mb.Top + 180, 220, 300)
            };

            backForm.Show();
            frontForm.Show();
            frontForm.BringToFront();
            Application.DoEvents();

            try
            {
                var tracker = new WindowTracker(0);
                var monBounds = new List<Rectangle> { mb };
                var monWork = new List<Rectangle> { Screen.PrimaryScreen.WorkingArea };

                WindowScanSnapshot snap = tracker.Scan(monBounds, monWork, true, true, true);

                DetectedWindowLedge backLedge = null;
                DetectedWindowLedge frontLedge = null;
                foreach (var l in snap.Ledges)
                {
                    if (l.Hwnd == backForm.Handle) backLedge = l;
                    if (l.Hwnd == frontForm.Handle) frontLedge = l;
                }

                Assert(frontLedge != null, "Front test window was not detected");
                Assert(backLedge != null, "Back test window was not detected");
                Assert(backLedge.VisibleSpans.Count == 2,
                    "Expected back window top edge to be split into 2 visible spans, got " + backLedge.VisibleSpans.Count);
                Assert(backLedge.VisibleSpans[0].X2 <= frontLedge.Left + 12, "Left visible span overlapped occluded area");
                Assert(backLedge.VisibleSpans[1].X1 >= frontLedge.Right - 12, "Right visible span overlapped occluded area");

                frontForm.Location = new Point(mb.Left + 950, mb.Top + 180);
                Application.DoEvents();
                snap = tracker.Scan(monBounds, monWork, true, true, true);
                backLedge = null;
                foreach (var l in snap.Ledges)
                    if (l.Hwnd == backForm.Handle) backLedge = l;

                Assert(backLedge != null && backLedge.VisibleSpans.Count == 1,
                    "Expected back window to reunite to 1 span after front moved aside");

                Console.WriteLine("[PASS] TestWindowTrackingAndOcclusion: Z-order occlusion split and un-occlusion verified");
            }
            finally
            {
                frontForm.Close();
                backForm.Close();
                frontForm.Dispose();
                backForm.Dispose();
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        private static void TestSnowmanSpawnAndClickCrumble()
        {
            var monitors = new List<Rectangle> { new Rectangle(0, 0, 1920, 1080) };
            var settings = new SnowSettings
            {
                Enabled = true,
                SnowmanEnabled = true,
                SnowmanHatMode = SnowmanHatMode.TopHat,
                SnowmanRandomColors = false,
                SnowmanHatColorArgb = Color.DarkBlue.ToArgb(),
                SnowmanScarfColorArgb = Color.Gold.ToArgb(),
                SnowmanScarfStripeColorArgb = Color.White.ToArgb()
            };

            var sim = new SnowSimulation(monitors, settings);
            var snap = new WindowScanSnapshot();
            snap.Monitors.Add(new MonitorScanResult { MonitorIndex = 0, Bounds = monitors[0] });
            snap.Ledges.Add(new DetectedWindowLedge
            {
                Key = 555,
                Hwnd = new IntPtr(555),
                MonitorIndex = 0,
                Left = 300,
                Top = 450,
                Right = 1000,
                Bottom = 900,
                IsTaskbar = false,
                VisibleSpans = new List<LedgeSpan> { new LedgeSpan { X1 = 300, X2 = 1000 } }
            });
            sim.ApplyWindowSnapshot(snap);

            using (var controller = new SnowmanController(sim, settings))
            {
                Assert(!controller.IsActive, "Snowman should start hidden");
                bool spawned = controller.ForceSpawnNow();
                Assert(spawned && controller.IsActive, "Snowman failed to spawn");

                for (int i = 0; i < 20; i++)
                    controller.Step(1f / 30f);
                Assert(controller.IsActive, "Snowman disappeared prematurely");

                SnowmanWindow smWin = null;
                foreach (Form f in Application.OpenForms)
                {
                    if (f is SnowmanWindow) { smWin = (SnowmanWindow)f; break; }
                }
                Assert(smWin != null && smWin.Visible, "SnowmanWindow not open/visible");

                SendMessage(smWin.Handle, NativeMethods.WM_LBUTTONDOWN, IntPtr.Zero, IntPtr.Zero);
                Application.DoEvents();

                Assert(!controller.IsActive, "Snowman stayed active after click!");
                Assert(!smWin.Visible, "SnowmanWindow remained visible after click!");
                Assert(sim.ActiveDebrisCount >= 20, "Expected >= 20 crumbling debris pieces after click, got " + sim.ActiveDebrisCount);

                for (int i = 0; i < 120; i++)
                    sim.Step(1f / 30f);
                Assert(sim.ActiveDebrisCount == 0, "Debris did not cleanly expire/settle: remaining=" + sim.ActiveDebrisCount);

                Console.WriteLine("[PASS] TestSnowmanSpawnAndClickCrumble: custom style spawn, WM_LBUTTONDOWN crumble, and debris cleanup verified");
            }
        }

        private static void TestLiveResizeSizeScalingAndCustomSnowman()
        {
            var monitors = new List<Rectangle> { new Rectangle(0, 0, 1920, 1080) };
            var settings = new SnowSettings
            {
                FlakeDensityPercent = 100,
                FlakeSizeMultiplier = 1.0f,
                MemoryBudgetMb = 64
            };
            var sim = new SnowSimulation(monitors, settings);
            int initialCount = sim.ActiveFlakeCount;
            int outCount;
            Snowflake[] before = sim.GetFlakesUnsafe(out outCount);
            float preservedX = before[0].X;
            float preservedY = before[0].Y;

            // Increase density, flake size, turbulence, and memory budget live
            settings.FlakeDensityPercent = 400;
            settings.FlakeSizeMultiplier = 2.4f;
            settings.TurbulenceStrength = 2.2f;
            settings.MemoryBudgetMb = 512;
            sim.UpdateSettings(settings);

            Snowflake[] after = sim.GetFlakesUnsafe(out outCount);
            Assert(outCount > initialCount * 3, "Expected flake pool to scale up dynamically beyond old cap");
            Assert(Math.Abs(after[0].X - preservedX) < 0.01f && Math.Abs(after[0].Y - preservedY) < 0.01f,
                "Existing flakes were reset instead of preserved during live density update!");
            Assert(sim.Debris.Length == 2048, "Expected 2048 debris pool at 512 MB budget, got " + sim.Debris.Length);
            Assert(SpriteCache.CrystalFrames == 60, "Expected 60 crystal rotation frames at 512 MB, got " + SpriteCache.CrystalFrames);
            Assert(SpriteCache.GetRadial(11).Size >= 24, "Expected scaled sprite size for 2.4x multiplier");

            // Check custom snowman style preview & painting
            settings.SnowmanHatMode = SnowmanHatMode.TopHat;
            settings.SnowmanHatColorArgb = Color.ForestGreen.ToArgb();
            settings.SnowmanScarfColorArgb = Color.Purple.ToArgb();
            settings.SnowmanScarfStripeColorArgb = Color.Yellow.ToArgb();
            SnowmanStyle previewStyle = SnowmanController.BuildStyleForPreview(settings);
            Assert(previewStyle.HasTopHat, "Expected TopHat preview style");
            Assert(previewStyle.HatColor.ToArgb() == Color.ForestGreen.ToArgb(), "Hat color mismatch");
            Assert(previewStyle.ScarfColor.ToArgb() == Color.Purple.ToArgb(), "Scarf color mismatch");

            using (var bmp = new Bitmap(160, 210))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                SnowmanWindow.PaintSnowman(g, 80f, 180f, 1.4f, 0.5f, true, 1.0f, previewStyle);
            }

            Console.WriteLine("[PASS] TestLiveResizeSizeScalingAndCustomSnowman: flakes={0}->{1}, crystals={2}, debris={3}",
                initialCount, outCount, SpriteCache.CrystalFrames, sim.Debris.Length);
        }

        private static void TestWindowDragSheddingAndSnowmanPassThrough()
        {
            var monitors = new List<Rectangle> { new Rectangle(0, 0, 1920, 1080) };
            var settings = new SnowSettings { Enabled = true, FlakeDensityPercent = 120, SnowmanEnabled = true };
            var sim = new SnowSimulation(monitors, settings);

            var hwnd = new IntPtr(909);
            var snap = new WindowScanSnapshot();
            snap.Monitors.Add(new MonitorScanResult { MonitorIndex = 0, Bounds = monitors[0] });
            snap.Ledges.Add(new DetectedWindowLedge
            {
                Key = 909,
                Hwnd = hwnd,
                MonitorIndex = 0,
                Left = 200,
                Top = 300,
                Right = 1000,
                Bottom = 700,
                IsTaskbar = false,
                VisibleSpans = new List<LedgeSpan> { new LedgeSpan { X1 = 200, X2 = 1000 } }
            });
            sim.ApplyWindowSnapshot(snap);

            for (int i = 0; i < 600; i++) sim.Step(1f / 30f);
            SurfaceState surf = sim.FindSurfaceByKey(909);
            float sumBefore = 0f;
            foreach (float h in surf.Columns) sumBefore += h;
            Assert(sumBefore > 50f, "Expected snow before drag");

            using (var sm = new SnowmanController(sim, settings))
            {
                Assert(sm.ForceSpawnNow(), "Failed to spawn snowman on window");
                Assert(sm.IsActive, "Snowman should be active");

                // Simulate dragging the host window
                sim.SetMovingWindow(hwnd);
                sm.OnWindowDragging(hwnd);

                Assert(surf.BeingDragged, "Surface should be flagged BeingDragged");
                float sumAfter = 0f;
                foreach (float h in surf.Columns) sumAfter += h;
                Assert(sumAfter == 0f, "Dragged window snow should shed cleanly instead of lagging");
                Assert(!sm.IsActive, "Snowman on dragged window should crumble away cleanly");

                sim.ClearAllDraggingFlags();
                Assert(!surf.BeingDragged, "Dragging flag should clear cleanly after drag");
            }

            // Verify SnowmanWindow bottom edge returns HTTRANSPARENT so it never steals titlebar drag
            using (var win = new SnowmanWindow())
            {
                win.ShowAt(200, 200);
                int screenX = 200 + SnowmanWindow.AnchorX;
                int screenYBottom = 200 + SnowmanWindow.AnchorBaseY;
                IntPtr lpBottom = new IntPtr(((screenYBottom & 0xFFFF) << 16) | (screenX & 0xFFFF));
                IntPtr hitBottom = SendMessage(win.Handle, NativeMethods.WM_NCHITTEST, IntPtr.Zero, lpBottom);
                Assert(hitBottom.ToInt32() == NativeMethods.HTTRANSPARENT,
                    "Expected HTTRANSPARENT near window top border, got " + hitBottom);
                win.HideSnowman();
            }

            Console.WriteLine("[PASS] TestWindowDragSheddingAndSnowmanPassThrough");
        }

        private static void TestOverlayRenderPerformance()
        {
            Rectangle mb = Screen.PrimaryScreen.Bounds;
            var monitors = new List<Rectangle> { mb };
            var settings = new SnowSettings
            {
                FlakeDensityPercent = 150,
                FlakeSizeMultiplier = 1.4f,
                MemoryBudgetMb = 256,
                MotionTrails = true
            };
            var sim = new SnowSimulation(monitors, settings);

            var snap = new WindowScanSnapshot();
            snap.Monitors.Add(new MonitorScanResult { MonitorIndex = 0, Bounds = mb });
            snap.Ledges.Add(new DetectedWindowLedge
            {
                Key = 777,
                Hwnd = new IntPtr(777),
                MonitorIndex = 0,
                Left = mb.Left + 100,
                Top = mb.Top + 400,
                Right = mb.Left + Math.Min(1400, mb.Width - 100),
                Bottom = mb.Bottom - 80,
                IsTaskbar = false,
                VisibleSpans = new List<LedgeSpan> { new LedgeSpan { X1 = mb.Left + 100, X2 = mb.Left + Math.Min(1400, mb.Width - 100) } }
            });
            sim.ApplyWindowSnapshot(snap);

            for (int i = 0; i < 300; i++) sim.Step(1f / 30f);
            sim.TriggerSnowmanCrumble(0, mb.Left + 500, mb.Top + 400, SnowmanController.BuildStyleForPreview(settings));

            using (var overlay = new OverlayWindow(0, mb))
            {
                overlay.Show();
                Application.DoEvents();

                for (int i = 0; i < 5; i++)
                {
                    sim.Step(1f / 30f);
                    overlay.Render(sim, settings.MotionTrails, settings.MemoryBudgetMb);
                }

                var proc = Process.GetCurrentProcess();
                TimeSpan cpuStart = proc.TotalProcessorTime;
                var sw = Stopwatch.StartNew();

                const int frames = 120;
                for (int i = 0; i < frames; i++)
                {
                    sim.Step(1f / 30f);
                    overlay.Render(sim, settings.MotionTrails, settings.MemoryBudgetMb);
                }

                sw.Stop();
                proc.Refresh();
                TimeSpan cpuEnd = proc.TotalProcessorTime;

                double msPerFrame = sw.Elapsed.TotalMilliseconds / frames;
                double cpuMsPerFrame = (cpuEnd - cpuStart).TotalMilliseconds / frames;
                double workingSetMb = proc.WorkingSet64 / (1024.0 * 1024.0);

                Assert(msPerFrame < 30.0, "Frame rendering too slow: " + msPerFrame + " ms");

                Console.WriteLine("[PASS] TestOverlayRenderPerformance ({0}x{1}, 150% density, trails, 256MB budget): {2:F2} ms/frame wall, {3:F2} ms/frame CPU, {4:F1} MB RAM",
                    mb.Width, mb.Height, msPerFrame, cpuMsPerFrame, workingSetMb);
            }
        }

        private static void TestSettingsFormLiveAndReset()
        {
            var initial = new SnowSettings();
            SnowSettings lastApplied = null;
            int applyCalls = 0;

            using (var form = new SettingsForm(
                initial,
                s => { lastApplied = s; applyCalls++; },
                () => { },
                () => new TelemetryInfo { ActualFps = 144f, RamMb = 95f, FlakeCount = 400, DebrisCapacity = 384 }))
            {
                form.Show();
                Application.DoEvents();

                // Simulate dragging FlakeSize slider -> must apply immediately!
                var tbSize = (ModernSlider)typeof(SettingsForm).GetField("_tbSize", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                tbSize.Value = 22; // 2.2x
                Application.DoEvents();
                Assert(applyCalls >= 1 && lastApplied != null && Math.Abs(lastApplied.FlakeSizeMultiplier - 2.2f) < 0.05f,
                    "Live apply failed on size slider change");

                // Simulate changing FPS to 240 and Uncapped = true
                var numFps = (NumericUpDown)typeof(SettingsForm).GetField("_numFps", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                var chkUncapped = (CheckBox)typeof(SettingsForm).GetField("_chkUncappedFps", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                numFps.Value = 240;
                chkUncapped.Checked = true;
                Application.DoEvents();
                Assert(lastApplied.TargetFps == 240 && lastApplied.UncappedFps, "Live apply failed on custom/uncapped FPS");

                // Verify Reset button works and applies defaults live
                Button resetBtn = null;
                foreach (Control c in form.Controls)
                {
                    if (c is Panel)
                    {
                        foreach (Control inner in c.Controls)
                        {
                            if (inner is Button && inner.Text == "Сбросить")
                                resetBtn = (Button)inner;
                        }
                    }
                }
                Assert(resetBtn != null, "Reset button not found");
                resetBtn.PerformClick();
                Application.DoEvents();
                Assert(Math.Abs(lastApplied.FlakeSizeMultiplier - 1.0f) < 0.01f && !lastApplied.UncappedFps,
                    "Reset button did not restore defaults live");

                Console.WriteLine("[PASS] TestSettingsFormLiveAndReset: live size/FPS/uncapped updates and Reset verified");
            }
        }

        private static void TestSettingsClampAndRoundTrip()
        {
            var s = new SnowSettings
            {
                FlakeDensityPercent = 9999,
                FlakeSizeMultiplier = 9.5f,
                TargetFps = 20000,
                MemoryBudgetMb = 5000,
                MaxWindowPileHeight = -5,
                SnowmanMinIntervalSec = 100,
                SnowmanMaxIntervalSec = 20
            };
            s.Clamp();
            Assert(s.FlakeDensityPercent == 2000, "FlakeDensityPercent clamp failed");
            Assert(Math.Abs(s.FlakeSizeMultiplier - 3.0f) < 0.01f, "FlakeSizeMultiplier clamp failed");
            Assert(s.TargetFps == 9999, "TargetFps clamp failed");
            Assert(s.MemoryBudgetMb == 1024, "MemoryBudgetMb clamp failed");
            Assert(s.MaxWindowPileHeight == 4, "MaxWindowPileHeight clamp failed");
            Assert(s.SnowmanMaxIntervalSec == 100, "SnowmanMaxIntervalSec >= Min failed");
            Console.WriteLine("[PASS] TestSettingsClampAndRoundTrip");
        }

        private static void TestUpdaterParsingAndVersionCompare()
        {
            Assert(Updater.CompareVersions("1.3.0", "1.2.0") > 0, "1.3.0 > 1.2.0");
            Assert(Updater.CompareVersions("v1.10.0", "1.2.0") > 0, "1.10.0 > 1.2.0");
            Assert(Updater.CompareVersions("v1.2.0", "1.2.0") == 0, "v1.2.0 == 1.2.0");
            Assert(Updater.CompareVersions("1.1.9", "1.2.0") < 0, "1.1.9 < 1.2.0");

            Assert(Updater.ResolveFeedUrl("alice/DesktopSnow") == "https://api.github.com/repos/alice/DesktopSnow/releases/latest",
                "Shorthand GitHub URL failed");
            Assert(Updater.ResolveFeedUrl("https://github.com/alice/DesktopSnow") == "https://api.github.com/repos/alice/DesktopSnow/releases/latest",
                "GitHub web URL conversion failed");
            Assert(!Updater.IsSafeDownloadUrl("http://example.com/DesktopSnow.exe"), "Plain HTTP must be rejected");
            Assert(Updater.IsSafeDownloadUrl("https://github.com/alice/DesktopSnow/releases/download/v1.3.0/DesktopSnow.exe"), "HTTPS must be accepted");

            string ghJson = "{\"tag_name\":\"v1.3.5\",\"body\":\"Новые снежинки\",\"assets\":[" +
                            "{\"name\":\"DesktopSnow-Windows.zip\",\"browser_download_url\":\"https://github.com/a/b/releases/download/v1.3.5/DesktopSnow-Windows.zip\"}," +
                            "{\"name\":\"DesktopSnow.exe\",\"browser_download_url\":\"https://github.com/a/b/releases/download/v1.3.5/DesktopSnow.exe\"}]}";
            UpdateInfo ghInfo = Updater.ParseReleasePayload(ghJson);
            Assert(ghInfo != null && ghInfo.Version == "v1.3.5", "GH version parse failed");
            Assert(ghInfo.DownloadUrl.EndsWith("/DesktopSnow.exe"), "GH exact exe asset selection failed");

            string customJson = "{\"version\":\"1.4.0\",\"windowsUrl\":\"https://example.org/DesktopSnow.exe\",\"windowsSha256\":\"abcd\",\"notes\":\"Fix\"}";
            UpdateInfo customInfo = Updater.ParseReleasePayload(customJson);
            Assert(customInfo != null && customInfo.Version == "1.4.0" && customInfo.Sha256 == "abcd", "Custom version.json parse failed");

            Console.WriteLine("[PASS] TestUpdaterParsingAndVersionCompare");
        }

        private static void TestLocalHttpUpdateDownloadSha256AndApply()
        {
            string sourceExe = Assembly.GetExecutingAssembly().Location;
            byte[] exeBytes = File.ReadAllBytes(sourceExe);
            string realHash = Updater.ComputeSha256(sourceExe);

            int port;
            var sock = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            try
            {
                sock.Start();
                port = ((IPEndPoint)sock.LocalEndpoint).Port;
            }
            finally
            {
                sock.Stop();
            }

            string baseUrl = "http://127.0.0.1:" + port + "/";
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(baseUrl);
                listener.Start();

                bool stop = false;
                bool serveBadHash = false;
                var serverThread = new Thread(() =>
                {
                    while (!stop)
                    {
                        try
                        {
                            HttpListenerContext ctx = listener.GetContext();
                            string path = ctx.Request.Url.AbsolutePath;
                            if (path == "/version.json")
                            {
                                string hash = serveBadHash ? new string('0', 64) : realHash;
                                string payload = string.Format(
                                    "{{\"version\":\"9.9.9\",\"windowsUrl\":\"{0}DesktopSnow.exe\",\"windowsSha256\":\"{1}\",\"notes\":\"Test release\"}}",
                                    baseUrl, hash);
                                byte[] b = Encoding.UTF8.GetBytes(payload);
                                ctx.Response.ContentType = "application/json";
                                ctx.Response.ContentLength64 = b.Length;
                                ctx.Response.OutputStream.Write(b, 0, b.Length);
                            }
                            else if (path == "/DesktopSnow.exe")
                            {
                                ctx.Response.ContentType = "application/octet-stream";
                                ctx.Response.ContentLength64 = exeBytes.Length;
                                ctx.Response.OutputStream.Write(exeBytes, 0, exeBytes.Length);
                            }
                            ctx.Response.Close();
                        }
                        catch { break; }
                    }
                }) { IsBackground = true };
                serverThread.Start();

                try
                {
                    UpdateCheckResult check = Updater.CheckForUpdate(baseUrl + "version.json");
                    Assert(check.UpdateAvailable && check.Info != null && check.Info.Version == "9.9.9",
                        "Local HTTP update check failed: " + check.ErrorMessage);

                    string downloaded = Updater.DownloadAndVerifyUpdate(check.Info, null);
                    Assert(File.Exists(downloaded) && Updater.ComputeSha256(downloaded) == realHash,
                        "Downloaded update missing or SHA-256 mismatch");

                    // Test self-replace relay
                    string targetPath = Path.Combine(Path.GetTempPath(), "DesktopSnow_TestTarget_" + Guid.NewGuid().ToString("N") + ".exe");
                    int rc = Updater.RunApplyUpdateMode(0, targetPath, relaunch: false);
                    Assert(rc == 0 && File.Exists(targetPath) && Updater.ComputeSha256(targetPath) == realHash,
                        "ApplyUpdateMode failed to overwrite target");
                    File.Delete(targetPath);
                    File.Delete(downloaded);

                    // Verify tampered SHA-256 is rejected
                    serveBadHash = true;
                    UpdateCheckResult badCheck = Updater.CheckForUpdate(baseUrl + "version.json");
                    bool threw = false;
                    try { Updater.DownloadAndVerifyUpdate(badCheck.Info, null); }
                    catch (InvalidDataException) { threw = true; }
                    Assert(threw, "Tampered SHA-256 was not rejected!");

                    Console.WriteLine("[PASS] TestLocalHttpUpdateDownloadSha256AndApply");
                }
                finally
                {
                    stop = true;
                    listener.Stop();
                }
            }
        }

        private static unsafe void TestGarlandLayoutAndPixelRender()
        {
            var s = new SnowSettings();
            GarlandLayout l1080 = GarlandRenderer.ComputeLayout(1920, 1080, s);
            GarlandLayout l2k = GarlandRenderer.ComputeLayout(2560, 1440, s);
            GarlandLayout l4k = GarlandRenderer.ComputeLayout(3840, 2160, s);

            Assert(l1080.Scale < l2k.Scale && l2k.Scale < l4k.Scale, "Auto resolution must scale garland proportionally with monitor");
            Assert(l1080.BulbX.Length >= 20 && l4k.BulbX.Length >= 20, "Auto resolution bulb count unexpected");

            // Manual target resolution override on 2560x1440
            s.GarlandAutoResolution = false;
            s.GarlandTargetWidth = 1280;
            s.GarlandTargetHeight = 720;
            GarlandLayout m720 = GarlandRenderer.ComputeLayout(2560, 1440, s);

            s.GarlandTargetWidth = 3840;
            s.GarlandTargetHeight = 2160;
            GarlandLayout m4k = GarlandRenderer.ComputeLayout(2560, 1440, s);
            Assert(m720.Scale > m4k.Scale && m720.BulbX.Length < m4k.BulbX.Length,
                "Manual resolution override must enlarge bulbs for 720p target and shrink/densify for 4K target");

            // Pixel render validation across all color & effect modes
            int w = 1280, h = 140;
            uint[] px = new uint[w * h];
            s.GarlandAutoResolution = true;
            s.GarlandEnabled = true;

            for (int cm = 0; cm <= 4; cm++)
            {
                s.GarlandColorMode = cm;
                s.GarlandCustomColorArgb = unchecked((int)0xFF46B8FF);
                s.GarlandEffectMode = cm % 5;
                Array.Clear(px, 0, px.Length);

                int dirtyCount = 0;
                int dirtyH = 0;
                fixed (uint* ptr = px)
                {
                    GarlandRenderer.RenderMonitorGarland(900, ptr, w, h, s, 1.25f + cm * 0.4f, (x1, y1, x2, y2) =>
                    {
                        dirtyCount++;
                        dirtyH = y2;
                    });
                }

                Assert(dirtyCount == 1 && dirtyH > 24 && dirtyH < h, "Expected single top-band dirty rect");
                int nonZero = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        uint v = px[y * w + x];
                        if (v != 0u)
                        {
                            Assert(y < dirtyH, "Garland drew outside dirty band!");
                            uint a = v >> 24;
                            uint r = (v >> 16) & 0xFFu;
                            uint g = (v >> 8) & 0xFFu;
                            uint b = v & 0xFFu;
                            Assert(r <= a && g <= a && b <= a, "Invalid premultiplied pixel in garland");
                            nonZero++;
                        }
                    }
                }
                Assert(nonZero > 5000, "Garland rendered too few pixels for mode " + cm);
            }

            Console.WriteLine("[PASS] TestGarlandLayoutAndPixelRender");
        }
    }
}
