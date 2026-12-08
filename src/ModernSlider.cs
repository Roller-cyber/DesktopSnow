using System;
using System.Collections.Generic;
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

    internal sealed class ModernDropdown : Control
    {
        public sealed class ItemList : List<string>
        {
            public void AddRange(object[] items)
            {
                if (items == null) return;
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] != null)
                        Add(items[i].ToString());
                }
            }
        }

        private sealed class PopupMenuForm : Form
        {
            private readonly ModernDropdown _owner;
            private readonly int _itemHeight = 27;
            private int _hoverIndex = -1;

            public PopupMenuForm(ModernDropdown owner)
            {
                _owner = owner;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                DoubleBuffered = true;
                KeyPreview = true;
                BackColor = Color.FromArgb(24, 31, 44);
                Font = owner.Font;

                int count = Math.Max(1, owner.Items.Count);
                Width = Math.Max(120, owner.Width);
                Height = count * _itemHeight + 4;
                _hoverIndex = owner.SelectedIndex;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
                using (var border = new Pen(Color.FromArgb(74, 100, 140), 1f))
                    e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

                for (int i = 0; i < _owner.Items.Count; i++)
                {
                    int y = 2 + i * _itemHeight;
                    var rect = new Rectangle(2, y, Width - 4, _itemHeight);
                    bool selected = (i == _owner.SelectedIndex);
                    bool hovered = (i == _hoverIndex);

                    if (hovered)
                    {
                        using (var hb = new SolidBrush(Color.FromArgb(46, 66, 98)))
                            e.Graphics.FillRectangle(hb, rect);
                    }
                    else if (selected)
                    {
                        using (var sb = new SolidBrush(Color.FromArgb(34, 48, 70)))
                            e.Graphics.FillRectangle(sb, rect);
                    }

                    if (selected)
                    {
                        using (var bar = new SolidBrush(Color.FromArgb(72, 152, 242)))
                            e.Graphics.FillRectangle(bar, 3, y + 5, 3, _itemHeight - 10);
                    }

                    var textRect = new Rectangle(12, y, Width - 20, _itemHeight);
                    Color fg = (hovered || selected) ? Color.White : Color.FromArgb(220, 230, 244);
                    TextRenderer.DrawText(e.Graphics, _owner.Items[i], Font, textRect, fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int idx = (e.Y - 2) / _itemHeight;
                if (idx < 0 || idx >= _owner.Items.Count) idx = -1;
                if (idx != _hoverIndex)
                {
                    _hoverIndex = idx;
                    Invalidate();
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                int idx = (e.Y - 2) / _itemHeight;
                if (idx >= 0 && idx < _owner.Items.Count)
                {
                    _owner.SelectFromPopup(idx);
                }
                base.OnMouseDown(e);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    _owner.ClosePopup();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Up && _owner.Items.Count > 0)
                {
                    _hoverIndex = Math.Max(0, (_hoverIndex < 0 ? _owner.SelectedIndex : _hoverIndex) - 1);
                    Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Down && _owner.Items.Count > 0)
                {
                    _hoverIndex = Math.Min(_owner.Items.Count - 1, (_hoverIndex < 0 ? _owner.SelectedIndex : _hoverIndex) + 1);
                    Invalidate();
                    e.Handled = true;
                }
                else if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _hoverIndex >= 0 && _hoverIndex < _owner.Items.Count)
                {
                    _owner.SelectFromPopup(_hoverIndex);
                    e.Handled = true;
                }
                base.OnKeyDown(e);
            }

            protected override void OnDeactivate(EventArgs e)
            {
                _owner.NotifyPopupClosed();
                base.OnDeactivate(e);
                BeginInvoke((Action)(() =>
                {
                    if (!IsDisposed) Dispose();
                }));
            }
        }

        private readonly ItemList _items = new ItemList();
        private int _selectedIndex = -1;
        private bool _hovering;
        private PopupMenuForm _popup;
        private int _lastClosedTicks;

        public event EventHandler SelectedIndexChanged;

        public ItemList Items { get { return _items; } }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = value;
                if (_items.Count == 0) next = -1;
                else if (next < -1) next = -1;
                else if (next >= _items.Count) next = _items.Count - 1;

                if (_selectedIndex != next)
                {
                    _selectedIndex = next;
                    Invalidate();
                    if (SelectedIndexChanged != null)
                        SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public bool IsDroppedDown
        {
            get { return _popup != null && !_popup.IsDisposed && _popup.Visible; }
        }

        public ModernDropdown()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.Selectable |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.FromArgb(36, 44, 58);
            ForeColor = Color.FromArgb(236, 242, 250);
            Cursor = Cursors.Hand;
            Size = new Size(200, 26);
        }

        public void OpenPopup()
        {
            if (_items.Count == 0 || !Enabled) return;
            if (_popup != null && !_popup.IsDisposed)
            {
                ClosePopup();
                return;
            }
            if (unchecked((uint)(Environment.TickCount - _lastClosedTicks)) < 180u)
                return;

            var pop = new PopupMenuForm(this);
            Point scrPt = PointToScreen(new Point(0, Height + 2));
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (scrPt.Y + pop.Height > wa.Bottom)
                scrPt.Y = PointToScreen(new Point(0, -pop.Height - 2)).Y;
            if (scrPt.X + pop.Width > wa.Right)
                scrPt.X = wa.Right - pop.Width;
            if (scrPt.X < wa.Left) scrPt.X = wa.Left;
            if (scrPt.Y < wa.Top) scrPt.Y = wa.Top;

            pop.Location = scrPt;
            _popup = pop;
            Invalidate();
            pop.Show(FindForm());
            pop.Focus();
        }

        public void ClosePopup()
        {
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.Dispose();
                _popup = null;
                _lastClosedTicks = Environment.TickCount;
                Invalidate();
            }
        }

        internal void SelectFromPopup(int idx)
        {
            ClosePopup();
            SelectedIndex = idx;
        }

        internal void NotifyPopupClosed()
        {
            _popup = null;
            _lastClosedTicks = Environment.TickCount;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = !Enabled
                ? Color.FromArgb(28, 34, 45)
                : (_hovering || IsDroppedDown ? Color.FromArgb(44, 54, 72) : BackColor);
            using (var fill = new SolidBrush(bg))
                e.Graphics.FillRectangle(fill, 0, 0, Width, Height);

            Color bc = IsDroppedDown
                ? Color.FromArgb(88, 158, 240)
                : (_hovering ? Color.FromArgb(86, 110, 146) : Color.FromArgb(66, 82, 108));
            using (var pen = new Pen(bc, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            string txt = (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : "";
            var textRect = new Rectangle(8, 0, Math.Max(10, Width - 28), Height);
            TextRenderer.DrawText(e.Graphics, txt, Font, textRect, Enabled ? ForeColor : Color.FromArgb(130, 145, 165),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Crisp chevron arrow on right
            int ax = Width - 15;
            int ay = Height / 2 - 2;
            using (var arrowPen = new Pen(Color.FromArgb(180, 202, 232), 1.6f))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                e.Graphics.DrawLine(arrowPen, ax - 4, ay, ax, ay + 4);
                e.Graphics.DrawLine(arrowPen, ax, ay + 4, ax + 4, ay);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                OpenPopup();
            }
            base.OnMouseDown(e);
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

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Space || keyData == Keys.Enter || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OpenPopup();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up && _items.Count > 0)
            {
                SelectedIndex = Math.Max(0, SelectedIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down && _items.Count > 0)
            {
                SelectedIndex = Math.Min(_items.Count - 1, SelectedIndex + 1);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ClosePopup();
            base.Dispose(disposing);
        }
    }
}
