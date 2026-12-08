using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal sealed class SnowmanWindow : Form
    {
        public const int WinWidth = 116;
        public const int WinHeight = 136;
        public const int AnchorX = 58;
        public const int AnchorBaseY = 126;

        private IntPtr _memDc;
        private IntPtr _dibBitmap;
        private IntPtr _oldBitmap;
        private IntPtr _dibBits;
        private bool _isHovering;

        public event EventHandler SnowmanClicked;

        public SnowmanWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(WinWidth, WinHeight);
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
                    NativeMethods.WS_EX_TOPMOST |
                    NativeMethods.WS_EX_TOOLWINDOW |
                    NativeMethods.WS_EX_NOACTIVATE;
                cp.Width = WinWidth;
                cp.Height = WinHeight;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_NCHITTEST)
            {
                // Never interfere while user is dragging/resizing a window or holding mouse capture elsewhere
                IntPtr moveHwnd, captureHwnd;
                if (NativeMethods.IsWindowMoveSizeActive(out moveHwnd, out captureHwnd) ||
                    (captureHwnd != IntPtr.Zero && captureHwnd != Handle))
                {
                    m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                    return;
                }

                long lp = m.LParam.ToInt64();
                int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                int ly = sy - Top;
                if (ly >= AnchorBaseY - 2)
                {
                    m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                    return;
                }
            }
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                return;
            }
            if (m.Msg == NativeMethods.WM_SETCURSOR)
            {
                Cursor.Current = Cursors.Hand;
                m.Result = (IntPtr)1;
                return;
            }
            if (m.Msg == NativeMethods.WM_LBUTTONDOWN)
            {
                var handler = SnowmanClicked;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovering = true;
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovering = false;
            base.OnMouseLeave(e);
        }

        private void InitDib()
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            _memDc = NativeMethods.CreateCompatibleDC(screenDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);

            var bmi = new NativeMethods.BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = WinWidth;
            bmi.bmiHeader.biHeight = -WinHeight;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;
            bmi.bmiColors = new uint[1];

            _dibBitmap = NativeMethods.CreateDIBSection(_memDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
            _oldBitmap = NativeMethods.SelectObject(_memDc, _dibBitmap);
        }

        public void ShowAt(int screenX, int screenY)
        {
            Location = new Point(screenX, screenY);
            if (!Visible)
                Show();
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                screenX, screenY, WinWidth, WinHeight,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        public void HideSnowman()
        {
            _isHovering = false;
            if (Visible || IsHandleCreated)
                Hide();
        }

        public unsafe void RenderFrame(int screenX, int screenY, float animTime, float spawnProgress, float fadeAlpha, SnowmanStyle style)
        {
            if (IsDisposed || !IsHandleCreated || _dibBits == IntPtr.Zero) return;

            // Zero DIB
            ulong* ptr = (ulong*)_dibBits.ToPointer();
            int qwords = (WinWidth * WinHeight * 4) >> 3;
            for (int i = 0; i < qwords; i++) ptr[i] = 0UL;

            // Compute elastic pop-in scale
            float scale = 1f;
            if (spawnProgress < 1f)
            {
                float t = Math.Max(0f, Math.Min(1f, spawnProgress));
                // Smooth overshoot bounce
                float inv = 1f - t;
                scale = 1f - inv * inv * inv * (float)Math.Cos(t * Math.PI * 1.4);
                if (scale < 0.05f) scale = 0.05f;
            }

            // Also check cursor distance for wave excitement
            NativeMethods.POINT cur;
            bool nearMouse = _isHovering;
            if (!nearMouse && NativeMethods.GetCursorPos(out cur))
            {
                float dx = cur.X - (screenX + AnchorX);
                float dy = cur.Y - (screenY + AnchorBaseY - 45);
                if (dx * dx + dy * dy < 90f * 90f)
                    nearMouse = true;
            }

            using (var bmp = new Bitmap(WinWidth, WinHeight, WinWidth * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                PaintSnowman(g, AnchorX, AnchorBaseY, scale, animTime, nearMouse, fadeAlpha, style);
            }

            var ptDst = new NativeMethods.POINT(screenX, screenY);
            var size = new NativeMethods.SIZE(WinWidth, WinHeight);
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

        public static void PaintSnowman(Graphics g, float anchorX, float anchorBaseY, float scale, float animTime, bool nearMouse, float fadeAlpha, SnowmanStyle style)
        {
            float breath = (float)Math.Sin(animTime * 2.6f) * 1.1f;
            float waveAngle = nearMouse
                ? (float)Math.Sin(animTime * 10.5f) * 24f - 18f
                : (float)Math.Sin(animTime * 2.1f) * 6f;

            byte masterAlpha = (byte)Math.Max(0, Math.Min(255, (int)(fadeAlpha * 255f)));

            GraphicsState outerState = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(anchorX, anchorBaseY);
            g.ScaleTransform(scale, scale);

            using (var sh = new SolidBrush(Color.FromArgb((int)(masterAlpha * 0.20f), 70, 95, 125)))
                g.FillEllipse(sh, -22f, -6.5f, 44f, 6.5f);

            DrawTwigArm(g, -17f, -47f + breath * 0.6f, -1f, -22f + (float)Math.Sin(animTime * 1.8f) * 4f, masterAlpha);
            DrawTwigArm(g, 17f, -47f + breath * 0.6f, 1f, waveAngle, masterAlpha);

            DrawSnowball(g, 0f, -20f, 22f, 20f, masterAlpha);
            DrawSnowball(g, 0f, -48f + breath * 0.6f, 16.5f, 15.5f, masterAlpha);

            using (var coal = new SolidBrush(Color.FromArgb(masterAlpha, 34, 38, 46)))
            {
                g.FillEllipse(coal, -2.3f, -51f + breath * 0.6f, 4.6f, 4.6f);
                g.FillEllipse(coal, -2.3f, -41f + breath * 0.4f, 4.6f, 4.6f);
                g.FillEllipse(coal, -2.2f, -26f, 4.4f, 4.4f);
            }

            float headY = -72f + breath;
            DrawSnowball(g, 0f, headY, 12.5f, 12f, masterAlpha);
            DrawScarf(g, 0f, -61f + breath * 0.8f, animTime, style, masterAlpha);

            float blinkCycle = animTime % 4.1f;
            bool blinking = blinkCycle > 3.92f;
            using (var coal = new SolidBrush(Color.FromArgb(masterAlpha, 28, 32, 38)))
            using (var gleam = new SolidBrush(Color.FromArgb(masterAlpha, 255, 255, 255)))
            {
                if (blinking)
                {
                    using (var p = new Pen(Color.FromArgb(masterAlpha, 36, 40, 48), 1.6f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, -6.2f, headY - 3f, -2.6f, headY - 3f);
                        g.DrawLine(p, 2.2f, headY - 3f, 5.8f, headY - 3f);
                    }
                }
                else
                {
                    g.FillEllipse(coal, -6.0f, headY - 4.8f, 3.4f, 3.6f);
                    g.FillEllipse(coal, 2.4f, headY - 4.8f, 3.4f, 3.6f);
                    g.FillEllipse(gleam, -5.2f, headY - 4.3f, 1.2f, 1.2f);
                    g.FillEllipse(gleam, 3.2f, headY - 4.3f, 1.2f, 1.2f);
                }

                g.FillEllipse(coal, -5.0f, headY + 3.2f, 2.1f, 2.1f);
                g.FillEllipse(coal, -2.5f, headY + 4.4f, 2.1f, 2.1f);
                g.FillEllipse(coal, 0.2f, headY + 4.5f, 2.1f, 2.1f);
                g.FillEllipse(coal, 2.9f, headY + 3.5f, 2.1f, 2.1f);
            }

            using (var blush = new SolidBrush(Color.FromArgb((int)(masterAlpha * 0.35f), 255, 130, 145)))
            {
                g.FillEllipse(blush, -9.5f, headY - 0.5f, 4.2f, 2.8f);
                g.FillEllipse(blush, 5.3f, headY - 0.5f, 4.2f, 2.8f);
            }

            PointF[] carrot =
            {
                new PointF(-0.5f, headY - 1.5f),
                new PointF(11.5f, headY + 0.7f),
                new PointF(-0.5f, headY + 2.6f)
            };
            using (var cb = new SolidBrush(Color.FromArgb(masterAlpha, 255, 122, 26)))
            using (var cp = new Pen(Color.FromArgb(masterAlpha, 204, 80, 10), 1f))
            {
                g.FillPolygon(cb, carrot);
                g.DrawPolygon(cp, carrot);
            }

            if (style.HasTopHat)
            {
                DrawTopHat(g, 0f, headY - 10f, style.HatColor, style.HatRibbonColor, masterAlpha);
            }
            else
            {
                DrawBeanie(g, 0f, headY - 8f, style.BeanieColor, style.ScarfStripeColor, masterAlpha);
            }

            g.Restore(outerState);
        }

        private static void DrawSnowball(Graphics g, float cx, float cy, float rx, float ry, byte alpha)
        {
            var rect = new RectangleF(cx - rx, cy - ry, rx * 2f, ry * 2f);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (var pgb = new PathGradientBrush(path))
                {
                    pgb.CenterPoint = new PointF(cx - rx * 0.28f, cy - ry * 0.30f);
                    pgb.CenterColor = Color.FromArgb(alpha, 255, 255, 255);
                    pgb.SurroundColors = new[] { Color.FromArgb(alpha, 218, 232, 246) };
                    g.FillPath(pgb, path);
                }
                using (var rim = new Pen(Color.FromArgb((int)(alpha * 0.85f), 132, 162, 194), 1.35f))
                {
                    g.DrawPath(rim, path);
                }
            }
        }

        private static void DrawTwigArm(Graphics g, float x, float y, float dir, float angleDeg, byte alpha)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angleDeg * dir);
            using (var pen = new Pen(Color.FromArgb(alpha, 108, 69, 36), 2.4f))
            using (var thin = new Pen(Color.FromArgb(alpha, 108, 69, 36), 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                thin.StartCap = LineCap.Round;
                thin.EndCap = LineCap.Round;
                g.DrawLine(pen, 0f, 0f, dir * 19f, -6f);
                g.DrawLine(thin, dir * 13f, -4f, dir * 18f, -11f);
                g.DrawLine(thin, dir * 15f, -4.5f, dir * 21f, -1f);
            }
            g.Restore(st);
        }

        private static void DrawScarf(Graphics g, float cx, float cy, float t, SnowmanStyle style, byte alpha)
        {
            Color main = Color.FromArgb(alpha, style.ScarfColor);
            Color stripe = Color.FromArgb(alpha, style.ScarfStripeColor);
            Color outline = Color.FromArgb((int)(alpha * 0.6f), 40, 40, 60);

            float sway = (float)Math.Sin(t * 3.1f) * 2.2f;

            // Dangling tail
            PointF[] tail =
            {
                new PointF(cx + 4f, cy + 2f),
                new PointF(cx + 12f + sway, cy + 16f),
                new PointF(cx + 5f + sway, cy + 17.5f),
                new PointF(cx - 1f, cy + 3f)
            };
            using (var b = new SolidBrush(main))
            using (var sb = new SolidBrush(stripe))
            using (var pen = new Pen(outline, 1f))
            {
                g.FillPolygon(b, tail);
                g.DrawPolygon(pen, tail);

                // Neck wrap
                g.FillRoundedRectangleCompatible(b, cx - 13f, cy - 3.5f, 26f, 7.5f);
                g.FillRectangle(sb, cx - 5f, cy - 3.2f, 4f, 7f);
                g.FillRectangle(sb, cx + 3f, cy - 3.2f, 3.5f, 7f);
            }
        }

        private static void DrawTopHat(Graphics g, float cx, float cy, Color hatColor, Color ribbonColor, byte alpha)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(-6f);

            Color hiColor = Color.FromArgb(
                alpha,
                Math.Min(255, hatColor.R + 36),
                Math.Min(255, hatColor.G + 38),
                Math.Min(255, hatColor.B + 42));
            Color rimColor = Color.FromArgb(
                alpha,
                Math.Max(0, (int)(hatColor.R * 0.55f)),
                Math.Max(0, (int)(hatColor.G * 0.55f)),
                Math.Max(0, (int)(hatColor.B * 0.55f)));

            using (var hat = new SolidBrush(Color.FromArgb(alpha, hatColor)))
            using (var hi = new SolidBrush(hiColor))
            using (var rib = new SolidBrush(Color.FromArgb(alpha, ribbonColor)))
            using (var rim = new Pen(rimColor, 1.1f))
            {
                g.FillRoundedRectangleCompatible(hat, -10.5f, -19f, 21f, 19f);
                g.FillRectangle(hi, -7f, -17f, 4f, 14f);
                g.FillRectangle(rib, -10.5f, -4.5f, 21f, 4f);
                g.FillRoundedRectangleCompatible(hat, -16f, -1.5f, 32f, 4.5f);
                g.DrawLine(rim, -15f, 2.8f, 15f, 2.8f);
            }

            g.Restore(st);
        }

        private static void DrawBeanie(Graphics g, float cx, float cy, Color mainCol, Color stripeCol, byte alpha)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(4f);

            using (var knit = new SolidBrush(Color.FromArgb(alpha, mainCol)))
            using (var cuff = new SolidBrush(Color.FromArgb(alpha, stripeCol)))
            using (var pom = new SolidBrush(Color.FromArgb(alpha, 248, 251, 255)))
            using (var rim = new Pen(Color.FromArgb((int)(alpha * 0.8f), 132, 162, 194), 1.15f))
            {
                g.FillPie(knit, -12.5f, -14f, 25f, 24f, 180f, 180f);
                g.FillRoundedRectangleCompatible(cuff, -13.5f, -3.5f, 27f, 6.2f);
                using (var cuffPath = new GraphicsPath())
                {
                    float r = 2.5f;
                    cuffPath.AddArc(-13.5f, -3.5f, r, r, 180, 90);
                    cuffPath.AddArc(13.5f - r, -3.5f, r, r, 270, 90);
                    cuffPath.AddArc(13.5f - r, 2.7f - r, r, r, 0, 90);
                    cuffPath.AddArc(-13.5f, 2.7f - r, r, r, 90, 90);
                    cuffPath.CloseFigure();
                    g.DrawPath(rim, cuffPath);
                }
                g.FillEllipse(pom, -4.5f, -19.5f, 9f, 9f);
                g.DrawEllipse(rim, -4.5f, -19.5f, 9f, 9f);
            }

            g.Restore(st);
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
}
