using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace UAVCam.UI
{
    public enum HmiIcon
    {
        None,
        ArrowUp,
        ArrowUpRight,
        ArrowRight,
        ArrowDownRight,
        ArrowDown,
        ArrowDownLeft,
        ArrowLeft,
        ArrowUpLeft,
        Stop,
        Home,
        Camera,
        Record,
        RecordStop,
        Plus,
        Minus,
        FocusNear,
        FocusFar,
        FocusAuto,
        Refresh,
        Check,
        Target,
        Calibrate,
        Sync,
        Laser,
        CameraOff,
        SwitchModel,
        Power,
        Send,
        Clock
    }

    public enum HmiButtonKind
    {
        Secondary,
        Primary,
        Danger,
        Ghost,
        DPad
    }

    /// <summary>
    /// 自绘按钮：支持主/次/危险/幽灵/方向键样式、矢量图标、选中态以及按住不放（Hold）事件。
    /// 普通按钮在鼠标抬起且仍在按钮内时触发 Click；HoldMode 按钮在按下时触发 PressStarted、释放时触发 PressEnded。
    /// </summary>
    public class HmiButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _pressInside;
        private HmiButtonKind _kind = HmiButtonKind.Secondary;
        private HmiIcon _icon = HmiIcon.None;
        private bool _isActive;
        private bool _holdMode;
        private bool _iconOnly;
        private float _uiScale = 1f;
        private float _iconScale = 0.42f;
        private float _cornerRadius = 3f;

        public HmiButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            BackColor = Theme.Panel;
            AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand;
        }

        public event EventHandler PressStarted;
        public event EventHandler PressEnded;

        public HmiButtonKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public HmiIcon Icon
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Invalidate();
                }
            }
        }

        public bool HoldMode
        {
            get { return _holdMode; }
            set
            {
                _holdMode = value;
                TabStop = !value;
                Invalidate();
            }
        }

        public bool IconOnly
        {
            get { return _iconOnly; }
            set { _iconOnly = value; Invalidate(); }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        public float IconScale
        {
            get { return _iconScale; }
            set { _iconScale = value; Invalidate(); }
        }

        public float CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public bool IsPressed
        {
            get { return _pressed; }
        }

        public override string Text
        {
            get { return base.Text; }
            set
            {
                if (base.Text != value)
                {
                    base.Text = value ?? string.Empty;
                    if (string.IsNullOrEmpty(AccessibleName))
                    {
                        AccessibleName = base.Text;
                    }

                    Invalidate();
                }
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled)
            {
                bool wasPressed = _pressed;
                _pressed = false;
                _hover = false;
                if (wasPressed && _holdMode)
                {
                    if (Capture)
                    {
                        Capture = false;
                    }

                    OnPressEnded(EventArgs.Empty);
                }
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
            if (!_holdMode)
            {
                _pressInside = false;
            }

            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
            {
                return;
            }

            if (TabStop)
            {
                Focus();
            }

            _pressed = true;
            _pressInside = true;
            if (_holdMode)
            {
                Capture = true;
                OnPressStarted(EventArgs.Empty);
            }

            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed || _holdMode)
            {
                return;
            }

            bool inside = ClientRectangle.Contains(e.Location);
            if (inside != _pressInside)
            {
                _pressInside = inside;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_pressed)
            {
                return;
            }

            bool inside = ClientRectangle.Contains(e.Location);
            _pressed = false;
            if (_holdMode)
            {
                if (Capture)
                {
                    Capture = false;
                }

                Invalidate();
                OnPressEnded(EventArgs.Empty);
            }
            else
            {
                Invalidate();
                if (inside && Enabled)
                {
                    OnClick(EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (_holdMode && _pressed && !Capture)
            {
                _pressed = false;
                Invalidate();
                OnPressEnded(EventArgs.Empty);
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter)
            {
                return true;
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _holdMode)
            {
                return;
            }

            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
        }

        protected virtual void OnPressStarted(EventArgs e)
        {
            var handler = PressStarted;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        protected virtual void OnPressEnded(EventArgs e)
        {
            var handler = PressEnded;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            Color back;
            Color hoverBack;
            Color pressBack;
            Color border;
            Color hoverBorder;
            Color text;

            if (_isActive)
            {
                back = Theme.AccentDark;
                hoverBack = Theme.AccentHoverTint;
                pressBack = Color.FromArgb(178, 228, 222);
                border = Theme.Accent;
                hoverBorder = Theme.AccentHover;
                text = Theme.Accent;
            }
            else
            {
                switch (_kind)
                {
                    case HmiButtonKind.Primary:
                        back = Theme.Accent;
                        hoverBack = Theme.AccentHover;
                        pressBack = Theme.AccentPressed;
                        border = Theme.Accent;
                        hoverBorder = Theme.AccentHover;
                        text = Theme.OnAccent;
                        break;
                    case HmiButtonKind.Danger:
                        back = Theme.Danger;
                        hoverBack = Color.FromArgb(184, 34, 43);
                        pressBack = Color.FromArgb(158, 28, 36);
                        border = Theme.Danger;
                        hoverBorder = Color.FromArgb(184, 34, 43);
                        text = Theme.OnAccent;
                        break;
                    case HmiButtonKind.Ghost:
                        back = BackColor;
                        hoverBack = Theme.PanelHover;
                        pressBack = Theme.PanelPressed;
                        border = BackColor;
                        hoverBorder = Theme.BorderStrong;
                        text = Theme.TextDim;
                        break;
                    case HmiButtonKind.DPad:
                        back = Theme.PanelRaised;
                        hoverBack = Theme.AccentDeep;
                        pressBack = Theme.AccentDark;
                        border = Theme.Border;
                        hoverBorder = Theme.Accent;
                        text = Theme.Text;
                        break;
                    default:
                        back = Theme.PanelRaised;
                        hoverBack = Theme.PanelHover;
                        pressBack = Theme.AccentDark;
                        border = Theme.Border;
                        hoverBorder = Theme.BorderStrong;
                        text = Theme.Text;
                        break;
                }
            }

            if (!Enabled)
            {
                bool ghost = _kind == HmiButtonKind.Ghost || _kind == HmiButtonKind.DPad;
                back = ghost ? BackColor : Theme.Panel;
                border = ghost ? BackColor : Theme.Border;
                text = Theme.DisabledText;
            }
            else if (_pressed)
            {
                back = pressBack;
                border = hoverBorder;
                if (_kind == HmiButtonKind.Ghost)
                {
                    text = Theme.Text;
                }
                else if (_kind == HmiButtonKind.DPad)
                {
                    text = Theme.Accent;
                }
                else if (_kind == HmiButtonKind.Danger)
                {
                    text = Theme.OnAccent;
                }
            }
            else if (_hover)
            {
                back = hoverBack;
                border = hoverBorder;
                if (_kind == HmiButtonKind.Ghost)
                {
                    text = Theme.Text;
                }

                if (_kind == HmiButtonKind.DPad)
                {
                    text = Theme.AccentHover;
                }

                if (_isActive)
                {
                    text = Theme.AccentHover;
                }
            }

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = _cornerRadius * _uiScale;
            if (_kind == HmiButtonKind.DPad)
            {
                radius = Math.Min(radius, 4f * _uiScale);
            }

            using (var path = Theme.RoundRect(rect, radius))
            using (var brush = new SolidBrush(back))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                var focusRect = new RectangleF(2.5f * _uiScale, 2.5f * _uiScale, Width - 5f * _uiScale, Height - 5f * _uiScale);
                Theme.DrawRoundRect(g, focusRect, Math.Max(1f, radius - 2f * _uiScale), Theme.WithAlpha(Theme.Accent, 150), 1f);
            }

            DrawContent(g, text);
        }

        private void DrawContent(Graphics g, Color color)
        {
            float s = _uiScale;
            bool hasIcon = _icon != HmiIcon.None;
            bool hasText = !string.IsNullOrEmpty(Text) && !_iconOnly;

            if (!hasIcon && !hasText)
            {
                return;
            }

            if (hasIcon && !hasText)
            {
                float size = Math.Min(Width, Height) * (_kind == HmiButtonKind.DPad ? 0.40f : 0.46f);
                size = Math.Max(8f, size);
                var box = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
                HmiIconPainter.Draw(g, _icon, box, color, Math.Max(1.4f, 1.9f * s));
                return;
            }

            if (!hasIcon && hasText)
            {
                Theme.DrawText(g, Text, Font, new Rectangle(4, 0, Width - 8, Height), color,
                    Theme.CenterCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            Size textSize = Theme.MeasureText(Text, Font);
            float desiredIcon = Math.Min(Height * _iconScale, 22f * s);
            float maxIcon = Math.Max(10f * s, Height * 0.36f);
            desiredIcon = Math.Min(desiredIcon, maxIcon);
            float gap = Math.Max(3f, 5f * s);
            float available = Width - 8f * s;
            float total = desiredIcon + gap + textSize.Width;

            if (total > available)
            {
                float reduce = total - available;
                float shrunk = Math.Max(9f * s, desiredIcon - reduce);
                gap = Math.Max(2f, gap - Math.Max(0f, reduce - (desiredIcon - shrunk)) * 0.5f);
                desiredIcon = shrunk;
                total = desiredIcon + gap + textSize.Width;
            }

            if (total > available)
            {
                // 空间过窄时只保留文字。
                Theme.DrawText(g, Text, Font, new Rectangle(3, 0, Width - 6, Height), color,
                    Theme.CenterCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            float startX = (Width - total) / 2f;
            var iconBox = new RectangleF(startX, (Height - desiredIcon) / 2f, desiredIcon, desiredIcon);
            HmiIconPainter.Draw(g, _icon, iconBox, color, Math.Max(1.3f, 1.7f * s));
            int textX = (int)Math.Round(startX + desiredIcon + gap);
            int textW = Math.Max(1, Width - textX - 2);
            Theme.DrawText(g, Text, Font, new Rectangle(textX, 0, textW, Height), color, Theme.LeftCenter);
        }
    }

    /// <summary>按钮内矢量图标绘制器，避免依赖字体符号与外部资源。</summary>
    public static class HmiIconPainter
    {
        public static void Draw(Graphics g, HmiIcon icon, RectangleF box, Color color, float stroke)
        {
            if (icon == HmiIcon.None)
            {
                return;
            }

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height / 2f;
            float r = Math.Min(box.Width, box.Height) / 2f;
            using (var pen = new Pen(color, stroke))
            using (var brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (icon)
                {
                    case HmiIcon.ArrowUp:
                        DrawArrow(g, pen, cx, cy, r, 0, -1);
                        break;
                    case HmiIcon.ArrowUpRight:
                        DrawArrow(g, pen, cx, cy, r, 0.7071f, -0.7071f);
                        break;
                    case HmiIcon.ArrowRight:
                        DrawArrow(g, pen, cx, cy, r, 1, 0);
                        break;
                    case HmiIcon.ArrowDownRight:
                        DrawArrow(g, pen, cx, cy, r, 0.7071f, 0.7071f);
                        break;
                    case HmiIcon.ArrowDown:
                        DrawArrow(g, pen, cx, cy, r, 0, 1);
                        break;
                    case HmiIcon.ArrowDownLeft:
                        DrawArrow(g, pen, cx, cy, r, -0.7071f, 0.7071f);
                        break;
                    case HmiIcon.ArrowLeft:
                        DrawArrow(g, pen, cx, cy, r, -1, 0);
                        break;
                    case HmiIcon.ArrowUpLeft:
                        DrawArrow(g, pen, cx, cy, r, -0.7071f, -0.7071f);
                        break;

                    case HmiIcon.Stop:
                    {
                        float half = r * 0.55f;
                        g.FillRectangle(brush, cx - half, cy - half, half * 2f, half * 2f);
                        break;
                    }

                    case HmiIcon.Home:
                    {
                        float w = r * 0.95f;
                        float top = cy - r * 0.85f;
                        float eave = cy - r * 0.15f;
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - w, eave),
                            new PointF(cx, top),
                            new PointF(cx + w, eave)
                        });
                        var body = new RectangleF(cx - w * 0.7f, eave, w * 1.4f, r * 0.95f);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(body.Left, body.Top),
                            new PointF(body.Left, body.Bottom),
                            new PointF(body.Right, body.Bottom),
                            new PointF(body.Right, body.Top)
                        });
                        var door = new RectangleF(cx - w * 0.2f, body.Bottom - r * 0.52f, w * 0.4f, r * 0.52f);
                        g.DrawRectangle(pen, door.X, door.Y, door.Width, door.Height);
                        break;
                    }

                    case HmiIcon.Camera:
                    {
                        var body = new RectangleF(cx - r * 0.95f, cy - r * 0.55f, r * 1.9f, r * 1.25f);
                        g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - r * 0.35f, body.Top),
                            new PointF(cx - r * 0.2f, body.Top - r * 0.3f),
                            new PointF(cx + r * 0.2f, body.Top - r * 0.3f),
                            new PointF(cx + r * 0.35f, body.Top)
                        });
                        g.DrawEllipse(pen, cx - r * 0.33f, cy - r * 0.23f, r * 0.66f, r * 0.66f);
                        break;
                    }

                    case HmiIcon.Record:
                        g.FillEllipse(brush, cx - r * 0.58f, cy - r * 0.58f, r * 1.16f, r * 1.16f);
                        break;

                    case HmiIcon.RecordStop:
                        g.DrawEllipse(pen, cx - r * 0.82f, cy - r * 0.82f, r * 1.64f, r * 1.64f);
                        float sh = r * 0.36f;
                        g.FillRectangle(brush, cx - sh, cy - sh, sh * 2f, sh * 2f);
                        break;

                    case HmiIcon.Plus:
                        g.DrawLine(pen, cx - r * 0.7f, cy, cx + r * 0.7f, cy);
                        g.DrawLine(pen, cx, cy - r * 0.7f, cx, cy + r * 0.7f);
                        break;

                    case HmiIcon.Minus:
                        g.DrawLine(pen, cx - r * 0.7f, cy, cx + r * 0.7f, cy);
                        break;

                    case HmiIcon.FocusNear:
                        g.DrawEllipse(pen, cx - r * 0.82f, cy - r * 0.82f, r * 1.64f, r * 1.64f);
                        g.DrawLine(pen, cx - r * 0.36f, cy, cx + r * 0.36f, cy);
                        break;

                    case HmiIcon.FocusFar:
                        g.DrawEllipse(pen, cx - r * 0.82f, cy - r * 0.82f, r * 1.64f, r * 1.64f);
                        g.DrawLine(pen, cx - r * 0.36f, cy, cx + r * 0.36f, cy);
                        g.DrawLine(pen, cx, cy - r * 0.36f, cx, cy + r * 0.36f);
                        break;

                    case HmiIcon.FocusAuto:
                        g.DrawEllipse(pen, cx - r * 0.78f, cy - r * 0.78f, r * 1.56f, r * 1.56f);
                        g.FillEllipse(brush, cx - r * 0.22f, cy - r * 0.22f, r * 0.44f, r * 0.44f);
                        break;

                    case HmiIcon.Refresh:
                    case HmiIcon.Calibrate:
                    {
                        float rr = r * 0.74f;
                        var arcRect = new RectangleF(cx - rr, cy - rr, rr * 2f, rr * 2f);
                        g.DrawArc(pen, arcRect, -50f, 280f);
                        // 箭头位于右上。
                        float angle = -50f * (float)Math.PI / 180f;
                        float ax = cx + rr * (float)Math.Cos(angle);
                        float ay = cy + rr * (float)Math.Sin(angle);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(ax - r * 0.38f, ay - r * 0.08f),
                            new PointF(ax, ay),
                            new PointF(ax - r * 0.06f, ay - r * 0.4f)
                        });
                        if (icon == HmiIcon.Calibrate)
                        {
                            g.FillEllipse(brush, cx - r * 0.16f, cy - r * 0.16f, r * 0.32f, r * 0.32f);
                        }

                        break;
                    }

                    case HmiIcon.Check:
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - r * 0.68f, cy + r * 0.02f),
                            new PointF(cx - r * 0.16f, cy + r * 0.52f),
                            new PointF(cx + r * 0.72f, cy - r * 0.5f)
                        });
                        break;

                    case HmiIcon.Target:
                    {
                        g.DrawEllipse(pen, cx - r * 0.72f, cy - r * 0.72f, r * 1.44f, r * 1.44f);
                        g.FillEllipse(brush, cx - r * 0.14f, cy - r * 0.14f, r * 0.28f, r * 0.28f);
                        g.DrawLine(pen, cx - r * 0.95f, cy, cx - r * 0.52f, cy);
                        g.DrawLine(pen, cx + r * 0.52f, cy, cx + r * 0.95f, cy);
                        g.DrawLine(pen, cx, cy - r * 0.95f, cx, cy - r * 0.52f);
                        g.DrawLine(pen, cx, cy + r * 0.52f, cx, cy + r * 0.95f);
                        break;
                    }

                    case HmiIcon.Sync:
                    case HmiIcon.Clock:
                    {
                        float rr = r * 0.82f;
                        g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2f, rr * 2f);
                        g.DrawLine(pen, cx, cy, cx, cy - rr * 0.58f);
                        g.DrawLine(pen, cx, cy, cx + rr * 0.46f, cy + rr * 0.2f);
                        break;
                    }

                    case HmiIcon.Laser:
                    {
                        g.FillEllipse(brush, cx - r * 0.34f, cy - r * 0.34f, r * 0.68f, r * 0.68f);
                        g.DrawArc(pen, cx - r * 0.7f, cy - r * 0.42f, r * 1.3f, r * 1.3f, -55f, 110f);
                        g.DrawArc(pen, cx - r * 0.95f, cy - r * 0.68f, r * 1.8f, r * 1.8f, -50f, 100f);
                        break;
                    }

                    case HmiIcon.CameraOff:
                    {
                        var body = new RectangleF(cx - r * 0.9f, cy - r * 0.5f, r * 1.8f, r * 1.15f);
                        g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
                        g.DrawEllipse(pen, cx - r * 0.3f, cy - r * 0.2f, r * 0.6f, r * 0.6f);
                        g.DrawLine(pen, cx - r * 0.9f, cy - r * 0.85f, cx + r * 0.9f, cy + r * 0.9f);
                        break;
                    }

                    case HmiIcon.SwitchModel:
                    {
                        g.DrawLine(pen, cx - r * 0.82f, cy - r * 0.34f, cx + r * 0.82f, cy - r * 0.34f);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx + r * 0.42f, cy - r * 0.7f),
                            new PointF(cx + r * 0.82f, cy - r * 0.34f),
                            new PointF(cx + r * 0.42f, cy + r * 0.02f)
                        });
                        g.DrawLine(pen, cx + r * 0.82f, cy + r * 0.38f, cx - r * 0.82f, cy + r * 0.38f);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - r * 0.42f, cy + r * 0.02f),
                            new PointF(cx - r * 0.82f, cy + r * 0.38f),
                            new PointF(cx - r * 0.42f, cy + r * 0.74f)
                        });
                        break;
                    }

                    case HmiIcon.Power:
                    {
                        float rr = r * 0.76f;
                        g.DrawArc(pen, cx - rr, cy - rr * 0.9f, rr * 2f, rr * 2f, -55f, 290f);
                        g.DrawLine(pen, cx, cy - r * 0.9f, cx, cy - r * 0.15f);
                        break;
                    }

                    case HmiIcon.Send:
                        g.DrawLine(pen, cx - r * 0.75f, cy + r * 0.55f, cx + r * 0.75f, cy - r * 0.55f);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx + r * 0.1f, cy - r * 0.62f),
                            new PointF(cx + r * 0.75f, cy - r * 0.55f),
                            new PointF(cx + r * 0.62f, cy + r * 0.1f)
                        });
                        break;

                    default:
                        g.FillEllipse(brush, cx - r * 0.35f, cy - r * 0.35f, r * 0.7f, r * 0.7f);
                        break;
                }
            }

            g.Restore(state);
        }

        private static void DrawArrow(Graphics g, Pen pen, float cx, float cy, float r, float ux, float uy)
        {
            float len = r * 0.62f;
            float sx = cx - ux * len;
            float sy = cy - uy * len;
            float ex = cx + ux * len;
            float ey = cy + uy * len;
            g.DrawLine(pen, sx, sy, ex, ey);

            // 箭头两翼：把 (ux,uy) 反向旋转 ±38°。
            float back = r * 0.5f;
            double tilt = 38.0 * Math.PI / 180.0;
            float cos = (float)Math.Cos(tilt);
            float sin = (float)Math.Sin(tilt);
            float bx = -ux * cos - (-uy) * sin;
            float by = -ux * sin + (-uy) * cos;
            float bx2 = -ux * cos + (-uy) * sin;
            float by2 = -ux * sin - (-uy) * cos;
            g.DrawLine(pen, ex, ey, ex + bx * back, ey + by * back);
            g.DrawLine(pen, ex, ey, ex + bx2 * back, ey + by2 * back);
        }
    }
}
