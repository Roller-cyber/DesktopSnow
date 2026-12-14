using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal unsafe sealed class OverlayWindow : Form
    {
        private struct DirtyRect
        {
            public int X1;
            public int Y1;
            public int X2;
            public int Y2;
        }

        private DirtyRect[] _dirtyRects = new DirtyRect[16384];
        private int _dirtyCount;
        private bool _dirtyOverflow;
        private bool _clearedWhilePaused;

        public readonly int MonitorIndex;
        public readonly Rectangle MonitorBounds;

        private readonly int _width;
        private readonly int _height;
        private IntPtr _memDc;
        private IntPtr _dibBitmap;
        private IntPtr _oldBitmap;
        private IntPtr _dibBits;

        public OverlayWindow(int monitorIndex, Rectangle bounds)
        {
            MonitorIndex = monitorIndex;
            MonitorBounds = bounds;
            _width = bounds.Width;
            _height = bounds.Height;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;

            InitDib();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style = NativeMethods.WS_POPUP;
                cp.ExStyle =
                    NativeMethods.WS_EX_LAYERED |
                    NativeMethods.WS_EX_TRANSPARENT |
                    NativeMethods.WS_EX_TOPMOST |
                    NativeMethods.WS_EX_TOOLWINDOW |
                    NativeMethods.WS_EX_NOACTIVATE;
                cp.X = MonitorBounds.Left;
                cp.Y = MonitorBounds.Top;
                cp.Width = _width;
                cp.Height = _height;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_NCHITTEST)
            {
                m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                return;
            }
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        private void InitDib()
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            _memDc = NativeMethods.CreateCompatibleDC(screenDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);

            var bmi = new NativeMethods.BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = _width;
            bmi.bmiHeader.biHeight = -_height; // Top-down DIB
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0; // BI_RGB
            bmi.bmiColors = new uint[1];

            _dibBitmap = NativeMethods.CreateDIBSection(_memDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
            _oldBitmap = NativeMethods.SelectObject(_memDc, _dibBitmap);
            ClearAllPixels();
        }

        public void EnsureTopMost()
        {
            if (!IsDisposed && IsHandleCreated)
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }

        public void RenderBlank()
        {
            if (_clearedWhilePaused) return;
            ClearPreviousDirtyOrAll();
            PresentLayered();
            _clearedWhilePaused = true;
        }

        public void Render(SnowSimulation sim, bool motionTrails = true, int memoryBudgetMb = 128)
        {
            Render(sim, null, 0f, memoryBudgetMb, renderSnow: true, cursorTrail: null);
        }

        public void Render(SnowSimulation sim, SnowSettings settings, float garlandTimeSec, bool renderSnow = true, CursorTrailEngine cursorTrail = null)
        {
            int memMb = settings != null ? settings.MemoryBudgetMb : 128;
            Render(sim, settings, garlandTimeSec, memMb, renderSnow, cursorTrail);
        }

        private void Render(SnowSimulation sim, SnowSettings settings, float garlandTimeSec, int memoryBudgetMb, bool renderSnow, CursorTrailEngine cursorTrail)
        {
            if (IsDisposed || !IsHandleCreated || _dibBits == IntPtr.Zero) return;
            _clearedWhilePaused = false;

            EnsureDirtyCapacity(memoryBudgetMb);
            ClearPreviousDirtyOrAll();

            uint* dstBase = (uint*)_dibBits.ToPointer();
            int ox = MonitorBounds.Left;
            int oy = MonitorBounds.Top;

            // 0. Draw festive garland along top edge of monitor before flakes so snow glides gently over glow
            if (settings != null && settings.GarlandEnabled)
            {
                GarlandRenderer.RenderMonitorGarland(
                    MonitorIndex,
                    dstBase,
                    _width,
                    _height,
                    settings,
                    garlandTimeSec,
                    PushDirtyRect);
            }

            if (renderSnow && sim != null)
            {
                // 1. Draw snowdrifts settled on window ledges & taskbar
                IList<SurfaceState> surfaces = sim.GetMonitorSurfaces(MonitorIndex);
                for (int i = 0; i < surfaces.Count; i++)
                {
                    DrawSurfaceDrift(dstBase, ox, oy, surfaces[i]);
                }

                // 2. Draw falling snowflakes (3 layers) cleanly without trailing smudges
                int flakeCount;
                Snowflake[] flakes = sim.GetFlakesUnsafe(out flakeCount);
                for (int i = 0; i < flakeCount; i++)
                {
                    if (flakes[i].MonitorIndex != MonitorIndex) continue;
                    Snowflake f = flakes[i];
                    SnowflakeSprite sp = f.IsCrystal
                        ? SpriteCache.GetCrystal(f.Angle)
                        : SpriteCache.GetRadial(f.SpriteIndex);
                    int half = sp.Size >> 1;

                    int lx = (int)Math.Round(f.X) - ox - half;
                    int ly = (int)Math.Round(f.Y) - oy - half;
                    BlitSprite(dstBase, lx, ly, sp, f.Alpha);
                }

                // 3. Draw crumbling snowman / shed debris if active on this monitor
                if (sim.ActiveDebrisCount > 0)
                {
                    DrawDebris(sim.Debris, ox, oy);
                }
            }

            if (cursorTrail != null && settings != null && settings.CursorTrailEnabled && cursorTrail.ActiveCount > 0)
            {
                DrawCursorTrail(dstBase, ox, oy, cursorTrail);
            }

            PresentLayered();
        }

        private void DrawCursorTrail(uint* dstBase, int ox, int oy, CursorTrailEngine trail)
        {
            TrailParticle[] items = trail.Particles;

            // Pass 1: Garland wire connecting linked bulbs along cursor path
            for (int i = 0; i < items.Length; i++)
            {
                if (!items[i].Active || items[i].MonitorIndex != MonitorIndex || !items[i].HasWirePrev) continue;
                int prevSlot = items[i].WirePrevSlot;
                if (prevSlot < 0 || prevSlot >= items.Length) continue;
                if (!items[prevSlot].Active || items[prevSlot].EmitId != items[i].WirePrevEmitId) continue;

                byte alpha = Math.Min(items[i].Alpha, items[prevSlot].Alpha);
                if (alpha < 12) continue;
                byte wa = (byte)(alpha * 200 / 255);
                uint wCol = Premul(wa, 34, 96, 56);
                DrawWireSegment(
                    dstBase,
                    (int)Math.Round(items[prevSlot].X) - ox,
                    (int)Math.Round(items[prevSlot].Y) - oy,
                    (int)Math.Round(items[i].X) - ox,
                    (int)Math.Round(items[i].Y) - oy,
                    wCol);
            }

            // Pass 2: Trail stamps
            for (int i = 0; i < items.Length; i++)
            {
                if (!items[i].Active || items[i].MonitorIndex != MonitorIndex || items[i].Alpha == 0) continue;
                SnowflakeSprite sp = TrailSpriteCache.GetSprite(items[i].Kind, items[i].Variant);
                int half = sp.Size >> 1;
                int lx = (int)Math.Round(items[i].X) - ox - half;
                int ly = (int)Math.Round(items[i].Y) - oy - half;
                BlitSprite(dstBase, lx, ly, sp, items[i].Alpha);
            }
        }

        private void DrawWireSegment(uint* dstBase, int x0, int y0, int x1, int y1, uint color)
        {
            int minX = Math.Max(0, Math.Min(x0, x1) - 2);
            int minY = Math.Max(0, Math.Min(y0, y1) - 2);
            int maxX = Math.Min(_width, Math.Max(x0, x1) + 3);
            int maxY = Math.Min(_height, Math.Max(y0, y1) + 3);
            if (maxX <= minX || maxY <= minY) return;
            PushDirtyRect(minX, minY, maxX, maxY);

            int dx = x1 - x0;
            int dy = y1 - y0;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (steps <= 0) return;

            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                int px = x0 + (int)Math.Round(dx * t);
                int py = y0 + (int)Math.Round(dy * t);
                for (int oy = 0; oy <= 1; oy++)
                {
                    int y = py + oy;
                    if (y < 0 || y >= _height) continue;
                    for (int ox = 0; ox <= 1; ox++)
                    {
                        int x = px + ox;
                        if (x < 0 || x >= _width) continue;
                        BlendPixel(dstBase + y * _width + x, color);
                    }
                }
            }
        }

        private void EnsureDirtyCapacity(int memoryBudgetMb)
        {
            int targetCap = memoryBudgetMb >= 512 ? 65536 : (memoryBudgetMb >= 256 ? 32768 : (memoryBudgetMb >= 128 ? 16384 : 4096));
            if (_dirtyRects.Length != targetCap)
            {
                ClearPreviousDirtyOrAll();
                _dirtyRects = new DirtyRect[targetCap];
            }
        }

        private void DrawSurfaceDrift(uint* dstBase, int ox, int oy, SurfaceState s)
        {
            if (s.Columns == null || s.VisibleSpans.Count == 0) return;

            int localTop = s.Top - oy;
            if (localTop < 0 || localTop >= _height + 4) return;

            for (int spIdx = 0; spIdx < s.VisibleSpans.Count; spIdx++)
            {
                LedgeSpan span = s.VisibleSpans[spIdx];
                int xStart = Math.Max(0, span.X1 - ox);
                int xEnd = Math.Min(_width - 1, span.X2 - ox);
                if (xEnd <= xStart) continue;

                float maxLocalH = 0f;
                int cStart = Math.Max(0, (span.X1 - s.Left) / SurfaceState.StepPx);
                int cEnd = Math.Min(s.ColumnCount - 1, (span.X2 - s.Left) / SurfaceState.StepPx);
                for (int c = cStart; c <= cEnd; c++)
                {
                    if (s.Columns[c] > maxLocalH) maxLocalH = s.Columns[c];
                }
                if (maxLocalH < 0.35f) continue;

                int dirtyTop = Math.Max(0, localTop - (int)Math.Ceiling(maxLocalH) - 3);
                int dirtyBottom = Math.Min(_height, localTop + 2);
                PushDirtyRect(xStart, dirtyTop, xEnd + 1, dirtyBottom);

                for (int lx = xStart; lx <= xEnd; lx++)
                {
                    float wx = lx + ox;
                    float fcol = (wx - s.Left) / SurfaceState.StepPx;
                    int c0 = (int)fcol;
                    if (c0 < 0) c0 = 0;
                    if (c0 >= s.ColumnCount) c0 = s.ColumnCount - 1;
                    int c1 = Math.Min(s.ColumnCount - 1, c0 + 1);
                    float frac = fcol - c0;
                    if (frac < 0f) frac = 0f;
                    if (frac > 1f) frac = 1f;

                    float h = s.Columns[c0] * (1f - frac) + s.Columns[c1] * frac;
                    if (h < 0.35f) continue;

                    float topYf = localTop - h;
                    int yTop = (int)Math.Floor(topYf);
                    float subCov = 1f - (topYf - yTop); // 0..1 coverage of top pixel
                    int yBase = Math.Min(_height - 1, localTop);

                    // Top anti-aliased icy rim pixel (keeps snow readable on bright white windows too!)
                    if (yTop >= 0 && yTop < _height)
                    {
                        byte a = (byte)(Math.Min(230, (int)(subCov * 210f)));
                        uint crestPx = Premul(a, 162, 190, 220);
                        BlendPixel(dstBase + yTop * _width + lx, crestPx);
                    }

                    // Smooth snow body down to window top border
                    for (int ly = Math.Max(0, yTop + 1); ly <= yBase; ly++)
                    {
                        float distFromTop = ly - topYf;
                        float distFromBase = localTop - ly;
                        uint px;
                        if (distFromTop < 1.35f)
                        {
                            // Subtle icy upper outline transition into pure snow highlight
                            px = Premul(246, 232, 242, 252);
                        }
                        else if (distFromBase <= 0.8f && h >= 3.2f)
                        {
                            // Delicate cool contact shadow where thicker snow meets window edge
                            px = Premul(242, 214, 228, 244);
                        }
                        else
                        {
                            // Pure crisp snow interior
                            px = Premul(252, 254, 255, 255);
                        }
                        dstBase[ly * _width + lx] = px;
                    }
                }
            }
        }

        private void DrawDebris(DebrisParticle[] debris, int ox, int oy)
        {
            bool anyOnMonitor = false;
            int minX = _width, minY = _height, maxX = 0, maxY = 0;

            for (int i = 0; i < debris.Length; i++)
            {
                if (!debris[i].Active || debris[i].MonitorIndex != MonitorIndex) continue;
                anyOnMonitor = true;
                int lx = (int)debris[i].X - ox;
                int ly = (int)debris[i].Y - oy;
                int pad = (int)Math.Ceiling(debris[i].Size) + 8;
                if (lx - pad < minX) minX = lx - pad;
                if (ly - pad < minY) minY = ly - pad;
                if (lx + pad > maxX) maxX = lx + pad;
                if (ly + pad > maxY) maxY = ly + pad;
            }

            if (!anyOnMonitor) return;

            minX = Math.Max(0, minX);
            minY = Math.Max(0, minY);
            maxX = Math.Min(_width, maxX);
            maxY = Math.Min(_height, maxY);
            if (maxX <= minX || maxY <= minY) return;

            PushDirtyRect(minX, minY, maxX, maxY);

            using (var bmp = new Bitmap(_width, _height, _width * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clip = new Region(new Rectangle(minX, minY, maxX - minX, maxY - minY));

                for (int i = 0; i < debris.Length; i++)
                {
                    DebrisParticle p = debris[i];
                    if (!p.Active || p.MonitorIndex != MonitorIndex) continue;

                    float lifeRatio = p.Life / p.MaxLife;
                    float fade = lifeRatio < 0.65f ? 1f : Math.Max(0f, (1f - lifeRatio) / 0.35f);
                    int alpha = Math.Max(0, Math.Min(255, (int)(fade * 255f)));
                    if (alpha < 4) continue;

                    float lx = p.X - ox;
                    float ly = p.Y - oy;

                    GraphicsState st = g.Save();
                    g.TranslateTransform(lx, ly);
                    g.RotateTransform(p.Angle * 57.29578f);

                    Color main = Color.FromArgb(alpha, Color.FromArgb(p.ColorArgb));
                    Color acc = Color.FromArgb(alpha, Color.FromArgb(p.AccentArgb));

                    switch (p.Kind)
                    {
                        case DebrisKind.SnowChunk:
                            {
                                float r = p.Size;
                                using (var brush = new SolidBrush(main))
                                using (var pen = new Pen(acc, Math.Max(1f, r * 0.16f)))
                                {
                                    g.FillEllipse(brush, -r, -r, r * 2f, r * 2f);
                                    if (r >= 3.2f)
                                        g.DrawEllipse(pen, -r, -r, r * 2f, r * 2f);
                                }
                            }
                            break;

                        case DebrisKind.Carrot:
                            {
                                float len = p.Size;
                                PointF[] pts =
                                {
                                    new PointF(-len * 0.4f, -3.2f),
                                    new PointF(len * 0.8f, 0f),
                                    new PointF(-len * 0.4f, 3.2f)
                                };
                                using (var b = new SolidBrush(main))
                                using (var pen = new Pen(acc, 1f))
                                {
                                    g.FillPolygon(b, pts);
                                    g.DrawPolygon(pen, pts);
                                }
                            }
                            break;

                        case DebrisKind.TopHat:
                            {
                                using (var brim = new SolidBrush(main))
                                using (var ribbon = new SolidBrush(acc))
                                {
                                    g.FillRectangle(brim, -12f, 2f, 24f, 4f);
                                    g.FillRectangle(brim, -8f, -12f, 16f, 15f);
                                    g.FillRectangle(ribbon, -8f, -1f, 16f, 3.2f);
                                }
                            }
                            break;

                        case DebrisKind.Beanie:
                            {
                                using (var knit = new SolidBrush(main))
                                using (var stripe = new SolidBrush(acc))
                                using (var pom = new SolidBrush(Color.FromArgb(alpha, 250, 252, 255)))
                                {
                                    g.FillPie(knit, -10f, -8f, 20f, 18f, 180f, 180f);
                                    g.FillRectangle(stripe, -10.5f, -1f, 21f, 4.5f);
                                    g.FillEllipse(pom, -3.5f, -13f, 7f, 7f);
                                }
                            }
                            break;

                        case DebrisKind.ScarfPiece:
                            {
                                using (var b = new SolidBrush(main))
                                using (var s = new SolidBrush(acc))
                                {
                                    g.FillRoundedRectangleCompatible(b, -8f, -3f, 16f, 6f);
                                    g.FillRectangle(s, -2f, -3f, 3f, 6f);
                                }
                            }
                            break;

                        case DebrisKind.Coal:
                            {
                                float r = p.Size;
                                using (var b = new SolidBrush(main))
                                    g.FillEllipse(b, -r, -r, r * 2f, r * 2f);
                            }
                            break;

                        case DebrisKind.Twig:
                            {
                                using (var pen = new Pen(main, 2.2f))
                                {
                                    pen.StartCap = LineCap.Round;
                                    pen.EndCap = LineCap.Round;
                                    g.DrawLine(pen, -8f, 0f, 8f, 0f);
                                    g.DrawLine(pen, 2f, 0f, 7f, -4.5f);
                                }
                            }
                            break;
                    }

                    g.Restore(st);
                }
            }
        }

        private void BlitSprite(uint* dstBase, int x0, int y0, SnowflakeSprite sp, byte flakeAlpha)
        {
            int sz = sp.Size;
            int xStart = x0 < 0 ? -x0 : 0;
            int yStart = y0 < 0 ? -y0 : 0;
            int xEnd = x0 + sz > _width ? _width - x0 : sz;
            int yEnd = y0 + sz > _height ? _height - y0 : sz;
            if (xStart >= xEnd || yStart >= yEnd) return;

            PushDirtyRect(x0 + xStart, y0 + yStart, x0 + xEnd, y0 + yEnd);

            uint[] pixels = sp.Pixels;
            uint alphaMul = (uint)flakeAlpha + 1u;

            for (int sy = yStart; sy < yEnd; sy++)
            {
                uint* row = dstBase + (y0 + sy) * _width + x0;
                int srcRow = sy * sz;
                for (int sx = xStart; sx < xEnd; sx++)
                {
                    uint spx = pixels[srcRow + sx];
                    if (spx == 0u) continue;

                    uint sa = ((spx >> 24) * alphaMul) >> 8;
                    if (sa == 0u) continue;

                    uint sr = (((spx >> 16) & 0xFFu) * alphaMul) >> 8;
                    uint sg = (((spx >> 8) & 0xFFu) * alphaMul) >> 8;
                    uint sb = ((spx & 0xFFu) * alphaMul) >> 8;

                    uint src = (sa << 24) | (sr << 16) | (sg << 8) | sb;
                    uint* dp = row + sx;
                    uint dst = *dp;
                    if (dst == 0u)
                    {
                        *dp = src;
                    }
                    else
                    {
                        uint inv = 256u - sa;
                        uint oa = sa + (((dst >> 24) * inv) >> 8);
                        uint or_ = sr + ((((dst >> 16) & 0xFFu) * inv) >> 8);
                        uint og = sg + ((((dst >> 8) & 0xFFu) * inv) >> 8);
                        uint ob = sb + (((dst & 0xFFu) * inv) >> 8);
                        if (oa > 255u) oa = 255u;
                        if (or_ > oa) or_ = oa;
                        if (og > oa) og = oa;
                        if (ob > oa) ob = oa;
                        *dp = (oa << 24) | (or_ << 16) | (og << 8) | ob;
                    }
                }
            }
        }

        private static void BlendPixel(uint* dp, uint src)
        {
            uint dst = *dp;
            if (dst == 0u)
            {
                *dp = src;
                return;
            }
            uint sa = src >> 24;
            if (sa == 0u) return;
            uint inv = 256u - sa;
            uint oa = sa + (((dst >> 24) * inv) >> 8);
            uint or_ = ((src >> 16) & 0xFFu) + ((((dst >> 16) & 0xFFu) * inv) >> 8);
            uint og = ((src >> 8) & 0xFFu) + ((((dst >> 8) & 0xFFu) * inv) >> 8);
            uint ob = (src & 0xFFu) + (((dst & 0xFFu) * inv) >> 8);
            if (oa > 255u) oa = 255u;
            if (or_ > oa) or_ = oa;
            if (og > oa) og = oa;
            if (ob > oa) ob = oa;
            *dp = (oa << 24) | (or_ << 16) | (og << 8) | ob;
        }

        private static uint Premul(byte a, byte r, byte g, byte b)
        {
            uint alphaMul = (uint)a + 1u;
            uint pr = (r * alphaMul) >> 8;
            uint pg = (g * alphaMul) >> 8;
            uint pb = (b * alphaMul) >> 8;
            return ((uint)a << 24) | (pr << 16) | (pg << 8) | pb;
        }

        private void PushDirtyRect(int x1, int y1, int x2, int y2)
        {
            if (_dirtyOverflow) return;
            if (_dirtyCount >= _dirtyRects.Length)
            {
                _dirtyOverflow = true;
                return;
            }
            _dirtyRects[_dirtyCount++] = new DirtyRect
            {
                X1 = x1 < 0 ? 0 : x1,
                Y1 = y1 < 0 ? 0 : y1,
                X2 = x2 > _width ? _width : x2,
                Y2 = y2 > _height ? _height : y2
            };
        }

        private void ClearPreviousDirtyOrAll()
        {
            if (_dirtyOverflow)
            {
                ClearAllPixels();
                _dirtyOverflow = false;
                _dirtyCount = 0;
                return;
            }

            uint* basePtr = (uint*)_dibBits.ToPointer();
            for (int i = 0; i < _dirtyCount; i++)
            {
                DirtyRect r = _dirtyRects[i];
                int len = r.X2 - r.X1;
                if (len <= 0) continue;
                for (int y = r.Y1; y < r.Y2; y++)
                {
                    uint* row = basePtr + y * _width + r.X1;
                    for (int x = 0; x < len; x++)
                        row[x] = 0u;
                }
            }
            _dirtyCount = 0;
        }

        private void ClearAllPixels()
        {
            if (_dibBits == IntPtr.Zero) return;
            ulong* ptr = (ulong*)_dibBits.ToPointer();
            int totalBytes = _width * _height * 4;
            int qwords = totalBytes >> 3;
            for (int i = 0; i < qwords; i++)
                ptr[i] = 0UL;
            if ((totalBytes & 4) != 0)
                ((uint*)ptr)[qwords * 2] = 0u;
        }

        private void PresentLayered()
        {
            var ptDst = new NativeMethods.POINT(MonitorBounds.Left, MonitorBounds.Top);
            var size = new NativeMethods.SIZE(_width, _height);
            var ptSrc = new NativeMethods.POINT(0, 0);
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };

            NativeMethods.UpdateLayeredWindow(
                Handle,
                IntPtr.Zero,
                ref ptDst,
                ref size,
                _memDc,
                ref ptSrc,
                0,
                ref blend,
                NativeMethods.ULW_ALPHA);
        }

        protected override void Dispose(bool disposing)
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero)
                    NativeMethods.SelectObject(_memDc, _oldBitmap);
                if (_dibBitmap != IntPtr.Zero)
                    NativeMethods.DeleteObject(_dibBitmap);
                NativeMethods.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
                _dibBitmap = IntPtr.Zero;
                _oldBitmap = IntPtr.Zero;
                _dibBits = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }
    }

    internal static class GraphicsExt
    {
        public static void FillRoundedRectangleCompatible(this Graphics g, Brush brush, float x, float y, float w, float h)
        {
            float r = Math.Min(w, h) * 0.4f;
            using (var path = new GraphicsPath())
            {
                path.AddArc(x, y, r, r, 180, 90);
                path.AddArc(x + w - r, y, r, r, 270, 90);
                path.AddArc(x + w - r, y + h - r, r, r, 0, 90);
                path.AddArc(x, y + h - r, r, r, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }
    }
}
