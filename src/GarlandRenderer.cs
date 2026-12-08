using System;
using System.Collections.Generic;

namespace DesktopSnow
{
    internal sealed class GarlandLayout
    {
        public int MonitorWidth;
        public int MonitorHeight;
        public int ReferenceWidth;
        public int ReferenceHeight;
        public float Scale;
        public int BandHeight;
        public float[] BulbX;
        public float[] BulbY;
    }

    internal sealed class GarlandSpriteSet
    {
        public int HaloSize;
        public int BulbSize;
        public uint[][] HaloSprites;
        public uint[][] BulbSprites;
    }

    internal static class GarlandRenderer
    {
        private struct CordPixel
        {
            public int Offset;
            public uint Color;
        }

        private sealed class CachedMonitorCord
        {
            public GarlandLayout Layout;
            public CordPixel[] CordPixels;
        }

        private static readonly object _cacheSync = new object();
        private static int _spriteColorMode = -1;
        private static int _spriteCustomArgb;
        private static float _spriteScale = -1f;
        private static GarlandSpriteSet _sprites;

        private static readonly Dictionary<int, CachedMonitorCord> _cordCache = new Dictionary<int, CachedMonitorCord>();

        // 4-bulb festive palettes: Classic multicolor, Warm white, Cool ice, Neon party
        private static readonly uint[][] Palettes =
        {
            new[] { 0xFFFF3B30u, 0xFFFFB820u, 0xFF28D458u, 0xFF3A8EFFu },
            new[] { 0xFFFFD27Au, 0xFFFFE5ADu, 0xFFFFC058u, 0xFFFFEEB8u },
            new[] { 0xFF72D2FFu, 0xFFFFFFFFu, 0xFF56A4FFu, 0xFFB8EAFFu },
            new[] { 0xFFFF46B8u, 0xFF36ECFFu, 0xFF9EFF3Cu, 0xFFFFD23Cu }
        };

        public static GarlandLayout ComputeLayout(int monitorWidthPx, int monitorHeightPx, SnowSettings settings)
        {
            int mw = Math.Max(320, monitorWidthPx);
            int mh = Math.Max(240, monitorHeightPx);
            bool autoRes = settings == null || settings.GarlandAutoResolution;

            int refW = autoRes ? mw : ClampInt(settings.GarlandTargetWidth, 640, 7680);
            int refH = autoRes ? mh : ClampInt(settings.GarlandTargetHeight, 480, 4320);

            float scale;
            if (autoRes)
            {
                scale = ClampFloat(mw / 1920f, 0.72f, 2.25f);
            }
            else
            {
                float wScale = mw / (float)refW;
                double aspect = (refH / (double)refW) / 0.5625;
                float hFactor = ClampFloat((float)Math.Sqrt(Math.Max(0.25, aspect)), 0.80f, 1.25f);
                scale = ClampFloat(wScale * hFactor, 0.45f, 2.50f);
            }

            float spacing = ClampFloat(72f * scale, 26f, 185f);
            int archCount = Math.Max(2, Math.Min(24, (int)Math.Round(mw / (spacing * 4f))));
            int bulbCount = archCount * 4;
            float stepX = mw / (float)bulbCount;

            int bulbsPerArch = 4;
            float archWidth = stepX * bulbsPerArch;
            float maxSag = ClampFloat(14f * scale, 6f, 34f);
            float socketDrop = ClampFloat(10.5f * scale, 5f, 24f);
            int haloPad = (int)Math.Ceiling(27f * scale);
            int bandH = Math.Min(mh, Math.Max(28, (int)Math.Ceiling(2f * scale + maxSag + socketDrop + haloPad + 4f)));

            var bx = new float[bulbCount];
            var by = new float[bulbCount];
            for (int i = 0; i < bulbCount; i++)
            {
                float x = (i + 0.5f) * stepX;
                float u = (x % archWidth) / archWidth;
                float wireY = 2.0f * scale + maxSag * (float)Math.Sin(u * Math.PI);
                bx[i] = x;
                by[i] = wireY + socketDrop;
            }

            return new GarlandLayout
            {
                MonitorWidth = mw,
                MonitorHeight = mh,
                ReferenceWidth = refW,
                ReferenceHeight = refH,
                Scale = scale,
                BandHeight = bandH,
                BulbX = bx,
                BulbY = by
            };
        }

        public static unsafe void RenderMonitorGarland(
            int monitorIndex,
            uint* dstBase,
            int widthPx,
            int heightPx,
            SnowSettings settings,
            float animTimeSec,
            Action<int, int, int, int> pushDirtyRect)
        {
            if (settings == null || !settings.GarlandEnabled || dstBase == null || widthPx <= 0 || heightPx <= 0)
                return;

            CachedMonitorCord cached = GetOrBuildMonitorCord(monitorIndex, widthPx, heightPx, settings);
            GarlandLayout layout = cached.Layout;
            int bandH = Math.Min(heightPx, layout.BandHeight);
            if (bandH <= 0) return;

            pushDirtyRect(0, 0, widthPx, bandH);

            // 1. Fast sparse copy of festoon wire + dark sockets
            CordPixel[] cord = cached.CordPixels;
            for (int i = 0; i < cord.Length; i++)
            {
                dstBase[cord[i].Offset] = cord[i].Color;
            }

            // 2. Render halos and glossy bulbs using cached sprites
            GarlandSpriteSet sprites = GetOrBuildSprites(settings.GarlandColorMode, settings.GarlandCustomColorArgb, layout.Scale);
            float masterBright = ClampFloat(settings.GarlandBrightnessPercent / 100f, 0.30f, 1.0f);
            int effect = settings.GarlandEffectMode;
            int count = layout.BulbX.Length;
            int haloHalf = sprites.HaloSize >> 1;
            int bulbHalf = sprites.BulbSize >> 1;

            for (int i = 0; i < count; i++)
            {
                float level = ComputeBulbBrightness(i, count, effect, animTimeSec);
                float glowStrength = level * masterBright;
                int paletteIdx = i & 3;

                int cx = (int)Math.Round(layout.BulbX[i]);
                int cy = (int)Math.Round(layout.BulbY[i]);

                int haloAlpha = (int)Math.Round(glowStrength * 178f);
                if (haloAlpha > 3)
                {
                    BlitSprite(dstBase, widthPx, heightPx, cx - haloHalf, cy - haloHalf, sprites.HaloSize, sprites.HaloSprites[paletteIdx], (byte)Math.Min(255, haloAlpha));
                }

                float bulbVis = (0.28f + 0.72f * level) * (0.45f + 0.55f * masterBright);
                int bulbAlpha = Math.Max(40, Math.Min(255, (int)Math.Round(bulbVis * 255f)));
                BlitSprite(dstBase, widthPx, heightPx, cx - bulbHalf, cy - bulbHalf, sprites.BulbSize, sprites.BulbSprites[paletteIdx], (byte)bulbAlpha);
            }
        }

        public static float ComputeBulbBrightness(int index, int totalCount, int effectMode, float t)
        {
            switch (effectMode)
            {
                case 0: // Steady cozy glow
                    return 0.90f + 0.10f * (float)Math.Sin(t * 1.3f + index * 0.75f);

                case 1: // Smooth alternating twinkle
                    {
                        float phase = ((index & 1) == 0) ? 0f : (float)Math.PI;
                        float s = 0.5f + 0.5f * (float)Math.Sin(t * 2.2f + phase + (index % 3) * 0.35f);
                        return 0.22f + 0.78f * s;
                    }

                case 2: // Running chase marquee
                    {
                        int span = 5;
                        float pos = (t * 5.2f) % span;
                        float dist = Math.Abs(((index % span) - pos));
                        if (dist > span * 0.5f) dist = span - dist;
                        float pulse = Math.Max(0f, 1f - dist / 1.35f);
                        return 0.18f + 0.82f * (pulse * pulse);
                    }

                case 3: // Brightness wave
                    {
                        float s = 0.5f + 0.5f * (float)Math.Sin(t * 2.8f - index * 0.52f);
                        return 0.20f + 0.80f * s * s;
                    }

                case 4: // Festive sparkle flicker
                default:
                    {
                        float a = (float)Math.Sin(t * 4.3f + index * 2.17f);
                        float b = (float)Math.Cos(t * 2.9f + index * 5.41f);
                        float v = 0.5f + 0.5f * (a * b);
                        return 0.16f + 0.84f * (v * v);
                    }
            }
        }

        private static CachedMonitorCord GetOrBuildMonitorCord(int monitorIndex, int widthPx, int heightPx, SnowSettings settings)
        {
            GarlandLayout desired = ComputeLayout(widthPx, heightPx, settings);
            lock (_cacheSync)
            {
                CachedMonitorCord existing;
                if (_cordCache.TryGetValue(monitorIndex, out existing))
                {
                    GarlandLayout l = existing.Layout;
                    if (l.MonitorWidth == desired.MonitorWidth &&
                        l.MonitorHeight == desired.MonitorHeight &&
                        l.ReferenceWidth == desired.ReferenceWidth &&
                        l.ReferenceHeight == desired.ReferenceHeight &&
                        Math.Abs(l.Scale - desired.Scale) < 0.005f)
                    {
                        return existing;
                    }
                }

                var rebuilt = BuildCordPixels(desired);
                _cordCache[monitorIndex] = rebuilt;
                return rebuilt;
            }
        }

        private static CachedMonitorCord BuildCordPixels(GarlandLayout layout)
        {
            int w = layout.MonitorWidth;
            int h = layout.BandHeight;
            float scale = layout.Scale;
            uint[] scratch = new uint[w * h];

            int count = layout.BulbX.Length;
            float stepX = w / (float)count;
            float archWidth = stepX * 4f;
            float maxSag = ClampFloat(14f * scale, 6f, 34f);
            float halfThick = Math.Max(0.95f, 1.35f * scale);

            // Paint dark festoon cord along smooth arch samples
            int samples = w * 2;
            for (int s = 0; s <= samples; s++)
            {
                float px = s * 0.5f;
                if (px >= w) px = w - 0.01f;
                float u = (px % archWidth) / archWidth;
                float py = 2.0f * scale + maxSag * (float)Math.Sin(u * Math.PI);

                int x0 = Math.Max(0, (int)Math.Floor(px - halfThick - 1f));
                int x1 = Math.Min(w - 1, (int)Math.Ceiling(px + halfThick + 1f));
                int y0 = Math.Max(0, (int)Math.Floor(py - halfThick - 1f));
                int y1 = Math.Min(h - 1, (int)Math.Ceiling(py + halfThick + 1f));

                for (int y = y0; y <= y1; y++)
                {
                    float dy = y - py;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x - px;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                        float cov = ClampFloat(1f - (dist - (halfThick - 0.5f)), 0f, 1f);
                        if (cov <= 0.02f) continue;

                        byte a = (byte)(cov * 235f);
                        // Slight upper sheen on cable
                        byte r = dy < 0 ? (byte)42 : (byte)22;
                        byte g = dy < 0 ? (byte)54 : (byte)32;
                        byte b = dy < 0 ? (byte)48 : (byte)28;
                        uint pxCol = Premul(a, r, g, b);
                        BlendIntoBuffer(scratch, y * w + x, pxCol);
                    }
                }
            }

            // Paint hanging stem + dark metallic socket cup for each bulb
            float socketDrop = ClampFloat(10.5f * scale, 5f, 24f);
            for (int i = 0; i < count; i++)
            {
                float bx = layout.BulbX[i];
                float u = (bx % archWidth) / archWidth;
                float wireY = 2.0f * scale + maxSag * (float)Math.Sin(u * Math.PI);

                float stemHalfW = Math.Max(0.8f, 1.15f * scale);
                float cupTop = wireY + socketDrop - 5.2f * scale;
                float cupBot = wireY + socketDrop - 1.2f * scale;
                float cupHalfW = Math.Max(1.6f, 2.7f * scale);

                int sx0 = Math.Max(0, (int)Math.Floor(bx - cupHalfW - 1f));
                int sx1 = Math.Min(w - 1, (int)Math.Ceiling(bx + cupHalfW + 1f));
                int sy0 = Math.Max(0, (int)Math.Floor(wireY));
                int sy1 = Math.Min(h - 1, (int)Math.Ceiling(cupBot + 1f));

                for (int y = sy0; y <= sy1; y++)
                {
                    float fy = y;
                    bool inCup = fy >= cupTop && fy <= cupBot;
                    float hw = inCup ? cupHalfW : stemHalfW;
                    for (int x = sx0; x <= sx1; x++)
                    {
                        float dx = Math.Abs(x - bx);
                        if (dx > hw + 0.8f) continue;
                        float cov = ClampFloat(1f - Math.Max(0f, dx - (hw - 0.5f)), 0f, 1f);
                        if (fy < wireY || fy > cupBot + 0.5f) cov *= 0.5f;
                        if (cov <= 0.02f) continue;

                        bool rim = inCup && (fy >= cupBot - 1.4f * scale);
                        byte a = (byte)(cov * 245f);
                        byte r = rim ? (byte)86 : (byte)34;
                        byte g = rim ? (byte)96 : (byte)46;
                        byte b = rim ? (byte)90 : (byte)40;
                        BlendIntoBuffer(scratch, y * w + x, Premul(a, r, g, b));
                    }
                }
            }

            var sparse = new List<CordPixel>(w * 12);
            for (int idx = 0; idx < scratch.Length; idx++)
            {
                if (scratch[idx] != 0u)
                    sparse.Add(new CordPixel { Offset = idx, Color = scratch[idx] });
            }

            return new CachedMonitorCord
            {
                Layout = layout,
                CordPixels = sparse.ToArray()
            };
        }

        private static GarlandSpriteSet GetOrBuildSprites(int colorMode, int customArgb, float scale)
        {
            lock (_cacheSync)
            {
                if (_sprites != null &&
                    _spriteColorMode == colorMode &&
                    (colorMode != 4 || _spriteCustomArgb == customArgb) &&
                    Math.Abs(_spriteScale - scale) < 0.01f)
                {
                    return _sprites;
                }

                uint[] colors = new uint[4];
                if (colorMode >= 0 && colorMode < Palettes.Length)
                {
                    Array.Copy(Palettes[colorMode], colors, 4);
                }
                else
                {
                    uint c = unchecked((uint)customArgb) | 0xFF000000u;
                    colors[0] = c;
                    colors[1] = c;
                    colors[2] = c;
                    colors[3] = c;
                }

                int haloSize = Math.Max(23, ((int)Math.Ceiling(54f * scale)) | 1);
                int bulbSize = Math.Max(9, ((int)Math.Ceiling(16f * scale)) | 1);

                var halos = new uint[4][];
                var bulbs = new uint[4][];
                for (int k = 0; k < 4; k++)
                {
                    halos[k] = BuildHaloSprite(haloSize, colors[k]);
                    bulbs[k] = BuildBulbSprite(bulbSize, scale, colors[k]);
                }

                _sprites = new GarlandSpriteSet
                {
                    HaloSize = haloSize,
                    BulbSize = bulbSize,
                    HaloSprites = halos,
                    BulbSprites = bulbs
                };
                _spriteColorMode = colorMode;
                _spriteCustomArgb = customArgb;
                _spriteScale = scale;
                return _sprites;
            }
        }

        private static uint[] BuildHaloSprite(int size, uint argb)
        {
            uint[] px = new uint[size * size];
            byte cr = (byte)((argb >> 16) & 0xFF);
            byte cg = (byte)((argb >> 8) & 0xFF);
            byte cb = (byte)(argb & 0xFF);

            float center = (size - 1) * 0.5f;
            float maxR = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                float dy = y - center;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float r = (float)Math.Sqrt(dx * dx + dy * dy) / maxR;
                    if (r >= 1f) continue;

                    float falloff = (float)Math.Pow(1f - r, 2.0);
                    byte a = (byte)(falloff * 242f);
                    if (a == 0) continue;

                    // Soft warmer/brighter inner center inside aura
                    float boost = Math.Max(0f, 1f - r * 2.2f);
                    byte rCol = (byte)Math.Min(255, (int)(cr + (255 - cr) * boost * 0.55f));
                    byte gCol = (byte)Math.Min(255, (int)(cg + (255 - cg) * boost * 0.55f));
                    byte bCol = (byte)Math.Min(255, (int)(cb + (255 - cb) * boost * 0.55f));
                    px[y * size + x] = Premul(a, rCol, gCol, bCol);
                }
            }
            return px;
        }

        private static uint[] BuildBulbSprite(int size, float scale, uint argb)
        {
            uint[] px = new uint[size * size];
            byte cr = (byte)((argb >> 16) & 0xFF);
            byte cg = (byte)((argb >> 8) & 0xFF);
            byte cb = (byte)(argb & 0xFF);

            float center = (size - 1) * 0.5f;
            float rx = Math.Max(2.2f, 4.4f * scale);
            float ry = Math.Max(2.8f, 6.2f * scale);

            for (int y = 0; y < size; y++)
            {
                float dy = (y - center) / ry;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / rx;
                    // Slightly pear-shaped / classic Christmas bulb silhouette
                    float widen = 1f + Math.Max(-0.18f, dy * 0.22f);
                    float d = (float)Math.Sqrt((dx / widen) * (dx / widen) + dy * dy);
                    float cov = ClampFloat((1.04f - d) * Math.Min(rx, ry) * 0.9f, 0f, 1f);
                    if (cov <= 0.02f) continue;

                    // Bright incandescent filament core + tiny upper-left glass specular
                    float core = Math.Max(0f, 1f - d * 1.45f);
                    float specDist = (float)Math.Sqrt((dx + 0.34f) * (dx + 0.34f) + (dy + 0.32f) * (dy + 0.32f));
                    float spec = Math.Max(0f, 1f - specDist / 0.34f);
                    float whiteMix = ClampFloat(core * 0.65f + spec * 0.72f, 0f, 0.96f);
                    float edgeDark = d > 0.78f ? 0.85f : 1.0f;

                    byte rCol = (byte)Math.Min(255, (int)((cr + (255 - cr) * whiteMix) * edgeDark));
                    byte gCol = (byte)Math.Min(255, (int)((cg + (255 - cg) * whiteMix) * edgeDark));
                    byte bCol = (byte)Math.Min(255, (int)((cb + (255 - cb) * whiteMix) * edgeDark));
                    byte a = (byte)(cov * 250f);

                    px[y * size + x] = Premul(a, rCol, gCol, bCol);
                }
            }
            return px;
        }

        private static unsafe void BlitSprite(uint* dstBase, int bufW, int bufH, int x0, int y0, int sz, uint[] src, byte alpha)
        {
            int xStart = x0 < 0 ? -x0 : 0;
            int yStart = y0 < 0 ? -y0 : 0;
            int xEnd = x0 + sz > bufW ? bufW - x0 : sz;
            int yEnd = y0 + sz > bufH ? bufH - y0 : sz;
            if (xStart >= xEnd || yStart >= yEnd) return;

            uint alphaMul = (uint)alpha + 1u;
            for (int sy = yStart; sy < yEnd; sy++)
            {
                uint* dstRow = dstBase + (y0 + sy) * bufW + x0;
                int srcRow = sy * sz;
                for (int sx = xStart; sx < xEnd; sx++)
                {
                    uint spx = src[srcRow + sx];
                    if (spx == 0u) continue;

                    uint sa = ((spx >> 24) * alphaMul) >> 8;
                    if (sa == 0u) continue;

                    uint sr = (((spx >> 16) & 0xFFu) * alphaMul) >> 8;
                    uint sg = (((spx >> 8) & 0xFFu) * alphaMul) >> 8;
                    uint sb = ((spx & 0xFFu) * alphaMul) >> 8;
                    uint srcCol = (sa << 24) | (sr << 16) | (sg << 8) | sb;

                    uint dst = dstRow[sx];
                    if (dst == 0u)
                    {
                        dstRow[sx] = srcCol;
                    }
                    else
                    {
                        uint inv = 256u - sa;
                        uint oa = sa + (((dst >> 24) * inv) >> 8);
                        if (oa > 255u) oa = 255u;
                        uint or_ = sr + ((((dst >> 16) & 0xFFu) * inv) >> 8);
                        uint og = sg + ((((dst >> 8) & 0xFFu) * inv) >> 8);
                        uint ob = sb + (((dst & 0xFFu) * inv) >> 8);
                        if (or_ > oa) or_ = oa;
                        if (og > oa) og = oa;
                        if (ob > oa) ob = oa;
                        dstRow[sx] = (oa << 24) | (or_ << 16) | (og << 8) | ob;
                    }
                }
            }
        }

        private static void BlendIntoBuffer(uint[] buf, int idx, uint src)
        {
            uint dst = buf[idx];
            if (dst == 0u)
            {
                buf[idx] = src;
                return;
            }
            uint sa = src >> 24;
            if (sa == 0u) return;
            uint inv = 256u - sa;
            uint oa = Math.Min(255u, sa + (((dst >> 24) * inv) >> 8));
            uint or_ = Math.Min(oa, ((src >> 16) & 0xFFu) + ((((dst >> 16) & 0xFFu) * inv) >> 8));
            uint og = Math.Min(oa, ((src >> 8) & 0xFFu) + ((((dst >> 8) & 0xFFu) * inv) >> 8));
            uint ob = Math.Min(oa, (src & 0xFFu) + (((dst & 0xFFu) * inv) >> 8));
            buf[idx] = (oa << 24) | (or_ << 16) | (og << 8) | ob;
        }

        private static uint Premul(byte a, byte r, byte g, byte b)
        {
            uint mul = (uint)a + 1u;
            uint pr = ((uint)r * mul) >> 8;
            uint pg = ((uint)g * mul) >> 8;
            uint pb = ((uint)b * mul) >> 8;
            return ((uint)a << 24) | (pr << 16) | (pg << 8) | pb;
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
