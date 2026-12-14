using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;

namespace DesktopSnow
{
    internal enum TrailParticleKind
    {
        Bulb = 0,
        CandyCane = 1,
        CookieMan = 2,
        CookieStar = 3,
        CookieTree = 4,
        Snowflake = 5,
        Sparkle = 6,
        Ornament = 7
    }

    internal struct TrailParticle
    {
        public bool Active;
        public uint EmitId;
        public TrailParticleKind Kind;
        public int MonitorIndex;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Life;
        public float MaxLife;
        public byte Variant;
        public byte Alpha;
        public bool HasWirePrev;
        public int WirePrevSlot;
        public uint WirePrevEmitId;
        public float WirePrevX;
        public float WirePrevY;
        public uint WireColor;
    }

    internal static class TrailSpriteCache
    {
        private static readonly object _sync = new object();
        private static string _builtKey = "";

        // Atlas slots built per style+colors+size
        private static SnowflakeSprite[] _bulbs = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _canes = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _cookieMen = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _cookieStars = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _cookieTrees = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _sparkles = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _ornaments = new SnowflakeSprite[4];
        private static SnowflakeSprite[] _tintedFlakes = new SnowflakeSprite[4];

        static TrailSpriteCache()
        {
            EnsureBuilt(new SnowSettings());
        }

        public static string[] GetThemeNamesForStyle(int style)
        {
            switch (style)
            {
                case 0: // Garland
                    return new[]
                    {
                        "Праздничное ассорти (разноцветная)",
                        "Тёплый золотой уют",
                        "Ледяной неон (голубой/бирюза)",
                        "Красно-белая классика",
                        "Изумруд и золото"
                    };
                case 1: // Candy Canes
                    return new[]
                    {
                        "Классическая (красно-белая)",
                        "Мятно-снежная (мятный/белый)",
                        "Зимний лёд (голубой/белый)",
                        "Золотой леденец (золото/крем)",
                        "Ягодная карамель (розовый/белый)"
                    };
                case 2: // Gingerbread Cookies
                    return new[]
                    {
                        "Пряничная классика (белая и красная глазурь)",
                        "Мятный пряник (мята и золото)",
                        "Зимний иней (голубая и белая)",
                        "Шоколад и крем",
                        "Ягодная глазурь (розовая/белая)"
                    };
                case 3: // Snowflakes
                    return new[]
                    {
                        "Морозный иней (белый/голубой)",
                        "Северное сияние (голубой/мятный)",
                        "Золотые кристаллы",
                        "Аметистовый мороз (сиреневый)",
                        "Зимний закат (розовый/белый)"
                    };
                case 4: // Sparkles
                    return new[]
                    {
                        "Золотой бенгальский огонь",
                        "Праздничный салют (разноцветные)",
                        "Серебристый мороз (голубой/белый)",
                        "Изумрудное сияние",
                        "Неоновый фейерверк"
                    };
                case 5: // Ornaments
                    return new[]
                    {
                        "Новогоднее ассорти (4 цвета)",
                        "Рубин и золото",
                        "Сапфир и серебро",
                        "Изумруд и малахит",
                        "Розовый перламутр"
                    };
                default: // 6: Holiday Mix
                    return new[]
                    {
                        "Праздничная классика",
                        "Уютное золото и карамель",
                        "Морозная зима",
                        "Мятно-золотой микс",
                        "Неоновая вечеринка"
                    };
            }
        }

        public static void ResolvePalette(SnowSettings s, out Color[] palette4, out Color primary, out Color secondary)
        {
            if (s == null) s = new SnowSettings();
            int style = Math.Max(0, Math.Min(SnowSettings.TrailStyleCount - 1, s.CursorTrailStyle));
            bool useCustom = s.GetActiveTrailUseCustom();
            int theme = Math.Max(0, Math.Min(4, s.GetActiveTrailTheme()));

            if (useCustom)
            {
                Color c0 = FromArgbInt(s.GetActiveTrailColorArgb(0));
                Color c1 = FromArgbInt(s.GetActiveTrailColorArgb(1));
                Color c2 = FromArgbInt(s.GetActiveTrailColorArgb(2));
                Color c3 = FromArgbInt(s.GetActiveTrailColorArgb(3));
                primary = c0;
                secondary = c1;
                palette4 = new[] { c0, c1, c2, c3 };
                return;
            }

            switch (style)
            {
                case 1: // Candy Canes
                    switch (theme)
                    {
                        case 1: primary = C(36, 206, 155); secondary = Color.White; break;
                        case 2: primary = C(56, 178, 255); secondary = Color.White; break;
                        case 3: primary = C(242, 168, 29); secondary = C(255, 248, 222); break;
                        case 4: primary = C(240, 78, 152); secondary = Color.White; break;
                        default: primary = C(232, 52, 64); secondary = Color.White; break;
                    }
                    palette4 = new[] { primary, secondary, primary, secondary };
                    return;

                case 2: // Cookies (all 4 swatches used across cookie glazes & sprinkles)
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(34, 218, 158), C(255, 210, 48), Color.White, C(16, 152, 82) }; break;
                        case 2: palette4 = new[] { C(56, 196, 255), Color.White, C(44, 116, 255), C(255, 214, 72) }; break;
                        case 3: palette4 = new[] { C(58, 24, 14), C(255, 248, 226), C(236, 44, 68), C(248, 176, 58) }; break;
                        case 4: palette4 = new[] { C(238, 54, 146), Color.White, C(162, 72, 255), C(48, 216, 158) }; break;
                        default: palette4 = new[] { C(232, 42, 56), Color.White, C(32, 196, 86), C(255, 210, 48) }; break;
                    }
                    primary = palette4[0];
                    secondary = palette4[1];
                    return;

                case 3: // Snowflakes
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(64, 194, 255), C(46, 238, 188), C(154, 104, 255), Color.White }; break;
                        case 2: palette4 = new[] { C(255, 212, 42), Color.White, C(255, 134, 24), C(255, 232, 118) }; break;
                        case 3: palette4 = new[] { C(196, 92, 255), Color.White, C(124, 68, 255), C(248, 162, 255) }; break;
                        case 4: palette4 = new[] { C(255, 82, 158), Color.White, C(255, 186, 108), C(192, 102, 255) }; break;
                        default: palette4 = new[] { Color.White, C(96, 224, 255), C(32, 92, 228), C(196, 240, 255) }; break;
                    }
                    primary = palette4[0];
                    secondary = palette4[1];
                    return;

                case 4: // Sparkles
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(255, 54, 74), C(255, 212, 40), C(44, 230, 118), C(56, 162, 255) }; break;
                        case 2: palette4 = new[] { C(78, 208, 255), Color.White, C(52, 124, 255), C(112, 248, 224) }; break;
                        case 3: palette4 = new[] { C(36, 222, 108), C(255, 216, 52), Color.White, C(52, 236, 204) }; break;
                        case 4: palette4 = new[] { C(255, 62, 178), C(40, 234, 255), C(174, 255, 48), C(255, 210, 46) }; break;
                        default: palette4 = new[] { C(255, 214, 42), C(255, 252, 236), C(255, 118, 22), C(238, 38, 66) }; break;
                    }
                    primary = palette4[0];
                    secondary = palette4[1];
                    return;

                case 5: // Ornaments
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(228, 28, 50), C(255, 206, 36), C(255, 248, 225), C(250, 114, 34) }; break;
                        case 2: palette4 = new[] { C(36, 104, 255), C(252, 254, 255), C(56, 216, 255), C(146, 84, 255) }; break;
                        case 3: palette4 = new[] { C(20, 178, 80), C(255, 212, 42), C(38, 226, 184), C(248, 255, 244) }; break;
                        case 4: palette4 = new[] { C(238, 44, 134), C(255, 252, 255), C(166, 78, 255), C(255, 154, 186) }; break;
                        default: palette4 = new[] { C(242, 42, 58), C(255, 202, 28), C(34, 212, 92), C(48, 144, 255) }; break;
                    }
                    primary = palette4[0];
                    secondary = palette4[1];
                    return;

                case 6: // Holiday Mix
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(255, 204, 42), C(255, 248, 218), C(255, 126, 24), C(148, 66, 28) }; primary = palette4[2]; secondary = palette4[1]; return;
                        case 2: palette4 = new[] { C(64, 202, 255), Color.White, C(42, 236, 192), C(48, 116, 255) }; primary = palette4[0]; secondary = Color.White; return;
                        case 3: palette4 = new[] { C(34, 218, 154), C(255, 210, 42), C(20, 164, 84), Color.White }; primary = palette4[0]; secondary = Color.White; return;
                        case 4: palette4 = new[] { C(255, 62, 178), C(40, 234, 255), C(168, 255, 48), C(255, 210, 46) }; primary = palette4[0]; secondary = Color.White; return;
                        default: palette4 = new[] { C(242, 42, 56), C(255, 204, 24), C(32, 216, 90), C(44, 142, 255) }; primary = C(232, 48, 60); secondary = Color.White; return;
                    }

                default: // 0: Garland
                    switch (theme)
                    {
                        case 1: palette4 = new[] { C(255, 210, 44), C(255, 248, 214), C(255, 128, 24), C(246, 72, 54) }; primary = palette4[0]; secondary = palette4[1]; return;
                        case 2: palette4 = new[] { C(58, 204, 255), Color.White, C(32, 238, 188), C(54, 108, 255) }; primary = palette4[0]; secondary = Color.White; return;
                        case 3: palette4 = new[] { C(240, 36, 52), Color.White, C(240, 36, 52), Color.White }; primary = palette4[0]; secondary = Color.White; return;
                        case 4: palette4 = new[] { C(24, 196, 86), C(255, 210, 34), C(36, 236, 194), C(255, 250, 218) }; primary = palette4[0]; secondary = palette4[1]; return;
                        default: palette4 = new[] { C(242, 42, 56), C(255, 204, 24), C(32, 216, 90), C(44, 142, 255) }; primary = palette4[0]; secondary = palette4[1]; return;
                    }
            }
        }

        private static Color C(int r, int g, int b)
        {
            return Color.FromArgb(255, r, g, b);
        }

        public static void RandomizeTrailAndFourColors(Random rng, SnowSettings s)
        {
            if (rng == null || s == null) return;
            int style = rng.Next(SnowSettings.TrailStyleCount);
            if (style == s.CursorTrailStyle && SnowSettings.TrailStyleCount > 1)
                style = (style + 1 + rng.Next(SnowSettings.TrailStyleCount - 1)) % SnowSettings.TrailStyleCount;

            Color[] cols = GenerateFourDistinctBrightColors(rng, allowWhiteSlot: style != 1);
            s.CursorTrailStyle = style;
            s.SetActiveTrailUseCustom(true);
            for (int i = 0; i < 4; i++)
                s.SetActiveTrailColorArgb(i, cols[i].ToArgb());
        }

        public static Color[] GenerateFourDistinctBrightColors(Random rng, bool allowWhiteSlot)
        {
            double baseHue = rng.NextDouble() * 360.0;
            // Stratified ~90-degree sectors with organic jitter guarantee all 4 hues are distinct
            double[] offsets =
            {
                rng.NextDouble() * 22.0,
                78.0 + rng.NextDouble() * 24.0,
                168.0 + rng.NextDouble() * 26.0,
                258.0 + rng.NextDouble() * 26.0
            };

            Color[] cols = new Color[4];
            for (int i = 0; i < 4; i++)
            {
                double hue = (baseHue + offsets[i]) % 360.0;
                double sat = 0.78 + rng.NextDouble() * 0.22;
                double val = 0.86 + rng.NextDouble() * 0.14;
                cols[i] = CursorEngine.ColorFromHsv(hue, sat, val);
            }

            // Shuffle slots so high-saturation hues appear in fresh visual positions
            for (int i = 3; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                Color tmp = cols[i];
                cols[i] = cols[j];
                cols[j] = tmp;
            }

            if (allowWhiteSlot && rng.Next(3) == 0)
            {
                int wIdx = rng.Next(4);
                cols[wIdx] = Color.White;
            }

            // Enforce strict pairwise separation so no two swatches ever look similar
            for (int guard = 0; guard < 12; guard++)
            {
                bool ok = true;
                for (int i = 0; i < 4 && ok; i++)
                {
                    for (int j = i + 1; j < 4; j++)
                    {
                        int d = Math.Abs(cols[i].R - cols[j].R) + Math.Abs(cols[i].G - cols[j].G) + Math.Abs(cols[i].B - cols[j].B);
                        if (d < 140)
                        {
                            ok = false;
                            break;
                        }
                    }
                }
                if (ok) break;
                baseHue = (baseHue + 47.0) % 360.0;
                for (int i = 0; i < 4; i++)
                {
                    if (cols[i].R == 255 && cols[i].G == 255 && cols[i].B == 255) continue;
                    cols[i] = CursorEngine.ColorFromHsv((baseHue + offsets[i]) % 360.0, 0.85, 0.94);
                }
            }

            return cols;
        }

        public static void RandomizeTrailOrder(Random rng, SnowSettings s)
        {
            if (rng == null || s == null) return;
            string prevKey = s.GetActiveTrailOrderKey();
            int len = SnowSettings.TrailOrderLen;
            int[] next = new int[len];

            for (int attempt = 0; attempt < 24; attempt++)
            {
                for (int i = 0; i < len; i++)
                    next[i] = rng.Next(4);

                // Inject at least one deliberate repetition along the sequence so it visually shows rhythm
                if (rng.Next(4) != 0)
                {
                    int repIdx = rng.Next(len - 1);
                    next[repIdx + 1] = next[repIdx];
                }

                // Require at least 3 of the 4 colors to participate in the cycle and differ from current/sequential 01230123
                int mask = 0;
                for (int i = 0; i < len; i++)
                    mask |= (1 << next[i]);
                int pop = ((mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1) + ((mask >> 3) & 1));
                if (pop < 3) continue;

                char[] ch = new char[len];
                for (int i = 0; i < len; i++) ch[i] = (char)('0' + next[i]);
                string candKey = new string(ch);
                if (candKey == prevKey || candKey == "01230123") continue;

                s.SetActiveTrailOrder(next);
                return;
            }

            s.SetActiveTrailOrder(new[] { 0, 0, 2, 1, 3, 2, 2, 1 });
        }

        public static void EnsureBuilt(SnowSettings s)
        {
            if (s == null) return;
            Color[] pal;
            Color primary, secondary;
            ResolvePalette(s, out pal, out primary, out secondary);
            float scale = Math.Max(0.5f, Math.Min(2.0f, s.CursorTrailSizePercent / 100f));
            bool useCustom = s.GetActiveTrailUseCustom();
            int theme = s.GetActiveTrailTheme();

            string key = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3:X8}|{4:X8}|{5:X8}|{6:X8}|{7:F2}",
                s.CursorTrailStyle,
                useCustom ? 1 : 0,
                theme,
                pal[0].ToArgb(),
                pal[1].ToArgb(),
                pal[2].ToArgb(),
                pal[3].ToArgb(),
                scale);

            lock (_sync)
            {
                if (_builtKey == key) return;

                var bulbs = new SnowflakeSprite[4];
                var canes = new SnowflakeSprite[4];
                var cookieMen = new SnowflakeSprite[4];
                var cookieStars = new SnowflakeSprite[4];
                var cookieTrees = new SnowflakeSprite[4];
                var sparkles = new SnowflakeSprite[4];
                var ornaments = new SnowflakeSprite[4];
                var flakes = new SnowflakeSprite[4];

                int bulbSz = ClampOdd((int)Math.Round(28 * scale), 17, 57);
                int caneSz = ClampOdd((int)Math.Round(26 * scale), 17, 51);
                int cookieSz = ClampOdd((int)Math.Round(26 * scale), 17, 51);
                int sparkSz = ClampOdd((int)Math.Round(22 * scale), 15, 47);
                int ornSz = ClampOdd((int)Math.Round(25 * scale), 15, 51);
                int flakeSz = ClampOdd((int)Math.Round(21 * scale), 13, 45);

                bool classicMixFlakes = (s.CursorTrailStyle == 6 && !useCustom && theme == 0);
                Color[] flakeCols = classicMixFlakes
                    ? new[] { Color.White, C(96, 224, 255), C(32, 92, 228), C(196, 240, 255) }
                    : pal;

                bool customCanes = (s.CursorTrailStyle == 1 && useCustom);
                Color caneAnchor = (pal[0].R + pal[0].G + pal[0].B <= 680) ? pal[0] : C(232, 52, 64);

                for (int i = 0; i < 4; i++)
                {
                    bulbs[i] = PaintBulbSprite(bulbSz, pal[i]);

                    Color cStripe = primary;
                    Color cBody = secondary;
                    if (customCanes)
                    {
                        bool slotIsWhite = (pal[i].R + pal[i].G + pal[i].B) > 680;
                        cStripe = slotIsWhite ? caneAnchor : pal[i];
                        cBody = slotIsWhite ? pal[i] : Color.White;
                    }
                    canes[i] = PaintCandyCaneSprite(caneSz, cStripe, cBody, (i - 1.5f) * 11f);

                    sparkles[i] = PaintSparkleSprite(sparkSz, pal[i], Color.White);
                    ornaments[i] = PaintOrnamentSprite(ornSz, pal[i]);
                    flakes[i] = PaintFlakeSprite(flakeSz, flakeCols[i]);

                    Color icingTrim = pal[i];
                    Color icingAccent = pal[(i + 1) & 3];
                    if ((s.CursorTrailStyle == 2 || s.CursorTrailStyle == 6) && !useCustom && theme == 0)
                    {
                        icingAccent = (i == 0 || i == 1) ? Color.White : C(255, 210, 48);
                    }
                    else if ((icingTrim.R + icingTrim.G + icingTrim.B) < 220)
                    {
                        icingAccent = Color.White;
                    }
                    cookieMen[i] = PaintCookieSprite(cookieSz, 0, icingTrim, icingAccent);
                    cookieStars[i] = PaintCookieSprite(cookieSz, 1, icingTrim, icingAccent);
                    cookieTrees[i] = PaintCookieSprite(cookieSz, 2, icingAccent, icingTrim);
                }

                _bulbs = bulbs;
                _canes = canes;
                _cookieMen = cookieMen;
                _cookieStars = cookieStars;
                _cookieTrees = cookieTrees;
                _sparkles = sparkles;
                _ornaments = ornaments;
                _tintedFlakes = flakes;
                _builtKey = key;
            }
        }

        public static SnowflakeSprite GetSprite(TrailParticleKind kind, byte variant)
        {
            int v = variant & 3;
            switch (kind)
            {
                case TrailParticleKind.Bulb: return _bulbs[v];
                case TrailParticleKind.CandyCane: return _canes[v];
                case TrailParticleKind.CookieMan: return _cookieMen[v];
                case TrailParticleKind.CookieStar: return _cookieStars[v];
                case TrailParticleKind.CookieTree: return _cookieTrees[v];
                case TrailParticleKind.Snowflake: return _tintedFlakes[v];
                case TrailParticleKind.Sparkle: return _sparkles[v];
                case TrailParticleKind.Ornament: return _ornaments[v];
                default: return _sparkles[v];
            }
        }

        private static SnowflakeSprite PaintBulbSprite(int sz, Color col)
        {
            return RenderToSprite(sz, g =>
            {
                float c = sz * 0.5f;
                float haloR = sz * 0.46f;
                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(c - haloR, c - haloR, haloR * 2f, haloR * 2f);
                    using (var pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(228, col);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, col) };
                        g.FillEllipse(pgb, c - haloR, c - haloR, haloR * 2f, haloR * 2f);
                    }
                }
                float capW = sz * 0.17f;
                using (var sock = new SolidBrush(Color.FromArgb(240, 32, 64, 44)))
                    g.FillRectangle(sock, c - capW * 0.5f, c - sz * 0.28f, capW, sz * 0.14f);

                float bw = sz * 0.34f;
                float bh = sz * 0.41f;
                float bx = c - bw * 0.5f;
                float by = c - bh * 0.36f;
                Color rim = ShadeJewel(col, 0.72f);
                using (var bulbB = new SolidBrush(Color.FromArgb(255, col)))
                using (var rimPen = new Pen(Color.FromArgb(150, rim), 1.0f))
                using (var coreB = new SolidBrush(Color.FromArgb(220, Color.White)))
                {
                    g.FillEllipse(bulbB, bx, by, bw, bh);
                    g.DrawEllipse(rimPen, bx, by, bw, bh);
                    g.FillEllipse(coreB, c - bw * 0.22f, by + bh * 0.17f, bw * 0.32f, bh * 0.25f);
                }
            });
        }

        private static SnowflakeSprite PaintCandyCaneSprite(int sz, Color stripeColor, Color bodyColor, float rotDeg)
        {
            return RenderToSprite(sz, g =>
            {
                float c = sz * 0.5f;
                float sc = sz / 26f;
                g.TranslateTransform(c, c);
                g.RotateTransform(rotDeg);
                CursorEngine.DrawCandyCane(
                    g,
                    cx: -1.4f * sc,
                    cy: -4.0f * sc,
                    angleDeg: 0f,
                    hookR: 3.6f * sc,
                    shaftLen: 11.6f * sc,
                    bodyW: 3.9f * sc,
                    outlinePad: 1.6f * sc,
                    stripeCol: stripeColor,
                    baseCol: bodyColor,
                    darkOutline: Color.FromArgb(215, 24, 20, 26));
            });
        }

        private static SnowflakeSprite PaintCookieSprite(int sz, int shapeKind, Color icingMain, Color icingAccent)
        {
            return RenderToSprite(sz, g =>
            {
                float sc = sz / 26f;
                Color dough = Color.FromArgb(255, 198, 126, 62);
                Color doughEdge = Color.FromArgb(245, 118, 66, 26);

                if (shapeKind == 0) // Gingerbread Man
                {
                    using (var edgeB = new SolidBrush(doughEdge))
                    using (var fillB = new SolidBrush(dough))
                    using (var armPen = new Pen(dough, 4.0f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var armOutPen = new Pen(doughEdge, 5.4f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        // Arms & legs outlines then fills
                        g.DrawLine(armOutPen, 5.5f * sc, 12.2f * sc, 20.5f * sc, 12.2f * sc);
                        g.DrawLine(armOutPen, 13.0f * sc, 15.0f * sc, 8.2f * sc, 22.0f * sc);
                        g.DrawLine(armOutPen, 13.0f * sc, 15.0f * sc, 17.8f * sc, 22.0f * sc);
                        g.FillEllipse(edgeB, 8.2f * sc, 3.2f * sc, 9.6f * sc, 9.6f * sc);
                        g.FillEllipse(edgeB, 8.8f * sc, 10.2f * sc, 8.4f * sc, 8.4f * sc);

                        g.DrawLine(armPen, 5.5f * sc, 12.2f * sc, 20.5f * sc, 12.2f * sc);
                        g.DrawLine(armPen, 13.0f * sc, 15.0f * sc, 8.2f * sc, 22.0f * sc);
                        g.DrawLine(armPen, 13.0f * sc, 15.0f * sc, 17.8f * sc, 22.0f * sc);
                        g.FillEllipse(fillB, 9.0f * sc, 4.0f * sc, 8.0f * sc, 8.0f * sc);
                        g.FillEllipse(fillB, 9.5f * sc, 10.8f * sc, 7.0f * sc, 7.2f * sc);
                    }
                    using (var eyeB = new SolidBrush(icingMain))
                    using (var btnB = new SolidBrush(icingAccent))
                    {
                        g.FillEllipse(eyeB, 10.8f * sc, 6.0f * sc, 1.7f * sc, 1.7f * sc);
                        g.FillEllipse(eyeB, 13.5f * sc, 6.0f * sc, 1.7f * sc, 1.7f * sc);
                        g.FillEllipse(btnB, 11.7f * sc, 12.0f * sc, 2.6f * sc, 2.6f * sc);
                        g.FillEllipse(btnB, 11.7f * sc, 15.2f * sc, 2.6f * sc, 2.6f * sc);
                    }
                }
                else if (shapeKind == 1) // Star Cookie with Icing Rim
                {
                    var pts = new PointF[10];
                    float c = sz * 0.5f;
                    for (int i = 0; i < 10; i++)
                    {
                        double a = -Math.PI * 0.5 + i * Math.PI / 5.0;
                        float r = (i & 1) == 0 ? 10.5f * sc : 5.2f * sc;
                        pts[i] = new PointF(c + (float)Math.Cos(a) * r, c + (float)Math.Sin(a) * r);
                    }
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddPolygon(pts);
                        using (var outPen = new Pen(doughEdge, 1.8f * sc) { LineJoin = LineJoin.Round })
                        using (var fill = new SolidBrush(dough))
                        using (var icingPen = new Pen(icingMain, 1.9f * sc) { LineJoin = LineJoin.Round })
                        using (var dotB = new SolidBrush(icingAccent))
                        {
                            g.DrawPath(outPen, gp);
                            g.FillPath(fill, gp);
                            g.DrawPath(icingPen, gp);
                            g.FillEllipse(dotB, c - 2.0f * sc, c - 2.0f * sc, 4.0f * sc, 4.0f * sc);
                        }
                    }
                }
                else // Tree Cookie with Frosting Zigzag
                {
                    var pts = new[]
                    {
                        new PointF(13.0f * sc, 2.8f * sc),
                        new PointF(21.2f * sc, 18.8f * sc),
                        new PointF(15.2f * sc, 18.8f * sc),
                        new PointF(15.2f * sc, 22.8f * sc),
                        new PointF(10.8f * sc, 22.8f * sc),
                        new PointF(10.8f * sc, 18.8f * sc),
                        new PointF(4.8f * sc, 18.8f * sc)
                    };
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddPolygon(pts);
                        using (var outPen = new Pen(doughEdge, 1.7f * sc) { LineJoin = LineJoin.Round })
                        using (var fill = new SolidBrush(dough))
                        using (var glazePen = new Pen(icingAccent, 2.1f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        using (var dotB = new SolidBrush(icingMain))
                        {
                            g.DrawPath(outPen, gp);
                            g.FillPath(fill, gp);
                            g.DrawLines(glazePen, new[]
                            {
                                new PointF(10.2f * sc, 9.6f * sc),
                                new PointF(15.8f * sc, 11.4f * sc),
                                new PointF(8.6f * sc, 15.2f * sc),
                                new PointF(17.8f * sc, 16.8f * sc)
                            });
                            g.FillEllipse(dotB, 11.6f * sc, 5.0f * sc, 2.8f * sc, 2.8f * sc);
                        }
                    }
                }
            });
        }

        private static SnowflakeSprite PaintSparkleSprite(int sz, Color col, Color core)
        {
            return RenderToSprite(sz, g =>
            {
                float c = sz * 0.5f;
                float rLong = sz * 0.44f;
                float rInner = sz * 0.13f;
                var pts = new[]
                {
                    new PointF(c, c - rLong),
                    new PointF(c + rInner, c - rInner),
                    new PointF(c + rLong, c),
                    new PointF(c + rInner, c + rInner),
                    new PointF(c, c + rLong),
                    new PointF(c - rInner, c + rInner),
                    new PointF(c - rLong, c),
                    new PointF(c - rInner, c - rInner)
                };
                using (var gp = new GraphicsPath())
                {
                    gp.AddPolygon(pts);
                    using (var glowB = new SolidBrush(Color.FromArgb(135, col)))
                    using (var fill = new SolidBrush(Color.FromArgb(255, col)))
                    using (var centerB = new SolidBrush(Color.FromArgb(245, core)))
                    {
                        g.FillEllipse(glowB, c - rLong * 0.62f, c - rLong * 0.62f, rLong * 1.24f, rLong * 1.24f);
                        g.FillPath(fill, gp);
                        g.FillEllipse(centerB, c - rInner * 0.78f, c - rInner * 0.78f, rInner * 1.56f, rInner * 1.56f);
                    }
                }
            });
        }

        private static Color ShadeJewel(Color col, float factor)
        {
            // Keep pearl/white baubles crisp cool ice-silver instead of dark mud gray
            if (col.R > 215 && col.G > 215 && col.B > 215)
                return Color.FromArgb(255, 174, 202, 232);
            return Color.FromArgb(
                255,
                Math.Max(0, Math.Min(255, (int)(col.R * factor))),
                Math.Max(0, Math.Min(255, (int)(col.G * factor * 0.94f))),
                Math.Max(0, Math.Min(255, (int)(col.B * factor * 1.04f))));
        }

        private static SnowflakeSprite PaintOrnamentSprite(int sz, Color col)
        {
            return RenderToSprite(sz, g =>
            {
                float c = sz * 0.5f;
                float r = sz * 0.35f;
                Color pure = Color.FromArgb(255, col);
                Color light = Blend(pure, Color.White, 0.34f);
                Color deep = ShadeJewel(pure, 0.70f);
                Color rim = ShadeJewel(pure, 0.45f);

                using (var outPen = new Pen(Color.FromArgb(195, rim), 1.15f))
                using (var grad = new LinearGradientBrush(new PointF(c - r, c - r), new PointF(c + r, c + r), light, deep))
                using (var cap = new SolidBrush(Color.FromArgb(255, 250, 202, 58)))
                using (var ringPen = new Pen(Color.FromArgb(230, 250, 202, 58), Math.Max(1.0f, sz * 0.055f)))
                using (var shine = new SolidBrush(Color.FromArgb(230, Color.White)))
                {
                    var cb = new ColorBlend(3);
                    cb.Colors = new[] { light, pure, deep };
                    cb.Positions = new[] { 0f, 0.45f, 1f };
                    grad.InterpolationColors = cb;

                    float bx = c - r;
                    float by = c - r + 1.4f;
                    g.DrawEllipse(ringPen, c - r * 0.16f, by - r * 0.45f, r * 0.32f, r * 0.32f);
                    g.FillEllipse(grad, bx, by, r * 2f, r * 2f);
                    g.DrawEllipse(outPen, bx, by, r * 2f, r * 2f);
                    g.FillRectangle(cap, c - r * 0.32f, by - r * 0.22f, r * 0.64f, r * 0.34f);
                    g.FillEllipse(shine, c - r * 0.50f, by + r * 0.34f, r * 0.34f, r * 0.26f);
                }
            });
        }

        private static SnowflakeSprite PaintFlakeSprite(int sz, Color col)
        {
            return RenderToSprite(sz, g =>
            {
                float c = sz * 0.5f;
                float r = sz * 0.41f;
                using (var outPen = new Pen(Color.FromArgb(95, 16, 34, 58), Math.Max(1.5f, sz * 0.12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (var armPen = new Pen(Color.FromArgb(255, col), Math.Max(1.3f, sz * 0.09f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int k = 0; k < 6; k++)
                    {
                        double a = k * Math.PI / 3.0;
                        float dx = (float)Math.Cos(a) * r;
                        float dy = (float)Math.Sin(a) * r;
                        g.DrawLine(outPen, c, c, c + dx, c + dy);
                        g.DrawLine(armPen, c, c, c + dx, c + dy);

                        float bx = c + dx * 0.58f;
                        float by = c + dy * 0.58f;
                        float tl = r * 0.32f;
                        foreach (double d in new[] { -0.62, 0.62 })
                        {
                            float tx = bx + (float)Math.Cos(a + d) * tl;
                            float ty = by + (float)Math.Sin(a + d) * tl;
                            g.DrawLine(armPen, bx, by, tx, ty);
                        }
                    }
                }
            });
        }

        private static SnowflakeSprite RenderToSprite(int sz, Action<Graphics> draw)
        {
            var sp = new SnowflakeSprite(sz);
            using (var bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    draw(g);
                }

                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, sz, sz), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    int[] temp = new int[sz * sz];
                    for (int y = 0; y < sz; y++)
                    {
                        Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), temp, y * sz, sz);
                    }
                    for (int i = 0; i < temp.Length; i++)
                        sp.Pixels[i] = unchecked((uint)temp[i]);
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }
            }
            return sp;
        }

        private static int ClampOdd(int v, int min, int max)
        {
            if (v < min) v = min;
            if (v > max) v = max;
            if ((v & 1) == 0) v++;
            return v;
        }

        private static Color FromArgbInt(int argb)
        {
            return Color.FromArgb(unchecked((int)(0xFF000000u | (uint)argb)));
        }

        private static Color Blend(Color a, Color b, float t)
        {
            float inv = 1f - t;
            return Color.FromArgb(
                255,
                Math.Max(0, Math.Min(255, (int)(a.R * inv + b.R * t))),
                Math.Max(0, Math.Min(255, (int)(a.G * inv + b.G * t))),
                Math.Max(0, Math.Min(255, (int)(a.B * inv + b.B * t))));
        }
    }

    internal sealed class CursorTrailEngine
    {
        public const int MaxParticles = 320;
        private readonly TrailParticle[] _particles = new TrailParticle[MaxParticles];
        private readonly List<Rectangle> _monitors = new List<Rectangle>();
        private readonly Random _rng = new Random();

        private int _writeCursor;
        private uint _nextEmitId = 1;
        private int _emitSeq;
        private float _prevMouseX;
        private float _prevMouseY;
        private bool _hasPrevMouse;
        private float _accumDist;

        private bool _hasLastGarland;
        private int _lastGarlandSlot;
        private uint _lastGarlandEmitId;
        private float _lastGarlandX;
        private float _lastGarlandY;

        public TrailParticle[] Particles { get { return _particles; } }
        public int ActiveCount { get; private set; }

        public CursorTrailEngine(IList<Rectangle> monitors)
        {
            UpdateMonitors(monitors);
        }

        public void UpdateMonitors(IList<Rectangle> monitors)
        {
            _monitors.Clear();
            if (monitors != null)
            {
                for (int i = 0; i < monitors.Count; i++)
                    _monitors.Add(monitors[i]);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _particles.Length; i++)
                _particles[i].Active = false;
            _writeCursor = 0;
            ActiveCount = 0;
            _emitSeq = 0;
            _hasPrevMouse = false;
            _hasLastGarland = false;
            _accumDist = 0f;
        }

        public void Step(float dt, SnowSettings s)
        {
            if (s == null || !s.CursorTrailEnabled)
            {
                if (ActiveCount > 0 || _hasPrevMouse)
                    Clear();
                return;
            }

            TrailSpriteCache.EnsureBuilt(s);

            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                float cx = pt.X;
                float cy = pt.Y;
                if (!_hasPrevMouse)
                {
                    _prevMouseX = cx;
                    _prevMouseY = cy;
                    _hasPrevMouse = true;
                }
                else
                {
                    float dx = cx - _prevMouseX;
                    float dy = cy - _prevMouseY;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 0.5f)
                    {
                        float spacing = ComputeSpacing(s);
                        if (dist > 320f)
                        {
                            // Teleport / monitor jump: reset wire link cleanly
                            _hasLastGarland = false;
                            EmitParticle(cx, cy, 0f, 0f, s);
                        }
                        else
                        {
                            _accumDist += dist;
                            float ux = dx / dist;
                            float uy = dy / dist;
                            float stepBack = _accumDist;
                            while (_accumDist >= spacing)
                            {
                                _accumDist -= spacing;
                                float frac = 1f - (_accumDist / Math.Max(0.01f, stepBack));
                                float ex = _prevMouseX + dx * frac;
                                float ey = _prevMouseY + dy * frac;
                                EmitParticle(ex, ey, ux * 16f, uy * 16f, s);
                            }
                        }
                        _prevMouseX = cx;
                        _prevMouseY = cy;
                    }
                    else
                    {
                        // Break garland chain cleanly if cursor pauses
                        if (ActiveCount == 0) _hasLastGarland = false;
                    }
                }
            }

            int alive = 0;
            for (int i = 0; i < _particles.Length; i++)
            {
                if (!_particles[i].Active) continue;
                _particles[i].Life += dt;
                if (_particles[i].Life >= _particles[i].MaxLife)
                {
                    _particles[i].Active = false;
                    continue;
                }

                float ratio = _particles[i].Life / _particles[i].MaxLife;
                if (_particles[i].Kind == TrailParticleKind.Bulb)
                {
                    // Gentle gravity sag on garland bulbs
                    _particles[i].Vy += 12f * dt;
                    _particles[i].Vx *= 0.94f;
                    _particles[i].X += _particles[i].Vx * dt;
                    _particles[i].Y += _particles[i].Vy * dt;
                }
                else
                {
                    _particles[i].X += _particles[i].Vx * dt;
                    _particles[i].Y += _particles[i].Vy * dt;
                    _particles[i].Vy += 26f * dt;
                    _particles[i].Vx *= 0.96f;
                }

                int mon = FindMonitorIndex(_particles[i].X, _particles[i].Y);
                if (mon < 0)
                {
                    _particles[i].Active = false;
                    continue;
                }
                _particles[i].MonitorIndex = mon;

                float fade = ratio < 0.10f
                    ? (0.85f + 0.15f * (ratio / 0.10f))
                    : (ratio < 0.62f
                        ? 1.0f
                        : Math.Max(0f, 1f - ((ratio - 0.62f) / 0.38f)));
                _particles[i].Alpha = (byte)Math.Max(0, Math.Min(255, (int)(fade * 255f)));
                alive++;
            }
            ActiveCount = alive;
        }

        private float ComputeSpacing(SnowSettings s)
        {
            float sizeScale = Math.Max(0.5f, Math.Min(2.0f, s.CursorTrailSizePercent / 100f));
            float densityScale = Math.Max(0.4f, Math.Min(2.0f, s.CursorTrailDensityPercent / 100f));
            float baseSp = s.CursorTrailStyle == 0 ? 22f : (s.CursorTrailStyle == 4 ? 14f : 20f);
            float sp = baseSp * (0.72f + 0.28f * sizeScale) / densityScale;
            return Math.Max(8f, Math.Min(54f, sp));
        }

        private void EmitParticle(float x, float y, float inheritVx, float inheritVy, SnowSettings s)
        {
            int mon = FindMonitorIndex(x, y);
            if (mon < 0) return;

            int seq = _emitSeq++;
            TrailParticleKind kind = PickKind(s.CursorTrailStyle, seq);
            float lengthMul = Math.Max(0.4f, Math.Min(2.5f, s.CursorTrailLengthPercent / 100f));
            float baseLife = (kind == TrailParticleKind.Bulb || kind == TrailParticleKind.Ornament) ? 1.18f : 0.98f;
            float maxLife = baseLife * lengthMul * (0.90f + (float)_rng.NextDouble() * 0.20f);

            int slot = _writeCursor;
            _writeCursor = (_writeCursor + 1) % _particles.Length;

            uint emitId = _nextEmitId++;
            if (_nextEmitId == 0) _nextEmitId = 1;

            // Ordered sequential color cycling OR dynamic random order over active 4 palette colors
            byte variant;
            if (s.CursorTrailRandomOrderEnabled)
            {
                variant = (byte)_rng.Next(4);
            }
            else
            {
                int[] order = s.GetActiveTrailOrder();
                variant = (byte)(order[seq % order.Length] & 3);
            }
            bool tightOrder = (kind == TrailParticleKind.Bulb || kind == TrailParticleKind.Ornament || s.CursorTrailStyle == 0 || s.CursorTrailStyle == 5);
            float jitterX = ((float)_rng.NextDouble() - 0.5f) * (tightOrder ? 2.0f : 9.0f);
            float jitterY = ((float)_rng.NextDouble() - 0.5f) * (tightOrder ? 2.0f : 8.0f);

            var p = new TrailParticle
            {
                Active = true,
                EmitId = emitId,
                Kind = kind,
                MonitorIndex = mon,
                X = x + jitterX,
                Y = y + jitterY,
                Vx = inheritVx * 0.22f + ((float)_rng.NextDouble() - 0.5f) * (tightOrder ? 5f : 26f),
                Vy = inheritVy * 0.22f + (tightOrder ? 3f : -10f + (float)_rng.NextDouble() * 24f),
                Life = 0f,
                MaxLife = maxLife,
                Variant = variant,
                Alpha = 255,
                HasWirePrev = false
            };

            if (kind == TrailParticleKind.Bulb)
            {
                if (_hasLastGarland && _particles[_lastGarlandSlot].Active && _particles[_lastGarlandSlot].EmitId == _lastGarlandEmitId)
                {
                    float distSq = (p.X - _lastGarlandX) * (p.X - _lastGarlandX) + (p.Y - _lastGarlandY) * (p.Y - _lastGarlandY);
                    if (distSq <= 110f * 110f && _particles[_lastGarlandSlot].MonitorIndex == mon)
                    {
                        p.HasWirePrev = true;
                        p.WirePrevSlot = _lastGarlandSlot;
                        p.WirePrevEmitId = _lastGarlandEmitId;
                        p.WirePrevX = _lastGarlandX;
                        p.WirePrevY = _lastGarlandY;
                        p.WireColor = unchecked((uint)Color.FromArgb(210, 32, 64, 46).ToArgb());
                    }
                }
                _lastGarlandSlot = slot;
                _lastGarlandEmitId = emitId;
                _lastGarlandX = p.X;
                _lastGarlandY = p.Y;
                _hasLastGarland = true;
            }
            else
            {
                _hasLastGarland = false;
            }

            _particles[slot] = p;
        }

        private static TrailParticleKind PickKind(int style, int seq)
        {
            switch (style)
            {
                case 0: return TrailParticleKind.Bulb;
                case 1: return TrailParticleKind.CandyCane;
                case 2:
                    int c = seq % 3;
                    if (c == 0) return TrailParticleKind.CookieMan;
                    if (c == 1) return TrailParticleKind.CookieStar;
                    return TrailParticleKind.CookieTree;
                case 3: return TrailParticleKind.Snowflake;
                case 4: return TrailParticleKind.Sparkle;
                case 5: return TrailParticleKind.Ornament;
                default: // 6: Festive Mix (clean ordered assortment)
                    int m = seq % 8;
                    switch (m)
                    {
                        case 0: return TrailParticleKind.Bulb;
                        case 1: return TrailParticleKind.CandyCane;
                        case 2: return TrailParticleKind.CookieMan;
                        case 3: return TrailParticleKind.Ornament;
                        case 4: return TrailParticleKind.Sparkle;
                        case 5: return TrailParticleKind.CookieStar;
                        case 6: return TrailParticleKind.Snowflake;
                        default: return TrailParticleKind.CookieTree;
                    }
            }
        }

        private int FindMonitorIndex(float x, float y)
        {
            int ix = (int)Math.Round(x);
            int iy = (int)Math.Round(y);
            for (int i = 0; i < _monitors.Count; i++)
            {
                if (_monitors[i].Contains(ix, iy))
                    return i;
            }
            return _monitors.Count > 0 ? 0 : -1;
        }
    }
}
