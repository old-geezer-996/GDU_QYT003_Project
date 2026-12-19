using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>
    /// 自绘下拉选择框。点击弹出 ToolStripDropDown 承载的自绘列表，外观与 HMI 主题保持一致。
    /// </summary>
    public class HmiSelect : Control
    {
        private readonly List<string> _items = new List<string>();
        private int _selectedIndex = -1;
        private string _placeholder = "请选择";
        private bool _hover;
        private float _uiScale = 1f;
        private ToolStripDropDown _dropDown;

        public HmiSelect()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
            BackColor = Theme.Panel;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;
            Cursor = Cursors.Hand;
        }

        public event EventHandler SelectedIndexChanged;

        public IList<string> Items
        {
            get { return _items; }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = value < 0 || value >= _items.Count ? -1 : value;
                if (_selectedIndex == clamped)
                {
                    return;
                }

                _selectedIndex = clamped;
                AccessibleName = SelectedItem ?? _placeholder;
                Invalidate();
                var handler = SelectedIndexChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        public string SelectedItem
        {
            get { return _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null; }
        }

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? string.Empty;
                if (_selectedIndex < 0)
                {
                    AccessibleName = _placeholder;
                }

                Invalidate();
            }
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        /// <summary>替换候选项，保留原选中索引（越界则清空），不触发 SelectedIndexChanged。</summary>
        public void SetItems(IList<string> items, int selectedIndex = -2)
        {
            _items.Clear();
            if (items != null)
            {
                foreach (string item in items)
                {
                    _items.Add(item ?? string.Empty);
                }
            }

            int index = selectedIndex == -2 ? _selectedIndex : selectedIndex;
            _selectedIndex = index >= 0 && index < _items.Count ? index : -1;
            AccessibleName = SelectedItem ?? _placeholder;
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hover = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled && _dropDown != null)
            {
                _dropDown.Close();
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
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                OpenDropDown();
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Down || keyData == Keys.Up || keyData == Keys.Space || keyData == Keys.Enter)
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

            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                if (_items.Count > 0)
                {
                    int next = _selectedIndex < 0 ? 0 : _selectedIndex + (e.KeyCode == Keys.Down ? 1 : -1);
                    next = Math.Max(0, Math.Min(_items.Count - 1, next));
                    SelectedIndex = next;
                }

                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OpenDropDown();
            }
        }

        public void OpenDropDown()
        {
            if (!Enabled || _items.Count == 0)
            {
                return;
            }

            if (_dropDown != null && _dropDown.Visible)
            {
                _dropDown.Close();
            }

            float s = _uiScale;
            int rowHeight = Math.Max((int)Math.Round(30f * s), Font.Height + (int)Math.Round(10f * s));
            int visibleRows = Math.Min(_items.Count, 9);
            int width = Math.Max(Width, (int)Math.Round(150f * s));
            width = Math.Min(width, Screen.FromControl(this).WorkingArea.Width - 20);
            int height = rowHeight * visibleRows + (int)Math.Round(8f * s);

            var popup = new SelectPopupControl(_items, _selectedIndex, Font, s, rowHeight)
            {
                BackColor = Theme.PanelRaised,
                Size = new Size(width, height)
            };

            var drop = new ToolStripDropDown
            {
                AutoSize = false,
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = Theme.PanelRaised,
                DropShadowEnabled = true
            };
            var host = new ToolStripControlHost(popup)
            {
                AutoSize = false,
                Size = new Size(width, height),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Theme.PanelRaised
            };
            drop.Items.Add(host);
            drop.Size = new Size(width, height);
            bool disposed = false;
            Action disposeLater = () =>
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                // 不能在 Closed 事件内同步 Dispose：ToolStripDropDown.Close() 返回后仍会访问自身字段。
                if (IsHandleCreated && !IsDisposed && !Disposing)
                {
                    BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            drop.Dispose();
                        }
                        catch
                        {
                            // 忽略已释放异常。
                        }
                    }));
                }
            };

            popup.ItemChosen += (sender, index) =>
            {
                drop.Close();
                SelectedIndex = index;
            };
            popup.Cancelled += (sender, args) => drop.Close();
            drop.Closed += (sender, args) =>
            {
                if (ReferenceEquals(_dropDown, drop))
                {
                    _dropDown = null;
                }

                disposeLater();
            };

            _dropDown = drop;
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            Point below = PointToScreen(new Point(0, Height + 2));
            if (below.Y + height <= wa.Bottom)
            {
                drop.Show(this, new Point(0, Height + 2));
            }
            else
            {
                drop.Show(this, new Point(0, -height - 2));
            }

            try
            {
                popup.Focus();
            }
            catch
            {
                // 弹出层焦点失败不影响选择。
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float s = _uiScale;
            Color back = !Enabled ? Theme.Panel : (_hover ? Theme.PanelHover : Theme.PanelRaised);
            Color border = !Enabled ? Theme.Border : (_hover || Focused ? Theme.Accent : Theme.Border);
            Color text = !Enabled ? Theme.DisabledText : (SelectedItem != null ? Theme.Text : Theme.TextMute);
            Color chevron = !Enabled ? Theme.DisabledText : (_hover ? Theme.Accent : Theme.TextDim);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = 3f * s;
            using (var path = Theme.RoundRect(rect, radius))
            using (var brush = new SolidBrush(back))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int pad = (int)Math.Round(10f * s);
            int chevronSize = (int)Math.Round(10f * s);
            int chevronX = Width - pad - chevronSize;
            var iconBox = new RectangleF(chevronX, (Height - chevronSize) / 2f - 1f, chevronSize, chevronSize);
            // 用旋转后的箭头绘制下拉指示。
            using (var pen = new Pen(chevron, Math.Max(1.4f, 1.6f * s)))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                float cx = iconBox.X + iconBox.Width / 2f;
                float cy = iconBox.Y + iconBox.Height / 2f;
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - iconBox.Width * 0.42f, cy - iconBox.Height * 0.18f),
                    new PointF(cx, cy + iconBox.Height * 0.24f),
                    new PointF(cx + iconBox.Width * 0.42f, cy - iconBox.Height * 0.18f)
                });
            }

            string textValue = SelectedItem ?? _placeholder;
            var textRect = new Rectangle(pad, 0, Math.Max(1, Width - pad - chevronSize - pad * 2 + 2), Height);
            Theme.DrawText(g, textValue, Font, textRect, text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            if (Focused && ShowFocusCues && Enabled)
            {
                Theme.DrawRoundRect(g, new RectangleF(2.5f * s, 2.5f * s, Width - 5f * s, Height - 5f * s), Math.Max(1f, radius - 1.5f * s), Theme.WithAlpha(Theme.Accent, 140), 1f);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _dropDown != null)
            {
                try
                {
                    _dropDown.Close();
                }
                catch
                {
                    // 忽略关闭弹层异常。
                }
            }

            base.Dispose(disposing);
        }

        private sealed class SelectPopupControl : Control
        {
            private readonly List<string> _items;
            private readonly int _rowHeight;
            private readonly float _scale;
            private int _selectedIndex;
            private int _hoverIndex = -1;
            private int _pad;

            public SelectPopupControl(List<string> items, int selectedIndex, Font font, float scale, int rowHeight)
            {
                _items = new List<string>(items);
                _selectedIndex = selectedIndex;
                _rowHeight = rowHeight;
                _scale = scale;
                _pad = (int)Math.Round(4f * scale);
                Font = font;
                _hoverIndex = selectedIndex;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.Selectable, true);
                TabStop = true;
                AccessibleRole = AccessibleRole.List;
            }

            public event Action<object, int> ItemChosen;
            public event EventHandler Cancelled;

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int index = IndexFromY(e.Y);
                if (index != _hoverIndex)
                {
                    _hoverIndex = index;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_hoverIndex != -1)
                {
                    _hoverIndex = -1;
                    Invalidate();
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left)
                {
                    return;
                }

                int index = IndexFromY(e.Y);
                if (index >= 0 && index < _items.Count)
                {
                    var handler = ItemChosen;
                    if (handler != null)
                    {
                        handler(this, index);
                    }
                }
            }

            protected override bool IsInputKey(Keys keyData)
            {
                if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Enter || keyData == Keys.Escape)
                {
                    return true;
                }

                return base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    var handler = Cancelled;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    if (_hoverIndex >= 0 && _hoverIndex < _items.Count)
                    {
                        var handler = ItemChosen;
                        if (handler != null)
                        {
                            handler(this, _hoverIndex);
                        }
                    }
                }
                else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    e.Handled = true;
                    int next = _hoverIndex < 0 ? 0 : _hoverIndex + (e.KeyCode == Keys.Down ? 1 : -1);
                    next = Math.Max(0, Math.Min(_items.Count - 1, next));
                    if (next != _hoverIndex)
                    {
                        _hoverIndex = next;
                        Invalidate();
                    }
                }
            }

            private int IndexFromY(int y)
            {
                int index = (y - _pad) / Math.Max(1, _rowHeight);
                if (y < _pad || index < 0 || index >= _items.Count)
                {
                    return -1;
                }

                return index;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Theme.PanelRaised);

                for (int i = 0; i < _items.Count; i++)
                {
                    var row = new Rectangle(_pad, _pad + i * _rowHeight, Width - _pad * 2, _rowHeight);
                    bool selected = i == _selectedIndex;
                    bool hover = i == _hoverIndex;
                    Color textColor = Theme.Text;
                    if (selected && hover)
                    {
                        Theme.FillRoundRect(g, row, 2f * _scale, Theme.AccentDark);
                        textColor = Theme.AccentHover;
                    }
                    else if (selected)
                    {
                        Theme.FillRoundRect(g, row, 2f * _scale, Theme.AccentHoverTint);
                        textColor = Theme.Accent;
                    }
                    else if (hover)
                    {
                        Theme.FillRoundRect(g, row, 2f * _scale, Theme.PanelHover);
                    }

                    int pad = (int)Math.Round(10f * _scale);
                    var textRect = new Rectangle(row.X + pad, row.Y, row.Width - pad * 2 - (int)Math.Round(18f * _scale), row.Height);
                    Theme.DrawText(g, _items[i], Font, textRect, textColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

                    if (selected)
                    {
                        float size = 12f * _scale;
                        var iconBox = new RectangleF(row.Right - pad - size, row.Y + (row.Height - size) / 2f, size, size);
                        HmiIconPainter.Draw(g, HmiIcon.Check, iconBox, Theme.Accent, Math.Max(1.4f, 1.8f * _scale));
                    }
                }

                var borderRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (var pen = new Pen(Theme.BorderStrong, 1f))
                {
                    g.DrawRectangle(pen, borderRect.X, borderRect.Y, borderRect.Width, borderRect.Height);
                }
            }
        }
    }
}
