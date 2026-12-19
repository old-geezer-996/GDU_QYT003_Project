using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using UAVCam.Core;

namespace UAVCam.UI
{
    /// <summary>型号选择卡片：型号名、类别、一句话特征、能力标签与角度范围；支持悬停/选中/键盘操作。</summary>
    public class ModelCard : Control
    {
        private bool _selected;
        private bool _hover;
        private bool _pressed;
        private float _uiScale = 1f;
        private int _index;

        public ModelCard(GimbalModelInfo model, int index)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
            _index = index;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
            BackColor = Theme.Bg;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ListItem;
            AccessibleName = "型号 " + Model.Name;
            AccessibleDescription = Model.Tagline + "。" + Model.Summary;
        }

        public GimbalModelInfo Model { get; }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected != value)
                {
                    _selected = value;
                    Invalidate();
                }
            }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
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
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            if (TabStop)
            {
                Focus();
            }

            _pressed = true;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_pressed)
            {
                return;
            }

            _pressed = false;
            Invalidate();
            if (ClientRectangle.Contains(e.Location))
            {
                OnClick(EventArgs.Empty);
            }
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
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float s = _uiScale;
            float radius = 4f * s;
            Color back = _selected ? Theme.AccentDeep : (_hover ? Theme.PanelHover : Theme.PanelRaised);
            if (_pressed)
            {
                back = _selected ? Color.FromArgb(206, 238, 233) : Theme.PanelPressed;
            }

            Color border = _selected ? Theme.Accent : (_hover ? Theme.BorderStrong : Theme.Border);
            var rect = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundRect(rect, radius))
            using (var brush = new SolidBrush(back))
            using (var pen = new Pen(border, _selected ? 2f : 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            // 左侧选中指示条
            if (_selected)
            {
                Theme.FillRoundRect(g, new RectangleF(0.75f, 12f * s, 3f * s, Math.Max(8f, Height - 24f * s)), 1.5f * s, Theme.Accent);
            }

            int padX = (int)Math.Round(16f * s);
            int padY = (int)Math.Round(13f * s);
            Font indexFont = Theme.Font(10.5f * s, FontStyle.Bold);
            Font categoryFont = Theme.Font(10.5f * s);
            Font nameFont = Theme.Font(23f * s, FontStyle.Bold);
            Font taglineFont = Theme.Font(11.5f * s);
            Font chipFont = Theme.Font(10.5f * s);
            Font axisFont = Theme.Font(10.5f * s);

            int contentW = Width - padX * 2;
            int y = padY;

            // 第一行：编号 + 类别
            string indexText = "M" + (_index + 1).ToString("00", CultureInfo.InvariantCulture);
            Theme.DrawText(g, indexText, indexFont, new Rectangle(padX, y, 60, indexFont.Height + 2), _selected ? Theme.Accent : Theme.TextDim, Theme.LeftTop);
            Theme.DrawText(g, Model.Category, categoryFont, new Rectangle(padX + 44, y, Math.Max(10, contentW - 44), indexFont.Height + 2),
                _selected ? Theme.Accent : Theme.TextMute, Theme.RightCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            y += indexFont.Height + (int)Math.Round(6f * s);

            // 第二行：型号名 + 选中标记
            int checkSize = (int)Math.Round(19f * s);
            int nameW = contentW - checkSize - (int)Math.Round(8f * s);
            Theme.DrawText(g, Model.Name, nameFont, new Rectangle(padX, y, Math.Max(10, nameW), nameFont.Height + 4),
                _selected ? Theme.Accent : Theme.Text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            var checkBox = new RectangleF(Width - padX - checkSize, y + (nameFont.Height - checkSize) / 2f + 2f * s, checkSize, checkSize);
            using (var checkPen = new Pen(_selected ? Theme.Accent : Theme.Border, Math.Max(1.2f, 1.4f * s)))
            using (var checkBrush = new SolidBrush(_selected ? Theme.Accent : Color.Transparent))
            {
                g.FillEllipse(checkBrush, checkBox);
                g.DrawEllipse(checkPen, checkBox);
            }

            if (_selected)
            {
                var iconBox = new RectangleF(checkBox.X + checkBox.Width * 0.22f, checkBox.Y + checkBox.Height * 0.22f, checkBox.Width * 0.56f, checkBox.Height * 0.56f);
                HmiIconPainter.Draw(g, HmiIcon.Check, iconBox, Theme.OnAccent, Math.Max(1.5f, 1.8f * s));
            }

            y += nameFont.Height + (int)Math.Round(3f * s);

            // 第三行：一句话特征
            Theme.DrawText(g, Model.Tagline, taglineFont, new Rectangle(padX, y, contentW, taglineFont.Height + 2), Theme.TextDim,
                Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            y += taglineFont.Height + (int)Math.Round(8f * s);

            // 底行位置（先计算，能力标签区域不越过它）
            int axisH = axisFont.Height + 2;
            int axisY = Height - padY - axisH;

            // 第四行：能力标签（自动换行）
            int chipPadX = (int)Math.Round(7f * s);
            int chipH = chipFont.Height + (int)Math.Round(5f * s);
            int chipGapX = (int)Math.Round(5f * s);
            int chipGapY = (int)Math.Round(5f * s);
            int cx = padX;
            int cy = y;
            foreach (string highlight in Model.Highlights)
            {
                Size textSize = Theme.MeasureText(highlight, chipFont);
                int chipW = textSize.Width + chipPadX * 2;
                if (cx > padX && cx + chipW > padX + contentW)
                {
                    cx = padX;
                    cy += chipH + chipGapY;
                }

                if (cy + chipH > axisY - (int)Math.Round(4f * s))
                {
                    break;
                }

                var chipRect = new RectangleF(cx, cy, chipW, chipH);
                Color chipBack = _selected ? Theme.AccentDark : Theme.Panel;
                Color chipBorder = _selected ? Theme.AccentBorder : Theme.Border;
                Theme.FillRoundRect(g, chipRect, 2f * s, chipBack);
                Theme.DrawRoundRect(g, chipRect, 2f * s, chipBorder, 1f);
                Theme.DrawText(g, highlight, chipFont, new Rectangle(cx, cy, chipW, chipH), _selected ? Theme.Accent : Theme.TextDim, Theme.CenterCenter);
                cx += chipW + chipGapX;
            }

            // 第五行：角度范围 / 步进
            string axisText = string.Format(
                CultureInfo.InvariantCulture,
                "方位 {0:0.#}°~{1:0.#}°  ·  俯仰 {2:0.#}°~{3:0.#}°  ·  步进 {4:0.#}°",
                Model.YawMin, Model.YawMax, Model.PitchMin, Model.PitchMax, Model.AngleResolutionDeg);
            using (var linePen = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(linePen, padX, axisY - (int)Math.Round(5f * s), padX + contentW, axisY - (int)Math.Round(5f * s));
            }

            Theme.DrawText(g, axisText, axisFont, new Rectangle(padX, axisY, contentW, axisH), Theme.TextMute,
                Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            if (Focused && ShowFocusCues)
            {
                Theme.DrawRoundRect(g, new RectangleF(3.5f * s, 3.5f * s, Width - 7f * s, Height - 7f * s), Math.Max(1f, radius - 2f * s),
                    Theme.WithAlpha(Theme.Accent, 130), 1f);
            }
        }
    }

    public static class ModelGridLayout
    {
        /// <summary>把区域划分为 cols × rows 的等分网格（3 列 2 行），返回每张卡片的边界。</summary>
        public static Rectangle[] Compute(Rectangle area, int count, float scale)
        {
            const int cols = 3;
            int rows = (int)Math.Ceiling(count / (double)cols);
            int gap = (int)Math.Round(14f * scale);
            int cardW = (area.Width - gap * (cols - 1)) / cols;
            int cardH = (area.Height - gap * (rows - 1)) / Math.Max(1, rows);
            var result = new Rectangle[count];
            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                result[i] = new Rectangle(area.X + col * (cardW + gap), area.Y + row * (cardH + gap), cardW, cardH);
            }

            return result;
        }
    }
}
