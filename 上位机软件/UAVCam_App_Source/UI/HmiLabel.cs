using System;
using System.Drawing;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>自绘单行文本标签，支持左/中/右对齐与颜色，双缓冲避免闪烁。</summary>
    public class HmiLabel : Control
    {
        private Color _textColor = Theme.Text;
        private ContentAlignment _textAlign = ContentAlignment.MiddleLeft;
        private bool _ellipsis = true;

        public HmiLabel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            AccessibleRole = AccessibleRole.StaticText;
            TabStop = false;
        }

        public Color TextColor
        {
            get { return _textColor; }
            set { _textColor = value; Invalidate(); }
        }

        public ContentAlignment TextAlign
        {
            get { return _textAlign; }
            set { _textAlign = value; Invalidate(); }
        }

        public bool Ellipsis
        {
            get { return _ellipsis; }
            set { _ellipsis = value; Invalidate(); }
        }

        public override string Text
        {
            get { return base.Text; }
            set
            {
                if (base.Text != value)
                {
                    base.Text = value ?? string.Empty;
                    AccessibleName = base.Text;
                    Invalidate();
                }
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            TextFormatFlags flags;
            switch (_textAlign)
            {
                case ContentAlignment.MiddleCenter:
                case ContentAlignment.TopCenter:
                case ContentAlignment.BottomCenter:
                    flags = Theme.CenterCenter;
                    break;
                case ContentAlignment.MiddleRight:
                case ContentAlignment.TopRight:
                case ContentAlignment.BottomRight:
                    flags = Theme.RightCenter | TextFormatFlags.Right;
                    break;
                default:
                    flags = Theme.LeftCenter;
                    break;
            }

            if (_ellipsis)
            {
                flags |= TextFormatFlags.EndEllipsis;
            }

            Color color = Enabled ? _textColor : Theme.DisabledText;
            Theme.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), color, flags);
        }
    }

    /// <summary>分区标题：编号 + 主标题 + 可选提示文本，顶部细线用于分割卡片。</summary>
    public class SectionLabel : Control
    {
        private string _index = string.Empty;
        private string _title = string.Empty;
        private string _hint = string.Empty;
        private bool _showTopLine = true;
        private float _uiScale = 1f;

        public SectionLabel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            AccessibleRole = AccessibleRole.StaticText;
            TabStop = false;
        }

        public string Index
        {
            get { return _index; }
            set { _index = value ?? string.Empty; UpdateName(); Invalidate(); }
        }

        public string Title
        {
            get { return _title; }
            set { _title = value ?? string.Empty; UpdateName(); Invalidate(); }
        }

        public string Hint
        {
            get { return _hint; }
            set { _hint = value ?? string.Empty; Invalidate(); }
        }

        public bool ShowTopLine
        {
            get { return _showTopLine; }
            set { _showTopLine = value; Invalidate(); }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        private void UpdateName()
        {
            AccessibleName = string.IsNullOrEmpty(_index) ? _title : _index + " " + _title;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            float s = _uiScale;
            if (_showTopLine)
            {
                using (var pen = new Pen(Theme.Border, 1f))
                {
                    g.DrawLine(pen, 0, 0, Width, 0);
                }
            }

            float y = _showTopLine ? 1f : 0f;
            var rect = new Rectangle(0, (int)y, Width, Height - (int)y);
            int x = 0;
            Font indexFont = Theme.Font(11f * s, FontStyle.Bold);
            Font titleFont = Theme.Font(15f * s, FontStyle.Bold);
            Font hintFont = Theme.Font(11f * s);

            if (!string.IsNullOrEmpty(_index))
            {
                Size indexSize = Theme.MeasureText(_index, indexFont);
                int indexY = rect.Y + (rect.Height - indexSize.Height) / 2;
                Theme.DrawText(g, _index, indexFont, new Rectangle(0, indexY, indexSize.Width + 2, indexSize.Height), Theme.Accent, Theme.LeftTop);
                x = indexSize.Width + (int)Math.Round(9f * s);
                // 编号与标题之间加一条短竖线，强化工业面板的刻度感。
                int lineH = (int)Math.Round(rect.Height * 0.42f);
                int lineY = rect.Y + (rect.Height - lineH) / 2;
                using (var pen = new Pen(Theme.BorderStrong, 1f))
                {
                    g.DrawLine(pen, x - (int)Math.Round(4f * s), lineY, x - (int)Math.Round(4f * s), lineY + lineH);
                }
            }

            Size titleSize = Theme.MeasureText(_title, titleFont);
            int titleY = rect.Y + (rect.Height - titleSize.Height) / 2;
            Theme.DrawText(g, _title, titleFont, new Rectangle(x, titleY, Math.Max(10, Width - x), titleSize.Height), Theme.Text, Theme.LeftTop);
            int titleEnd = x + titleSize.Width + (int)Math.Round(12f * s);

            if (!string.IsNullOrEmpty(_hint) && titleEnd < Width - 10)
            {
                int hintW = Width - titleEnd;
                Theme.DrawText(g, _hint, hintFont, new Rectangle(titleEnd, rect.Y, hintW, rect.Height), Theme.TextMute,
                    Theme.RightCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
