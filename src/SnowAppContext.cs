using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal struct TelemetryInfo
    {
        public float ActualFps;
        public double RamMb;
        public int FlakeCount;
        public int DebrisCapacity;
    }

    internal sealed class SnowAppContext : ApplicationContext
    {
        public const string ShowSettingsEventName = @"Local\DesktopSnow_OpenSettings_Event";

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        private SnowSettings _settings;
        private readonly WindowTracker _tracker;
        private readonly List<OverlayWindow> _overlays = new List<OverlayWindow>();
        private readonly List<Rectangle> _workingAreas = new List<Rectangle>();
        private SnowSimulation _sim;
        private SnowmanController _snowman;
        private CursorTrailEngine _cursorTrail;

        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly ToolStripMenuItem _miEnabled;
        private readonly ToolStripMenuItem _miGarland;
        private readonly ToolStripMenuItem _miAutoStart;
        private bool _suppressTrayEvents;
        private readonly System.Windows.Forms.Timer _frameTimer;
        private readonly Stopwatch _clock = new Stopwatch();
        private float _garlandAnimTimeSec;
        private readonly Process _selfProcess = Process.GetCurrentProcess();

        private Thread _highFpsThread;
        private volatile bool _highFpsRunning;
        private readonly AutoResetEvent _frameDoneEvent = new AutoResetEvent(false);
        private int _framePending;

        private UpdateInfo _balloonPendingUpdate;
        private SettingsForm _settingsForm;
        private long _lastFrameTicks;
        private float _windowPollAccum;
        private float _topMostAccum;
        private bool _highPrecisionTimerActive;
        private bool _cadenceInitialized;
        private bool _cadenceUseHighLoop;
        private int _cadenceFps;
        private long _lastFrameRenderMsBits = BitConverter.DoubleToInt64Bits(1.0);
        private bool _dirtySessionRecovered;
        private bool _disposed;

        // Drag smoothness tracking
        private IntPtr _lastFgHwnd;
        private NativeMethods.RECT _lastFgRect;
        private float _customDragCooldown;
        private bool _wasDraggingWindow;

        // Second-instance wakeup listener
        private EventWaitHandle _openSettingsEvent;
        private Thread _wakeupThread;

        // Live telemetry
        private int _fpsFrameAccum;
        private long _fpsWindowStartTicks;
        private float _measuredFps;
        private double _measuredRamMb;

        public SnowAppContext(bool startInBackground = false)
        {
            CursorEngine.RecoverIfPreviousSessionDirty();
            bool isFirstRun = !File.Exists(SnowSettings.ConfigFilePath);
            bool wasDirty = SnowSettings.WasPreviousSessionDirty();
            _settings = SnowSettings.Load();
            if (wasDirty)
            {
                SnowSettings.MarkSessionActive(false);
                if (_settings.Enabled)
                {
                    _settings.Enabled = false;
                    _settings.Save();
                    _dirtySessionRecovered = true;
                }
            }
            if (!_settings.AutoStartInitialized)
            {
                if (SnowSettings.IsPersistentExecutablePath())
                {
                    if (!SnowSettings.IsAutoStartEnabled())
                        SnowSettings.SetAutoStart(true);
                    _settings.AutoStartInitialized = true;
                    _settings.Save();
                }
                else if (isFirstRun)
                {
                    _settings.Save();
                }
            }
            else if (SnowSettings.IsAutoStartEnabled() && SnowSettings.IsPersistentExecutablePath())
            {
                SnowSettings.SetAutoStart(true);
            }
            else if (isFirstRun)
            {
                _settings.Save();
            }
            _tracker = new WindowTracker((uint)_selfProcess.Id);

            _appIcon = CreateSnowflakeTrayIcon();

            _miEnabled = new ToolStripMenuItem("Снег включён")
            {
                Checked = _settings.Enabled,
                CheckOnClick = true
            };
            _miEnabled.CheckedChanged += (s, e) =>
            {
                if (_suppressTrayEvents) return;
                _settings.Enabled = _miEnabled.Checked;
                SnowSettings.MarkSessionActive(_settings.Enabled);
                _settings.Save();
                UpdateTrayTooltip();
                ApplyTimerCadence();
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                    _settingsForm.SetSnowEnabledExternal(_settings.Enabled);
                if (!_settings.Enabled)
                {
                    _snowman.HideImmediate();
                    if (!_settings.GarlandEnabled)
                        RenderBlankAll();
                }
            };

            _miGarland = new ToolStripMenuItem("Гирлянда наверху экрана")
            {
                Checked = _settings.GarlandEnabled,
                CheckOnClick = true
            };
            _miGarland.CheckedChanged += (s, e) =>
            {
                if (_suppressTrayEvents) return;
                _settings.GarlandEnabled = _miGarland.Checked;
                _settings.Save();
                UpdateTrayTooltip();
                ApplyTimerCadence();
                if (!_settings.Enabled && !_settings.GarlandEnabled)
                    RenderBlankAll();
            };

            var miSpawnSnowman = new ToolStripMenuItem("Позвать снеговика сейчас");
            miSpawnSnowman.Click += (s, e) => SpawnSnowmanAction();

            var miShake = new ToolStripMenuItem("Стряхнуть сугробы");
            miShake.Click += (s, e) =>
            {
                if (_sim != null) _sim.ShakeAllSnow();
            };

            var miSettings = new ToolStripMenuItem("Настройки...");
            miSettings.Click += (s, e) => OpenSettings();

            var miCheckUpdates = new ToolStripMenuItem("Проверить обновления...");
            miCheckUpdates.Click += (s, e) => OpenUpdatesFromTray();

            _miAutoStart = new ToolStripMenuItem("Автозапуск с Windows")
            {
                Checked = SnowSettings.IsAutoStartEnabled(),
                CheckOnClick = true
            };
            _miAutoStart.CheckedChanged += (s, e) =>
            {
                if (_suppressTrayEvents) return;
                if (!SnowSettings.SetAutoStart(_miAutoStart.Checked))
                {
                    _suppressTrayEvents = true;
                    _miAutoStart.Checked = SnowSettings.IsAutoStartEnabled();
                    _suppressTrayEvents = false;
                    return;
                }
                _settings.AutoStartInitialized = true;
                _settings.Save();
            };

            var miExit = new ToolStripMenuItem("Выход");
            miExit.Click += (s, e) => ExitThread();

            var menu = new ContextMenuStrip();
            menu.Items.Add(_miEnabled);
            menu.Items.Add(_miGarland);
            menu.Items.Add(miSpawnSnowman);
            menu.Items.Add(miShake);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miSettings);
            menu.Items.Add(miCheckUpdates);
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => OpenSettings();
            _trayIcon.BalloonTipClicked += (s, e) =>
            {
                if (_balloonPendingUpdate != null)
                {
                    OpenSettings(tabIndex: 5, knownUpdate: _balloonPendingUpdate);
                }
            };
            UpdateTrayTooltip();

            RebuildMonitors();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.SessionEnding += OnSessionEnding;

            _clock.Start();
            _lastFrameTicks = _clock.ElapsedTicks;
            _fpsWindowStartTicks = _lastFrameTicks;

            _frameTimer = new System.Windows.Forms.Timer();
            _frameTimer.Tick += (s, e) => RunSingleFrame();
            StartOpenSettingsListener();

            // Apply startup random rolls when user ticked random cursor / trail checkboxes
            var startRng = new Random(Guid.NewGuid().GetHashCode());
            if (_settings.CursorRandomEnabled)
                CursorEngine.RandomizeCursor(startRng, _settings);
            if (_settings.CursorTrailRandomEnabled)
                TrailSpriteCache.RandomizeTrailAndFourColors(startRng, _settings);

            // Open Settings FIRST on interactive launch (or crash recovery) so UI is ready before snow renders
            if (!startInBackground || _dirtySessionRecovered)
                OpenSettings();

            SnowSettings.MarkSessionActive(_settings.Enabled);
            CursorEngine.ApplySystemCursor(_settings);
            ApplyTimerCadence();
            ScheduleSilentStartupUpdateCheck();
        }

        private void StartOpenSettingsListener()
        {
            try
            {
                bool createdNew;
                _openSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName, out createdNew);
                _wakeupThread = new Thread(() =>
                {
                    while (!_disposed && _openSettingsEvent != null)
                    {
                        try
                        {
                            if (_openSettingsEvent.WaitOne(500) && !_disposed)
                            {
                                Control invoker = _overlays.Count > 0 ? (Control)_overlays[0] : _settingsForm;
                                if (invoker != null && !invoker.IsDisposed && invoker.IsHandleCreated)
                                    invoker.BeginInvoke((Action)OpenSettings);
                            }
                        }
                        catch
                        {
                            break;
                        }
                    }
                })
                {
                    IsBackground = true,
                    Name = "DesktopSnow_WakeupListener"
                };
                _wakeupThread.Start();
            }
            catch
            {
            }
        }

        private void SpawnSnowmanAction()
        {
            if (!_settings.Enabled)
                _miEnabled.Checked = true;
            if (!_settings.SnowmanEnabled)
            {
                _settings.SnowmanEnabled = true;
                _settings.Save();
                _snowman.UpdateSettings(_settings);
            }
            if (_snowman.IsActive)
                _snowman.HideImmediate();
            _snowman.ForceSpawnNow();
        }

        private void UpdateTrayTooltip()
        {
            if (_settings.Enabled || _settings.GarlandEnabled || _settings.CursorTrailEnabled || _settings.CursorThemeEnabled)
                _trayIcon.Text = "DesktopSnow — включён";
            else
                _trayIcon.Text = "DesktopSnow — на паузе";
        }

        private void StopHighFpsLoop()
        {
            _highFpsRunning = false;
            _frameDoneEvent.Set();
            if (_highFpsThread != null)
            {
                try { _highFpsThread.Join(300); } catch { }
                _highFpsThread = null;
            }
            Interlocked.Exchange(ref _framePending, 0);
        }

        private void ApplyTimerCadence()
        {
            if (!_settings.Enabled && !_settings.GarlandEnabled && !_settings.CursorTrailEnabled)
            {
                _cadenceInitialized = false;
                _frameTimer.Stop();
                StopHighFpsLoop();
                if (_highPrecisionTimerActive)
                {
                    try { timeEndPeriod(1); } catch { }
                    _highPrecisionTimerActive = false;
                }
                return;
            }

            bool useHighLoop = _settings.UncappedFps || _settings.TargetFps >= 45;
            bool needHighRes = useHighLoop || _settings.TargetFps > 32;

            if (_cadenceInitialized &&
                useHighLoop == _cadenceUseHighLoop &&
                (_settings.UncappedFps || _cadenceFps == _settings.TargetFps))
            {
                return;
            }
            _cadenceInitialized = true;
            _cadenceUseHighLoop = useHighLoop;
            _cadenceFps = _settings.TargetFps;

            if (needHighRes && !_highPrecisionTimerActive)
            {
                try { timeBeginPeriod(1); _highPrecisionTimerActive = true; } catch { }
            }
            else if (!needHighRes && _highPrecisionTimerActive)
            {
                try { timeEndPeriod(1); _highPrecisionTimerActive = false; } catch { }
            }

            if (useHighLoop)
            {
                _frameTimer.Stop();
                if (!_highFpsRunning)
                {
                    _highFpsRunning = true;
                    _highFpsThread = new Thread(HighFpsWorker)
                    {
                        IsBackground = true,
                        Name = "DesktopSnow_FpsPacer"
                    };
                    _highFpsThread.Start();
                }
            }
            else
            {
                StopHighFpsLoop();
                int interval = Math.Max(10, (int)Math.Round(1000.0 / Math.Max(1, _settings.TargetFps)));
                _frameTimer.Interval = interval;
                _frameTimer.Start();
            }
        }

        private void HighFpsWorker()
        {
            long nextFrameTicks = _clock.ElapsedTicks;

            while (_highFpsRunning && !_disposed)
            {
                bool uncapped = _settings.UncappedFps;
                int fps = Math.Max(1, _settings.TargetFps);

                if (!uncapped)
                {
                    long ticksPerFrame = (long)(Stopwatch.Frequency / (double)fps);
                    long now = _clock.ElapsedTicks;
                    long rem = nextFrameTicks - now;
                    if (rem > 0)
                    {
                        double remMs = rem * 1000.0 / Stopwatch.Frequency;
                        if (remMs > 1.8)
                            Thread.Sleep((int)(remMs - 1.0));
                        else
                            Thread.SpinWait(40);
                        continue;
                    }
                    nextFrameTicks += ticksPerFrame;
                    if (nextFrameTicks < now - ticksPerFrame * 2)
                        nextFrameTicks = now;
                }

                if (Interlocked.CompareExchange(ref _framePending, 1, 0) == 0)
                {
                    Control invoker = _overlays.Count > 0 ? (Control)_overlays[0] : null;
                    if (invoker != null && !invoker.IsDisposed && invoker.IsHandleCreated)
                    {
                        try
                        {
                            invoker.BeginInvoke((Action)(() =>
                            {
                                long renderStart = _clock.ElapsedTicks;
                                try { RunSingleFrame(); }
                                finally
                                {
                                    double renderMs = (_clock.ElapsedTicks - renderStart) * 1000.0 / Stopwatch.Frequency;
                                    Interlocked.Exchange(ref _lastFrameRenderMsBits, BitConverter.DoubleToInt64Bits(renderMs));
                                    Interlocked.Exchange(ref _framePending, 0);
                                    _frameDoneEvent.Set();
                                }
                            }));
                            _frameDoneEvent.WaitOne(50);
                            int extraWait = 0;
                            while (_highFpsRunning && !_disposed && Interlocked.CompareExchange(ref _framePending, 0, 0) != 0 && extraWait < 12)
                            {
                                _frameDoneEvent.WaitOne(35);
                                extraWait++;
                            }
                        }
                        catch
                        {
                            Interlocked.Exchange(ref _framePending, 0);
                            Thread.Sleep(10);
                        }
                    }
                    else
                    {
                        Interlocked.Exchange(ref _framePending, 0);
                        Thread.Sleep(15);
                    }
                }
                else
                {
                    _frameDoneEvent.WaitOne(16);
                }

                // Always leave breathing room for WinForms message pump so extreme density/FPS never freezes UI clicks
                double lastRenderMs = BitConverter.Int64BitsToDouble(Interlocked.Read(ref _lastFrameRenderMsBits));
                if (uncapped || _clock.ElapsedTicks >= nextFrameTicks)
                {
                    int uiCooldownMs = Math.Max(2, Math.Min(35, (int)Math.Ceiling(lastRenderMs * 0.45)));
                    Thread.Sleep(uiCooldownMs);
                }
            }
        }

        private void RebuildMonitors()
        {
            if (_snowman != null)
            {
                _snowman.Dispose();
                _snowman = null;
            }
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].Dispose();
            _overlays.Clear();
            _workingAreas.Clear();

            Screen[] screens = Screen.AllScreens;
            var boundsList = new List<Rectangle>(screens.Length);
            for (int i = 0; i < screens.Length; i++)
            {
                boundsList.Add(screens[i].Bounds);
                _workingAreas.Add(screens[i].WorkingArea);
                var overlay = new OverlayWindow(i, screens[i].Bounds);
                overlay.Show();
                overlay.EnsureTopMost();
                _overlays.Add(overlay);
            }

            _sim = new SnowSimulation(boundsList, _settings);
            _snowman = new SnowmanController(_sim, _settings);
            if (_cursorTrail == null)
                _cursorTrail = new CursorTrailEngine(boundsList);
            else
                _cursorTrail.UpdateMonitors(boundsList);

            if (_settings.Enabled || _settings.GarlandEnabled)
            {
                WindowScanSnapshot snap = _tracker.Scan(_sim.Monitors, _workingAreas, _settings.SettleOnWindows, _settings.SettleOnTaskbar, _settings.PauseOnFullscreen);
                _sim.ApplyWindowSnapshot(snap);
            }
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            CursorEngine.RestoreSystemCursors();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_disposed || _overlays.Count == 0) return;
            try
            {
                _overlays[0].BeginInvoke((Action)RebuildMonitors);
            }
            catch
            {
            }
        }

        private void RunSingleFrame()
        {
            if (_disposed || _sim == null) return;

            long now = _clock.ElapsedTicks;
            float dt = (float)((now - _lastFrameTicks) / (double)Stopwatch.Frequency);
            _lastFrameTicks = now;
            if (dt <= 0f) dt = 0.001f;
            if (dt > 0.1f) dt = 0.1f;

            // Update telemetry every ~0.5s
            _fpsFrameAccum++;
            double fpsElapsed = (now - _fpsWindowStartTicks) / (double)Stopwatch.Frequency;
            if (fpsElapsed >= 0.5)
            {
                _measuredFps = (float)(_fpsFrameAccum / fpsElapsed);
                _fpsFrameAccum = 0;
                _fpsWindowStartTicks = now;
                _selfProcess.Refresh();
                _measuredRamMb = _selfProcess.WorkingSet64 / (1024.0 * 1024.0);
            }

            if (!_settings.Enabled && !_settings.GarlandEnabled && !_settings.CursorTrailEnabled)
                return;

            _garlandAnimTimeSec += dt;
            if (_cursorTrail != null)
                _cursorTrail.Step(dt, _settings);

            if (!_settings.Enabled)
            {
                if (_settings.GarlandEnabled)
                {
                    _windowPollAccum += dt;
                    if (_windowPollAccum >= 0.30f)
                    {
                        _windowPollAccum = 0f;
                        WindowScanSnapshot snap = _tracker.Scan(
                            _sim.Monitors,
                            _workingAreas,
                            false,
                            false,
                            _settings.PauseOnFullscreen);
                        _sim.ApplyWindowSnapshot(snap);
                    }
                    for (int i = 0; i < _overlays.Count; i++)
                    {
                        if (_sim.IsMonitorPaused(i))
                            _overlays[i].RenderBlank();
                        else
                            _overlays[i].Render(_sim, _settings, _garlandAnimTimeSec, renderSnow: false, cursorTrail: _cursorTrail);
                    }
                }
                else
                {
                    if (_cursorTrail != null && _cursorTrail.ActiveCount > 0)
                    {
                        for (int i = 0; i < _overlays.Count; i++)
                            _overlays[i].Render(_sim, _settings, _garlandAnimTimeSec, renderSnow: false, cursorTrail: _cursorTrail);
                    }
                    else
                    {
                        RenderBlankAll();
                    }
                }
                return;
            }

            IntPtr moveHwnd, captureHwnd;
            bool inMoveSize = NativeMethods.IsWindowMoveSizeActive(out moveHwnd, out captureHwnd);
            bool anyCapture = captureHwnd != IntPtr.Zero;

            if (!inMoveSize && anyCapture)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    NativeMethods.RECT fgRect;
                    if (NativeMethods.TryGetWindowBounds(fg, out fgRect))
                    {
                        if (fg == _lastFgHwnd)
                        {
                            int diff = Math.Abs(fgRect.Left - _lastFgRect.Left)
                                     + Math.Abs(fgRect.Top - _lastFgRect.Top)
                                     + Math.Abs(fgRect.Width - _lastFgRect.Width)
                                     + Math.Abs(fgRect.Height - _lastFgRect.Height);
                            if (diff >= 2)
                            {
                                _customDragCooldown = 0.08f;
                                moveHwnd = fg;
                            }
                        }
                        _lastFgHwnd = fg;
                        _lastFgRect = fgRect;
                    }
                }
            }
            else if (!anyCapture)
            {
                _lastFgHwnd = IntPtr.Zero;
            }

            if (_customDragCooldown > 0f)
            {
                _customDragCooldown -= dt;
                if (moveHwnd == IntPtr.Zero) moveHwnd = _lastFgHwnd;
            }

            bool isDraggingWindow = inMoveSize || _customDragCooldown > 0f;
            if (isDraggingWindow)
            {
                _wasDraggingWindow = true;
                if (moveHwnd != IntPtr.Zero)
                {
                    _sim.SetMovingWindow(moveHwnd);
                    _snowman.OnWindowDragging(moveHwnd);
                }
                _windowPollAccum = 0f;
            }
            else
            {
                if (_wasDraggingWindow)
                {
                    _wasDraggingWindow = false;
                    _sim.ClearAllDraggingFlags();
                    _windowPollAccum = 10f;
                }

                _windowPollAccum += dt;
                if (_windowPollAccum >= 0.15f)
                {
                    _windowPollAccum = 0f;
                    WindowScanSnapshot snap = _tracker.Scan(
                        _sim.Monitors,
                        _workingAreas,
                        _settings.SettleOnWindows,
                        _settings.SettleOnTaskbar,
                        _settings.PauseOnFullscreen);
                    _sim.ApplyWindowSnapshot(snap);
                }
            }

            _sim.Step(dt);
            _snowman.Step(dt);

            // Always present at full configured FPS — never drop FPS during drags
            for (int i = 0; i < _overlays.Count; i++)
            {
                if (_sim.IsMonitorPaused(i))
                    _overlays[i].RenderBlank();
                else
                    _overlays[i].Render(_sim, _settings, _garlandAnimTimeSec, renderSnow: true, cursorTrail: _cursorTrail);
            }

            if (!isDraggingWindow && !anyCapture)
            {
                _topMostAccum += dt;
                if (_topMostAccum >= 2.5f)
                {
                    _topMostAccum = 0f;
                    for (int i = 0; i < _overlays.Count; i++)
                    {
                        if (!_sim.IsMonitorPaused(i))
                            _overlays[i].EnsureTopMost();
                    }
                    _snowman.EnsureTopMost();
                }
            }
        }

        private void RenderBlankAll()
        {
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].RenderBlank();
        }

        private TelemetryInfo GetTelemetry()
        {
            return new TelemetryInfo
            {
                ActualFps = _measuredFps,
                RamMb = _measuredRamMb,
                FlakeCount = _sim != null ? _sim.ActiveFlakeCount : 0,
                DebrisCapacity = _sim != null ? _sim.Debris.Length : 0
            };
        }

        private void ScheduleSilentStartupUpdateCheck()
        {
            if (!_settings.AutoCheckUpdates || string.IsNullOrEmpty(Updater.ResolveFeedUrl(_settings.UpdateSource)))
                return;

            string src = _settings.UpdateSource;
            bool autoInstall = _settings.AutoInstallUpdates;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(4000);
                if (_disposed) return;

                UpdateCheckResult res = Updater.CheckForUpdate(src);
                if (!res.UpdateAvailable || res.Info == null || _disposed) return;

                if (autoInstall)
                {
                    try
                    {
                        string tempExe = Updater.DownloadAndVerifyUpdate(res.Info, null);
                        if (_disposed || _overlays.Count == 0) return;
                        Control inv = _overlays[0];
                        if (!inv.IsDisposed && inv.IsHandleCreated)
                        {
                            inv.BeginInvoke((Action)(() =>
                            {
                                string targetExe = Application.ExecutablePath;
                                int pid = _selfProcess.Id;
                                Updater.LaunchUpdateRelayAndExit(tempExe, targetExe, pid);
                                ExitThread();
                            }));
                        }
                    }
                    catch { }
                }
                else if (_overlays.Count > 0)
                {
                    try
                    {
                        Control inv = _overlays[0];
                        if (!inv.IsDisposed && inv.IsHandleCreated)
                        {
                            inv.BeginInvoke((Action)(() =>
                            {
                                if (_disposed) return;
                                _balloonPendingUpdate = res.Info;
                                _trayIcon.ShowBalloonTip(
                                    7000,
                                    "Доступно обновление DesktopSnow " + res.Info.Version,
                                    "Нажмите сюда, чтобы скачать и установить новую версию.",
                                    ToolTipIcon.Info);
                            }));
                        }
                    }
                    catch { }
                }
            });
        }

        private void OpenUpdatesFromTray()
        {
            OpenSettings(tabIndex: 5, triggerCheck: true);
        }

        private void OpenSettings()
        {
            OpenSettings(tabIndex: -1);
        }

        private void OpenSettings(int tabIndex, bool triggerCheck = false, UpdateInfo knownUpdate = null)
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                if (tabIndex >= 0)
                {
                    if (triggerCheck || knownUpdate != null)
                        _settingsForm.TriggerUpdateCheckFromMenu(knownUpdate);
                    else
                        _settingsForm.SelectTab(tabIndex);
                }
                _settingsForm.BringToFront();
                _settingsForm.Activate();
                return;
            }

            _settingsForm = new SettingsForm(
                _settings,
                updated =>
                {
                    bool prevEnabled = _settings.Enabled;
                    bool prevWin = _settings.SettleOnWindows;
                    bool prevTb = _settings.SettleOnTaskbar;
                    bool prevFs = _settings.PauseOnFullscreen;

                    _settings = updated;
                    SnowSettings.MarkSessionActive(_settings.Enabled);
                    CursorEngine.ApplySystemCursor(_settings);
                    _suppressTrayEvents = true;
                    _miEnabled.Checked = _settings.Enabled;
                    _miGarland.Checked = _settings.GarlandEnabled;
                    _suppressTrayEvents = false;
                    UpdateTrayTooltip();
                    ApplyTimerCadence();
                    _sim.UpdateSettings(_settings);
                    _snowman.UpdateSettings(_settings);
                    if (_cursorTrail != null)
                    {
                        if (_settings.CursorTrailEnabled)
                            TrailSpriteCache.EnsureBuilt(_settings);
                        else
                            _cursorTrail.Clear();
                    }
                    if (!_settings.Enabled)
                    {
                        _snowman.HideImmediate();
                        if (!_settings.GarlandEnabled && (!_settings.CursorTrailEnabled || (_cursorTrail != null && _cursorTrail.ActiveCount == 0)))
                        {
                            RenderBlankAll();
                            return;
                        }
                    }
                    if (prevEnabled != _settings.Enabled ||
                        prevWin != _settings.SettleOnWindows ||
                        prevTb != _settings.SettleOnTaskbar ||
                        prevFs != _settings.PauseOnFullscreen)
                    {
                        WindowScanSnapshot snap = _tracker.Scan(
                            _sim.Monitors,
                            _workingAreas,
                            _settings.SettleOnWindows,
                            _settings.SettleOnTaskbar,
                            _settings.PauseOnFullscreen);
                        _sim.ApplyWindowSnapshot(snap);
                    }
                },
                SpawnSnowmanAction,
                GetTelemetry,
                () => ExitThread(),
                _appIcon,
                () => ExitThread(),
                dirtyRecovered: _dirtySessionRecovered);
            _dirtySessionRecovered = false;
            _settingsForm.Show();
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            if (tabIndex >= 0)
            {
                if (triggerCheck || knownUpdate != null)
                    _settingsForm.TriggerUpdateCheckFromMenu(knownUpdate);
                else
                    _settingsForm.SelectTab(tabIndex);
            }
        }

        private static Icon CreateSnowflakeTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var bg = new SolidBrush(Color.FromArgb(30, 56, 92)))
                    g.FillEllipse(bg, 1, 1, 30, 30);

                using (var pen = new Pen(Color.White, 2.2f))
                using (var tipPen = new Pen(Color.FromArgb(215, 240, 255), 1.6f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    tipPen.StartCap = LineCap.Round;
                    tipPen.EndCap = LineCap.Round;

                    float cx = 16f, cy = 16f;
                    for (int k = 0; k < 6; k++)
                    {
                        double a = k * Math.PI / 3.0;
                        float dx = (float)Math.Cos(a);
                        float dy = (float)Math.Sin(a);
                        g.DrawLine(pen, cx, cy, cx + dx * 10.5f, cy + dy * 10.5f);

                        double a1 = a + 0.55;
                        double a2 = a - 0.55;
                        float bx = cx + dx * 6.5f;
                        float by = cy + dy * 6.5f;
                        g.DrawLine(tipPen, bx, by, bx + (float)Math.Cos(a1) * 3.8f, by + (float)Math.Sin(a1) * 3.8f);
                        g.DrawLine(tipPen, bx, by, bx + (float)Math.Cos(a2) * 3.8f, by + (float)Math.Sin(a2) * 3.8f);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        protected override void ExitThreadCore()
        {
            if (!_disposed)
            {
                _disposed = true;
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                SystemEvents.SessionEnding -= OnSessionEnding;
                CursorEngine.RestoreSystemCursors();
                StopHighFpsLoop();
                SnowSettings.MarkSessionActive(false);
                _frameTimer.Stop();
                _frameTimer.Dispose();
                if (_highPrecisionTimerActive)
                {
                    try { timeEndPeriod(1); } catch { }
                    _highPrecisionTimerActive = false;
                }
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                    _settingsForm.Close();
                if (_snowman != null)
                    _snowman.Dispose();
                for (int i = 0; i < _overlays.Count; i++)
                    _overlays[i].Dispose();
                _overlays.Clear();

                _frameDoneEvent.Dispose();
                if (_openSettingsEvent != null)
                {
                    try { _openSettingsEvent.Set(); } catch { }
                    _openSettingsEvent.Dispose();
                    _openSettingsEvent = null;
                }
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _appIcon.Dispose();
            }
            base.ExitThreadCore();
        }
    }
}
