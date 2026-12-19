using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace UAVCam.UI
{
    public enum LogLevel
    {
        Info,
        Tx,
        Rx,
        Warn,
        Error
    }

    public sealed class LogEntry
    {
        public DateTime Time { get; set; }
        public string Channel { get; set; }
        public string Message { get; set; }
        public LogLevel Level { get; set; }
    }

    /// <summary>通信日志视图：等宽行布局、按级别着色、鼠标滚轮翻看、双击回到底部。</summary>
    public class LogView : Control
    {
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private const int MaxEntries = 800;
        private int _scrollLines;
        private float _uiScale = 1f;

        public LogView()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "通信日志";
            TabStop = false;
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        public int EntryCount
        {
            get { return _entries.Count; }
        }

        public void Add(LogEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            _entries.Add(entry);
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(0, _entries.Count - MaxEntries);
            }

            Invalidate();
        }

        public void Clear()
        {
            _entries.Clear();
            _scrollLines = 0;
            Invalidate();
        }

        public void ScrollToBottom()
        {
            if (_scrollLines != 0)
            {
                _scrollLines = 0;
                Invalidate();
            }
        }

        private int LineHeight
        {
            get { return Math.Max(16, Font.Height + Math.Max(3, (int)Math.Round(4f * _uiScale))); }
        }

        private int VisibleRows
        {
            get
            {
                int pad = (int)Math.Round(8f * _uiScale);
                return Math.Max(1, (Height - pad * 2) / LineHeight);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int maxScroll = Math.Max(0, _entries.Count - VisibleRows);
            int delta = e.Delta > 0 ? -3 : 3;
            int next = Math.Max(0, Math.Min(maxScroll, _scrollLines + delta));
            if (next != _scrollLines)
            {
                _scrollLines = next;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            ScrollToBottom();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
        }

        private void ClampScroll()
        {
            int maxScroll = Math.Max(0, _entries.Count - VisibleRows);
            if (_scrollLines > maxScroll)
            {
                _scrollLines = maxScroll;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Panel);
            float s = _uiScale;
            int padX = (int)Math.Round(12f * s);
            int padY = (int)Math.Round(8f * s);
            int lineH = LineHeight;
            int rows = VisibleRows;
            int maxScroll = Math.Max(0, _entries.Count - rows);
            if (_scrollLines > maxScroll)
            {
                _scrollLines = maxScroll;
            }

            if (_entries.Count == 0)
            {
                Theme.DrawText(g, "暂无通信数据 · 打开串口并发送指令后，TX / RX 帧将在此显示", Font,
                    new Rectangle(padX, 0, Math.Max(1, Width - padX * 2), Height), Theme.TextMute,
                    Theme.LeftCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            Font timeFont = Theme.Font(11f * s);
            int timeW = (int)Math.Round(78f * s);
            int channelW = (int)Math.Round(36f * s);
            int gap = (int)Math.Round(8f * s);
            int scrollReserve = maxScroll > 0 ? (int)Math.Round(10f * s) : 0;
            int start = Math.Max(0, _entries.Count - rows - _scrollLines);
            int end = Math.Min(_entries.Count, start + rows);

            int y = padY;
            for (int i = start; i < end; i++)
            {
                LogEntry entry = _entries[i];
                var row = new Rectangle(0, y, Width, lineH);
                if (i == _entries.Count - 1 && _scrollLines == 0)
                {
                    using (var highlight = new SolidBrush(Theme.AccentDeep))
                    {
                        g.FillRectangle(highlight, 0, y, Width - scrollReserve, lineH);
                    }
                }

                Color channelColor;
                Color messageColor;
                switch (entry.Level)
                {
                    case LogLevel.Tx:
                        channelColor = Theme.Accent;
                        messageColor = Theme.Text;
                        break;
                    case LogLevel.Rx:
                        channelColor = Theme.Success;
                        messageColor = Theme.Text;
                        break;
                    case LogLevel.Warn:
                        channelColor = Theme.Warn;
                        messageColor = Theme.Warn;
                        break;
                    case LogLevel.Error:
                        channelColor = Theme.Danger;
                        messageColor = Theme.Danger;
                        break;
                    default:
                        channelColor = Theme.TextDim;
                        messageColor = Theme.TextDim;
                        break;
                }

                Theme.DrawText(g, entry.Time.ToString("HH:mm:ss.fff"), timeFont,
                    new Rectangle(padX, y, timeW, lineH), Theme.TextMute, Theme.LeftCenter);

                int channelX = padX + timeW + gap;
                Theme.DrawText(g, entry.Channel, Font, new Rectangle(channelX, y, channelW, lineH), channelColor, Theme.LeftCenter);

                int msgX = channelX + channelW + gap;
                int msgW = Math.Max(10, Width - msgX - padX - scrollReserve);
                Theme.DrawText(g, entry.Message, Font, new Rectangle(msgX, y, msgW, lineH), messageColor,
                    Theme.LeftCenter | TextFormatFlags.EndEllipsis);

                y += lineH;
            }

            if (maxScroll > 0)
            {
                float barW = Math.Max(2f, 3f * s);
                float trackX = Width - barW - 3f * s;
                float trackTop = padY;
                float trackH = Height - padY * 2f;
                float thumbH = Math.Max(18f * s, trackH * rows / _entries.Count);
                float thumbTravel = Math.Max(1f, trackH - thumbH);
                float ratio = _entries.Count > rows ? _scrollLines / (float)(_entries.Count - rows) : 0f;
                float thumbY = trackTop + thumbTravel * ratio;
                Theme.FillRoundRect(g, new RectangleF(trackX, trackTop, barW, trackH), barW / 2f, Theme.PanelHover);
                Theme.FillRoundRect(g, new RectangleF(trackX, thumbY, barW, thumbH), barW / 2f, Theme.BorderStrong);
            }
        }
    }
}
