using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopSnow
{
    internal enum DebrisKind
    {
        SnowChunk,
        Carrot,
        TopHat,
        Beanie,
        ScarfPiece,
        Coal,
        Twig
    }

    internal struct Snowflake
    {
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float TrailX;
        public float TrailY;
        public float BaseVy;
        public float VxDrift;
        public float MouseVx;
        public float MouseVy;
        public float Phase;
        public float Freq;
        public float Phase2;
        public float Freq2;
        public float SwayAmp;
        public float Angle;
        public float SpinSpeed;
        public bool IsCrystal;
        public byte SpriteIndex; // 0..11 for radial
        public byte Layer;       // 0=far, 1=mid, 2=near
        public byte BaseAlpha;   // 95..255
        public byte Alpha;       // Dynamic shimmered alpha
        public int MonitorIndex;
        public float IgnoreLedgeUntilY;
    }

    internal struct DebrisParticle
    {
        public bool Active;
        public DebrisKind Kind;
        public int MonitorIndex;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Angle;
        public float AngularVel;
        public float Size;
        public float Life;
        public float MaxLife;
        public int ColorArgb;
        public int AccentArgb;
        public byte BouncesLeft;
        public float IgnoreLedgeUntilY;
    }

    internal sealed class SnowmanStyle
    {
        public bool HasTopHat;
        public Color HatColor;
        public Color HatRibbonColor;
        public Color ScarfColor;
        public Color ScarfStripeColor;
        public Color BeanieColor;
    }

    internal sealed class SurfaceState
    {
        public const int StepPx = 2;

        public long Key;
        public IntPtr Hwnd;
        public int MonitorIndex;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public bool IsTaskbar;
        public bool SeenThisScan;
        public bool BeingDragged;

        public float[] Columns;
        public bool[] VisibleMask;
        public List<LedgeSpan> VisibleSpans = new List<LedgeSpan>();

        public int ColumnCount
        {
            get { return Columns != null ? Columns.Length : 0; }
        }
    }

    internal sealed class SnowSimulation
    {
        private readonly Random _rng = new Random();
        private readonly List<Rectangle> _monitors = new List<Rectangle>();
        private readonly bool[] _monitorPaused;
        private readonly Dictionary<long, SurfaceState> _surfaces = new Dictionary<long, SurfaceState>();
        private readonly List<SurfaceState>[] _surfacesByMonitor;
        private readonly List<long> _removeKeys = new List<long>();

        private Snowflake[] _flakes = new Snowflake[512];
        private int _activeFlakeCount;
        private readonly int[] _monitorFlakeTargets;

        public DebrisParticle[] Debris { get; private set; }
        public int ActiveDebrisCount { get; private set; }
        public int ActiveFlakeCount { get { return _activeFlakeCount; } }

        private SnowSettings _settings;
        private float _time;
        private float _currentWind;
        private float _gustPulse;
        private int _prevCursorX;
        private int _prevCursorY;
        private bool _hasPrevCursor;
        private float _cursorVx;
        private float _cursorVy;

        public IList<Rectangle> Monitors { get { return _monitors; } }

        public SnowSimulation(IList<Rectangle> monitors, SnowSettings settings)
        {
            _settings = settings.Clone();
            for (int i = 0; i < monitors.Count; i++)
                _monitors.Add(monitors[i]);

            _monitorPaused = new bool[_monitors.Count];
            _surfacesByMonitor = new List<SurfaceState>[_monitors.Count];
            _monitorFlakeTargets = new int[_monitors.Count];
            for (int i = 0; i < _monitors.Count; i++)
                _surfacesByMonitor[i] = new List<SurfaceState>();

            Debris = new DebrisParticle[ComputeDebrisCapacity(_settings.MemoryBudgetMb)];
            SpriteCache.EnsureBuilt(_settings.FlakeSizeMultiplier, _settings.MemoryBudgetMb);
            ResizeFlakePool(preserveExisting: false);
        }

        private static int ComputeDebrisCapacity(int memoryBudgetMb)
        {
            if (memoryBudgetMb >= 512) return 2048;
            if (memoryBudgetMb >= 256) return 1024;
            if (memoryBudgetMb >= 128) return 384;
            return 128;
        }

        public void UpdateSettings(SnowSettings settings)
        {
            _settings = settings.Clone();
            SpriteCache.EnsureBuilt(_settings.FlakeSizeMultiplier, _settings.MemoryBudgetMb);

            int targetDebris = ComputeDebrisCapacity(_settings.MemoryBudgetMb);
            if (Debris.Length != targetDebris)
            {
                var nextDebris = new DebrisParticle[targetDebris];
                int copyLen = Math.Min(Debris.Length, targetDebris);
                Array.Copy(Debris, nextDebris, copyLen);
                Debris = nextDebris;
                int cnt = 0;
                for (int i = 0; i < Debris.Length; i++)
                    if (Debris[i].Active) cnt++;
                ActiveDebrisCount = cnt;
            }

            ResizeFlakePool(preserveExisting: true);
        }

        public void SetMovingWindow(IntPtr movingHwnd)
        {
            if (movingHwnd == IntPtr.Zero) return;
            foreach (SurfaceState s in _surfaces.Values)
            {
                if (s.Hwnd == movingHwnd && !s.BeingDragged)
                {
                    s.BeingDragged = true;
                    ShedSurfaceSnow(s, 4);
                    if (s.Columns != null)
                        Array.Clear(s.Columns, 0, s.Columns.Length);
                }
            }
        }

        public void ClearAllDraggingFlags()
        {
            foreach (SurfaceState s in _surfaces.Values)
                s.BeingDragged = false;
        }

        public void ShakeAllSnow()
        {
            foreach (SurfaceState s in _surfaces.Values)
            {
                if (s.Columns == null) continue;
                for (int i = 0; i < s.Columns.Length; i += 3)
                {
                    if (s.Columns[i] > 2.5f && s.VisibleMask[i])
                    {
                        float wx = s.Left + i * SurfaceState.StepPx;
                        SpawnLooseFlake(s.MonitorIndex, wx, s.Top - s.Columns[i], (_rng.Next(2) == 0 ? -1f : 1f) * (25f + (float)_rng.NextDouble() * 45f), 25f, s.Top + 6f);
                    }
                    s.Columns[i] = 0f;
                    if (i + 1 < s.Columns.Length) s.Columns[i + 1] = 0f;
                    if (i + 2 < s.Columns.Length) s.Columns[i + 2] = 0f;
                }
            }
        }

        private void ResizeFlakePool(bool preserveExisting)
        {
            int[] newTargets = new int[_monitors.Count];
            int newTotal = 0;
            for (int m = 0; m < _monitors.Count; m++)
            {
                Rectangle mb = _monitors[m];
                float megapixels = (mb.Width * (float)mb.Height) / 1000000f;
                int count = (int)Math.Round(megapixels * 90f * (_settings.FlakeDensityPercent / 100f));
                if (count < 16) count = 16;
                newTargets[m] = count;
                newTotal += count;
            }

            if (!preserveExisting || _activeFlakeCount == 0)
            {
                if (_flakes.Length < newTotal)
                    _flakes = new Snowflake[Math.Max(newTotal, 256)];

                int idx = 0;
                for (int m = 0; m < _monitors.Count; m++)
                {
                    _monitorFlakeTargets[m] = newTargets[m];
                    Rectangle mb = _monitors[m];
                    for (int i = 0; i < newTargets[m]; i++)
                        _flakes[idx++] = CreateFlake(m, mb, randomY: true);
                }
                _activeFlakeCount = newTotal;
                return;
            }

            // Preserve existing flakes per monitor smoothly so live slider dragging never flickers!
            var rebuilt = new Snowflake[Math.Max(newTotal, _flakes.Length)];
            var perMonExisting = new List<Snowflake>[_monitors.Count];
            for (int m = 0; m < _monitors.Count; m++)
                perMonExisting[m] = new List<Snowflake>(newTargets[m]);

            for (int i = 0; i < _activeFlakeCount; i++)
            {
                int m = _flakes[i].MonitorIndex;
                if (m >= 0 && m < _monitors.Count)
                    perMonExisting[m].Add(_flakes[i]);
            }

            int writeIdx = 0;
            for (int m = 0; m < _monitors.Count; m++)
            {
                _monitorFlakeTargets[m] = newTargets[m];
                Rectangle mb = _monitors[m];
                List<Snowflake> existing = perMonExisting[m];
                int keep = Math.Min(existing.Count, newTargets[m]);
                for (int i = 0; i < keep; i++)
                    rebuilt[writeIdx++] = existing[i];
                for (int i = keep; i < newTargets[m]; i++)
                    rebuilt[writeIdx++] = CreateFlake(m, mb, randomY: true);
            }

            _flakes = rebuilt;
            _activeFlakeCount = writeIdx;
        }

        private Snowflake CreateFlake(int monitorIndex, Rectangle mb, bool randomY)
        {
            int roll = _rng.Next(100);
            byte layer;
            byte sprite;
            bool isCrystal = false;
            byte baseAlpha;
            float baseVy;
            float sway;

            if (roll < 38)
            {
                layer = 0;
                sprite = (byte)_rng.Next(0, 4);
                baseAlpha = (byte)_rng.Next(100, 165);
                baseVy = 34f + (float)_rng.NextDouble() * 26f;
                sway = 14f + (float)_rng.NextDouble() * 16f;
            }
            else if (roll < 78)
            {
                layer = 1;
                sprite = (byte)_rng.Next(4, 9);
                baseAlpha = (byte)_rng.Next(175, 232);
                baseVy = 58f + (float)_rng.NextDouble() * 34f;
                sway = 20f + (float)_rng.NextDouble() * 24f;
            }
            else
            {
                layer = 2;
                isCrystal = _rng.Next(100) < 32;
                sprite = (byte)_rng.Next(8, 12);
                baseAlpha = (byte)_rng.Next(215, 255);
                baseVy = 82f + (float)_rng.NextDouble() * 44f;
                sway = 26f + (float)_rng.NextDouble() * 30f;
            }

            float x = mb.Left + (float)_rng.NextDouble() * mb.Width;
            float y = randomY
                ? mb.Top + (float)_rng.NextDouble() * mb.Height
                : mb.Top - 10f - (float)_rng.NextDouble() * 32f;

            return new Snowflake
            {
                MonitorIndex = monitorIndex,
                X = x,
                Y = y,
                PrevX = x,
                PrevY = y,
                TrailX = x,
                TrailY = y,
                BaseVy = baseVy,
                VxDrift = ((float)_rng.NextDouble() - 0.5f) * 14f,
                MouseVx = 0f,
                MouseVy = 0f,
                Phase = (float)(_rng.NextDouble() * Math.PI * 2.0),
                Freq = 1.1f + (float)_rng.NextDouble() * 1.9f,
                Phase2 = (float)(_rng.NextDouble() * Math.PI * 2.0),
                Freq2 = 0.55f + (float)_rng.NextDouble() * 1.1f,
                SwayAmp = sway,
                Angle = (float)(_rng.NextDouble() * Math.PI),
                SpinSpeed = ((float)_rng.NextDouble() - 0.5f) * 2.6f,
                IsCrystal = isCrystal,
                SpriteIndex = sprite,
                Layer = layer,
                BaseAlpha = baseAlpha,
                Alpha = baseAlpha,
                IgnoreLedgeUntilY = -100000f
            };
        }

        private void SpawnLooseFlake(int monitorIndex, float x, float y, float vx, float vy, float ignoreUntilY)
        {
            SpawnDebris(new DebrisParticle
            {
                Active = true,
                Kind = DebrisKind.SnowChunk,
                MonitorIndex = monitorIndex,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy,
                Angle = 0f,
                AngularVel = ((float)_rng.NextDouble() - 0.5f) * 4f,
                Size = (2.4f + (float)_rng.NextDouble() * 2.4f) * Math.Min(1.6f, Math.Max(0.7f, _settings.FlakeSizeMultiplier)),
                Life = 0f,
                MaxLife = 1.6f + (float)_rng.NextDouble() * 1.0f,
                ColorArgb = unchecked((int)0xF0FFFFFF),
                AccentArgb = unchecked((int)0xB0B8D0E8),
                BouncesLeft = 0,
                IgnoreLedgeUntilY = ignoreUntilY
            });
        }

        public void ApplyWindowSnapshot(WindowScanSnapshot snapshot)
        {
            for (int m = 0; m < _monitors.Count && m < snapshot.Monitors.Count; m++)
            {
                _monitorPaused[m] = snapshot.Monitors[m].IsFullscreenCovered;
                _surfacesByMonitor[m].Clear();
            }

            foreach (SurfaceState s in _surfaces.Values)
                s.SeenThisScan = false;

            for (int i = 0; i < snapshot.Ledges.Count; i++)
            {
                DetectedWindowLedge det = snapshot.Ledges[i];
                int width = det.Right - det.Left;
                int colCount = Math.Max(1, (width + SurfaceState.StepPx - 1) / SurfaceState.StepPx);

                SurfaceState existing;
                if (_surfaces.TryGetValue(det.Key, out existing))
                {
                    existing.SeenThisScan = true;
                    int dx = det.Left - existing.Left;
                    int dy = det.Top - existing.Top;
                    int oldColCount = existing.ColumnCount;
                    int dw = (det.Right - det.Left) - (existing.Right - existing.Left);

                    bool smoothMove = Math.Abs(dx) <= 45 && Math.Abs(dy) <= 35 && Math.Abs(dw) <= 6;
                    if (smoothMove && existing.Columns != null && oldColCount == colCount)
                    {
                        int moveDist = Math.Abs(dx) + Math.Abs(dy);
                        if (moveDist > 16)
                        {
                            float shedRatio = Math.Min(0.45f, (moveDist - 12) * 0.015f);
                            for (int c = 0; c < colCount; c++)
                            {
                                if (existing.Columns[c] > 3f)
                                {
                                    float shed = existing.Columns[c] * shedRatio;
                                    existing.Columns[c] -= shed;
                                    if (c % 5 == 0 && _rng.Next(100) < 45)
                                    {
                                        SpawnLooseFlake(
                                            det.MonitorIndex,
                                            det.Left + c * SurfaceState.StepPx,
                                            det.Top - existing.Columns[c],
                                            -dx * 1.8f + ((float)_rng.NextDouble() - 0.5f) * 35f,
                                            15f + (float)_rng.NextDouble() * 30f,
                                            det.Top + 8f);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        ShedSurfaceSnow(existing, 7);
                        existing.Columns = new float[colCount];
                        existing.VisibleMask = new bool[colCount];
                    }

                    existing.Left = det.Left;
                    existing.Top = det.Top;
                    existing.Right = det.Right;
                    existing.Bottom = det.Bottom;
                    existing.IsTaskbar = det.IsTaskbar;
                    existing.MonitorIndex = det.MonitorIndex;
                    existing.VisibleSpans = det.VisibleSpans;
                    existing.BeingDragged = false;
                    UpdateVisibilityMask(existing);
                }
                else
                {
                    var created = new SurfaceState
                    {
                        Key = det.Key,
                        Hwnd = det.Hwnd,
                        MonitorIndex = det.MonitorIndex,
                        Left = det.Left,
                        Top = det.Top,
                        Right = det.Right,
                        Bottom = det.Bottom,
                        IsTaskbar = det.IsTaskbar,
                        SeenThisScan = true,
                        Columns = new float[colCount],
                        VisibleMask = new bool[colCount],
                        VisibleSpans = det.VisibleSpans
                    };
                    UpdateVisibilityMask(created);
                    _surfaces[det.Key] = created;
                    existing = created;
                }

                if (existing.MonitorIndex >= 0 && existing.MonitorIndex < _monitors.Count)
                    _surfacesByMonitor[existing.MonitorIndex].Add(existing);
            }

            _removeKeys.Clear();
            foreach (KeyValuePair<long, SurfaceState> kv in _surfaces)
            {
                if (!kv.Value.SeenThisScan)
                {
                    ShedSurfaceSnow(kv.Value, 8);
                    _removeKeys.Add(kv.Key);
                }
            }
            for (int i = 0; i < _removeKeys.Count; i++)
                _surfaces.Remove(_removeKeys[i]);
        }

        private void UpdateVisibilityMask(SurfaceState s)
        {
            int len = s.VisibleMask.Length;
            bool[] oldMask = new bool[len];
            Array.Copy(s.VisibleMask, oldMask, len);
            Array.Clear(s.VisibleMask, 0, len);

            for (int i = 0; i < s.VisibleSpans.Count; i++)
            {
                LedgeSpan span = s.VisibleSpans[i];
                int c1 = Math.Max(0, (span.X1 - s.Left) / SurfaceState.StepPx);
                int c2 = Math.Min(len - 1, (span.X2 - s.Left) / SurfaceState.StepPx);
                for (int c = c1; c <= c2; c++)
                    s.VisibleMask[c] = true;
            }

            for (int c = 0; c < len; c++)
            {
                if (oldMask[c] && !s.VisibleMask[c])
                {
                    if (s.Columns[c] > 4f && c % 8 == 0)
                    {
                        SpawnLooseFlake(
                            s.MonitorIndex,
                            s.Left + c * SurfaceState.StepPx,
                            s.Top - s.Columns[c] * 0.5f,
                            ((float)_rng.NextDouble() - 0.5f) * 40f,
                            18f,
                            s.Top + 6f);
                    }
                    s.Columns[c] = 0f;
                }
            }
        }

        private void ShedSurfaceSnow(SurfaceState s, int stride)
        {
            if (s.Columns == null) return;
            for (int c = 0; c < s.Columns.Length; c += stride)
            {
                if (s.VisibleMask[c] && s.Columns[c] > 2.2f)
                {
                    SpawnLooseFlake(
                        s.MonitorIndex,
                        s.Left + c * SurfaceState.StepPx,
                        s.Top - s.Columns[c],
                        ((float)_rng.NextDouble() - 0.5f) * 35f,
                        15f + (float)_rng.NextDouble() * 25f,
                        s.Top + 6f);
                }
            }
        }

        public bool IsMonitorPaused(int monitorIndex)
        {
            if (monitorIndex < 0 || monitorIndex >= _monitorPaused.Length) return false;
            return _monitorPaused[monitorIndex];
        }

        public IList<SurfaceState> GetMonitorSurfaces(int monitorIndex)
        {
            return _surfacesByMonitor[monitorIndex];
        }

        public SurfaceState FindSurfaceByKey(long key)
        {
            SurfaceState s;
            _surfaces.TryGetValue(key, out s);
            return s;
        }

        public List<SurfaceState> GetSnowmanCandidateLedges(int requiredWidthPx, int requiredHeadroomPx)
        {
            var result = new List<SurfaceState>();
            foreach (SurfaceState s in _surfaces.Values)
            {
                if (IsMonitorPaused(s.MonitorIndex)) continue;
                Rectangle mb = _monitors[s.MonitorIndex];
                if (s.Top - mb.Top < requiredHeadroomPx) continue;
                for (int i = 0; i < s.VisibleSpans.Count; i++)
                {
                    if (s.VisibleSpans[i].X2 - s.VisibleSpans[i].X1 >= requiredWidthPx)
                    {
                        result.Add(s);
                        break;
                    }
                }
            }
            return result;
        }

        public void TriggerSnowmanCrumble(int monitorIndex, float centerX, float baseY, SnowmanStyle style)
        {
            for (int i = 0; i < 20; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2.0;
                float spd = 50f + (float)_rng.NextDouble() * 155f;
                SpawnDebris(new DebrisParticle
                {
                    Active = true,
                    Kind = DebrisKind.SnowChunk,
                    MonitorIndex = monitorIndex,
                    X = centerX + ((float)_rng.NextDouble() - 0.5f) * 28f,
                    Y = baseY - 18f - (float)_rng.NextDouble() * 55f,
                    Vx = (float)Math.Cos(a) * spd,
                    Vy = (float)Math.Sin(a) * spd - 70f,
                    Angle = 0f,
                    AngularVel = ((float)_rng.NextDouble() - 0.5f) * 5f,
                    Size = 2.2f + (float)_rng.NextDouble() * 2.8f,
                    Life = 0f,
                    MaxLife = 1.25f + (float)_rng.NextDouble() * 0.7f,
                    ColorArgb = unchecked((int)0xFFFFFFFF),
                    AccentArgb = unchecked((int)0xCCB0CCE6),
                    BouncesLeft = 1
                });
            }

            int[] tierY = { -18, -46, -72 };
            int[] tierCount = { 7, 5, 4 };
            float[] tierRadius = { 9.5f, 7.5f, 6.0f };
            for (int t = 0; t < 3; t++)
            {
                for (int i = 0; i < tierCount[t]; i++)
                {
                    float vx = ((float)_rng.NextDouble() - 0.5f) * 195f;
                    float vy = -75f - (float)_rng.NextDouble() * 130f;
                    SpawnDebris(new DebrisParticle
                    {
                        Active = true,
                        Kind = DebrisKind.SnowChunk,
                        MonitorIndex = monitorIndex,
                        X = centerX + ((float)_rng.NextDouble() - 0.5f) * 20f,
                        Y = baseY + tierY[t] + ((float)_rng.NextDouble() - 0.5f) * 12f,
                        Vx = vx,
                        Vy = vy,
                        Angle = 0f,
                        AngularVel = ((float)_rng.NextDouble() - 0.5f) * 8f,
                        Size = tierRadius[t] * (0.7f + (float)_rng.NextDouble() * 0.55f),
                        Life = 0f,
                        MaxLife = 1.75f + (float)_rng.NextDouble() * 0.6f,
                        ColorArgb = unchecked((int)0xFFF8FCFF),
                        AccentArgb = unchecked((int)0xFF9BB8D6),
                        BouncesLeft = 1
                    });
                }
            }

            SpawnDebris(new DebrisParticle
            {
                Active = true,
                Kind = DebrisKind.Carrot,
                MonitorIndex = monitorIndex,
                X = centerX + 5f,
                Y = baseY - 72f,
                Vx = 45f + (float)_rng.NextDouble() * 75f,
                Vy = -140f - (float)_rng.NextDouble() * 60f,
                Angle = 0.2f,
                AngularVel = 9f,
                Size = 11f,
                Life = 0f,
                MaxLife = 2.1f,
                ColorArgb = unchecked((int)0xFFFF7A1A),
                AccentArgb = unchecked((int)0xFFCC4E00),
                BouncesLeft = 1
            });

            SpawnDebris(new DebrisParticle
            {
                Active = true,
                Kind = style.HasTopHat ? DebrisKind.TopHat : DebrisKind.Beanie,
                MonitorIndex = monitorIndex,
                X = centerX,
                Y = baseY - 90f,
                Vx = ((float)_rng.NextDouble() - 0.5f) * 90f,
                Vy = -175f,
                Angle = -0.1f,
                AngularVel = ((float)_rng.NextDouble() > 0.5 ? 1f : -1f) * 6.5f,
                Size = 16f,
                Life = 0f,
                MaxLife = 2.2f,
                ColorArgb = style.HasTopHat ? style.HatColor.ToArgb() : style.BeanieColor.ToArgb(),
                AccentArgb = style.HasTopHat ? style.HatRibbonColor.ToArgb() : style.ScarfStripeColor.ToArgb(),
                BouncesLeft = 1
            });

            for (int i = 0; i < 2; i++)
            {
                SpawnDebris(new DebrisParticle
                {
                    Active = true,
                    Kind = DebrisKind.ScarfPiece,
                    MonitorIndex = monitorIndex,
                    X = centerX + (i == 0 ? -8f : 10f),
                    Y = baseY - 58f,
                    Vx = (i == 0 ? -65f : 70f) + ((float)_rng.NextDouble() - 0.5f) * 40f,
                    Vy = -95f - (float)_rng.NextDouble() * 50f,
                    Angle = i * 0.8f,
                    AngularVel = (i == 0 ? -5f : 5.5f),
                    Size = 14f,
                    Life = 0f,
                    MaxLife = 2.0f,
                    ColorArgb = style.ScarfColor.ToArgb(),
                    AccentArgb = style.ScarfStripeColor.ToArgb(),
                    BouncesLeft = 1
                });
            }

            for (int i = 0; i < 2; i++)
            {
                SpawnDebris(new DebrisParticle
                {
                    Active = true,
                    Kind = DebrisKind.Twig,
                    MonitorIndex = monitorIndex,
                    X = centerX + (i == 0 ? -24f : 24f),
                    Y = baseY - 48f,
                    Vx = (i == 0 ? -95f : 95f),
                    Vy = -110f,
                    Angle = i == 0 ? -0.5f : 0.5f,
                    AngularVel = i == 0 ? -7f : 7f,
                    Size = 16f,
                    Life = 0f,
                    MaxLife = 1.9f,
                    ColorArgb = unchecked((int)0xFF6B4423),
                    AccentArgb = unchecked((int)0xFF472C15),
                    BouncesLeft = 1
                });
            }

            for (int i = 0; i < 4; i++)
            {
                SpawnDebris(new DebrisParticle
                {
                    Active = true,
                    Kind = DebrisKind.Coal,
                    MonitorIndex = monitorIndex,
                    X = centerX + ((float)_rng.NextDouble() - 0.5f) * 12f,
                    Y = baseY - 35f - i * 11f,
                    Vx = ((float)_rng.NextDouble() - 0.5f) * 130f,
                    Vy = -120f - (float)_rng.NextDouble() * 70f,
                    Angle = 0f,
                    AngularVel = ((float)_rng.NextDouble() - 0.5f) * 10f,
                    Size = 3.2f,
                    Life = 0f,
                    MaxLife = 1.8f,
                    ColorArgb = unchecked((int)0xFF22252A),
                    AccentArgb = unchecked((int)0xFF505560),
                    BouncesLeft = 1
                });
            }
        }

        private void SpawnDebris(DebrisParticle p)
        {
            for (int i = 0; i < Debris.Length; i++)
            {
                if (!Debris[i].Active)
                {
                    Debris[i] = p;
                    ActiveDebrisCount++;
                    return;
                }
            }

            int oldest = 0;
            float bestRatio = -1f;
            for (int i = 0; i < Debris.Length; i++)
            {
                float ratio = Debris[i].Life / Debris[i].MaxLife;
                if (ratio > bestRatio)
                {
                    bestRatio = ratio;
                    oldest = i;
                }
            }
            Debris[oldest] = p;
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.08f) dt = 0.08f;
            _time += dt;

            // Dynamic evolving wind + occasional organic gusts
            float gustWave = (float)Math.Pow(Math.Max(0.0, Math.Sin(_time * 0.23 + 0.7)), 3.0) * 28f * _settings.TurbulenceStrength;
            float gustDir = Math.Sin(_time * 0.09) >= 0.0 ? 1f : -1f;
            _gustPulse += (gustWave * gustDir - _gustPulse) * Math.Min(1f, dt * 1.4f);

            float targetWind = ((float)(
                Math.Sin(_time * 0.19) * 22.0 +
                Math.Sin(_time * 0.47 + 1.3) * 14.0 +
                Math.Sin(_time * 1.32 + 2.7) * 7.5) * _settings.WindStrength) + _gustPulse * _settings.WindStrength;
            _currentWind += (targetWind - _currentWind) * Math.Min(1f, dt * 2.1f);

            int curX = 0, curY = 0;
            bool hasCursor = false;
            if (_settings.MouseSwirl)
            {
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    curX = pt.X;
                    curY = pt.Y;
                    hasCursor = true;
                    if (_hasPrevCursor)
                    {
                        float rawVx = (curX - _prevCursorX) / dt;
                        float rawVy = (curY - _prevCursorY) / dt;
                        _cursorVx = Math.Max(-650f, Math.Min(650f, rawVx));
                        _cursorVy = Math.Max(-650f, Math.Min(650f, rawVy));
                    }
                    _prevCursorX = curX;
                    _prevCursorY = curY;
                    _hasPrevCursor = true;
                }
            }

            StepSurfaces(dt);
            StepFlakes(dt, hasCursor, curX, curY);
            StepDebris(dt);
        }

        private void StepSurfaces(float dt)
        {
            foreach (SurfaceState s in _surfaces.Values)
            {
                if (IsMonitorPaused(s.MonitorIndex) || s.Columns == null) continue;
                int maxH = s.IsTaskbar ? _settings.MaxTaskbarPileHeight : _settings.MaxWindowPileHeight;
                float invMax = 1f / Math.Max(1, maxH);

                for (int i = 0; i < s.VisibleSpans.Count; i++)
                {
                    LedgeSpan span = s.VisibleSpans[i];
                    int c1 = Math.Max(0, (span.X1 - s.Left) / SurfaceState.StepPx);
                    int c2 = Math.Min(s.Columns.Length - 1, (span.X2 - s.Left) / SurfaceState.StepPx);
                    if (c2 <= c1) continue;

                    for (int c = c1; c <= c2; c++)
                    {
                        float h = s.Columns[c];
                        if (h <= 0f) continue;

                        if (h > maxH) h = Math.Max(maxH, h - 18f * dt);

                        float norm = h * invMax;
                        float meltScale = s.IsTaskbar ? 0.065f : 0.11f;
                        float melt = (0.006f * norm + meltScale * norm * norm) * dt;
                        h -= melt;
                        if (h < 0.02f) h = 0f;

                        if (h > maxH * 0.68f && Math.Abs(_currentWind) > 22f && _rng.Next(2200) == 0)
                        {
                            h -= 1.0f;
                            SpawnLooseFlake(
                                s.MonitorIndex,
                                s.Left + c * SurfaceState.StepPx,
                                s.Top - h,
                                _currentWind * 1.45f,
                                8f,
                                s.Top + 4f);
                        }

                        s.Columns[c] = h;
                    }

                    for (int c = c1 + 1; c < c2; c++)
                    {
                        float h = s.Columns[c];
                        if (h <= 0.05f && s.Columns[c - 1] <= 0.6f && s.Columns[c + 1] <= 0.6f) continue;
                        float avg = (s.Columns[c - 1] + h * 2f + s.Columns[c + 1]) * 0.25f;
                        s.Columns[c] += (avg - h) * Math.Min(1f, dt * 1.1f);
                    }
                }
            }
        }

        private void StepFlakes(float dt, bool hasCursor, int curX, int curY)
        {
            float turb = _settings.TurbulenceStrength;
            float speedMul = _settings.FallSpeedMultiplier;
            float mouseDecay = (float)Math.Exp(-2.4 * dt);

            for (int i = 0; i < _activeFlakeCount; i++)
            {
                Snowflake f = _flakes[i];
                int m = f.MonitorIndex;
                if (IsMonitorPaused(m)) continue;

                Rectangle mb = _monitors[m];
                f.PrevX = f.X;
                f.PrevY = f.Y;
                float trailFollow = Math.Min(1f, dt * 16f);
                f.TrailX += (f.X - f.TrailX) * trailFollow;
                f.TrailY += (f.Y - f.TrailY) * trailFollow;

                float layerScale = f.Layer == 0 ? 0.58f : (f.Layer == 1 ? 0.92f : 1.22f);

                // 2D travelling wind eddy wave makes snow swirl across different regions dynamically
                float spatialEddyX = (float)(Math.Sin(f.Y * 0.0042 - _time * 1.15 + f.X * 0.0011) * Math.Cos(f.X * 0.0028 + _time * 0.72));
                float spatialEddyY = (float)(Math.Sin(f.X * 0.0055 + _time * 1.4) * Math.Cos(f.Y * 0.0048 - _time * 0.85));

                float sway = (float)(Math.Sin(_time * f.Freq + f.Phase) * f.SwayAmp
                           + Math.Cos(_time * f.Freq2 + f.Phase2) * (f.SwayAmp * 0.48f * turb));

                float vx = _currentWind * layerScale
                         + spatialEddyX * 26f * turb * layerScale
                         + f.VxDrift
                         + sway
                         + f.MouseVx;

                float vy = f.BaseVy * speedMul * (1f + (0.24f * (float)Math.Sin(_time * f.Freq2 + f.Phase2) + 0.18f * spatialEddyY) * turb);
                if (vy < f.BaseVy * speedMul * 0.35f) vy = f.BaseVy * speedMul * 0.35f;
                vy += f.MouseVy;

                // Lively cursor vortex / snow wake
                if (hasCursor && curX >= mb.Left && curX <= mb.Right && curY >= mb.Top && curY <= mb.Bottom)
                {
                    float dx = f.X - curX;
                    float dy = f.Y - curY;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > 9f && d2 < 12100f) // 110px radius
                    {
                        float dist = (float)Math.Sqrt(d2);
                        float factor = 1f - dist / 110f;
                        float invD = 1f / dist;
                        // Radial push + tangential vortex swirl + cursor velocity wake
                        f.MouseVx += ((dx * invD * 85f - dy * invD * 65f) * factor + _cursorVx * factor * 0.35f) * dt * 3.2f;
                        f.MouseVy += ((dy * invD * 55f + dx * invD * 45f) * factor + _cursorVy * factor * 0.25f - 28f * factor) * dt * 3.2f;
                    }
                }

                f.MouseVx *= mouseDecay;
                f.MouseVy *= mouseDecay;

                f.X += vx * dt;
                f.Y += vy * dt;

                if (f.IsCrystal)
                {
                    f.Angle += (f.SpinSpeed + spatialEddyX * 1.1f * turb) * dt;
                    // Subtle sparkle shimmer as crystal rotates
                    float shimmer = 0.88f + 0.12f * (float)Math.Sin(_time * 4.2f + f.Phase);
                    f.Alpha = (byte)Math.Min(255, (int)(f.BaseAlpha * shimmer));
                }
                else
                {
                    f.Alpha = f.BaseAlpha;
                }

                if (f.X < mb.Left - 12)
                {
                    f.X += mb.Width + 24;
                    f.PrevX = f.X;
                    f.TrailX = f.X;
                }
                else if (f.X > mb.Right + 12)
                {
                    f.X -= mb.Width + 24;
                    f.PrevX = f.X;
                    f.TrailX = f.X;
                }

                bool settled = false;
                if (f.Layer > 0 && vy > 4f && f.Y >= f.IgnoreLedgeUntilY)
                {
                    List<SurfaceState> list = _surfacesByMonitor[m];
                    for (int sIdx = 0; sIdx < list.Count; sIdx++)
                    {
                        SurfaceState s = list[sIdx];
                        if (s.BeingDragged) continue;
                        if (f.X < s.Left || f.X >= s.Right) continue;
                        if (f.PrevY > s.Top + 3f || f.Y < s.Top - _settings.MaxTaskbarPileHeight - 4) continue;

                        int col = (int)((f.X - s.Left) / SurfaceState.StepPx);
                        if (col < 0 || col >= s.ColumnCount || !s.VisibleMask[col]) continue;

                        float surfaceY = s.Top - s.Columns[col];
                        if (f.PrevY <= surfaceY + 3.5f && f.Y >= surfaceY - 0.5f)
                        {
                            float localMax = ComputeLocalCap(s, col);
                            if (s.Columns[col] < localMax)
                            {
                                float deposit = f.Layer == 2 ? 5.4f : 3.6f;
                                DepositSnow(s, col, deposit, localMax);
                                settled = true;
                                break;
                            }
                            else
                            {
                                int dir = _currentWind >= 0 ? 1 : -1;
                                bool slid = false;
                                for (int step = 1; step <= 3; step++)
                                {
                                    int nc = col + dir * step;
                                    if (nc >= 0 && nc < s.ColumnCount && s.VisibleMask[nc])
                                    {
                                        float nCap = ComputeLocalCap(s, nc);
                                        if (s.Columns[nc] + 0.5f < nCap)
                                        {
                                            DepositSnow(s, nc, 1.4f, nCap);
                                            slid = true;
                                            settled = true;
                                            break;
                                        }
                                    }
                                }
                                if (!slid)
                                    f.IgnoreLedgeUntilY = s.Top + 8f;
                                break;
                            }
                        }
                    }
                }

                if (settled || f.Y > mb.Bottom + 14)
                {
                    _flakes[i] = CreateFlake(m, mb, randomY: false);
                }
                else
                {
                    _flakes[i] = f;
                }
            }
        }

        private float ComputeLocalCap(SurfaceState s, int col)
        {
            int maxH = s.IsTaskbar ? _settings.MaxTaskbarPileHeight : _settings.MaxWindowPileHeight;

            int distEdge = 20;
            for (int i = 0; i < s.VisibleSpans.Count; i++)
            {
                LedgeSpan span = s.VisibleSpans[i];
                int c1 = (span.X1 - s.Left) / SurfaceState.StepPx;
                int c2 = (span.X2 - s.Left) / SurfaceState.StepPx;
                if (col >= c1 && col <= c2)
                {
                    distEdge = Math.Min(col - c1, c2 - col);
                    break;
                }
            }

            float edgeFactor = distEdge >= 6 ? 1f : (0.18f + 0.82f * (distEdge / 6f));
            float wave = 0.86f + 0.14f * (float)Math.Sin(col * 0.13 + (s.Key & 0xFF) * 0.31);
            return maxH * edgeFactor * wave;
        }

        private static void DepositSnow(SurfaceState s, int col, float amount, float localCap)
        {
            float[] weights = { 0.09f, 0.22f, 0.38f, 0.22f, 0.09f };
            for (int k = -2; k <= 2; k++)
            {
                int tc = col + k;
                if (tc >= 0 && tc < s.ColumnCount && s.VisibleMask[tc])
                    s.Columns[tc] = Math.Min(localCap, s.Columns[tc] + amount * weights[k + 2]);
            }

            for (int pass = 0; pass < 3; pass++)
            {
                int start = Math.Max(1, col - 5);
                int end = Math.Min(s.ColumnCount - 2, col + 5);
                for (int c = start; c <= end; c++)
                {
                    if (!s.VisibleMask[c]) continue;
                    float h = s.Columns[c];
                    if (s.VisibleMask[c - 1] && h - s.Columns[c - 1] > 0.85f)
                    {
                        float shift = (h - s.Columns[c - 1] - 0.85f) * 0.36f;
                        s.Columns[c] -= shift;
                        s.Columns[c - 1] += shift;
                    }
                    if (s.VisibleMask[c + 1] && h - s.Columns[c + 1] > 0.85f)
                    {
                        float shift = (h - s.Columns[c + 1] - 0.85f) * 0.36f;
                        s.Columns[c] -= shift;
                        s.Columns[c + 1] += shift;
                    }
                }
            }
        }

        private void StepDebris(float dt)
        {
            int activeCount = 0;
            for (int i = 0; i < Debris.Length; i++)
            {
                DebrisParticle p = Debris[i];
                if (!p.Active) continue;

                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    p.Active = false;
                    Debris[i] = p;
                    continue;
                }

                Rectangle mb = _monitors[p.MonitorIndex];
                float prevY = p.Y;
                p.Vy += 560f * dt;
                p.Vx += _currentWind * 0.45f * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Angle += p.AngularVel * dt;

                if (p.Vy > 0f && p.Y >= p.IgnoreLedgeUntilY)
                {
                    List<SurfaceState> list = _surfacesByMonitor[p.MonitorIndex];
                    for (int sIdx = 0; sIdx < list.Count; sIdx++)
                    {
                        SurfaceState s = list[sIdx];
                        if (p.X < s.Left || p.X >= s.Right) continue;
                        int col = (int)((p.X - s.Left) / SurfaceState.StepPx);
                        if (col < 0 || col >= s.ColumnCount || !s.VisibleMask[col]) continue;

                        float surfaceY = s.Top - s.Columns[col];
                        if (prevY <= surfaceY + 4f && p.Y >= surfaceY - p.Size * 0.35f)
                        {
                            if (p.Kind == DebrisKind.SnowChunk && p.BouncesLeft == 0)
                            {
                                float cap = ComputeLocalCap(s, col);
                                if (s.Columns[col] < cap)
                                    DepositSnow(s, col, Math.Min(2.2f, p.Size * 0.45f), cap);
                                p.Active = false;
                                break;
                            }
                            else if (p.BouncesLeft > 0)
                            {
                                p.Y = surfaceY - p.Size * 0.35f;
                                p.Vy = -p.Vy * 0.34f;
                                p.Vx *= 0.62f;
                                p.AngularVel *= 0.45f;
                                p.BouncesLeft--;
                                if (p.Kind == DebrisKind.SnowChunk)
                                {
                                    p.Size *= 0.72f;
                                    float cap = ComputeLocalCap(s, col);
                                    if (s.Columns[col] < cap)
                                        DepositSnow(s, col, 1.4f, cap);
                                }
                                break;
                            }
                        }
                    }
                }

                if (p.Y > mb.Bottom + 30)
                    p.Active = false;

                if (p.Active)
                    activeCount++;

                Debris[i] = p;
            }
            ActiveDebrisCount = activeCount;
        }

        public Snowflake[] GetFlakesUnsafe(out int count)
        {
            count = _activeFlakeCount;
            return _flakes;
        }
    }
}
