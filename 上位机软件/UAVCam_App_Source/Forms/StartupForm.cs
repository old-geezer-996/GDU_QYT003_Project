using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Windows.Forms;
using UAVCam.Core;
using UAVCam.Services;
using UAVCam.UI;

namespace UAVCam.Forms
{
    /// <summary>启动向导返回值：已选型号；若用户选择立即连接则携带已打开的串口链路。</summary>
    public sealed class StartupResult
    {
        public GimbalModelInfo Model { get; set; }
        public bool OpenRequested { get; set; }
        public SerialLink Link { get; set; }
        public SerialSettings Settings { get; set; }
    }

    /// <summary>
    /// 启动向导（两步）：
    ///   步骤 1：提示用户选择云台型号（6 个型号卡片，功能与角度限位随型号变化）。
    ///   步骤 2：提示用户选择串口、波特率、数据位、停止位、校验位；默认 115200 / 8N1，串口保持关闭，
    ///           用户可「打开串口并进入」或「稍后连接」。
    /// 界面所有位置和字号都随窗口尺寸按比例重排。
    /// </summary>
    public sealed class StartupForm : Form
    {
        private const int DesignWidth = 1120;
        private const int DesignHeight = 740;

        private readonly List<ModelCard> _cards = new List<ModelCard>();
        private readonly HmiButton _btnExit;
        private readonly HmiButton _btnNext;
        private readonly HmiButton _btnBack;
        private readonly HmiButton _btnSkip;
        private readonly HmiButton _btnConnect;
        private readonly HmiButton _btnRefreshPorts;
        private readonly HmiSelect _selPort;
        private readonly HmiSelect _selBaud;
        private readonly HmiSelect _selDataBits;
        private readonly HmiSelect _selStopBits;
        private readonly HmiSelect _selParity;

        private int _step = 1;
        private GimbalModelInfo _selectedModel;
        private string[] _ports = Array.Empty<string>();
        private string _error = string.Empty;
        private SerialLink _preparedLink;
        private float _s = 1f;

        private RectangleF _detailRect;
        private RectangleF _rectStep2Left;
        private RectangleF _rectStep2Right;
        private RectangleF _errorRect;

        public StartupForm()
        {
            Text = "UAVCam · 启动向导";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = true;
            ShowInTaskbar = true;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;

            // 型号卡片（3 列 × 2 行）
            IReadOnlyList<GimbalModelInfo> models = GimbalModelCatalog.All;
            for (int i = 0; i < models.Count; i++)
            {
                var card = new ModelCard(models[i], i);
                card.Click += OnCardClicked;
                _cards.Add(card);
                Controls.Add(card);
            }

            // 步骤 1 按钮
            _btnExit = new HmiButton { Text = "退出", Kind = HmiButtonKind.Ghost, Icon = HmiIcon.Power };
            _btnExit.Click += (sender, args) => Close();
            Controls.Add(_btnExit);

            _btnNext = new HmiButton { Text = "下一步：串口设置", Kind = HmiButtonKind.Primary, Icon = HmiIcon.ArrowRight, Enabled = false };
            _btnNext.Click += (sender, args) => GoToStep(2);
            Controls.Add(_btnNext);

            // 步骤 2 控件
            _btnBack = new HmiButton { Text = "返回上一步", Kind = HmiButtonKind.Ghost, Icon = HmiIcon.ArrowLeft };
            _btnBack.Click += (sender, args) => GoToStep(1);
            Controls.Add(_btnBack);

            _btnSkip = new HmiButton { Text = "稍后连接，进入测试台", Kind = HmiButtonKind.Ghost };
            _btnSkip.Click += (sender, args) => EnterWithoutOpening();
            Controls.Add(_btnSkip);

            _btnConnect = new HmiButton { Text = "打开串口并进入", Kind = HmiButtonKind.Primary, Icon = HmiIcon.Power };
            _btnConnect.Click += (sender, args) => TryOpenAndEnter();
            Controls.Add(_btnConnect);

            _btnRefreshPorts = new HmiButton { Text = "刷新", Kind = HmiButtonKind.Secondary, Icon = HmiIcon.Refresh };
            _btnRefreshPorts.Click += (sender, args) => RefreshPorts();
            Controls.Add(_btnRefreshPorts);

            _selPort = new HmiSelect { Placeholder = "未检测到串口 · 点击刷新" };
            _selBaud = new HmiSelect();
            _selBaud.SetItems(new[] { "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600" }, 4);
            _selDataBits = new HmiSelect();
            _selDataBits.SetItems(new[] { "5", "6", "7", "8" }, 3);
            _selStopBits = new HmiSelect();
            _selStopBits.SetItems(new[] { "1", "1.5", "2" }, 0);
            _selParity = new HmiSelect();
            _selParity.SetItems(new[] { "无校验 (N)", "奇校验 (O)", "偶校验 (E)", "标记 (M)", "空格 (S)" }, 0);

            foreach (HmiSelect select in new[] { _selPort, _selDataBits, _selStopBits, _selParity, _selBaud })
            {
                select.SelectedIndexChanged += (sender, args) =>
                {
                    _error = string.Empty;
                    UpdateConnectEnabled();
                    Invalidate();
                };
                Controls.Add(select);
            }

            RefreshPorts();
            GoToStep(1, false);
        }

        public StartupResult Result { get; private set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBarTheme(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            float dpi = Math.Max(1f, DeviceDpi / 96f);
            MinimumSize = new Size((int)Math.Round(960 * dpi), (int)Math.Round(680 * dpi));
            int desiredW = (int)Math.Round(1120 * dpi);
            int desiredH = (int)Math.Round(780 * dpi);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int w = Math.Min(desiredW, Math.Max(MinimumSize.Width, wa.Width - 40));
            int h = Math.Min(desiredH, Math.Max(MinimumSize.Height, wa.Height - 60));
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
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
                if (_step == 2)
                {
                    GoToStep(1);
                }
                else
                {
                    Close();
                }
            }
            else if (e.KeyCode == Keys.Enter && _step == 1 && _selectedModel != null)
            {
                e.Handled = true;
                GoToStep(2);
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

            _btnNext.Enabled = true;
            Invalidate();
        }

        private void GoToStep(int step, bool updateLayout = true)
        {
            _step = step == 2 ? 2 : 1;
            bool stepOne = _step == 1;
            foreach (ModelCard card in _cards)
            {
                card.Visible = stepOne;
            }

            _btnExit.Visible = stepOne;
            _btnNext.Visible = stepOne;
            _btnBack.Visible = !stepOne;
            _btnSkip.Visible = !stepOne;
            _btnConnect.Visible = !stepOne;

            bool serialVisible = !stepOne;
            _selPort.Visible = serialVisible;
            _selBaud.Visible = serialVisible;
            _selDataBits.Visible = serialVisible;
            _selStopBits.Visible = serialVisible;
            _selParity.Visible = serialVisible;
            _btnRefreshPorts.Visible = serialVisible;

            _error = string.Empty;
            if (updateLayout)
            {
                LayoutAll();
                Invalidate();
            }
        }

        private void RefreshPorts()
        {
            string previous = _selPort.SelectedItem;
            _ports = SerialLink.GetAvailablePortNames();
            _selPort.SetItems(_ports, -1);
            int index = previous == null ? -1 : Array.IndexOf(_ports, previous);
            if (index < 0 && _ports.Length > 0)
            {
                index = 0;
            }

            _selPort.SelectedIndex = index;
            _selPort.Placeholder = _ports.Length == 0 ? "未检测到串口 · 点击刷新" : "请选择串口";
            _error = string.Empty;
            UpdateConnectEnabled();
            Invalidate();
        }

        private void UpdateConnectEnabled()
        {
            if (_btnConnect != null)
            {
                _btnConnect.Enabled = _selPort.SelectedItem != null;
            }
        }

        private SerialSettings BuildSettingsFromUi(out string error)
        {
            error = null;
            string port = _selPort.SelectedItem;
            if (string.IsNullOrEmpty(port))
            {
                error = "未选择串口：请插入 USB 转串口设备并点击「刷新」，或选择「稍后连接」。";
                return null;
            }

            int baud;
            if (!int.TryParse(_selBaud.SelectedItem, NumberStyles.Integer, CultureInfo.InvariantCulture, out baud) || baud <= 0)
            {
                error = "波特率无效。";
                return null;
            }

            int dataBits;
            if (!int.TryParse(_selDataBits.SelectedItem, NumberStyles.Integer, CultureInfo.InvariantCulture, out dataBits) || dataBits < 5 || dataBits > 8)
            {
                error = "数据位无效。";
                return null;
            }

            StopBits stopBits;
            switch (_selStopBits.SelectedIndex)
            {
                case 0: stopBits = StopBits.One; break;
                case 1: stopBits = StopBits.OnePointFive; break;
                case 2: stopBits = StopBits.Two; break;
                default:
                    error = "停止位无效。";
                    return null;
            }

            Parity parity;
            switch (_selParity.SelectedIndex)
            {
                case 0: parity = Parity.None; break;
                case 1: parity = Parity.Odd; break;
                case 2: parity = Parity.Even; break;
                case 3: parity = Parity.Mark; break;
                case 4: parity = Parity.Space; break;
                default:
                    error = "校验位无效。";
                    return null;
            }

            return new SerialSettings
            {
                PortName = port,
                BaudRate = baud,
                DataBits = dataBits,
                StopBits = stopBits,
                Parity = parity
            };
        }

        private void TryOpenAndEnter()
        {
            string error;
            SerialSettings settings = BuildSettingsFromUi(out error);
            if (settings == null)
            {
                _error = error;
                Invalidate();
                return;
            }

            var link = new SerialLink();
            try
            {
                link.Open(settings);
            }
            catch (Exception ex)
            {
                link.Dispose();
                _error = ex.Message;
                Invalidate();
                return;
            }

            _preparedLink = link;
            Result = new StartupResult
            {
                Model = _selectedModel,
                OpenRequested = true,
                Link = link,
                Settings = settings
            };
            DialogResult = DialogResult.OK;
            Close();
        }

        private void EnterWithoutOpening()
        {
            Result = new StartupResult
            {
                Model = _selectedModel,
                OpenRequested = false,
                Link = null,
                Settings = null
            };
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (_preparedLink != null && (Result == null || !ReferenceEquals(Result.Link, _preparedLink)))
            {
                _preparedLink.Dispose();
                _preparedLink = null;
            }
        }

        // ---------------------------------------------------------------------
        // 自适应布局
        // ---------------------------------------------------------------------

        private void ComputeScale()
        {
            float dpi = Math.Max(1f, DeviceDpi / 96f);
            float raw = Math.Min(ClientSize.Width / (DesignWidth * dpi), ClientSize.Height / (DesignHeight * dpi));
            _s = Math.Max(0.72f, Math.Min(2.6f, raw)) * dpi;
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

            ComputeScale();
            float s = _s;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int margin = S(30f);
            int footerH = S(44f);
            int bottom = S(20f);
            int footerY = h - bottom - footerH;
            int headerBottom = S(126f);

            // 步骤 1
            int detailH = S(86f);
            int detailY = footerY - S(10f) - detailH;
            _detailRect = new RectangleF(margin, detailY, w - margin * 2, detailH);
            int cardsTop = headerBottom + S(4f);
            int cardsBottom = detailY - S(10f);
            var cardsArea = new Rectangle(margin, cardsTop, w - margin * 2, Math.Max(S(160f), cardsBottom - cardsTop));
            Rectangle[] rects = ModelGridLayout.Compute(cardsArea, _cards.Count, s);
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].Bounds = rects[i];
                _cards[i].UiScale = s;
            }

            foreach (ModelCard card in _cards)
            {
                card.Invalidate();
            }

            _btnExit.Bounds = new Rectangle(margin, footerY, S(104f), footerH);
            _btnNext.Bounds = new Rectangle(w - margin - S(226f), footerY, S(226f), footerH);
            ApplyButton(_btnExit, 13.5f, false);
            ApplyButton(_btnNext, 14.5f, true);

            // 步骤 2 底部按钮
            _btnBack.Bounds = new Rectangle(margin, footerY, S(132f), footerH);
            _btnConnect.Bounds = new Rectangle(w - margin - S(212f), footerY, S(212f), footerH);
            _btnSkip.Bounds = new Rectangle(_btnConnect.Left - S(12f) - S(196f), footerY, S(196f), footerH);
            ApplyButton(_btnBack, 13.5f, false);
            ApplyButton(_btnSkip, 13.5f, false);
            ApplyButton(_btnConnect, 14.5f, true);

            // 步骤 2 卡片与字段
            int cardTop = headerBottom;
            int cardBottom = footerY - S(12f);
            int cardH = Math.Max(S(260f), cardBottom - cardTop);
            float leftW = (w - margin * 2) * 0.56f;
            int gap = S(16f);
            _rectStep2Left = new RectangleF(margin, cardTop, leftW, cardH);
            _rectStep2Right = new RectangleF(margin + leftW + gap, cardTop, w - margin - (margin + leftW + gap), cardH);

            int pad = S(20f);
            int innerX = (int)_rectStep2Left.X + pad;
            int innerW = (int)_rectStep2Left.Width - pad * 2;
            int y = (int)_rectStep2Left.Y + pad + S(36f);
            int labelH = S(18f);
            int controlH = S(36f);
            int labelGap = S(4f);
            int rowGap = S(11f);
            int fieldFontPx = (int)Math.Round(13.5f * s);

            // 串口 + 刷新
            y += labelH + labelGap;
            int refreshW = S(66f);
            _selPort.Bounds = new Rectangle(innerX, y, innerW - refreshW - S(8f), controlH);
            _btnRefreshPorts.Bounds = new Rectangle(innerX + innerW - refreshW, y, refreshW, controlH);
            y += controlH + rowGap;

            // 波特率
            y += labelH + labelGap;
            _selBaud.Bounds = new Rectangle(innerX, y, innerW, controlH);
            y += controlH + rowGap;

            // 数据位 + 停止位
            y += labelH + labelGap;
            int colGap = S(10f);
            int col1 = (int)((innerW - colGap) * 0.42f);
            _selDataBits.Bounds = new Rectangle(innerX, y, col1, controlH);
            _selStopBits.Bounds = new Rectangle(innerX + col1 + colGap, y, innerW - col1 - colGap, controlH);
            y += controlH + rowGap;

            // 校验位
            y += labelH + labelGap;
            _selParity.Bounds = new Rectangle(innerX, y, innerW, controlH);
            y += controlH + S(8f);

            _errorRect = new RectangleF(innerX, y, innerW, Math.Max(S(24f), _rectStep2Left.Bottom - pad - y));

            int selectFontPx = Math.Max(11, fieldFontPx);
            foreach (HmiSelect select in new[] { _selPort, _selBaud, _selDataBits, _selStopBits, _selParity })
            {
                select.Font = Theme.Font(selectFontPx);
                select.UiScale = s;
                select.Invalidate();
            }

            _btnRefreshPorts.Font = Theme.Font(Math.Max(10, (int)Math.Round(12f * s)));
            _btnRefreshPorts.IconScale = 0.40f;
            _btnRefreshPorts.UiScale = s;
            _btnRefreshPorts.Invalidate();

            Invalidate();
        }

        private void ApplyButton(HmiButton button, float fontPx, bool bold)
        {
            button.Font = Theme.Font(fontPx * _s, bold ? FontStyle.Bold : FontStyle.Regular);
            button.UiScale = _s;
            button.IconScale = 0.4f;
            button.Invalidate();
        }

        // ---------------------------------------------------------------------
        // 绘制
        // ---------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);

            float s = _s;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int margin = S(30f);
            bool stepOne = _step == 1;

            DrawHeader(g, s, w, margin, stepOne);

            if (stepOne)
            {
                DrawDetailStrip(g, s);
            }
            else
            {
                DrawStepTwoCards(g, s, margin);
            }
        }

        private void DrawHeader(Graphics g, float s, int w, int margin, bool stepOne)
        {
            // 品牌标记
            int mark = S(20f);
            Theme.FillRoundRect(g, new RectangleF(margin, S(20f), mark, mark), 3f * s, Theme.Accent);
            Font markFont = Theme.Font(13f * s, FontStyle.Bold);
            Theme.DrawText(g, "U", markFont, new Rectangle(margin, S(20f), mark, mark), Theme.OnAccent, Theme.CenterCenter);
            Font brandFont = Theme.Font(13f * s, FontStyle.Bold);
            Font brandSubFont = Theme.Font(10.5f * s);
            Theme.DrawText(g, "UAVCAM", brandFont, new Rectangle(margin + mark + S(8f), S(20f), S(90f), mark), Theme.Text, Theme.LeftCenter);
            Theme.DrawText(g, "//  GIMBAL TEST BENCH  ·  作者：老家伙", brandSubFont, new Rectangle(margin + mark + S(76f), S(20f), S(420f), mark), Theme.TextMute, Theme.LeftCenter);

            // 步骤指示
            string stepText = "STEP  " + _step.ToString(CultureInfo.InvariantCulture) + " / 2";
            Font stepFont = Theme.Font(11f * s, FontStyle.Bold);
            Theme.DrawText(g, stepText, stepFont, new Rectangle(w - margin - S(120f), S(18f), S(120f), S(20f)), Theme.Accent, Theme.RightCenter | TextFormatFlags.Right);
            Font stepNameFont = Theme.Font(10.5f * s);
            string stepName = stepOne ? "选择云台型号" : "配置串口连接";
            Theme.DrawText(g, stepName, stepNameFont, new Rectangle(w - margin - S(220f), S(18f), S(92f), S(20f)), Theme.TextDim, Theme.RightCenter | TextFormatFlags.Right);
            float segW = S(74f);
            float segY = S(44f);
            Theme.FillRoundRect(g, new RectangleF(w - margin - segW, segY, segW, Math.Max(2f, 3f * s)), 1.5f * s, stepOne ? Theme.Accent : Theme.Border);
            Theme.FillRoundRect(g, new RectangleF(w - margin - segW * 2 - S(6f), segY, segW, Math.Max(2f, 3f * s)), 1.5f * s, stepOne ? Theme.Border : Theme.Accent);

            // 标题与副标题
            string title = stepOne ? "选择云台型号" : "配置串口连接";
            string subtitle = stepOne
                ? "请选择当前接入集线盒的云台 · 不同型号支持的控制功能与角度限位不同"
                : "通过 USB 转串口连接集线盒 · 默认 115200 / 8N1，串口保持关闭直至您选择打开";
            Font titleFont = Theme.Font(30f * s, FontStyle.Bold);
            Font subFont = Theme.Font(12.5f * s);
            Theme.DrawText(g, title, titleFont, new Rectangle(margin, S(48f), w - margin * 2, titleFont.Height + 4), Theme.Text, Theme.LeftCenter);
            Theme.DrawText(g, subtitle, subFont, new Rectangle(margin, S(92f), w - margin * 2, subFont.Height + 4), Theme.TextDim, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawDetailStrip(Graphics g, float s)
        {
            var rect = _detailRect;
            if (rect.Width <= 4 || rect.Height <= 4)
            {
                return;
            }

            Theme.FillRoundRect(g, rect, 4f * s, Theme.Panel);
            Theme.DrawRoundRect(g, rect, 4f * s, Theme.Border, 1f);

            int padX = (int)Math.Round(18f * s);
            int leftBarW = Math.Max(2, (int)Math.Round(3f * s));
            using (var barBrush = new SolidBrush(_selectedModel != null ? Theme.Accent : Theme.Border))
            {
                g.FillRectangle(barBrush, rect.X + padX - (int)(7f * s), rect.Y + (int)(16f * s), leftBarW, (int)(rect.Height - (int)(32f * s)));
            }

            int textX = (int)rect.X + padX + (int)(4f * s);
            int textW = (int)rect.Width - padX * 2 - (int)(10f * s);
            if (_selectedModel == null)
            {
                Font hintFont = Theme.Font(13f * s);
                Theme.DrawText(g, "请选择一个云台型号以继续 · 型号决定可用的控制功能、分辨率档位与角度限位", hintFont,
                    new Rectangle(textX, (int)rect.Y, textW, (int)rect.Height), Theme.TextMute, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            Font kickerFont = Theme.Font(10.5f * s, FontStyle.Bold);
            Font nameFont = Theme.Font(14f * s, FontStyle.Bold);
            Font bodyFont = Theme.Font(12f * s);
            int padY = (int)Math.Round(11f * s);
            int kickerH = kickerFont.Height + 2;
            Theme.DrawText(g, "已选型号 / " + _selectedModel.Category, kickerFont, new Rectangle(textX, (int)rect.Y + padY, textW, kickerH), Theme.Accent, Theme.LeftCenter);
            string nameAndTag = _selectedModel.Name + "  ·  " + _selectedModel.Tagline;
            Theme.DrawText(g, nameAndTag, nameFont, new Rectangle(textX, (int)rect.Y + padY + kickerH + (int)(2f * s), textW, nameFont.Height + 2), Theme.Text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            int bodyY = (int)rect.Y + padY + kickerH + nameFont.Height + (int)(7f * s);
            int bodyH = Math.Max(10, (int)rect.Bottom - padY - bodyY);
            Theme.DrawText(g, _selectedModel.Summary, bodyFont, new Rectangle(textX, bodyY, textW, bodyH), Theme.TextDim,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void DrawStepTwoCards(Graphics g, float s, int margin)
        {
            RectangleF left = _rectStep2Left;
            RectangleF right = _rectStep2Right;
            if (left.Width <= 4 || right.Width <= 4)
            {
                return;
            }

            float radius = 4f * s;
            Theme.FillRoundRect(g, left, radius, Theme.Panel);
            Theme.DrawRoundRect(g, left, radius, Theme.Border, 1f);
            Theme.FillRoundRect(g, right, radius, Theme.Panel);
            Theme.DrawRoundRect(g, right, radius, Theme.Border, 1f);

            int pad = S(20f);
            int lx = (int)left.X + pad;
            int lw = (int)left.Width - pad * 2;

            // 左卡片标题
            Font kickerFont = Theme.Font(10.5f * s, FontStyle.Bold);
            Font titleFont = Theme.Font(16f * s, FontStyle.Bold);
            Font labelFont = Theme.Font(11.5f * s);
            int titleY = (int)left.Y + pad;
            Theme.DrawText(g, "PORT", kickerFont, new Rectangle(lx, titleY, S(50f), titleFont.Height + 2), Theme.Accent, Theme.LeftCenter);
            Theme.DrawText(g, "串口参数", titleFont, new Rectangle(lx + S(46f), titleY, lw - S(46f), titleFont.Height + 2), Theme.Text, Theme.LeftCenter);

            // 字段标签：与 LayoutAll 中控件位置对应的行
            int y = titleY + S(36f);
            int labelH = S(18f);
            int labelGap = S(4f);
            int controlH = S(36f);
            int rowGap = S(11f);

            Theme.DrawText(g, "串口 / COM 端口", labelFont, new Rectangle(lx, y, lw, labelH), Theme.TextDim, Theme.LeftCenter);
            y += labelH + labelGap + controlH + rowGap;
            Theme.DrawText(g, "波特率 (bps)", labelFont, new Rectangle(lx, y, lw, labelH), Theme.TextDim, Theme.LeftCenter);
            y += labelH + labelGap + controlH + rowGap;

            int colGap = S(10f);
            int col1 = (int)((lw - colGap) * 0.42f);
            Theme.DrawText(g, "数据位", labelFont, new Rectangle(lx, y, col1, labelH), Theme.TextDim, Theme.LeftCenter);
            Theme.DrawText(g, "停止位", labelFont, new Rectangle(lx + col1 + colGap, y, lw - col1 - colGap, labelH), Theme.TextDim, Theme.LeftCenter);
            y += labelH + labelGap + controlH + rowGap;
            Theme.DrawText(g, "校验位", labelFont, new Rectangle(lx, y, lw, labelH), Theme.TextDim, Theme.LeftCenter);

            // 错误或操作提示（位于左侧卡片底部）
            if (!string.IsNullOrEmpty(_error))
            {
                Font errorFont = Theme.Font(12f * s);
                var errRect = new Rectangle((int)_errorRect.X, (int)_errorRect.Y, (int)_errorRect.Width, (int)_errorRect.Height);
                Theme.FillRoundRect(g, errRect, 2f * s, Theme.DangerDark);
                Theme.DrawRoundRect(g, errRect, 2f * s, Theme.DangerBorder, 1f);
                Theme.DrawText(g, _error, errorFont, new Rectangle(errRect.X + S(10f), errRect.Y + S(4f), errRect.Width - S(20f), errRect.Height - S(8f)),
                    Theme.Danger, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
            else
            {
                Font hintFont = Theme.Font(11.5f * s);
                string hint = _ports.Length == 0
                    ? "当前系统未枚举到串口。请确认 USB 转串口已插入并安装驱动，点击「刷新」；也可先「稍后连接」进入测试台。"
                    : "选择串口后点击「打开串口并进入」；若想先查看界面，可选择「稍后连接，进入测试台」。";
                Theme.DrawText(g, hint, hintFont, new Rectangle((int)_errorRect.X, (int)_errorRect.Y, (int)_errorRect.Width, (int)_errorRect.Height),
                    Theme.TextMute, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            // 右卡片：配置摘要
            DrawStepTwoSummary(g, s, right);
        }

        private void DrawStepTwoSummary(Graphics g, float s, RectangleF card)
        {
            int pad = S(20f);
            int x = (int)card.X + pad;
            int w = (int)card.Width - pad * 2;
            int y = (int)card.Y + pad;
            Font kickerFont = Theme.Font(10.5f * s, FontStyle.Bold);
            Font nameFont = Theme.Font(25f * s, FontStyle.Bold);
            Font subFont = Theme.Font(12f * s);
            Font chipFont = Theme.Font(10.5f * s);
            Font bodyFont = Theme.Font(12f * s);
            Font labelFont = Theme.Font(11f * s, FontStyle.Bold);
            Font configFont = Theme.Font(15f * s, FontStyle.Bold);

            Theme.DrawText(g, "MODEL / 当前型号", kickerFont, new Rectangle(x, y, w, kickerFont.Height + 2), Theme.Accent, Theme.LeftCenter);
            y += kickerFont.Height + S(7f);
            Theme.DrawText(g, _selectedModel.Name, nameFont, new Rectangle(x, y, w, nameFont.Height + 4), Theme.Text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            y += nameFont.Height + S(4f);
            Theme.DrawText(g, _selectedModel.Category + "  ·  " + _selectedModel.Tagline, subFont, new Rectangle(x, y, w, subFont.Height + 2), Theme.TextDim, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            y += subFont.Height + S(12f);

            // 能力标签
            int chipPadX = S(7f);
            int chipH = chipFont.Height + S(5f);
            int chipGap = S(5f);
            int cx = x;
            foreach (string highlight in _selectedModel.Highlights)
            {
                int chipW = Theme.MeasureText(highlight, chipFont).Width + chipPadX * 2;
                if (cx > x && cx + chipW > x + w)
                {
                    cx = x;
                    y += chipH + chipGap;
                }

                var chipRect = new RectangleF(cx, y, chipW, chipH);
                Theme.FillRoundRect(g, chipRect, 2f * s, Theme.AccentDark);
                Theme.DrawRoundRect(g, chipRect, 2f * s, Theme.AccentBorder, 1f);
                Theme.DrawText(g, highlight, chipFont, new Rectangle(cx, y, chipW, chipH), Theme.Accent, Theme.CenterCenter);
                cx += chipW + chipGap;
            }

            y += chipH + S(12f);
            using (var pen = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(pen, x, y, x + w, y);
            }

            y += S(10f);
            Size summarySize = TextRenderer.MeasureText(g, _selectedModel.Summary, bodyFont, new Size(w, 1000),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int summaryH = Math.Min(summarySize.Height + S(4f), S(84f));
            Theme.DrawText(g, _selectedModel.Summary, bodyFont, new Rectangle(x, y, w, summaryH), Theme.TextDim,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += summaryH + S(10f);

            using (var pen = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(pen, x, y, x + w, y);
            }

            y += S(12f);
            Theme.DrawText(g, "SERIAL / 串口预览", kickerFont, new Rectangle(x, y, w, kickerFont.Height + 2), Theme.Accent, Theme.LeftCenter);
            y += kickerFont.Height + S(7f);
            string port = _selPort.SelectedItem;
            string frame = (_selDataBits.SelectedItem ?? "8") + SerialSettings.ParityToLetter(IndexToParity(_selParity.SelectedIndex)) + (_selStopBits.SelectedItem ?? "1");
            string configLine = string.IsNullOrEmpty(port)
                ? "未选择串口 · 进入后保持关闭"
                : string.Format(CultureInfo.InvariantCulture, "{0} · {1} bps · {2}", port, _selBaud.SelectedItem, frame);
            Theme.DrawText(g, configLine, configFont, new Rectangle(x, y, w, configFont.Height + 4), string.IsNullOrEmpty(port) ? Theme.TextDim : Theme.Text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            y += configFont.Height + S(8f);

            // 提示框：按文字实际高度收缩，避免出现大片空白底色
            string note = "· 集线盒串口为 3.3V TTL，默认 115200 / 8N1，仅使用一种串口类型。\n"
                + "· 握手帧 BB EE GG HH II 44：GG=01 表示串口模式；若为 PWM / S-BUS 模式，请先断开对应设备。\n"
                + "· 「稍后连接」进入测试台后，可在左侧「串口链路」面板重新打开 / 关闭串口。";
            Font noteFont = Theme.Font(11.5f * s);
            int noteTextW = w - S(28f);
            Size noteSize = TextRenderer.MeasureText(g, note, noteFont, new Size(noteTextW, 1000),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int availableNoteH = (int)card.Bottom - pad - y;
            int noteH = Math.Min(availableNoteH, noteSize.Height + S(20f));
            if (noteH >= S(36f))
            {
                var noteRect = new RectangleF(x, y, w, noteH);
                Theme.FillRoundRect(g, noteRect, 3f * s, Theme.PanelRaised);
                Theme.DrawRoundRect(g, noteRect, 3f * s, Theme.Border, 1f);
                Theme.FillRoundRect(g, new RectangleF(noteRect.X, noteRect.Y + S(6f), Math.Max(2f, 2.5f * s), noteRect.Height - S(12f)), 1.2f * s, Theme.Accent);
                Theme.DrawText(g, note, noteFont, new Rectangle((int)noteRect.X + S(12f), (int)noteRect.Y + S(9f), noteTextW, (int)noteRect.Height - S(12f)),
                    Theme.TextDim, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }

        private static Parity IndexToParity(int index)
        {
            switch (index)
            {
                case 1: return Parity.Odd;
                case 2: return Parity.Even;
                case 3: return Parity.Mark;
                case 4: return Parity.Space;
                default: return Parity.None;
            }
        }
    }
}
