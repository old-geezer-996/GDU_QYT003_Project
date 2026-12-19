using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using UAVCam.Core;
using UAVCam.UI;

namespace UAVCam.Forms
{
    /// <summary>运行中切换云台型号的模态窗口，复用型号卡片与能力说明。</summary>
    public sealed class ModelPickerForm : Form
    {
        private const int DesignWidth = 960;
        private const int DesignHeight = 690;

        private readonly List<ModelCard> _cards = new List<ModelCard>();
        private readonly HmiButton _btnCancel;
        private readonly HmiButton _btnApply;
        private GimbalModelInfo _selectedModel;
        private float _s = 1f;
        private RectangleF _detailRect;

        public ModelPickerForm(GimbalModelInfo currentModel)
        {
            _selectedModel = currentModel;
            Text = "UAVCam · 切换云台型号";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;

            IReadOnlyList<GimbalModelInfo> models = GimbalModelCatalog.All;
            for (int i = 0; i < models.Count; i++)
            {
                var card = new ModelCard(models[i], i);
                card.Selected = currentModel != null && models[i].Id == currentModel.Id;
                card.Click += OnCardClicked;
                _cards.Add(card);
                Controls.Add(card);
            }

            _btnCancel = new HmiButton { Text = "取消", Kind = HmiButtonKind.Ghost };
            _btnCancel.Click += (sender, args) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(_btnCancel);

            _btnApply = new HmiButton { Text = "应用型号", Kind = HmiButtonKind.Primary, Icon = HmiIcon.Check };
            _btnApply.Click += (sender, args) =>
            {
                Result = _selectedModel;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_btnApply);
        }

        public GimbalModelInfo Result { get; private set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBarTheme(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            float dpi = Math.Max(1f, DeviceDpi / 96f);
            MinimumSize = new Size((int)Math.Round(860 * dpi), (int)Math.Round(620 * dpi));
            int desiredW = (int)Math.Round(1000 * dpi);
            int desiredH = (int)Math.Round(700 * dpi);
            Rectangle wa = Screen.FromControl(Owner ?? this).WorkingArea;
            int w = Math.Min(desiredW, Math.Max(MinimumSize.Width, wa.Width - 80));
            int h = Math.Min(desiredH, Math.Max(MinimumSize.Height, wa.Height - 100));
            StartPosition = FormStartPosition.Manual;
            int centerX = Owner != null ? Owner.Left + (Owner.Width - w) / 2 : wa.X + (wa.Width - w) / 2;
            int centerY = Owner != null ? Owner.Top + (Owner.Height - h) / 2 : wa.Y + (wa.Height - h) / 2;
            centerX = Math.Max(wa.X, Math.Min(wa.Right - w, centerX));
            centerY = Math.Max(wa.Y, Math.Min(wa.Bottom - h, centerY));
            Bounds = new Rectangle(centerX, centerY, w, h);
            LayoutAll();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated)
            {
                LayoutAll();
            }
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            LayoutAll();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private void OnCardClicked(object sender, EventArgs e)
        {
            var card = sender as ModelCard;
            if (card == null)
            {
                return;
            }

            _selectedModel = card.Model;
            foreach (ModelCard item in _cards)
            {
                item.Selected = ReferenceEquals(item, card);
            }

            Invalidate();
        }

        private int S(float value)
        {
            return (int)Math.Round(value * _s);
        }

        private void LayoutAll()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            float dpi = Math.Max(1f, DeviceDpi / 96f);
            _s = Math.Max(0.72f, Math.Min(2.4f, Math.Min(ClientSize.Width / (DesignWidth * dpi), ClientSize.Height / (DesignHeight * dpi)))) * dpi;
            float s = _s;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int margin = S(28f);
            int footerH = S(42f);
            int bottom = S(18f);
            int footerY = h - bottom - footerH;
            int detailH = S(78f);
            int detailY = footerY - S(10f) - detailH;
            _detailRect = new RectangleF(margin, detailY, w - margin * 2, detailH);
            int top = S(106f);
            int cardsH = Math.Max(S(150f), detailY - S(10f) - top);
            Rectangle[] rects = ModelGridLayout.Compute(new Rectangle(margin, top, w - margin * 2, cardsH), _cards.Count, s);
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].Bounds = rects[i];
                _cards[i].UiScale = s;
                _cards[i].Invalidate();
            }

            _btnCancel.Bounds = new Rectangle(margin, footerY, S(100f), footerH);
            _btnApply.Bounds = new Rectangle(w - margin - S(150f), footerY, S(150f), footerH);
            _btnCancel.Font = Theme.Font(13f * s);
            _btnCancel.UiScale = s;
            _btnApply.Font = Theme.Font(13.5f * s, FontStyle.Bold);
            _btnApply.UiScale = s;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            float s = _s;
            int w = ClientSize.Width;
            int margin = S(28f);

            int mark = S(18f);
            Theme.FillRoundRect(g, new RectangleF(margin, S(16f), mark, mark), 3f * s, Theme.Accent);
            Theme.DrawText(g, "U", Theme.Font(12f * s, FontStyle.Bold), new Rectangle(margin, S(16f), mark, mark), Theme.OnAccent, Theme.CenterCenter);
            Theme.DrawText(g, "UAVCAM  //  SWITCH MODEL  ·  作者：老家伙", Theme.Font(11f * s, FontStyle.Bold), new Rectangle(margin + mark + S(8f), S(16f), S(420f), mark), Theme.TextDim, Theme.LeftCenter);

            Font titleFont = Theme.Font(27f * s, FontStyle.Bold);
            Font subFont = Theme.Font(12f * s);
            Theme.DrawText(g, "切换云台型号", titleFont, new Rectangle(margin, S(42f), w - margin * 2, titleFont.Height + 4), Theme.Text, Theme.LeftCenter);
            Theme.DrawText(g, "切换后将立即刷新可用控制功能与角度限位；串口与视频连接保持不变", subFont, new Rectangle(margin, S(80f), w - margin * 2, subFont.Height + 2), Theme.TextDim, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            // 详情条
            var rect = _detailRect;
            Theme.FillRoundRect(g, rect, 4f * s, Theme.Panel);
            Theme.DrawRoundRect(g, rect, 4f * s, Theme.Border, 1f);
            if (_selectedModel != null)
            {
                int pad = S(16f);
                int textX = (int)rect.X + pad;
                int textW = (int)rect.Width - pad * 2;
                Font kicker = Theme.Font(10.5f * s, FontStyle.Bold);
                Font name = Theme.Font(13.5f * s, FontStyle.Bold);
                Font body = Theme.Font(12f * s);
                int y = (int)rect.Y + S(8f);
                Theme.DrawText(g, "已选型号 / " + _selectedModel.Category + "  ·  " + _selectedModel.AngleRangeText, kicker,
                    new Rectangle(textX, y, textW, kicker.Height + 2), Theme.Accent, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
                y += kicker.Height + S(3f);
                Theme.DrawText(g, _selectedModel.Name + "  ·  " + _selectedModel.Tagline, name, new Rectangle(textX, y, textW, name.Height + 2), Theme.Text, Theme.LeftCenter);
                y += name.Height + S(4f);
                if (_selectedModel.Id == GimbalModelId.GTZMHD10X)
                {
                    Theme.DrawText(g, "资料第 17–18 页跨页未单独注明 -10X 指定角度单位，软件按同类变焦云台取 0.1° 步进。", body,
                        new Rectangle(textX, y, textW, Math.Max(10, (int)rect.Bottom - S(9f) - y)), Theme.Warn, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
                }
                else
                {
                    Theme.DrawText(g, _selectedModel.Summary, body, new Rectangle(textX, y, textW, Math.Max(10, (int)rect.Bottom - S(9f) - y)), Theme.TextDim,
                        Theme.LeftCenter | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }
}
