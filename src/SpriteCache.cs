using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopSnow
{
    internal sealed class SnowflakeSprite
    {
        public readonly int Size;
        public readonly uint[] Pixels; // Premultiplied BGRA (0xAARRGGBB)

        public SnowflakeSprite(int size)
        {
            Size = size;
            Pixels = new uint[size * size];
        }
    }

    internal static class SpriteCache
    {
        private static readonly object _sync = new object();
        private static float _builtScale = -1f;
        private static int _builtRotFrames = -1;

        private static SnowflakeSprite[] _radialSprites = new SnowflakeSprite[12];
        private static SnowflakeSprite[] _crystalSprites = new SnowflakeSprite[18];

        public const int RadialCount = 12;
        public static int CrystalFrames { get { return _crystalSprites.Length; } }

        static SpriteCache()
        {
            EnsureBuilt(1.0f, 18);
        }

        public static void EnsureBuilt(float sizeScale, int memoryBudgetMb)
        {
            int rotFrames = memoryBudgetMb >= 512 ? 60 : (memoryBudgetMb >= 256 ? 36 : (memoryBudgetMb >= 128 ? 18 : 6));
            lock (_sync)
            {
                if (Math.Abs(_builtScale - sizeScale) < 0.01f && _builtRotFrames == rotFrames)
                    return;

                var rad = new SnowflakeSprite[RadialCount];
                // 0..3: delicate distant snow particles
                rad[0] = MakeRadialSprite(ScaleSize(4, sizeScale, 3), 1.15f * sizeScale);
                rad[1] = MakeRadialSprite(ScaleSize(5, sizeScale, 3), 1.45f * sizeScale);
                rad[2] = MakeRadialSprite(ScaleSize(5, sizeScale, 3), 1.75f * sizeScale);
                rad[3] = MakeRadialSprite(ScaleSize(6, sizeScale, 4), 2.05f * sizeScale);

                // 4..7: medium clean flakes
                rad[4] = MakeRadialSprite(ScaleSize(6, sizeScale, 4), 2.25f * sizeScale);
                rad[5] = MakeRadialSprite(ScaleSize(7, sizeScale, 4), 2.55f * sizeScale);
                rad[6] = MakeRadialSprite(ScaleSize(7, sizeScale, 5), 2.85f * sizeScale);
                rad[7] = MakeRadialSprite(ScaleSize(8, sizeScale, 5), 3.15f * sizeScale);

                // 8..11: crisp soft foreground flakes
                rad[8] = MakeRadialSprite(ScaleSize(8, sizeScale, 5), 3.4f * sizeScale);
                rad[9] = MakeRadialSprite(ScaleSize(9, sizeScale, 6), 3.7f * sizeScale);
                rad[10] = MakeRadialSprite(ScaleSize(10, sizeScale, 6), 4.1f * sizeScale);
                rad[11] = MakeRadialSprite(ScaleSize(11, sizeScale, 7), 4.5f * sizeScale);

                var crys = new SnowflakeSprite[rotFrames];
                int starSize = ScaleSize(14, sizeScale, 9);
                if ((starSize & 1) == 0) starSize++;
                float starRad = 5.6f * sizeScale;
                for (int r = 0; r < rotFrames; r++)
                {
                    float angle = (float)(r * (Math.PI / 3.0) / rotFrames);
                    crys[r] = MakeDendriticCrystalSprite(starSize, starRad, angle, sizeScale);
                }

                _radialSprites = rad;
                _crystalSprites = crys;
                _builtScale = sizeScale;
                _builtRotFrames = rotFrames;
            }
        }

        public static SnowflakeSprite GetRadial(int index)
        {
            SnowflakeSprite[] arr = _radialSprites;
            if (index < 0) index = 0;
            if (index >= arr.Length) index = arr.Length - 1;
            return arr[index];
        }

        public static SnowflakeSprite GetCrystal(float angleRad)
        {
            SnowflakeSprite[] arr = _crystalSprites;
            int n = arr.Length;
            if (n <= 0) return GetRadial(11);
            double norm = angleRad % (Math.PI / 3.0);
            if (norm < 0) norm += Math.PI / 3.0;
            int idx = (int)(norm / (Math.PI / 3.0) * n) % n;
            return arr[idx];
        }

        private static int ScaleSize(int baseSize, float scale, int minSize)
        {
            int s = (int)Math.Ceiling(baseSize * scale) + 1;
            if (s < minSize) s = minSize;
            if (s > 48) s = 48;
            return s;
        }

        private static SnowflakeSprite MakeRadialSprite(int size, float radius)
        {
            if (radius < 0.8f) radius = 0.8f;
            var sp = new SnowflakeSprite(size);
            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist >= radius) continue;

                    float t = dist / radius;
                    // Smooth optical soft-focus snow falloff, pure luminous white (no murky gray halo)
                    float alphaF = t <= 0.35f
                        ? 255f
                        : 255f * (float)Math.Pow(Math.Cos(((t - 0.35f) / 0.65f) * (Math.PI * 0.5)), 1.65);

                    sp.Pixels[y * size + x] = Premultiply(alphaF, 255f, 255f, 255f);
                }
            }
            return sp;
        }

        private static SnowflakeSprite MakeDendriticCrystalSprite(int size, float radius, float angleOffset, float sizeScale)
        {
            var sp = new SnowflakeSprite(size);
            int ss = size * 2; // 2x supersampled for razor-sharp crystal facets
            float cx = ss * 0.5f;
            float cy = ss * 0.5f;
            float r = radius * 2f;

            using (var hi = new Bitmap(ss, ss, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(hi))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float mainW = Math.Max(1.8f, 2.0f * sizeScale);
                float twigW = Math.Max(1.3f, 1.45f * sizeScale);

                // Subtle icy-white edge glow so crystals read crisply on light and dark backgrounds alike
                using (var glowPen = new Pen(Color.FromArgb(65, 200, 226, 252), mainW + 1.4f))
                using (var mainPen = new Pen(Color.FromArgb(248, 255, 255, 255), mainW))
                using (var twigPen = new Pen(Color.FromArgb(238, 248, 252, 255), twigW))
                using (var coreBrush = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                {
                    glowPen.StartCap = LineCap.Round;
                    glowPen.EndCap = LineCap.Round;
                    mainPen.StartCap = LineCap.Round;
                    mainPen.EndCap = LineCap.Round;
                    twigPen.StartCap = LineCap.Round;
                    twigPen.EndCap = LineCap.Round;

                    for (int k = 0; k < 6; k++)
                    {
                        double ang = angleOffset + k * Math.PI / 3.0;
                        float dx = (float)Math.Cos(ang);
                        float dy = (float)Math.Sin(ang);

                        float tipX = cx + dx * r;
                        float tipY = cy + dy * r;
                        g.DrawLine(glowPen, cx, cy, tipX, tipY);
                        g.DrawLine(mainPen, cx, cy, tipX, tipY);

                        // Outer & inner dendritic branches
                        float bx1 = cx + dx * (r * 0.62f);
                        float by1 = cy + dy * (r * 0.62f);
                        float bLen1 = r * 0.30f;

                        float bx2 = cx + dx * (r * 0.36f);
                        float by2 = cy + dy * (r * 0.36f);
                        float bLen2 = r * 0.20f;

                        for (int s = -1; s <= 1; s += 2)
                        {
                            double bAng = ang + s * 0.62;
                            float bdx = (float)Math.Cos(bAng);
                            float bdy = (float)Math.Sin(bAng);
                            g.DrawLine(twigPen, bx1, by1, bx1 + bdx * bLen1, by1 + bdy * bLen1);
                            if (r >= 9f)
                                g.DrawLine(twigPen, bx2, by2, bx2 + bdx * bLen2, by2 + bdy * bLen2);
                        }
                    }

                    float cr = Math.Max(1.8f, r * 0.16f);
                    g.FillEllipse(coreBrush, cx - cr, cy - cr, cr * 2f, cr * 2f);
                }

                using (var dst = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
                using (var gd = Graphics.FromImage(dst))
                {
                    gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gd.SmoothingMode = SmoothingMode.HighQuality;
                    gd.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gd.Clear(Color.Transparent);
                    gd.DrawImage(hi, new Rectangle(0, 0, size, size), new Rectangle(0, 0, ss, ss), GraphicsUnit.Pixel);

                    BitmapData bd = dst.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    try
                    {
                        int[] raw = new int[size * size];
                        for (int y = 0; y < size; y++)
                        {
                            Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), raw, y * size, size);
                        }
                        for (int i = 0; i < raw.Length; i++)
                            sp.Pixels[i] = unchecked((uint)raw[i]);
                    }
                    finally
                    {
                        dst.UnlockBits(bd);
                    }
                }
            }

            return sp;
        }

        private static uint Premultiply(float a, float r, float g, float b)
        {
            int ia = ClampByte((int)(a + 0.5f));
            if (ia == 0) return 0u;
            int ir = ClampByte((int)(r * ia / 255f + 0.5f));
            int ig = ClampByte((int)(g * ia / 255f + 0.5f));
            int ib = ClampByte((int)(b * ia / 255f + 0.5f));
            return ((uint)ia << 24) | ((uint)ir << 16) | ((uint)ig << 8) | (uint)ib;
        }

        private static int ClampByte(int v)
        {
            return v < 0 ? 0 : (v > 255 ? 255 : v);
        }
    }
}
