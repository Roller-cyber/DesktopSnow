using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopSnow
{
    internal sealed class SnowmanController : IDisposable
    {
        private enum SnowmanState
        {
            Hidden,
            Spawning,
            Active,
            FadingOut
        }

        private readonly Random _rng = new Random();
        private readonly SnowmanWindow _window;
        private readonly SnowSimulation _sim;
        private SnowSettings _settings;

        private SnowmanState _state = SnowmanState.Hidden;
        private float _nextSpawnCountdown;
        private float _stateTime;
        private float _animTime;
        private float _renderThrottleAccum;

        private long _hostKey;
        private int _hostMonitorIndex;
        private int _offsetFromHostLeft;
        private int _lastWorldCenterX;
        private int _lastWorldBaseY;
        private int _lastWinX;
        private int _lastWinY;
        private SnowmanStyle _style;

        private static readonly Color[][] ScarfPalettes =
        {
            new[] { Color.FromArgb(215, 48, 56), Color.FromArgb(248, 225, 195), Color.FromArgb(46, 118, 180) },
            new[] { Color.FromArgb(32, 152, 162), Color.FromArgb(236, 248, 250), Color.FromArgb(195, 58, 72) },
            new[] { Color.FromArgb(48, 108, 205), Color.FromArgb(228, 240, 255), Color.FromArgb(215, 155, 42) },
            new[] { Color.FromArgb(175, 62, 156), Color.FromArgb(245, 222, 245), Color.FromArgb(52, 136, 115) }
        };

        public bool IsActive { get { return _state != SnowmanState.Hidden; } }

        public SnowmanController(SnowSimulation sim, SnowSettings settings)
        {
            _sim = sim;
            _settings = settings.Clone();
            _window = new SnowmanWindow();
            _window.SnowmanClicked += OnSnowmanClicked;
            ScheduleNextSpawn();
        }

        public void UpdateSettings(SnowSettings settings)
        {
            _settings = settings.Clone();
            if (!_settings.SnowmanEnabled && _state != SnowmanState.Hidden)
            {
                HideImmediate();
            }
            else
            {
                if (_state != SnowmanState.Hidden && !_settings.SnowmanRandomColors)
                {
                    _style = BuildStyle(_settings, _rng, _style != null ? _style.HasTopHat : true);
                    _renderThrottleAccum = 1f;
                }
                if (_state == SnowmanState.Hidden && _nextSpawnCountdown > _settings.SnowmanMaxIntervalSec)
                {
                    ScheduleNextSpawn();
                }
            }
        }

        public static SnowmanStyle BuildStyleForPreview(SnowSettings settings)
        {
            return new SnowmanStyle
            {
                HasTopHat = settings.SnowmanHatMode != SnowmanHatMode.Beanie,
                HatColor = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanHatColorArgb))),
                HatRibbonColor = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanScarfColorArgb))),
                ScarfColor = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanScarfColorArgb))),
                ScarfStripeColor = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanScarfStripeColorArgb))),
                BeanieColor = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanHatColorArgb)))
            };
        }

        private static SnowmanStyle BuildStyle(SnowSettings settings, Random rng, bool fallbackTopHat)
        {
            bool topHat;
            if (settings.SnowmanHatMode == SnowmanHatMode.TopHat) topHat = true;
            else if (settings.SnowmanHatMode == SnowmanHatMode.Beanie) topHat = false;
            else topHat = rng != null ? rng.Next(2) == 0 : fallbackTopHat;

            if (settings.SnowmanRandomColors && rng != null)
            {
                Color[] pal = ScarfPalettes[rng.Next(ScarfPalettes.Length)];
                return new SnowmanStyle
                {
                    HasTopHat = topHat,
                    HatColor = Color.FromArgb(34, 38, 48),
                    HatRibbonColor = pal[0],
                    ScarfColor = pal[0],
                    ScarfStripeColor = pal[1],
                    BeanieColor = pal[2]
                };
            }

            Color hatCol = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanHatColorArgb)));
            Color scarfCol = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanScarfColorArgb)));
            Color stripeCol = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)settings.SnowmanScarfStripeColorArgb)));
            return new SnowmanStyle
            {
                HasTopHat = topHat,
                HatColor = hatCol,
                HatRibbonColor = scarfCol,
                ScarfColor = scarfCol,
                ScarfStripeColor = stripeCol,
                BeanieColor = hatCol
            };
        }

        public void HideImmediate()
        {
            _state = SnowmanState.Hidden;
            _window.HideSnowman();
            ScheduleNextSpawn();
        }

        public bool ForceSpawnNow()
        {
            if (!_settings.SnowmanEnabled || !_settings.Enabled)
                return false;

            if (_state != SnowmanState.Hidden)
                return true;

            return TrySpawn();
        }

        public void EnsureTopMost()
        {
            if (_state != SnowmanState.Hidden && _window.Visible)
            {
                NativeMethods.SetWindowPos(
                    _window.Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }

        public void OnWindowDragging(IntPtr movingHwnd)
        {
            if (_state == SnowmanState.Hidden || movingHwnd == IntPtr.Zero) return;
            SurfaceState host = _sim.FindSurfaceByKey(_hostKey);
            if (host != null && host.Hwnd == movingHwnd)
            {
                _window.HideSnowman();
                _state = SnowmanState.Hidden;
                if (!_sim.IsMonitorPaused(_hostMonitorIndex))
                    _sim.TriggerSnowmanCrumble(_hostMonitorIndex, _lastWorldCenterX, _lastWorldBaseY, _style);
                ScheduleNextSpawn();
            }
        }

        public void Step(float dt)
        {
            if (!_settings.Enabled || !_settings.SnowmanEnabled)
            {
                if (_state != SnowmanState.Hidden)
                    HideImmediate();
                return;
            }

            if (_state == SnowmanState.Hidden)
            {
                _nextSpawnCountdown -= dt;
                if (_nextSpawnCountdown <= 0f)
                {
                    if (!TrySpawn())
                    {
                        // Retry shortly if no visible ledge was available yet
                        _nextSpawnCountdown = 5f;
                    }
                }
                return;
            }

            _stateTime += dt;
            _animTime += dt;

            // Validate host surface & follow window movement
            SurfaceState host = _sim.FindSurfaceByKey(_hostKey);
            bool hostValid = false;
            int worldCenterX = _lastWorldCenterX;
            int worldBaseY = _lastWorldBaseY;

            if (host != null && !_sim.IsMonitorPaused(host.MonitorIndex))
            {
                worldCenterX = host.Left + _offsetFromHostLeft;
                // Check if worldCenterX is still on a visible (non-occluded) span
                for (int i = 0; i < host.VisibleSpans.Count; i++)
                {
                    LedgeSpan sp = host.VisibleSpans[i];
                    if (worldCenterX >= sp.X1 + 14 && worldCenterX <= sp.X2 - 14)
                    {
                        hostValid = true;
                        break;
                    }
                }

                if (hostValid)
                {
                    int col = Math.Max(0, Math.Min(host.ColumnCount - 1, _offsetFromHostLeft / SurfaceState.StepPx));
                    float pileH = host.Columns != null && col < host.Columns.Length ? host.Columns[col] : 0f;
                    worldBaseY = host.Top - 2 - (int)Math.Min(6f, pileH * 0.45f);
                }
            }

            if (!hostValid)
            {
                // Host closed, covered, or went fullscreen -> crumble realistically!
                _window.HideSnowman();
                _state = SnowmanState.Hidden;
                if (!_sim.IsMonitorPaused(_hostMonitorIndex))
                    _sim.TriggerSnowmanCrumble(_hostMonitorIndex, _lastWorldCenterX, _lastWorldBaseY, _style);
                ScheduleNextSpawn();
                return;
            }

            _lastWorldCenterX = worldCenterX;
            _lastWorldBaseY = worldBaseY;

            int winX = worldCenterX - SnowmanWindow.AnchorX;
            int winY = worldBaseY - SnowmanWindow.AnchorBaseY;
            if (winX != _lastWinX || winY != _lastWinY)
            {
                _lastWinX = winX;
                _lastWinY = winY;
            }

            float spawnProgress = 1f;
            float fadeAlpha = 1f;

            if (_state == SnowmanState.Spawning)
            {
                spawnProgress = Math.Min(1f, _stateTime / 0.45f);
                if (spawnProgress >= 1f)
                {
                    _state = SnowmanState.Active;
                    _stateTime = 0f;
                }
            }
            else if (_state == SnowmanState.Active)
            {
                if (_stateTime >= _settings.SnowmanLifetimeSec)
                {
                    _state = SnowmanState.FadingOut;
                    _stateTime = 0f;
                }
            }
            else if (_state == SnowmanState.FadingOut)
            {
                fadeAlpha = Math.Max(0f, 1f - _stateTime / 0.7f);
                if (fadeAlpha <= 0f)
                {
                    HideImmediate();
                    return;
                }
            }

            // Throttle snowman layered redraw to ~24 FPS (unless window moved, then update immediately!)
            _renderThrottleAccum += dt;
            if (_renderThrottleAccum >= 0.04f || _state == SnowmanState.Spawning || _state == SnowmanState.FadingOut)
            {
                _renderThrottleAccum = 0f;
                _window.RenderFrame(winX, winY, _animTime, spawnProgress, fadeAlpha, _style);
            }
            else
            {
                // Still keep location locked to moving host window every tick
                if (_window.Left != winX || _window.Top != winY)
                    _window.Location = new Point(winX, winY);
            }
        }

        private void OnSnowmanClicked(object sender, EventArgs e)
        {
            if (_state == SnowmanState.Hidden) return;
            _window.HideSnowman();
            _state = SnowmanState.Hidden;
            _sim.TriggerSnowmanCrumble(_hostMonitorIndex, _lastWorldCenterX, _lastWorldBaseY, _style);
            ScheduleNextSpawn();
        }

        private bool TrySpawn()
        {
            List<SurfaceState> candidates = _sim.GetSnowmanCandidateLedges(104, 122);
            if (candidates.Count == 0) return false;

            // Prefer normal windows 70% of the time if both windows and taskbar exist
            var windowLedges = new List<SurfaceState>();
            var taskbarLedges = new List<SurfaceState>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].IsTaskbar) taskbarLedges.Add(candidates[i]);
                else windowLedges.Add(candidates[i]);
            }

            SurfaceState chosen;
            if (windowLedges.Count > 0 && (taskbarLedges.Count == 0 || _rng.Next(100) < 70))
                chosen = windowLedges[_rng.Next(windowLedges.Count)];
            else
                chosen = taskbarLedges[_rng.Next(taskbarLedges.Count)];

            // Find eligible wide spans on chosen surface
            var wideSpans = new List<LedgeSpan>();
            for (int i = 0; i < chosen.VisibleSpans.Count; i++)
            {
                if (chosen.VisibleSpans[i].X2 - chosen.VisibleSpans[i].X1 >= 104)
                    wideSpans.Add(chosen.VisibleSpans[i]);
            }
            if (wideSpans.Count == 0) return false;

            LedgeSpan span = wideSpans[_rng.Next(wideSpans.Count)];
            int minX = span.X1 + 48;
            int maxX = span.X2 - 48;
            if (maxX < minX) return false;

            int worldX = _rng.Next(minX, maxX + 1);
            int offsetLeft = worldX - chosen.Left;
            int col = Math.Max(0, Math.Min(chosen.ColumnCount - 1, offsetLeft / SurfaceState.StepPx));
            float pileH = chosen.Columns != null && col < chosen.Columns.Length ? chosen.Columns[col] : 0f;
            int worldBaseY = chosen.Top - 2 - (int)Math.Min(6f, pileH * 0.45f);

            _style = BuildStyle(_settings, _rng, true);

            _hostKey = chosen.Key;
            _hostMonitorIndex = chosen.MonitorIndex;
            _offsetFromHostLeft = offsetLeft;
            _lastWorldCenterX = worldX;
            _lastWorldBaseY = worldBaseY;
            _lastWinX = worldX - SnowmanWindow.AnchorX;
            _lastWinY = worldBaseY - SnowmanWindow.AnchorBaseY;

            _state = SnowmanState.Spawning;
            _stateTime = 0f;
            _animTime = 0f;
            _renderThrottleAccum = 1f;

            _window.ShowAt(_lastWinX, _lastWinY);
            _window.RenderFrame(_lastWinX, _lastWinY, 0f, 0.1f, 1f, _style);
            return true;
        }

        private void ScheduleNextSpawn()
        {
            int minS = Math.Max(5, _settings.SnowmanMinIntervalSec);
            int maxS = Math.Max(minS, _settings.SnowmanMaxIntervalSec);
            _nextSpawnCountdown = minS + (float)_rng.NextDouble() * (maxS - minS);
        }

        public void Dispose()
        {
            _window.Dispose();
        }
    }
}
