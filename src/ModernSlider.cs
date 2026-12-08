using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal sealed class ModernSlider : Control
    {
        private int _minimum;
        private int _maximum = 100;
        private int _value;
        private int _smallChange = 1;
        private int _largeChange = 10;
        private string _minLabel = "";
        private string _maxLabel = "";
        private bool _dragging;
        private bool _hovering;

        public event EventHandler ValueChanged;

        public ModernSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            Size = new Size(210, 34);
            Cursor = Cursors.Hand;
        }

        public int Minimum
        {
            get { return _minimum; }
            set
            {
                _minimum = value;
                if (_maximum < _minimum) _maximum = _minimum;
                if (_value < _minimum) Value = _minimum;
                Invalidate();
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = value;
                if (_minimum > _maximum) _minimum = _maximum;
                if (_value > _maximum) Value = _maximum;
                Invalidate();
            }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = value < _minimum ? _minimum : (value > _maximum ? _maximum : value);
                if (clamped == _value) return;
                _value = clamped;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public int SmallChange
        {
            get { return _smallChange; }
            set { _smallChange = Math.Max(1, value); }
        }

        public int LargeChange
        {
            get { return _largeChange; }
            set { _largeChange = Math.Max(1, value); }
        }

        public string MinLabel
        {
            get { return _minLabel; }
            set { _minLabel = value ?? ""; Invalidate(); }
        }

        public string MaxLabel
        {
            get { return _maxLabel; }
            set { _maxLabel = value ?? ""; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            const int padX = 9;
            int trackW = Math.Max(10, Width - padX * 2);
            int trackY = 10;
            int trackH = 4;

            float t = _maximum > _minimum
                ? (_value - _minimum) / (float)(_maximum - _minimum)
                : 0f;
            float thumbX = padX + t * trackW;

            // Background rail
            using (var railBrush = new SolidBrush(Color.FromArgb(52, 65, 86)))
            using (var fillBrush = new SolidBrush(Color.FromArgb(72, 152, 242)))
            {
                FillCapsule(g, railBrush, padX, trackY - trackH * 0.5f, trackW, trackH);
                if (thumbX > padX + 1f)
                    FillCapsule(g, fillBrush, padX, trackY - trackH * 0.5f, thumbX - padX, trackH);
            }

            // Visible tick marks at 0%, 25%, 50%, 75%, 100%
            using (var tickPen = new Pen(Color.FromArgb(128, 152, 184), 1.1f))
            {
                for (int i = 0; i <= 4; i++)
                {
                    float tx = padX + (i / 4f) * trackW;
                    float tickTop = trackY + 6f;
                    float tickBot = (i == 0 || i == 4) ? trackY + 11f : trackY + 9f;
                    g.DrawLine(tickPen, tx, tickTop, tx, tickBot);
                }
            }

            // Thumb handle
            float r = _dragging ? 7.2f : (_hovering ? 6.8f : 6.2f);
            using (var thumbGlow = new SolidBrush(Color.FromArgb(_dragging || _hovering ? 75 : 35, 110, 185, 255)))
            using (var thumbFill = new SolidBrush(Color.FromArgb(236, 246, 255)))
            using (var thumbBorder = new Pen(Color.FromArgb(58, 138, 232), 1.8f))
            {
                g.FillEllipse(thumbGlow, thumbX - r - 2.5f, trackY - r - 2.5f, (r + 2.5f) * 2f, (r + 2.5f) * 2f);
                g.FillEllipse(thumbFill, thumbX - r, trackY - r, r * 2f, r * 2f);
                g.DrawEllipse(thumbBorder, thumbX - r, trackY - r, r * 2f, r * 2f);
            }

            // Min and Max limit labels visibly aligned under track bounds
            using (var limFont = new Font("Segoe UI", 7.6f))
            using (var limBrush = new SolidBrush(Color.FromArgb(158, 182, 212)))
            {
                if (!string.IsNullOrEmpty(_minLabel))
                    g.DrawString(_minLabel, limFont, limBrush, padX - 4f, trackY + 11.5f);

                if (!string.IsNullOrEmpty(_maxLabel))
                {
                    SizeF sz = g.MeasureString(_maxLabel, limFont);
                    g.DrawString(_maxLabel, limFont, limBrush, Math.Max(padX, Width - padX + 4f - sz.Width), trackY + 11.5f);
                }
            }
        }

        private static void FillCapsule(Graphics g, Brush b, float x, float y, float w, float h)
        {
            if (w <= 0.5f) return;
            if (w <= h)
            {
                g.FillEllipse(b, x, y, w, h);
                return;
            }
            using (var path = new GraphicsPath())
            {
                path.AddArc(x, y, h, h, 90, 180);
                path.AddArc(x + w - h, y, h, h, 270, 180);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }

        private void SetFromMouseX(int x)
        {
            const int padX = 9;
            int trackW = Math.Max(1, Width - padX * 2);
            float t = (x - padX) / (float)trackW;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            Value = _minimum + (int)Math.Round(t * (_maximum - _minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                _dragging = true;
                Capture = true;
                SetFromMouseX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
                SetFromMouseX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging && e.Button == MouseButtons.Left)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int delta = e.Delta > 0 ? _smallChange : -_smallChange;
            Value += delta;
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right ||
                   keyData == Keys.Up || keyData == Keys.Down ||
                   base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
            {
                Value -= _smallChange;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
            {
                Value += _smallChange;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.PageDown)
            {
                Value -= _largeChange;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.PageUp)
            {
                Value += _largeChange;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
    }
}
