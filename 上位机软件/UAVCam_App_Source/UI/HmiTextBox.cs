using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>带 HMI 描边的单行输入框，内部承载无边框 TextBox，支持占位文本与错误态描边。</summary>
    public class HmiTextBox : Control
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly TextBox _inner;
        private string _placeholder = string.Empty;
        private bool _hasError;
        private bool _hover;
        private float _uiScale = 1f;

        public HmiTextBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            AccessibleRole = AccessibleRole.Grouping;

            _inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.PanelRaised,
                ForeColor = Theme.Text,
                TextAlign = HorizontalAlignment.Left,
                TabStop = true
            };
            _inner.TextChanged += (sender, args) =>
            {
                OnTextChanged(EventArgs.Empty);
                Invalidate();
            };
            _inner.GotFocus += (sender, args) => Invalidate();
            _inner.LostFocus += (sender, args) => Invalidate();
            _inner.HandleCreated += (sender, args) => ApplyCueBanner();
            _inner.KeyDown += (sender, args) =>
            {
                var handler = InputKeyDown;
                if (handler != null)
                {
                    handler(this, args);
                }
            };
            Controls.Add(_inner);
        }

        public event KeyEventHandler InputKeyDown;

        public override string Text
        {
            get { return _inner.Text; }
            set { _inner.Text = value ?? string.Empty; }
        }

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? string.Empty;
                ApplyCueBanner();
                Invalidate();
            }
        }

        private void ApplyCueBanner()
        {
            if (_inner != null && _inner.IsHandleCreated)
            {
                try
                {
                    SendMessage(_inner.Handle, EM_SETCUEBANNER, new IntPtr(1), _placeholder ?? string.Empty);
                }
                catch
                {
                    // 低版本系统不支持占位提示时忽略。
                }
            }
        }

        public bool HasError
        {
            get { return _hasError; }
            set
            {
                if (_hasError != value)
                {
                    _hasError = value;
                    Invalidate();
                }
            }
        }

        public HorizontalAlignment TextAlign
        {
            get { return _inner.TextAlign; }
            set { _inner.TextAlign = value; }
        }

        public int MaxLength
        {
            get { return _inner.MaxLength; }
            set { _inner.MaxLength = value; }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set
            {
                _uiScale = Math.Max(0.5f, value);
                UpdateInnerBounds();
            }
        }

        public new bool Enabled
        {
            get { return base.Enabled; }
            set
            {
                base.Enabled = value;
                if (_inner != null)
                {
                    _inner.Enabled = value;
                    _inner.BackColor = value ? Theme.PanelRaised : Theme.Panel;
                    _inner.ForeColor = value ? Theme.Text : Theme.TextMute;
                    Invalidate();
                }
            }
        }

        public void FocusInput()
        {
            _inner.Focus();
            _inner.SelectAll();
        }

        public void SelectAll()
        {
            _inner.SelectAll();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_inner != null)
            {
                _inner.Font = Font;
                UpdateInnerBounds();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateInnerBounds();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            UpdateInnerBounds();
        }

        private void UpdateInnerBounds()
        {
            if (_inner == null)
            {
                return;
            }

            float s = _uiScale;
            int padX = (int)Math.Round(9f * s);
            int textHeight = Math.Max(_inner.PreferredHeight, Font.Height + (int)Math.Round(4f * s));
            int height = Math.Min(Math.Max(textHeight, ClientSize.Height - (int)Math.Round(6f * s)), ClientSize.Height);
            int y = Math.Max(0, (ClientSize.Height - height) / 2);
            _inner.SetBounds(padX, y, Math.Max(10, ClientSize.Width - padX * 2), height);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (_inner != null)
            {
                _inner.Enabled = Enabled;
                _inner.BackColor = Enabled ? Theme.PanelRaised : Theme.Panel;
                _inner.ForeColor = Enabled ? Theme.Text : Theme.TextMute;
            }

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
            if (Enabled)
            {
                _inner.Focus();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float s = _uiScale;
            bool focused = _inner.Focused;
            Color back = !Enabled ? Theme.Panel : Theme.PanelRaised;
            Color border = !Enabled ? Theme.Border : (_hasError ? Theme.Danger : (focused ? Theme.Accent : (_hover ? Theme.BorderStrong : Theme.Border)));
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = 3f * s;
            using (var path = Theme.RoundRect(rect, radius))
            using (var brush = new SolidBrush(back))
            using (var pen = new Pen(border, _hasError || focused ? 1.5f : 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
        }
    }
}
