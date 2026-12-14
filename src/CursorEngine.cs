using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace DesktopSnow
{
    internal sealed class CursorVisualSpec
    {
        public int Shape;
        public int Decor;
        public Color Primary;
        public Color Accent;
        public int SizePx;
        public string CustomFilePath;
        public int CustomHotspotMode;
    }

    internal static class CursorEngine
    {
        private static readonly object _sync = new object();
        private static string _cachedKey = "";
        private static bool _appliedNormal;
        private static bool _appliedHandToo;

        public static string[] GetThemeNamesForShape(int shape)
        {
            switch (shape)
            {
                case 1: // Santa Hat
                    return new[]
                    {
                        "Классика Санты (красный/белый)",
                        "Изумрудный эльф (зелёный/золото)",
                        "Синий бархат (синий/белый)",
                        "Розовый зефир (розовый/белый)",
                        "Ночной волшебник (фиолетовый/золото)"
                    };
                case 2: // Magic Wand
                    return new[]
                    {
                        "Золотая фея (золото/крем)",
                        "Ледяная искра (голубой/белый)",
                        "Розовая магия (розовый/белый)",
                        "Изумрудное чудо (мята/золото)",
                        "Звёздный аметист (сиреневый/золото)"
                    };
                case 3: // Candy Cane
                    return new[]
                    {
                        "Классическая (красно-белая)",
                        "Мятно-снежная (мятный/белый)",
                        "Зимний лёд (голубой/белый)",
                        "Золотой леденец (золото/крем)",
                        "Ягодная карамель (розовый/белый)"
                    };
                case 4: // Christmas Tree
                    return new[]
                    {
                        "Лесная классика (зелёная/золото)",
                        "Заснеженная голубая ель",
                        "Изумрудный блеск (яркая)",
                        "Зимний аметист (фиолетовая)",
                        "Золотая ёлка (золото/крем)"
                    };
                case 5: // Winter Mitten
                    return new[]
                    {
                        "Зимняя синяя (синий/белый)",
                        "Варежка Санты (красный/белый)",
                        "Мятный уют (бирюза/белый)",
                        "Золотой кашемир (золото/крем)",
                        "Фиолетовая сказка (сиреневый/белый)"
                    };
                default: // 0: Crystal Arrow
                    return new[]
                    {
                        "Ледяной кристалл (голубой/белый)",
                        "Снежная классика (серебро/синий)",
                        "Северное сияние (бирюза/крем)",
                        "Золотой лёд (золото/белый)",
                        "Аметистовый иней (сиреневый/белый)"
                    };
            }
        }

        public static string GetDecorDisplayName(int decor)
        {
            switch (decor)
            {
                case 1: return "Снежинка";
                case 2: return "Золотая звезда";
                case 3: return "Ёлочный шарик";
                case 4: return "Колокольчик";
                default: return "Без декора";
            }
        }

        public static void ResolveThemeSpec(int shape, int themeIdx, out Color primary, out Color accent, out int decor)
        {
            int sh = Math.Max(0, Math.Min(5, shape));
            int th = Math.Max(0, Math.Min(4, themeIdx));
            switch (sh)
            {
                case 1: // Santa Hat
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 30, 168, 86); accent = Color.FromArgb(255, 255, 216, 80); decor = 4; return;
                        case 2: primary = Color.FromArgb(255, 42, 110, 224); accent = Color.White; decor = 1; return;
                        case 3: primary = Color.FromArgb(255, 236, 76, 152); accent = Color.White; decor = 2; return;
                        case 4: primary = Color.FromArgb(255, 126, 70, 232); accent = Color.FromArgb(255, 255, 216, 90); decor = 2; return;
                        default: primary = Color.FromArgb(255, 218, 42, 56); accent = Color.FromArgb(255, 248, 251, 255); decor = 1; return;
                    }
                case 2: // Magic Wand
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 70, 196, 255); accent = Color.White; decor = 1; return;
                        case 2: primary = Color.FromArgb(255, 255, 100, 176); accent = Color.FromArgb(255, 255, 240, 250); decor = 2; return;
                        case 3: primary = Color.FromArgb(255, 44, 212, 140); accent = Color.FromArgb(255, 255, 240, 156); decor = 2; return;
                        case 4: primary = Color.FromArgb(255, 178, 102, 255); accent = Color.FromArgb(255, 255, 232, 133); decor = 2; return;
                        default: primary = Color.FromArgb(255, 255, 204, 62); accent = Color.FromArgb(255, 255, 247, 198); decor = 2; return;
                    }
                case 3: // Candy Cane
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 36, 206, 155); accent = Color.White; decor = 0; return;
                        case 2: primary = Color.FromArgb(255, 56, 178, 255); accent = Color.White; decor = 1; return;
                        case 3: primary = Color.FromArgb(255, 242, 168, 29); accent = Color.FromArgb(255, 255, 248, 222); decor = 0; return;
                        case 4: primary = Color.FromArgb(255, 240, 78, 152); accent = Color.White; decor = 0; return;
                        default: primary = Color.FromArgb(255, 232, 46, 62); accent = Color.White; decor = 0; return;
                    }
                case 4: // Christmas Tree
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 34, 168, 156); accent = Color.White; decor = 1; return;
                        case 2: primary = Color.FromArgb(255, 20, 150, 76); accent = Color.FromArgb(255, 255, 228, 100); decor = 2; return;
                        case 3: primary = Color.FromArgb(255, 108, 70, 216); accent = Color.FromArgb(255, 255, 224, 102); decor = 0; return;
                        case 4: primary = Color.FromArgb(255, 226, 162, 32); accent = Color.FromArgb(255, 255, 248, 204); decor = 0; return;
                        default: primary = Color.FromArgb(255, 30, 174, 82); accent = Color.FromArgb(255, 255, 214, 72); decor = 0; return;
                    }
                case 5: // Winter Mitten
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 218, 46, 66); accent = Color.White; decor = 0; return;
                        case 2: primary = Color.FromArgb(255, 38, 184, 146); accent = Color.White; decor = 0; return;
                        case 3: primary = Color.FromArgb(255, 232, 156, 36); accent = Color.FromArgb(255, 255, 246, 216); decor = 0; return;
                        case 4: primary = Color.FromArgb(255, 148, 84, 232); accent = Color.White; decor = 0; return;
                        default: primary = Color.FromArgb(255, 58, 124, 228); accent = Color.White; decor = 0; return;
                    }
                default: // 0: Crystal Arrow
                    switch (th)
                    {
                        case 1: primary = Color.FromArgb(255, 226, 240, 255); accent = Color.FromArgb(255, 46, 123, 232); decor = 1; return;
                        case 2: primary = Color.FromArgb(255, 38, 216, 164); accent = Color.FromArgb(255, 255, 255, 208); decor = 2; return;
                        case 3: primary = Color.FromArgb(255, 255, 200, 52); accent = Color.White; decor = 2; return;
                        case 4: primary = Color.FromArgb(255, 181, 92, 255); accent = Color.FromArgb(255, 245, 232, 255); decor = 1; return;
                        default: primary = Color.FromArgb(255, 66, 184, 255); accent = Color.White; decor = 1; return;
                    }
            }
        }

        public static void RandomizeCursor(Random rng, SnowSettings s)
        {
            if (rng == null || s == null) return;
            int prevKind = s.CursorKind;
            int shape = rng.Next(SnowSettings.CursorShapeCount);
            if (shape == prevKind && SnowSettings.CursorShapeCount > 1)
                shape = (shape + 1 + rng.Next(SnowSettings.CursorShapeCount - 1)) % SnowSettings.CursorShapeCount;

            double hue1 = rng.NextDouble() * 360.0;
            Color primary = ColorFromHsv(hue1, 0.72 + rng.NextDouble() * 0.26, 0.78 + rng.NextDouble() * 0.18);
            Color accent;
            if (rng.Next(2) == 0)
            {
                accent = rng.Next(2) == 0 ? Color.White : Color.FromArgb(255, 255, 236, 136);
            }
            else
            {
                double hue2 = (hue1 + 140.0 + rng.NextDouble() * 80.0) % 360.0;
                accent = ColorFromHsv(hue2, 0.70 + rng.NextDouble() * 0.25, 0.90);
            }

            if (Math.Abs(primary.R - accent.R) + Math.Abs(primary.G - accent.G) + Math.Abs(primary.B - accent.B) < 180)
                accent = Color.White;

            // Keep candy cane body light enough for dark-ink rim readability if hue2 is dark
            if (shape == 3 && (accent.R + accent.G + accent.B) < 420)
                accent = Color.White;

            int decor = (shape == 3 || shape == 5)
                ? (rng.Next(3) == 0 ? 1 + rng.Next(4) : 0)
                : rng.Next(5);

            s.CursorPreset = -1;
            s.CursorKind = shape;
            s.SetActiveCursorUseCustom(true);
            s.SetActiveCursorPrimaryArgb(primary.ToArgb());
            s.SetActiveCursorAccentArgb(accent.ToArgb());
            s.SetActiveCursorDecor(decor);
        }

        internal static Color ColorFromHsv(double hueDeg, double sat, double val)
        {
            double h = ((hueDeg % 360.0) + 360.0) % 360.0;
            double c = val * sat;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = val - c;
            double r1 = 0, g1 = 0, b1 = 0;
            if (h < 60) { r1 = c; g1 = x; }
            else if (h < 120) { r1 = x; g1 = c; }
            else if (h < 180) { g1 = c; b1 = x; }
            else if (h < 240) { g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; b1 = c; }
            else { r1 = c; b1 = x; }
            return Color.FromArgb(
                255,
                Math.Max(0, Math.Min(255, (int)Math.Round((r1 + m) * 255.0))),
                Math.Max(0, Math.Min(255, (int)Math.Round((g1 + m) * 255.0))),
                Math.Max(0, Math.Min(255, (int)Math.Round((b1 + m) * 255.0))));
        }

        public static CursorVisualSpec ResolveVisualSpec(SnowSettings s)
        {
            if (s == null) s = new SnowSettings();
            var spec = new CursorVisualSpec
            {
                SizePx = Math.Max(24, Math.Min(64, s.CursorSizePx)),
                CustomFilePath = s.CursorCustomFilePath ?? "",
                CustomHotspotMode = Math.Max(0, Math.Min(2, s.CursorCustomHotspot))
            };

            // Modern per-shape model (when CursorPreset < 0)
            if (s.CursorPreset < 0)
            {
                int kind = Math.Max(0, Math.Min(SnowSettings.CursorShapeCount, s.CursorKind));
                if (kind == 6)
                {
                    spec.Shape = -1;
                    spec.Decor = 0;
                    spec.Primary = FromArgbInt(s.CursorPrimaryColorArgb);
                    spec.Accent = FromArgbInt(s.CursorAccentColorArgb);
                    return spec;
                }

                spec.Shape = kind;
                if (s.GetActiveCursorUseCustom())
                {
                    spec.Decor = Math.Max(0, Math.Min(4, s.GetActiveCursorDecor()));
                    spec.Primary = FromArgbInt(s.GetActiveCursorPrimaryArgb());
                    spec.Accent = FromArgbInt(s.GetActiveCursorAccentArgb());
                }
                else
                {
                    ResolveThemeSpec(kind, s.GetActiveCursorTheme(), out spec.Primary, out spec.Accent, out spec.Decor);
                }
                return spec;
            }

            switch (s.CursorPreset)
            {
                case 1: // Ice Crystal Arrow
                    spec.Shape = 0;
                    spec.Decor = 1;
                    spec.Primary = Color.FromArgb(255, 66, 184, 255);
                    spec.Accent = Color.White;
                    break;
                case 2: // Christmas Tree
                    spec.Shape = 4;
                    spec.Decor = 0;
                    spec.Primary = Color.FromArgb(255, 32, 162, 82);
                    spec.Accent = Color.FromArgb(255, 255, 214, 72);
                    break;
                case 3: // Candy Cane
                    spec.Shape = 3;
                    spec.Decor = 0;
                    spec.Primary = Color.FromArgb(255, 232, 46, 62);
                    spec.Accent = Color.White;
                    break;
                case 4: // Santa Hat
                    spec.Shape = 1;
                    spec.Decor = 1;
                    spec.Primary = Color.FromArgb(255, 218, 42, 56);
                    spec.Accent = Color.FromArgb(255, 248, 251, 255);
                    break;
                case 5: // Magic Star Wand
                    spec.Shape = 2;
                    spec.Decor = 2;
                    spec.Primary = Color.FromArgb(255, 255, 204, 62);
                    spec.Accent = Color.FromArgb(255, 255, 247, 198);
                    break;
                case 6: // Winter Mitten
                    spec.Shape = 5;
                    spec.Decor = 0;
                    spec.Primary = Color.FromArgb(255, 58, 124, 228);
                    spec.Accent = Color.White;
                    break;
                case 7: // Custom file
                    spec.Shape = -1;
                    spec.Decor = 0;
                    spec.Primary = FromArgbInt(s.CursorPrimaryColorArgb);
                    spec.Accent = FromArgbInt(s.CursorAccentColorArgb);
                    break;
                default: // 0: Custom creator
                    spec.Shape = Math.Max(0, Math.Min(5, s.CursorCustomShape));
                    spec.Decor = Math.Max(0, Math.Min(4, s.CursorCustomDecor));
                    spec.Primary = FromArgbInt(s.CursorPrimaryColorArgb);
                    spec.Accent = FromArgbInt(s.CursorAccentColorArgb);
                    break;
            }
            return spec;
        }

        private static Color FromArgbInt(int argb)
        {
            return Color.FromArgb(unchecked((int)(0xFF000000u | (uint)argb)));
        }

        public static void ApplyToCreatorPreset(SnowSettings s, int presetIndex)
        {
            if (s == null) return;
            int prev = s.CursorPreset;
            s.CursorPreset = presetIndex;
            CursorVisualSpec resolved = ResolveVisualSpec(s);
            if (resolved.Shape >= 0)
            {
                s.CursorCustomShape = resolved.Shape;
                s.CursorCustomDecor = resolved.Decor;
                s.CursorPrimaryColorArgb = resolved.Primary.ToArgb();
                s.CursorAccentColorArgb = resolved.Accent.ToArgb();
                s.CursorPreset = 0;
            }
            else
            {
                s.CursorPreset = prev;
            }
        }

        private static string BuildCacheKey(SnowSettings s, CursorVisualSpec spec)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4:X8}|{5:X8}|{6}|{7}|{8}",
                s.CursorPreset,
                s.CursorKind,
                spec.Shape,
                spec.Decor,
                spec.Primary.ToArgb(),
                spec.Accent.ToArgb(),
                spec.SizePx,
                spec.CustomHotspotMode,
                spec.CustomFilePath);
        }

        public static void ApplySystemCursor(SnowSettings s)
        {
            bool wantNormal = (s != null && s.CursorThemeEnabled);
            bool wantHand = (s != null && s.CursorReplaceHand);
            if (!wantNormal && !wantHand)
            {
                RestoreSystemCursors();
                return;
            }

            CursorVisualSpec spec = ResolveVisualSpec(s);
            string key = BuildCacheKey(s, spec);

            lock (_sync)
            {
                bool needsVisualRefresh = (_cachedKey != key);
                if (!needsVisualRefresh && _appliedNormal == wantNormal && _appliedHandToo == wantHand)
                    return;

                // Restore defaults before applying if user unchecked either Arrow or Hand replacement
                if ((_appliedNormal && !wantNormal) || (_appliedHandToo && !wantHand))
                {
                    try { NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0); } catch { }
                }

                bool normalOk = !wantNormal;
                if (wantNormal)
                {
                    IntPtr hNorm = BuildMasterCursor(s, spec);
                    if (hNorm != IntPtr.Zero)
                    {
                        normalOk = NativeMethods.SetSystemCursor(hNorm, NativeMethods.OCR_NORMAL);
                        if (!normalOk)
                            NativeMethods.DestroyCursor(hNorm);
                    }
                }

                bool handOk = !wantHand;
                if (wantHand)
                {
                    IntPtr hHand = BuildHandCursor(spec);
                    if (hHand != IntPtr.Zero)
                    {
                        handOk = NativeMethods.SetSystemCursor(hHand, NativeMethods.OCR_HAND);
                        if (!handOk)
                            NativeMethods.DestroyCursor(hHand);
                    }
                }

                _cachedKey = key;
                _appliedNormal = wantNormal && normalOk;
                _appliedHandToo = wantHand && handOk;
                SnowSettings.MarkCursorSessionActive(_appliedNormal || _appliedHandToo);
            }
        }

        public static void RestoreSystemCursors()
        {
            lock (_sync)
            {
                bool wasActive = _appliedNormal || _appliedHandToo || SnowSettings.WasCursorSessionDirty();
                _cachedKey = "";
                _appliedNormal = false;
                _appliedHandToo = false;

                if (wasActive)
                {
                    try { NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0); } catch { }
                }
                SnowSettings.MarkCursorSessionActive(false);
            }
        }

        public static void RecoverIfPreviousSessionDirty()
        {
            if (SnowSettings.WasCursorSessionDirty())
            {
                try { NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0); } catch { }
                SnowSettings.MarkCursorSessionActive(false);
            }
        }

        public static IntPtr BuildMasterCursor(SnowSettings s, CursorVisualSpec spec)
        {
            int sz = spec.SizePx;
            if (spec.Shape == -1 && !string.IsNullOrWhiteSpace(spec.CustomFilePath) && File.Exists(spec.CustomFilePath))
            {
                string ext = Path.GetExtension(spec.CustomFilePath).ToLowerInvariant();
                if (ext == ".cur" || ext == ".ico")
                {
                    IntPtr loaded = NativeMethods.LoadImage(
                        IntPtr.Zero,
                        spec.CustomFilePath,
                        NativeMethods.IMAGE_CURSOR,
                        sz,
                        sz,
                        NativeMethods.LR_LOADFROMFILE);
                    if (loaded != IntPtr.Zero)
                        return loaded;
                }

                try
                {
                    using (var img = Image.FromFile(spec.CustomFilePath))
                    using (var scaled = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
                    using (Graphics g = Graphics.FromImage(scaled))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        float ratio = Math.Min((sz - 2f) / img.Width, (sz - 2f) / img.Height);
                        float dw = img.Width * ratio;
                        float dh = img.Height * ratio;
                        float dx = (spec.CustomHotspotMode == 1) ? (sz - dw) * 0.5f : 1f;
                        float dy = (spec.CustomHotspotMode == 1) ? (sz - dh) * 0.5f : 1f;
                        g.DrawImage(img, dx, dy, dw, dh);

                        int hx = 2, hy = 2;
                        if (spec.CustomHotspotMode == 1) { hx = sz / 2; hy = sz / 2; }
                        else if (spec.CustomHotspotMode == 2) { hx = sz / 2; hy = 2; }
                        return CreateCursorFromBitmap(scaled, hx, hy);
                    }
                }
                catch
                {
                    // Fall through to painted winter arrow
                }
            }

            int hotX, hotY;
            using (Bitmap bmp = RenderCursorBitmap(spec, out hotX, out hotY))
            {
                return CreateCursorFromBitmap(bmp, hotX, hotY);
            }
        }

        public static IntPtr BuildHandCursor(CursorVisualSpec spec)
        {
            int sz = Math.Max(24, Math.Min(64, spec.SizePx));
            using (var bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
            {
                int hotX, hotY;
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    DrawHandCursorArt(g, sz, spec, out hotX, out hotY);
                }
                return CreateCursorFromBitmap(bmp, hotX, hotY);
            }
        }

        public static IntPtr BuildHandCursorForSettings(SnowSettings s)
        {
            CursorVisualSpec spec = ResolveVisualSpec(s);
            return BuildHandCursor(spec);
        }

        public static void DrawHandCursorPreview(Graphics g, int x, int y, int sz, SnowSettings s)
        {
            CursorVisualSpec spec = ResolveVisualSpec(s);
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            int hx, hy;
            DrawHandCursorArt(g, sz, spec, out hx, out hy);
            g.Restore(st);
        }

        private static void DrawHandCursorArt(Graphics g, int sz, CursorVisualSpec spec, out int hotX, out int hotY)
        {
            float sc = sz / 32f;
            hotX = Math.Max(1, (int)Math.Round(11.5f * sc));
            hotY = Math.Max(1, (int)Math.Round(3.2f * sc));

            Color primary = spec.Primary;
            Color accent = spec.Accent;
            Color darkOutline = Color.FromArgb(245, 16, 24, 38);
            Color deepTone = Mix(primary, Color.FromArgb(16, 28, 48), 0.36f);
            Color lightTone = Mix(primary, Color.White, 0.36f);

            using (var handPath = new GraphicsPath())
            {
                // Pointing index finger tip & shaft -> curled knuckles -> palm -> thumb -> wrist
                handPath.AddBezier(
                    new PointF(9.2f * sc, 13.6f * sc),
                    new PointF(9.2f * sc, 4.2f * sc),
                    new PointF(9.2f * sc, 2.4f * sc),
                    new PointF(11.5f * sc, 2.4f * sc));
                handPath.AddBezier(
                    new PointF(11.5f * sc, 2.4f * sc),
                    new PointF(13.8f * sc, 2.4f * sc),
                    new PointF(13.8f * sc, 4.2f * sc),
                    new PointF(13.8f * sc, 11.4f * sc));

                // Middle finger knuckle arch
                handPath.AddBezier(
                    new PointF(13.8f * sc, 11.4f * sc),
                    new PointF(14.8f * sc, 9.5f * sc),
                    new PointF(16.8f * sc, 9.6f * sc),
                    new PointF(17.5f * sc, 12.0f * sc));
                // Ring finger knuckle arch
                handPath.AddBezier(
                    new PointF(17.5f * sc, 12.0f * sc),
                    new PointF(18.6f * sc, 10.6f * sc),
                    new PointF(20.4f * sc, 10.8f * sc),
                    new PointF(20.9f * sc, 13.2f * sc));
                // Pinky knuckle & outer palm down to wrist
                handPath.AddBezier(
                    new PointF(20.9f * sc, 13.2f * sc),
                    new PointF(22.2f * sc, 12.4f * sc),
                    new PointF(23.8f * sc, 13.4f * sc),
                    new PointF(23.6f * sc, 16.4f * sc));
                handPath.AddBezier(
                    new PointF(23.6f * sc, 16.4f * sc),
                    new PointF(23.4f * sc, 19.6f * sc),
                    new PointF(22.0f * sc, 21.8f * sc),
                    new PointF(21.2f * sc, 23.2f * sc));

                handPath.AddLine(new PointF(21.2f * sc, 23.2f * sc), new PointF(9.6f * sc, 23.2f * sc));

                // Tucked cozy left thumb
                handPath.AddBezier(
                    new PointF(9.6f * sc, 23.2f * sc),
                    new PointF(7.2f * sc, 21.0f * sc),
                    new PointF(3.6f * sc, 17.6f * sc),
                    new PointF(4.2f * sc, 14.6f * sc));
                handPath.AddBezier(
                    new PointF(4.2f * sc, 14.6f * sc),
                    new PointF(4.8f * sc, 12.6f * sc),
                    new PointF(7.6f * sc, 13.2f * sc),
                    new PointF(9.2f * sc, 15.2f * sc));
                handPath.CloseFigure();

                using (var outPen = new Pen(darkOutline, 2.0f * sc) { LineJoin = LineJoin.Round })
                using (var fill = new LinearGradientBrush(new PointF(5f * sc, 4f * sc), new PointF(23f * sc, 23f * sc), lightTone, deepTone))
                using (var creasePen = new Pen(Color.FromArgb(135, darkOutline), 1.05f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawPath(outPen, handPath);
                    g.FillPath(fill, handPath);

                    // Subtle gloved finger crease ticks
                    g.DrawLine(creasePen, 13.8f * sc, 11.4f * sc, 13.8f * sc, 14.5f * sc);
                    g.DrawLine(creasePen, 17.5f * sc, 12.0f * sc, 17.3f * sc, 15.2f * sc);
                    g.DrawLine(creasePen, 20.9f * sc, 13.2f * sc, 20.5f * sc, 16.0f * sc);
                }
            }

            // Festive cuff matching active theme style
            if (spec.Shape == 3)
            {
                // Candy-cane striped cuff band
                using (var cuff = new GraphicsPath())
                {
                    var rf = new RectangleF(8.8f * sc, 22.8f * sc, 13.2f * sc, 4.6f * sc);
                    float r = 2.0f * sc;
                    cuff.AddArc(rf.X, rf.Y, r, r, 180, 90);
                    cuff.AddArc(rf.Right - r, rf.Y, r, r, 270, 90);
                    cuff.AddArc(rf.Right - r, rf.Bottom - r, r, r, 0, 90);
                    cuff.AddArc(rf.X, rf.Bottom - r, r, r, 90, 90);
                    cuff.CloseFigure();

                    using (var outPen = new Pen(darkOutline, 1.8f * sc) { LineJoin = LineJoin.Round })
                    using (var baseB = new SolidBrush(accent))
                    using (var stripePen = new Pen(primary, 2.2f * sc))
                    {
                        GraphicsState cs = g.Save();
                        g.SetClip(cuff);
                        g.FillPath(baseB, cuff);
                        for (float sx = 7f * sc; sx < 26f * sc; sx += 4.6f * sc)
                            g.DrawLine(stripePen, sx, 22f * sc, sx - 3.6f * sc, 28.4f * sc);
                        g.Restore(cs);
                        g.DrawPath(outPen, cuff);
                    }
                }
            }
            else
            {
                // Plush scalloped winter cuff in Accent color with crisp cool bottom shading
                Color cuffHi = accent;
                Color cuffSh = Mix(accent, Color.FromArgb(168, 194, 228), 0.45f);
                float[] pxList = { 10.2f, 13.2f, 16.4f, 19.6f };
                float pr = 2.3f * sc;
                float cy = 24.4f * sc;
                using (var outB = new SolidBrush(darkOutline))
                using (var bandOut = new Pen(darkOutline, 1.8f * sc) { LineJoin = LineJoin.Round })
                using (var cuffG = new LinearGradientBrush(new PointF(0, 22f * sc), new PointF(0, 27.6f * sc), cuffHi, cuffSh))
                {
                    float pad = 0.85f * sc;
                    for (int i = 0; i < pxList.Length; i++)
                    {
                        float px = pxList[i] * sc;
                        g.FillEllipse(outB, px - pr - pad, cy - pr - pad, (pr + pad) * 2f, (pr + pad) * 2f);
                    }
                    g.DrawRectangle(bandOut, 9.2f * sc, 23.0f * sc, 12.0f * sc, 3.8f * sc);
                    g.FillRectangle(cuffG, 9.2f * sc, 23.0f * sc, 12.0f * sc, 3.8f * sc);
                    for (int i = 0; i < pxList.Length; i++)
                    {
                        float px = pxList[i] * sc;
                        g.FillEllipse(cuffG, px - pr, cy - pr, pr * 2f, pr * 2f);
                    }
                }
            }

            // Tiny contrasting winter motif on back of glove
            using (var starPen = new Pen(Color.FromArgb(220, accent), 1.0f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float mx = 15.2f * sc;
                float my = 18.6f * sc;
                float mr = 1.9f * sc;
                g.DrawLine(starPen, mx - mr, my, mx + mr, my);
                g.DrawLine(starPen, mx, my - mr, mx, my + mr);
            }
        }

        private static IntPtr CreateCursorFromBitmap(Bitmap bmp, int hotX, int hotY)
        {
            IntPtr tmpIcon = bmp.GetHicon();
            try
            {
                NativeMethods.ICONINFO info;
                if (!NativeMethods.GetIconInfo(tmpIcon, out info))
                    return IntPtr.Zero;
                try
                {
                    info.fIcon = false;
                    info.xHotspot = Math.Max(0, Math.Min(bmp.Width - 1, hotX));
                    info.yHotspot = Math.Max(0, Math.Min(bmp.Height - 1, hotY));
                    return NativeMethods.CreateIconIndirect(ref info);
                }
                finally
                {
                    if (info.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(info.hbmColor);
                    if (info.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(info.hbmMask);
                }
            }
            finally
            {
                NativeMethods.DestroyIcon(tmpIcon);
            }
        }

        public static Bitmap RenderCursorBitmap(CursorVisualSpec spec, out int hotX, out int hotY)
        {
            int sz = Math.Max(24, Math.Min(64, spec.SizePx));
            var bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                DrawCursorArt(g, sz, spec, out hotX, out hotY);
            }
            return bmp;
        }

        public static void DrawCursorPreview(Graphics g, int x, int y, int sz, SnowSettings s)
        {
            CursorVisualSpec spec = ResolveVisualSpec(s);
            spec.SizePx = sz;
            if (spec.Shape == -1 && !string.IsNullOrWhiteSpace(spec.CustomFilePath) && File.Exists(spec.CustomFilePath))
            {
                try
                {
                    using (var img = Image.FromFile(spec.CustomFilePath))
                    {
                        g.DrawImage(img, new Rectangle(x, y, sz, sz));
                        return;
                    }
                }
                catch { }
            }

            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            int hx, hy;
            DrawCursorArt(g, sz, spec, out hx, out hy);
            g.Restore(st);
        }

        private static void DrawCursorArt(Graphics g, int sz, CursorVisualSpec spec, out int hotX, out int hotY)
        {
            float sc = sz / 32f;
            Color primary = spec.Primary;
            Color accent = spec.Accent;
            Color darkOutline = Color.FromArgb(245, 16, 24, 38);
            Color deepTone = Mix(primary, Color.FromArgb(16, 28, 48), 0.36f);
            Color lightTone = Mix(primary, Color.White, 0.38f);

            PointF decorPos = new PointF(21.5f * sc, 22.5f * sc);

            switch (spec.Shape)
            {
                case 1: // Santa Hat / Cozy Winter Cap
                    hotX = Math.Max(1, (int)Math.Round(2.5f * sc));
                    hotY = Math.Max(1, (int)Math.Round(2.5f * sc));
                    using (var hatPath = new GraphicsPath())
                    {
                        hatPath.AddBezier(
                            new PointF(4.0f * sc, 4.0f * sc),
                            new PointF(14.0f * sc, 3.5f * sc),
                            new PointF(23.5f * sc, 10.5f * sc),
                            new PointF(25.5f * sc, 19.5f * sc));
                        hatPath.AddLine(new PointF(25.5f * sc, 19.5f * sc), new PointF(9.0f * sc, 25.0f * sc));
                        hatPath.AddBezier(
                            new PointF(9.0f * sc, 25.0f * sc),
                            new PointF(6.5f * sc, 17.0f * sc),
                            new PointF(5.5f * sc, 10.0f * sc),
                            new PointF(4.0f * sc, 4.0f * sc));
                        hatPath.CloseFigure();

                        using (var outPen = new Pen(darkOutline, 2.2f * sc) { LineJoin = LineJoin.Round })
                        using (var fill = new LinearGradientBrush(new PointF(3f * sc, 3f * sc), new PointF(26f * sc, 25f * sc), lightTone, deepTone))
                        {
                            g.DrawPath(outPen, hatPath);
                            g.FillPath(fill, hatPath);
                        }
                    }
                    // Fluffy fur trim along base
                    for (int k = 0; k < 5; k++)
                    {
                        float t = k / 4f;
                        float cx = (8.5f + t * 17.5f) * sc;
                        float cy = (24.5f - t * 5.2f) * sc;
                        float r = 3.1f * sc;
                        using (var outB = new SolidBrush(darkOutline))
                        using (var furB = new SolidBrush(accent))
                        {
                            g.FillEllipse(outB, cx - r - 0.7f * sc, cy - r - 0.7f * sc, (r + 0.7f * sc) * 2f, (r + 0.7f * sc) * 2f);
                            g.FillEllipse(furB, cx - r, cy - r, r * 2f, r * 2f);
                        }
                    }
                    // Small bright tip pom-pom right near hotspot
                    {
                        float pr = 2.6f * sc;
                        using (var outB = new SolidBrush(darkOutline))
                        using (var pomB = new SolidBrush(accent))
                        {
                            g.FillEllipse(outB, 2.8f * sc - pr - 0.7f * sc, 2.8f * sc - pr - 0.7f * sc, (pr + 0.7f * sc) * 2f, (pr + 0.7f * sc) * 2f);
                            g.FillEllipse(pomB, 2.8f * sc - pr, 2.8f * sc - pr, pr * 2f, pr * 2f);
                        }
                    }
                    decorPos = new PointF(14.5f * sc, 14.5f * sc);
                    break;

                case 2: // Magic Star Wand
                    hotX = Math.Max(1, (int)Math.Round(3.0f * sc));
                    hotY = Math.Max(1, (int)Math.Round(3.0f * sc));
                    using (var wandOut = new Pen(darkOutline, 4.6f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var wandFill = new Pen(Color.FromArgb(255, 132, 82, 46), 2.8f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var wandShine = new Pen(accent, 1.1f * sc) { DashStyle = DashStyle.Dot })
                    {
                        PointF wStart = new PointF(10.5f * sc, 10.5f * sc);
                        PointF wEnd = new PointF(28.0f * sc, 28.0f * sc);
                        g.DrawLine(wandOut, wStart, wEnd);
                        g.DrawLine(wandFill, wStart, wEnd);
                        g.DrawLine(wandShine, new PointF(13f * sc, 13f * sc), new PointF(26.5f * sc, 26.5f * sc));
                    }
                    DrawFivePointStar(g, 9.2f * sc, 9.2f * sc, 7.6f * sc, 3.4f * sc, -0.58f, primary, accent, darkOutline, sc);
                    decorPos = new PointF(22.5f * sc, 13.5f * sc);
                    break;

                case 3: // Candy Cane Pointer (smooth geometric circular arc + tangent shaft + clipped barber stripes)
                    hotX = Math.Max(1, (int)Math.Round(3.5f * sc));
                    hotY = Math.Max(1, (int)Math.Round(4.5f * sc));
                    DrawCandyCane(
                        g,
                        cx: 10.0f * sc,
                        cy: 9.2f * sc,
                        angleDeg: -28f,
                        hookR: 4.5f * sc,
                        shaftLen: 17.5f * sc,
                        bodyW: 4.6f * sc,
                        outlinePad: 2.0f * sc,
                        stripeCol: primary,
                        baseCol: accent,
                        darkOutline: darkOutline);
                    decorPos = new PointF(10.5f * sc, 21.5f * sc);
                    break;

                case 4: // Christmas Tree Pointer (layered lush curved boughs + trunk + tinsel + baubles + crisp star)
                    {
                        double radTree = -22.0 * Math.PI / 180.0;
                        float tPx = 16.4f * sc;
                        float tPy = 18.0f * sc;
                        // Exact top tip of golden topper star in world space
                        float tipLocalY = -15.8f * sc;
                        hotX = Math.Max(1, (int)Math.Round(tPx - tipLocalY * Math.Sin(radTree)));
                        hotY = Math.Max(1, (int)Math.Round(tPy + tipLocalY * Math.Cos(radTree)));

                        GraphicsState treeState = g.Save();
                        g.TranslateTransform(tPx, tPy);
                        g.RotateTransform(-22f);

                        // 1. Sturdy warm wooden trunk
                        using (var trunkOut = new Pen(darkOutline, 1.9f * sc) { LineJoin = LineJoin.Round })
                        using (var trunkFill = new LinearGradientBrush(
                            new PointF(-2.2f * sc, 6.5f * sc), new PointF(2.2f * sc, 11.4f * sc),
                            Color.FromArgb(255, 146, 92, 52), Color.FromArgb(255, 86, 48, 22)))
                        {
                            var tr = new RectangleF(-2.1f * sc, 6.2f * sc, 4.2f * sc, 5.2f * sc);
                            g.DrawRectangle(trunkOut, tr.X, tr.Y, tr.Width, tr.Height);
                            g.FillRectangle(trunkFill, tr);
                        }

                        // 2. Three overlapping curved pine tiers (bottom -> middle -> top)
                        DrawTreeTier(g, sc, 0f, 0.2f, 10.2f, 7.6f, lightTone, deepTone, darkOutline);
                        DrawTreeTier(g, sc, 0f, -5.4f, 7.8f, 7.2f, lightTone, deepTone, darkOutline);
                        DrawTreeTier(g, sc, 0f, -10.8f, 5.4f, 6.8f, lightTone, deepTone, darkOutline);

                        // 3. Soft shimmering tinsel garlands across bottom & middle tiers
                        using (var tinselOut = new Pen(Color.FromArgb(140, 48, 36, 12), 1.9f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        using (var tinselPen = new Pen(accent, 1.15f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawBezier(tinselOut, -4.2f * sc, -3.2f * sc, -1.2f * sc, -1.6f * sc, 2.0f * sc, -2.0f * sc, 4.5f * sc, -4.6f * sc);
                            g.DrawBezier(tinselPen, -4.2f * sc, -3.2f * sc, -1.2f * sc, -1.6f * sc, 2.0f * sc, -2.0f * sc, 4.5f * sc, -4.6f * sc);

                            g.DrawBezier(tinselOut, -6.4f * sc, 2.6f * sc, -1.8f * sc, 4.6f * sc, 2.8f * sc, 4.0f * sc, 6.8f * sc, 1.2f * sc);
                            g.DrawBezier(tinselPen, -6.4f * sc, 2.6f * sc, -1.8f * sc, 4.6f * sc, 2.8f * sc, 4.0f * sc, 6.8f * sc, 1.2f * sc);
                        }

                        // 4. Colorful jewel ornaments with crisp gleam
                        DrawMiniOrnament(g, -1.3f * sc, -5.0f * sc, 1.65f * sc, Color.FromArgb(255, 245, 52, 66), darkOutline, sc);
                        DrawMiniOrnament(g, 2.6f * sc, -0.4f * sc, 1.70f * sc, Color.FromArgb(255, 68, 178, 255), darkOutline, sc);
                        DrawMiniOrnament(g, -3.6f * sc, 0.8f * sc, 1.65f * sc, Color.FromArgb(255, 255, 206, 46), darkOutline, sc);
                        DrawMiniOrnament(g, -4.8f * sc, 5.2f * sc, 1.75f * sc, Color.FromArgb(255, 248, 72, 148), darkOutline, sc);
                        DrawMiniOrnament(g, 4.2f * sc, 5.4f * sc, 1.75f * sc, Color.FromArgb(255, 245, 52, 66), darkOutline, sc);

                        // 5. Crisp 5-point golden topper star with full ink outline so it stands out on white too
                        Color starWarm = Mix(accent, Color.FromArgb(255, 242, 172, 24), 0.35f);
                        DrawFivePointStar(g, 0f, -12.0f * sc, 3.8f * sc, 1.85f * sc, -(float)(Math.PI * 0.5), starWarm, Color.White, darkOutline, sc * 0.95f);

                        g.Restore(treeState);
                    }
                    decorPos = new PointF(24.5f * sc, 9.5f * sc);
                    break;

                case 5: // Cozy Winter Mitten (clean single contour palm+thumb + fluffy scalloped wool cuff + stitched snowflake)
                    {
                        double radMit = -30.0 * Math.PI / 180.0;
                        float mPx = 13.6f * sc;
                        float mPy = 15.8f * sc;
                        // Top dome apex maps right near (7, 5)
                        hotX = Math.Max(1, (int)Math.Round(mPx - (-12.0f * sc) * Math.Sin(radMit)));
                        hotY = Math.Max(1, (int)Math.Round(mPy + (-12.0f * sc) * Math.Cos(radMit)));

                        GraphicsState mitState = g.Save();
                        g.TranslateTransform(mPx, mPy);
                        g.RotateTransform(-30f);

                        // Unified non-self-intersecting palm + thumb silhouette
                        using (var mitPath = new GraphicsPath())
                        {
                            mitPath.AddBezier(
                                new PointF(-5.8f * sc, 5.2f * sc),
                                new PointF(-6.8f * sc, -1.2f * sc),
                                new PointF(-6.2f * sc, -12.0f * sc),
                                new PointF(0.0f * sc, -12.2f * sc));
                            mitPath.AddBezier(
                                new PointF(0.0f * sc, -12.2f * sc),
                                new PointF(5.6f * sc, -12.0f * sc),
                                new PointF(6.2f * sc, -6.2f * sc),
                                new PointF(5.5f * sc, -2.0f * sc));
                            // Outward protruding cozy thumb
                            mitPath.AddBezier(
                                new PointF(5.5f * sc, -2.0f * sc),
                                new PointF(8.8f * sc, -5.2f * sc),
                                new PointF(11.6f * sc, -3.2f * sc),
                                new PointF(10.6f * sc, 0.2f * sc));
                            mitPath.AddBezier(
                                new PointF(10.6f * sc, 0.2f * sc),
                                new PointF(9.6f * sc, 3.0f * sc),
                                new PointF(7.2f * sc, 4.4f * sc),
                                new PointF(5.8f * sc, 5.2f * sc));
                            mitPath.CloseFigure();

                            using (var outPen = new Pen(darkOutline, 2.0f * sc) { LineJoin = LineJoin.Round })
                            using (var fill = new LinearGradientBrush(new PointF(-6f * sc, -12f * sc), new PointF(10f * sc, 6f * sc), lightTone, deepTone))
                            using (var thumbSeam = new Pen(Color.FromArgb(120, darkOutline), 1.05f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            using (var knitPen = new Pen(Color.FromArgb(220, accent), 1.05f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            {
                                g.DrawPath(outPen, mitPath);
                                g.FillPath(fill, mitPath);

                                // Soft inner rim highlight on top dome
                                using (var hiPen = new Pen(Color.FromArgb(95, Color.White), 1.1f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                {
                                    g.DrawArc(hiPen, -4.6f * sc, -10.8f * sc, 8.8f * sc, 7.6f * sc, 200f, 115f);
                                }

                                // Subtle thumb crease defining separation from palm
                                g.DrawBezier(thumbSeam, 5.5f * sc, -2.0f * sc, 4.4f * sc, -0.4f * sc, 4.2f * sc, 1.4f * sc, 4.9f * sc, 2.8f * sc);

                                // Cozy tiny knitted snowflake motif centered cleanly on back of palm
                                float kx = -0.3f * sc;
                                float ky = -3.8f * sc;
                                float kr = 2.6f * sc;
                                for (int k = 0; k < 3; k++)
                                {
                                    double ka = k * Math.PI / 3.0;
                                    float dx = (float)Math.Cos(ka) * kr;
                                    float dy = (float)Math.Sin(ka) * kr;
                                    g.DrawLine(knitPen, kx - dx, ky - dy, kx + dx, ky + dy);
                                }
                            }
                        }

                        // Fluffy scalloped knitted wool cuff at wrist base (drawn cleanly as soft puffs with cool winter shadow)
                        Color cuffHi = accent;
                        Color cuffShadow = Mix(accent, Color.FromArgb(172, 198, 228), 0.45f);
                        float cuffY = 4.6f * sc;
                        float puffR = 2.25f * sc;
                        float[] puffXs = { -5.4f, -2.7f, 0.0f, 2.7f, 5.4f };

                        using (var outBrush = new SolidBrush(darkOutline))
                        using (var cuffGrad = new LinearGradientBrush(
                            new PointF(0, (4.0f) * sc), new PointF(0, (9.4f) * sc), cuffHi, cuffShadow))
                        {
                            float pad = 0.85f * sc;
                            for (int i = 0; i < puffXs.Length; i++)
                            {
                                float px = puffXs[i] * sc;
                                g.FillEllipse(outBrush, px - puffR - pad, cuffY - pad, (puffR + pad) * 2f, (puffR + pad) * 2f);
                            }
                            using (var bandOut = new Pen(darkOutline, 1.8f * sc) { LineJoin = LineJoin.Round })
                                g.DrawRectangle(bandOut, -5.8f * sc, 5.6f * sc, 11.6f * sc, 3.2f * sc);

                            g.FillRectangle(cuffGrad, -5.8f * sc, 5.6f * sc, 11.6f * sc, 3.2f * sc);
                            for (int i = 0; i < puffXs.Length; i++)
                            {
                                float px = puffXs[i] * sc;
                                g.FillEllipse(cuffGrad, px - puffR, cuffY, puffR * 2f, puffR * 2f);
                            }
                        }

                        g.Restore(mitState);
                    }
                    decorPos = new PointF(24.8f * sc, 8.8f * sc);
                    break;

                default: // 0: Crisp Crystal Arrow (cleanest precision pointer)
                    hotX = Math.Max(1, (int)Math.Round(2.0f * sc));
                    hotY = Math.Max(1, (int)Math.Round(2.0f * sc));
                    var pts = new[]
                    {
                        new PointF(2.2f * sc, 2.2f * sc),
                        new PointF(22.2f * sc, 14.8f * sc),
                        new PointF(13.8f * sc, 16.0f * sc),
                        new PointF(18.0f * sc, 25.0f * sc),
                        new PointF(14.8f * sc, 26.6f * sc),
                        new PointF(10.6f * sc, 17.6f * sc),
                        new PointF(5.6f * sc, 22.8f * sc)
                    };
                    using (var arrow = new GraphicsPath())
                    {
                        arrow.AddPolygon(pts);
                        using (var outPen = new Pen(darkOutline, 2.3f * sc) { LineJoin = LineJoin.Round })
                        using (var rimPen = new Pen(accent, 1.15f * sc) { LineJoin = LineJoin.Round })
                        using (var fill = new LinearGradientBrush(new PointF(2f * sc, 2f * sc), new PointF(22f * sc, 26f * sc), lightTone, deepTone))
                        {
                            g.DrawPath(outPen, arrow);
                            g.FillPath(fill, arrow);
                            g.DrawPath(rimPen, arrow);
                        }
                    }
                    // Specular upper bevel facet
                    using (var facet = new GraphicsPath())
                    {
                        facet.AddPolygon(new[]
                        {
                            new PointF(3.5f * sc, 4.0f * sc),
                            new PointF(19.2f * sc, 14.2f * sc),
                            new PointF(12.0f * sc, 14.8f * sc)
                        });
                        using (var fb = new SolidBrush(Color.FromArgb(85, Color.White)))
                            g.FillPath(fb, facet);
                    }
                    decorPos = new PointF(22.8f * sc, 22.8f * sc);
                    break;
            }

            DrawCursorDecor(g, spec.Decor, decorPos.X, decorPos.Y, sc, accent, darkOutline);
        }

        private static void DrawTreeTier(
            Graphics g, float sc, float cx, float apexY, float halfW, float tierH,
            Color lightTone, Color deepTone, Color darkOutline)
        {
            float botY = apexY + tierH;
            using (var gp = new GraphicsPath())
            {
                // Left flaring pine bough
                gp.AddBezier(
                    new PointF(cx * sc, apexY * sc),
                    new PointF((cx - halfW * 0.28f) * sc, (apexY + tierH * 0.42f) * sc),
                    new PointF((cx - halfW * 0.72f) * sc, (apexY + tierH * 0.78f) * sc),
                    new PointF((cx - halfW) * sc, botY * sc));
                // Gently scalloped curved bough bottom (two subtle pine arches)
                gp.AddBezier(
                    new PointF((cx - halfW) * sc, botY * sc),
                    new PointF((cx - halfW * 0.55f) * sc, (botY + 1.4f) * sc),
                    new PointF((cx - halfW * 0.15f) * sc, (botY + 1.4f) * sc),
                    new PointF(cx * sc, (botY + 0.6f) * sc));
                gp.AddBezier(
                    new PointF(cx * sc, (botY + 0.6f) * sc),
                    new PointF((cx + halfW * 0.15f) * sc, (botY + 1.4f) * sc),
                    new PointF((cx + halfW * 0.55f) * sc, (botY + 1.4f) * sc),
                    new PointF((cx + halfW) * sc, botY * sc));
                // Right flaring pine bough
                gp.AddBezier(
                    new PointF((cx + halfW) * sc, botY * sc),
                    new PointF((cx + halfW * 0.72f) * sc, (apexY + tierH * 0.78f) * sc),
                    new PointF((cx + halfW * 0.28f) * sc, (apexY + tierH * 0.42f) * sc),
                    new PointF(cx * sc, apexY * sc));
                gp.CloseFigure();

                using (var outPen = new Pen(darkOutline, 2.0f * sc) { LineJoin = LineJoin.Round })
                using (var fill = new LinearGradientBrush(
                    new PointF((cx - halfW * 0.35f) * sc, apexY * sc),
                    new PointF((cx + halfW * 0.35f) * sc, (botY + 1.4f) * sc),
                    lightTone, deepTone))
                {
                    g.DrawPath(outPen, gp);
                    g.FillPath(fill, gp);
                }
            }
        }

        private static void DrawMiniOrnament(Graphics g, float x, float y, float d, Color col, Color darkOutline, float sc)
        {
            using (var rim = new SolidBrush(Color.FromArgb(200, darkOutline)))
            using (var fill = new SolidBrush(col))
            using (var shine = new SolidBrush(Color.FromArgb(225, Color.White)))
            {
                float pad = 0.48f * sc;
                g.FillEllipse(rim, x - d * 0.5f - pad, y - d * 0.5f - pad, d + pad * 2f, d + pad * 2f);
                g.FillEllipse(fill, x - d * 0.5f, y - d * 0.5f, d, d);
                g.FillEllipse(shine, x - d * 0.28f, y - d * 0.30f, d * 0.35f, d * 0.30f);
            }
        }

        private static void DrawCursorDecor(Graphics g, int decor, float cx, float cy, float sc, Color accent, Color darkOutline)
        {
            if (decor <= 0) return;

            switch (decor)
            {
                case 1: // Crisp Snowflake Charm
                    float r = 4.6f * sc;
                    using (var outPen = new Pen(darkOutline, 1.8f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var armPen = new Pen(accent, 1.15f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            double a = k * Math.PI / 3.0;
                            float dx = (float)Math.Cos(a) * r;
                            float dy = (float)Math.Sin(a) * r;
                            g.DrawLine(outPen, cx - dx, cy - dy, cx + dx, cy + dy);
                            g.DrawLine(armPen, cx - dx, cy - dy, cx + dx, cy + dy);
                        }
                        using (var core = new SolidBrush(Color.White))
                            g.FillEllipse(core, cx - 1.3f * sc, cy - 1.3f * sc, 2.6f * sc, 2.6f * sc);
                    }
                    break;

                case 2: // Golden 4-Point Star
                    DrawFivePointStar(g, cx, cy, 4.8f * sc, 2.1f * sc, -0.3f, Color.FromArgb(255, 255, 212, 68), Color.White, darkOutline, sc * 0.75f);
                    break;

                case 3: // Glossy Christmas Ornament Ball
                    float br = 4.2f * sc;
                    using (var outB = new SolidBrush(darkOutline))
                    using (var bauble = new LinearGradientBrush(new PointF(cx - br, cy - br), new PointF(cx + br, cy + br), Color.FromArgb(255, 255, 92, 92), Color.FromArgb(255, 175, 22, 36)))
                    using (var shine = new SolidBrush(Color.FromArgb(215, Color.White)))
                    using (var cap = new SolidBrush(Color.FromArgb(255, 245, 200, 72)))
                    {
                        g.FillEllipse(outB, cx - br - 0.8f * sc, cy - br - 0.8f * sc, (br + 0.8f * sc) * 2f, (br + 0.8f * sc) * 2f);
                        g.FillEllipse(bauble, cx - br, cy - br, br * 2f, br * 2f);
                        g.FillRectangle(cap, cx - 1.4f * sc, cy - br - 1.6f * sc, 2.8f * sc, 2.0f * sc);
                        g.FillEllipse(shine, cx - 2.0f * sc, cy - 2.2f * sc, 2.0f * sc, 1.5f * sc);
                    }
                    break;

                case 4: // Golden Holiday Bell
                    using (var bell = new GraphicsPath())
                    {
                        bell.AddBezier(
                            new PointF(cx - 3.6f * sc, cy + 3.2f * sc),
                            new PointF(cx - 2.8f * sc, cy - 3.8f * sc),
                            new PointF(cx + 2.8f * sc, cy - 3.8f * sc),
                            new PointF(cx + 3.6f * sc, cy + 3.2f * sc));
                        bell.CloseFigure();
                        using (var outPen = new Pen(darkOutline, 1.6f * sc) { LineJoin = LineJoin.Round })
                        using (var gold = new SolidBrush(Color.FromArgb(255, 255, 212, 74)))
                        using (var bow = new SolidBrush(Color.FromArgb(255, 232, 46, 62)))
                        {
                            g.DrawPath(outPen, bell);
                            g.FillPath(gold, bell);
                            g.FillEllipse(gold, cx - 1.3f * sc, cy + 2.4f * sc, 2.6f * sc, 2.2f * sc);
                            g.FillEllipse(bow, cx - 1.8f * sc, cy - 4.4f * sc, 3.6f * sc, 2.0f * sc);
                        }
                    }
                    break;
            }
        }

        private static void DrawFivePointStar(
            Graphics g, float cx, float cy, float outerR, float innerR, float angleOffset,
            Color fillCol, Color rimCol, Color darkOutline, float sc)
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = angleOffset + i * (Math.PI / 5.0);
                float r = (i & 1) == 0 ? outerR : innerR;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
            }
            using (var gp = new GraphicsPath())
            {
                gp.AddPolygon(pts);
                using (var outPen = new Pen(darkOutline, Math.Max(1.2f, 1.8f * sc)) { LineJoin = LineJoin.Round })
                using (var fill = new SolidBrush(fillCol))
                using (var rim = new Pen(rimCol, Math.Max(0.8f, 0.9f * sc)) { LineJoin = LineJoin.Round })
                {
                    g.DrawPath(outPen, gp);
                    g.FillPath(fill, gp);
                    g.DrawPath(rim, gp);
                }
            }
        }

        internal static void DrawCandyCane(
            Graphics g, float cx, float cy, float angleDeg,
            float hookR, float shaftLen, float bodyW, float outlinePad,
            Color stripeCol, Color baseCol, Color darkOutline)
        {
            GraphicsState outerState = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angleDeg);

            using (var center = new GraphicsPath())
            {
                center.AddArc(-hookR, -hookR, hookR * 2f, hookR * 2f, 175f, 185f);
                center.AddLine(hookR, 0f, hookR, shaftLen);

                using (var outPen = new Pen(darkOutline, bodyW + outlinePad)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                })
                {
                    g.DrawPath(outPen, center);
                }

                using (var widenPen = new Pen(Color.Black, bodyW)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                })
                using (var bodyPath = (GraphicsPath)center.Clone())
                {
                    bodyPath.Widen(widenPen);
                    using (var bodyFill = new SolidBrush(baseCol))
                    {
                        g.FillPath(bodyFill, bodyPath);
                    }

                    GraphicsState clipState = g.Save();
                    g.SetClip(bodyPath, CombineMode.Replace);
                    g.RotateTransform(-38f);
                    float extent = hookR + shaftLen + bodyW + 10f;
                    float period = Math.Max(3.4f, bodyW * 1.15f);
                    float thick = period * 0.44f;
                    using (var stripeBrush = new SolidBrush(stripeCol))
                    {
                        for (float sy = -extent; sy <= extent; sy += period)
                        {
                            g.FillRectangle(stripeBrush, -extent, sy, extent * 2f, thick);
                        }
                    }
                    g.Restore(clipState);

                    using (var sheenPen = new Pen(Color.FromArgb(128, Color.White), Math.Max(0.9f, bodyW * 0.24f))
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    })
                    {
                        GraphicsState sheenState = g.Save();
                        g.SetClip(bodyPath, CombineMode.Replace);
                        g.TranslateTransform(-bodyW * 0.16f, -bodyW * 0.16f);
                        g.DrawPath(sheenPen, center);
                        g.Restore(sheenState);
                    }
                }
            }

            g.Restore(outerState);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            float inv = 1f - t;
            return Color.FromArgb(
                255,
                Math.Max(0, Math.Min(255, (int)(a.R * inv + b.R * t))),
                Math.Max(0, Math.Min(255, (int)(a.G * inv + b.G * t))),
                Math.Max(0, Math.Min(255, (int)(a.B * inv + b.B * t))));
        }
    }
}
