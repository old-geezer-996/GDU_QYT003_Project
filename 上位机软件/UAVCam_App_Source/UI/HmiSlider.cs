using System;
using System.Drawing;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>自绘水平滑块：拖动时触发 ValueChanged，释放时触发 ValueCommitted（用于下发指令）。</summary>
    public class HmiSlider : Control
    {
        private int _minimum = 0;
        private int _maximum = 100;
        private int _value = 50;
        private int _step = 1;
        private bool _showValue = true;
        private string _valueFormat = "{0}";
        private bool _dragging;
        private bool _hover;
        private float _uiScale = 1f;

        public HmiSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);
            BackColor = Theme.Panel;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
        }

        public event EventHandler ValueChanged;
        public event EventHandler ValueCommitted;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; _value = Clamp(_value); UpdateName(); Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(value, _minimum); _value = Clamp(_value); UpdateName(); Invalidate(); }
        }

        public int Step
        {
            get { return _step; }
            set { _step = Math.Max(1, value); }
        }

        public bool ShowValue
        {
            get { return _showValue; }
            set { _showValue = value; Invalidate(); }
        }

        public string ValueFormat
        {
            get { return _valueFormat; }
            set { _valueFormat = value ?? "{0}"; Invalidate(); }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Clamp(value);
                if (_value == clamped)
                {
                    return;
                }

                _value = clamped;
                UpdateName();
                Invalidate();
                var handler = ValueChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        public void SetValueSilent(int value)
        {
            _value = Clamp(value);
            UpdateName();
            Invalidate();
        }

        private int Clamp(int value)
        {
            return Math.Max(_minimum, Math.Min(_maximum, value));
        }

        private void UpdateName()
        {
            AccessibleName = string.Format(ValueFormat, _value);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled)
            {
                _dragging = false;
                _hover = false;
            }

            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
            {
                return;
            }

            Focus();
            _dragging = true;
            Capture = true;
            UpdateFromX(e.X);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                UpdateFromX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_dragging)
            {
                return;
            }

            _dragging = false;
            if (Capture)
            {
                Capture = false;
            }

            Invalidate();
            var handler = ValueCommitted;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled)
            {
                return;
            }

            int direction = e.Delta > 0 ? 1 : -1;
            int next = Clamp(_value + direction * Math.Max(_step, (int)Math.Round((_maximum - _minimum) * 0.02)));
            if (next != _value)
            {
                _value = next;
                UpdateName();
                Invalidate();
                var changed = ValueChanged;
                if (changed != null)
                {
                    changed(this, EventArgs.Empty);
                }

                var committed = ValueCommitted;
                if (committed != null)
                {
                    committed(this, EventArgs.Empty);
                }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)
            {
                return true;
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled)
            {
                return;
            }

            int direction = 0;
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
            {
                direction = 1;
            }
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
            {
                direction = -1;
            }

            if (direction != 0)
            {
                e.Handled = true;
                int next = Clamp(_value + direction * _step);
                if (next != _value)
                {
                    _value = next;
                    UpdateName();
                    Invalidate();
                    var changed = ValueChanged;
                    if (changed != null)
                    {
                        changed(this, EventArgs.Empty);
                    }

                    var committed = ValueCommitted;
                    if (committed != null)
                    {
                        committed(this, EventArgs.Empty);
                    }
                }
            }
        }

        private void UpdateFromX(int x)
        {
            float s = _uiScale;
            float valueWidth = _showValue ? Math.Min(62f * s, Width * 0.32f) : 0f;
            float thumbRadius = 6f * s;
            float trackLeft = 2f * s + thumbRadius;
            float trackRight = Width - valueWidth - 2f * s - thumbRadius;
            if (trackRight <= trackLeft)
            {
                return;
            }

            float ratio = (x - trackLeft) / (trackRight - trackLeft);
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            int raw = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
            int stepped = _minimum + (int)Math.Round((raw - _minimum) / (double)_step) * _step;
            int next = Clamp(stepped);
            if (next != _value)
            {
                _value = next;
                UpdateName();
                Invalidate();
                var handler = ValueChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float s = _uiScale;
            Color accent = !Enabled ? Theme.DisabledText : (_dragging || _hover ? Theme.AccentHover : Theme.Accent);
            float valueWidth = _showValue ? Math.Min(62f * s, Width * 0.32f) : 0f;
            float thumbRadius = 6f * s;
            float trackLeft = 2f * s + thumbRadius;
            float trackRight = Width - valueWidth - 2f * s - thumbRadius;
            if (trackRight <= trackLeft)
            {
                return;
            }

            float cy = Height / 2f;
            float trackH = Math.Max(3f, 4f * s);
            float ratio = _maximum > _minimum ? (_value - _minimum) / (float)(_maximum - _minimum) : 0f;
            float thumbX = trackLeft + (trackRight - trackLeft) * ratio;

            using (var backPen = new Pen(Theme.Border, trackH) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            using (var accentPen = new Pen(accent, trackH) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            using (var thumbBrush = new SolidBrush(accent))
            using (var ringPen = new Pen(Theme.Panel, Math.Max(1.5f, 2f * s)))
            {
                g.DrawLine(backPen, trackLeft, cy, trackRight, cy);
                if (thumbX > trackLeft)
                {
                    g.DrawLine(accentPen, trackLeft, cy, thumbX, cy);
                }

                float radius = thumbRadius * (_dragging || _hover ? 1.08f : 0.92f);
                g.FillEllipse(thumbBrush, thumbX - radius, cy - radius, radius * 2f, radius * 2f);
                if (!_dragging)
                {
                    g.DrawEllipse(ringPen, thumbX - radius, cy - radius, radius * 2f, radius * 2f);
                }
            }

            if (_showValue)
            {
                var valueRect = new Rectangle(Width - (int)Math.Ceiling(valueWidth), 0, (int)Math.Ceiling(valueWidth) - (int)Math.Round(2f * s), Height);
                Color valueColor = Enabled ? Theme.Text : Theme.TextMute;
                string text = string.Format(_valueFormat, _value);
                Theme.DrawText(g, text, Font, valueRect, valueColor, Theme.RightCenter | TextFormatFlags.Right);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                using (var pen = new Pen(Theme.WithAlpha(Theme.Accent, 110), 1f))
                {
                    g.DrawRectangle(pen, 1, 1, Width - 2, Height - 2);
                }
            }
        }
    }
}
