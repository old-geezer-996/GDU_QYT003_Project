using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using UAVCam.Core;
using UAVCam.Protocol;
using UAVCam.Services;
using UAVCam.UI;

namespace UAVCam.Forms
{
    public sealed partial class MainForm
    {
        private RectangleF _rcSerialLabelBaud, _rcSerialLabelData, _rcSerialLabelStop, _rcSerialLabelParity;
        private RectangleF _rcYawLabel, _rcPitchLabel;

        private int S(float units)
        {
            return (int)Math.Round(units * _s);
        }

        private static void Distribute(Control[] controls, float[] weights, int x, int y, int width, int height, int gap)
        {
            float totalWeight = 0f;
            foreach (float weight in weights)
            {
                totalWeight += Math.Max(0.01f, weight);
            }

            int available = width - gap * (controls.Length - 1);
            int cursor = x;
            for (int i = 0; i < controls.Length; i++)
            {
                int w = i == controls.Length - 1
                    ? x + width - cursor
                    : (int)Math.Round(available * (Math.Max(0.01f, weights[i]) / totalWeight));
                w = Math.Max(8, w);
                controls[i].Bounds = new Rectangle(cursor, y, w, height);
                cursor += w + gap;
            }
        }

        // =====================================================================
        // 主布局：所有位置和字号随窗口尺寸重排
        // =====================================================================

        private void LayoutAll()
        {
            if (_layoutBusy || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            _layoutBusy = true;
            SuspendLayout();
            try
            {
                int w = ClientSize.Width;
                int h = ClientSize.Height;
                float dpi = Math.Max(1f, DeviceDpi / 96f);
                float raw = Math.Min(w / (1440f * dpi), h / (900f * dpi));
                _s = Math.Max(0.64f, Math.Min(2.8f, raw)) * dpi;
                float s = _s;

                int marginX = S(14f);
                int marginY = S(10f);
                int gap = S(10f);
                int topH = S(56f);
                _rcTopBar = new RectangleF(0, 0, w, topH);

                // 顶部右侧状态条
                int chipH = S(36f);
                int chipY = (topH - S(4f) - chipH) / 2;
                int clockW = S(96f);
                _rcTopClock = new RectangleF(w - marginX - clockW, chipY, clockW, chipH);
                int linkW = S(188f);
                _rcTopLinkChip = new RectangleF(_rcTopClock.X - S(8f) - linkW, chipY, linkW, chipH);
                int hubW = S(168f);
                _rcTopHubChip = new RectangleF(_rcTopLinkChip.X - S(6f) - hubW, chipY, hubW, chipH);
                int switchW = S(86f);
                int switchX = (int)(_rcTopHubChip.X - S(6f) - switchW);
                _btnSwitchModel.Bounds = new Rectangle(switchX, chipY + S(4f), switchW, chipH - S(8f));
                int modelW = S(166f);
                _rcTopModelChip = new RectangleF(switchX - S(6f) - modelW, chipY, modelW, chipH);

                // 日志卡片
                int logH = S(106f);
                _rcLogCard = new RectangleF(marginX, h - marginY - logH, w - marginX * 2, logH);
                int contentTop = topH + S(2f);
                int contentH = Math.Max(S(320f), (int)_rcLogCard.Y - S(8f) - contentTop);

                // 三列宽度
                int leftW = (int)Math.Max(S(280f), Math.Min(S(356f), w * 0.218f));
                int rightW = (int)Math.Max(S(330f), Math.Min(S(430f), w * 0.252f));
                int maxSide = w - marginX * 2 - gap * 2 - S(430f);
                if (leftW + rightW > maxSide && maxSide > 0)
                {
                    float k = maxSide / (float)(leftW + rightW);
                    leftW = (int)Math.Floor(leftW * k);
                    rightW = (int)Math.Floor(rightW * k);
                }

                int leftX = marginX;
                int rightX = w - marginX - rightW;
                int centerX = leftX + leftW + gap;
                int centerW = Math.Max(S(320f), rightX - gap - centerX);

                // 左列：串口链路 + 姿态遥测
                int serialH = (int)Math.Max(S(266f), Math.Min(S(300f), contentH * 0.45f));
                _rcSerialCard = new RectangleF(leftX, contentTop, leftW, serialH);
                _rcTelemetryCard = new RectangleF(leftX, contentTop + serialH + gap, leftW, contentH - serialH - gap);
                LayoutSerialCard();
                LayoutTelemetryCard();

                // 右列：型号功能卡片 + 可滚动内容
                _rcRightCard = new RectangleF(rightX, contentTop, rightW, contentH);
                int rpad = S(12f);
                _secRight.Bounds = new Rectangle((int)_rcRightCard.X + rpad, (int)_rcRightCard.Y + S(8f), rightW - rpad * 2, S(24f));
                int scrollTop = (int)_rcRightCard.Y + S(38f);
                _rightScroll.Bounds = new Rectangle((int)_rcRightCard.X + 1, scrollTop, rightW - 2, Math.Max(S(80f), (int)_rcRightCard.Bottom - scrollTop - 1));

                // 中列：相机条、视频、操控台
                int camBarH = S(28f);
                _secVideo.Bounds = new Rectangle(centerX, contentTop, S(150f), camBarH);
                int refreshW = S(58f);
                _btnRefreshCam.Bounds = new Rectangle(centerX + centerW - refreshW, contentTop + S(1f), refreshW, camBarH - S(2f));
                int camW = Math.Min(S(260f), Math.Max(S(130f), centerW - S(150f) - refreshW - S(10f)));
                _selCamera.Bounds = new Rectangle(_btnRefreshCam.Left - S(8f) - camW, contentTop + S(1f), camW, camBarH - S(2f));

                int deckH = S(238f);
                int videoTop = contentTop + camBarH + S(8f);
                int videoH = Math.Max(S(130f), contentTop + contentH - videoTop - S(8f) - deckH);
                _videoView.Bounds = new Rectangle(centerX, videoTop, centerW, videoH);
                int deckY = videoTop + videoH + S(8f);
                _rcDeckCard = new RectangleF(centerX, deckY, centerW, deckH);
                LayoutDeck();

                // 日志
                int logPad = S(12f);
                int clearW = S(52f);
                _secLog.Bounds = new Rectangle((int)_rcLogCard.X + logPad, (int)_rcLogCard.Y + S(8f),
                    Math.Max(S(80f), (int)_rcLogCard.Width - logPad * 2 - clearW - S(8f)), S(24f));
                _btnClearLog.Bounds = new Rectangle((int)_rcLogCard.Right - logPad - clearW, (int)_rcLogCard.Y + S(9f), clearW, S(22f));
                int logBodyTop = (int)_rcLogCard.Y + S(35f);
                _logView.Bounds = new Rectangle((int)_rcLogCard.X + logPad, logBodyTop, (int)_rcLogCard.Width - logPad * 2,
                    Math.Max(S(20f), (int)_rcLogCard.Bottom - logBodyTop - S(6f)));

                ApplyFonts(s);
            }
            finally
            {
                ResumeLayout(true);
                _layoutBusy = false;
            }

            if (!_inRightLayout && _rightRows.Count > 0)
            {
                LayoutRightPanel();
            }
        }

        private void LayoutSerialCard()
        {
            int x = (int)_rcSerialCard.X + S(12f);
            int w = (int)_rcSerialCard.Width - S(24f);
            int y = (int)_rcSerialCard.Y + S(8f);

            _secSerial.Bounds = new Rectangle(x, y, w, S(22f));
            y = _secSerial.Bottom + S(7f);

            int refreshW = S(54f);
            int ctrlH = S(32f);
            _selPort.Bounds = new Rectangle(x, y, w - refreshW - S(6f), ctrlH);
            _btnRefreshPorts.Bounds = new Rectangle(x + w - refreshW, y, refreshW, ctrlH);
            y += ctrlH + S(7f);

            int labelH = S(14f);
            int labelGap = S(2f);
            int selH = S(30f);
            int rowGap = S(7f);
            int colGap = S(7f);

            int baudW = (int)((w - colGap) * 0.62f);
            _rcSerialLabelBaud = new RectangleF(x, y, baudW, labelH);
            _rcSerialLabelData = new RectangleF(x + baudW + colGap, y, w - baudW - colGap, labelH);
            _selBaud.Bounds = new Rectangle(x, y + labelH + labelGap, baudW, selH);
            _selDataBits.Bounds = new Rectangle(x + baudW + colGap, y + labelH + labelGap, w - baudW - colGap, selH);
            y += labelH + labelGap + selH + rowGap;

            int halfW = (w - colGap) / 2;
            _rcSerialLabelStop = new RectangleF(x, y, halfW, labelH);
            _rcSerialLabelParity = new RectangleF(x + halfW + colGap, y, w - halfW - colGap, labelH);
            _selStopBits.Bounds = new Rectangle(x, y + labelH + labelGap, halfW, selH);
            _selParity.Bounds = new Rectangle(x + halfW + colGap, y + labelH + labelGap, w - halfW - colGap, selH);
            y += labelH + labelGap + selH + S(9f);

            _btnSerialToggle.Bounds = new Rectangle(x, y, w, S(34f));
            y += S(34f) + S(6f);
            _rcSerialStatus = new RectangleF(x, y, w, Math.Max(S(22f), (int)_rcSerialCard.Bottom - S(8f) - y));
        }

        private void LayoutTelemetryCard()
        {
            int x = (int)_rcTelemetryCard.X + S(12f);
            int w = (int)_rcTelemetryCard.Width - S(24f);
            int y = (int)_rcTelemetryCard.Y + S(8f);

            _secTelemetry.Bounds = new Rectangle(x, y, w, S(22f));
            y = _secTelemetry.Bottom + S(7f);

            int boxGap = S(8f);
            int boxH = S(78f);
            int boxW = (w - boxGap) / 2;
            _rcYawBox = new RectangleF(x, y, boxW, boxH);
            _rcPitchBox = new RectangleF(x + boxW + boxGap, y, w - boxW - boxGap, boxH);
            y += boxH + S(8f);

            int btnGap = S(6f);
            int btnH = S(32f);
            int btnW = (w - btnGap) / 2;
            _btnQueryAngle.Bounds = new Rectangle(x, y, btnW, btnH);
            _btnAutoQuery.Bounds = new Rectangle(x + btnW + btnGap, y, w - btnW - btnGap, btnH);
            y += btnH + S(8f);

            int hintH = S(16f);
            _rcAngleHint = new RectangleF(x, y, w, hintH);
            y += hintH + S(2f);

            int labelH = S(14f);
            int inGap = S(6f);
            int inW = (w - inGap) / 2;
            _rcYawLabel = new RectangleF(x, y, inW, labelH);
            _rcPitchLabel = new RectangleF(x + inW + inGap, y, inW, labelH);
            y += labelH + S(2f);

            int inputH = S(34f);
            int setW = S(60f);
            int inputW = (w - setW - inGap * 2) / 2;
            _txtYaw.Bounds = new Rectangle(x, y, inputW, inputH);
            _txtPitch.Bounds = new Rectangle(x + inputW + inGap, y, inputW, inputH);
            _btnSetAngle.Bounds = new Rectangle(x + w - setW, y, setW, inputH);
        }

        private void LayoutDeck()
        {
            int pad = S(10f);
            int innerX = (int)_rcDeckCard.X + pad;
            int innerY = (int)_rcDeckCard.Y + pad;
            int innerW = (int)_rcDeckCard.Width - pad * 2;
            int innerH = (int)_rcDeckCard.Height - pad * 2;

            int dpadSize = Math.Min(S(180f), innerH);
            int dpadX = innerX;
            int dpadY = innerY + (innerH - dpadSize) / 2;
            int cellGap = S(4f);
            int cell = (dpadSize - cellGap * 2) / 3;
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    _dpad[r, c].Bounds = new Rectangle(dpadX + c * (cell + cellGap), dpadY + r * (cell + cellGap), cell, cell);
                }
            }

            int rightW = Math.Min(S(240f), Math.Max(S(164f), (int)(innerW * 0.36f)));
            int rightX = innerX + innerW - rightW;
            int dpadRight = dpadX + dpadSize;
            _deckSep1X = dpadRight + S(5f);
            _deckSep2X = rightX - S(5f);
            _deckSepTop = _rcDeckCard.Y + S(12f);
            _deckSepBottom = _rcDeckCard.Bottom - S(12f);

            // 中间动作组
            int midX = dpadRight + S(10f);
            int midW = Math.Max(S(120f), rightX - S(10f) - midX);
            int mgap = S(6f);
            int speedH = S(26f);
            int rowH = (int)Math.Max(S(28f), Math.Min(S(46f), (innerH - mgap * 3 - speedH) / 3f));
            int totalH = rowH * 3 + mgap * 3 + speedH;
            int my = innerY + Math.Max(0, (innerH - totalH) / 2);

            int half = (midW - S(6f)) / 2;
            _btnHome.Bounds = new Rectangle(midX, my, half, rowH);
            _btnStop.Bounds = new Rectangle(midX + half + S(6f), my, midW - half - S(6f), rowH);
            my += rowH + mgap;

            Distribute(new Control[] { _btnPhoto, _btnRecStart, _btnRecStop }, new[] { 0.82f, 1.12f, 1.12f }, midX, my, midW, rowH, S(6f));
            my += rowH + mgap;

            _btnModePhoto.Bounds = new Rectangle(midX, my, half, rowH);
            _btnModeVideo.Bounds = new Rectangle(midX + half + S(6f), my, midW - half - S(6f), rowH);
            my += rowH + mgap;

            int captionW = S(54f);
            _rcSpeedCaption = new RectangleF(midX, my, captionW, speedH);
            _sliderSpeed.Bounds = new Rectangle(midX + captionW, my, Math.Max(S(54f), midW - captionW), speedH);

            // 右侧：变焦 + 对焦
            int capH = S(16f);
            int rgap = S(5f);
            int rowRH = (int)Math.Max(S(24f), Math.Min(S(42f), (innerH - capH * 2 - rgap * 3) / 3f));
            int rTotal = capH * 2 + rowRH * 3 + rgap * 3;
            int ry = innerY + Math.Max(0, (innerH - rTotal) / 2);
            _rcZoomCaption = new RectangleF(rightX, ry, rightW, capH);
            ry += capH;
            Distribute(new Control[] { _btnZoomIn, _btnZoomOut, _btnZoomStop }, new[] { 1f, 1f, 0.78f }, rightX, ry, rightW, rowRH, rgap);
            ry += rowRH + rgap;
            _rcFocusCaption = new RectangleF(rightX, ry, rightW, capH);
            ry += capH;
            Distribute(new Control[] { _btnFocusNear, _btnFocusFar }, new[] { 1f, 1f }, rightX, ry, rightW, rowRH, rgap);
            ry += rowRH + rgap;
            Distribute(new Control[] { _btnFocusStop, _btnFocusAuto }, new[] { 0.9f, 1.1f }, rightX, ry, rightW, rowRH, rgap);
        }

        private void ApplyFonts(float s)
        {
            _btnSwitchModel.Font = Theme.Font(11.5f * s);
            SetButtonMetrics(_btnSwitchModel, s, 0.38f);
            _btnSwitchModel.BackColor = Theme.Bg;

            foreach (SectionLabel label in new[] { _secSerial, _secTelemetry, _secVideo, _secRight, _secLog })
            {
                label.UiScale = s;
                label.Invalidate();
            }

            _secSerial.BackColor = Theme.Panel;
            _secTelemetry.BackColor = Theme.Panel;
            _secRight.BackColor = Theme.Panel;
            _secLog.BackColor = Theme.Panel;
            _secVideo.BackColor = Theme.Bg;

            foreach (HmiSelect select in new[] { _selPort, _selBaud, _selDataBits, _selStopBits, _selParity })
            {
                select.Font = Theme.Font(12.5f * s);
                select.UiScale = s;
                select.BackColor = Theme.Panel;
                select.Invalidate();
            }

            SetButtonMetrics(_btnRefreshPorts, s, 0.38f);
            _btnRefreshPorts.Font = Theme.Font(11.5f * s);
            _btnRefreshPorts.BackColor = Theme.Panel;

            _selCamera.Font = Theme.Font(12.5f * s);
            _selCamera.UiScale = s;
            _selCamera.BackColor = Theme.Bg;
            _selCamera.Invalidate();

            SetButtonMetrics(_btnRefreshCam, s, 0.38f);
            _btnRefreshCam.Font = Theme.Font(11.5f * s);
            _btnRefreshCam.BackColor = Theme.Bg;

            _btnSerialToggle.Font = Theme.Font(13.5f * s, FontStyle.Bold);
            SetButtonMetrics(_btnSerialToggle, s, 0.40f);

            _btnQueryAngle.Font = Theme.Font(12f * s);
            _btnAutoQuery.Font = Theme.Font(12f * s);
            SetButtonMetrics(_btnQueryAngle, s, 0.36f);
            SetButtonMetrics(_btnAutoQuery, s, 0.36f);

            _txtYaw.Font = Theme.Font(13f * s);
            _txtPitch.Font = Theme.Font(13f * s);
            _txtYaw.UiScale = s;
            _txtPitch.UiScale = s;
            _txtYaw.Invalidate();
            _txtPitch.Invalidate();

            _btnSetAngle.Font = Theme.Font(12f * s);
            SetButtonMetrics(_btnSetAngle, s, 0.34f);

            foreach (HmiButton button in _dpad)
            {
                button.UiScale = s;
                button.BackColor = Theme.Panel;
                button.CornerRadius = 3f;
            }

            _sliderSpeed.Font = Theme.Font(11.5f * s);
            _sliderSpeed.UiScale = s;
            _sliderSpeed.BackColor = Theme.Panel;

            foreach (HmiButton button in new[] { _btnHome, _btnStop, _btnPhoto, _btnRecStart, _btnRecStop })
            {
                button.Font = Theme.Font(12.5f * s, button == _btnStop ? FontStyle.Bold : FontStyle.Regular);
                SetButtonMetrics(button, s, 0.38f);
            }

            foreach (HmiButton button in new[] { _btnModePhoto, _btnModeVideo })
            {
                button.Font = Theme.Font(12f * s);
                SetButtonMetrics(button, s, 0.36f);
            }

            foreach (HmiButton button in new[] { _btnZoomOut, _btnZoomIn, _btnZoomStop, _btnFocusNear, _btnFocusFar, _btnFocusStop, _btnFocusAuto })
            {
                button.Font = Theme.Font(11.5f * s);
                SetButtonMetrics(button, s, 0.34f);
            }

            _btnClearLog.Font = Theme.Font(11f * s);
            SetButtonMetrics(_btnClearLog, s, 0.34f);
            _btnClearLog.BackColor = Theme.Panel;

            _logView.Font = Theme.Font(11.5f * s);
            _logView.UiScale = s;
            _logView.BackColor = Theme.Panel;
            _videoView.UiScale = s;
            _rightScroll.BackColor = Theme.Panel;
        }

        private static void SetButtonMetrics(HmiButton button, float s, float iconScale)
        {
            button.UiScale = s;
            button.IconScale = iconScale;
            button.Invalidate();
        }

        // =====================================================================
        // 右侧面板布局
        // =====================================================================

        private void LayoutRightPanel()
        {
            if (_inRightLayout || _rightScroll == null || _rightScroll.IsDisposed || !_rightScroll.IsHandleCreated)
            {
                return;
            }

            if (_rightScroll.Width < S(80f) || _rightRows.Count == 0)
            {
                return;
            }

            _inRightLayout = true;
            try
            {
                _rightScroll.SuspendLayout();
                float s = _s;
                int padX = S(12f);
                int padY = S(6f);
                int bottomPad = S(10f);
                int viewportH = _rightScroll.Height;
                int fullW = _rightScroll.Width;

                float total = padY;
                for (int i = 0; i < _rightRows.Count; i++)
                {
                    RightRow row = _rightRows[i];
                    if (row.Kind == RightRowKind.Section)
                    {
                        if (i > 0)
                        {
                            total += S(10f);
                        }

                        total += S(26f) + S(4f);
                    }
                    else if (row.Kind == RightRowKind.Field)
                    {
                        total += S(32f) + S(6f);
                    }
                    else
                    {
                        total += S(16f) + S(3f) + S(32f) + S(8f);
                    }
                }

                total += bottomPad;

                bool scrolling = total > viewportH;
                // 纵向滚动条出现后会占去客户区宽度；若首轮未预留宽度，会导致子控件溢出并出现横向滚动条。
                // 因此最多重排两轮：检测到滚动条已显示但首轮未预留时，带预留宽度再排一次。
                for (int pass = 0; pass < 3; pass++)
                {
                    int scrollReserve = scrolling ? SystemInformation.VerticalScrollBarWidth + S(2f) : 0;
                    int contentW = Math.Max(S(110f), fullW - padX * 2 - scrollReserve);
                    int x0 = padX;
                    int y = padY;

                    for (int i = 0; i < _rightRows.Count; i++)
                    {
                        RightRow row = _rightRows[i];
                        if (row.Kind == RightRowKind.Section)
                        {
                            if (i > 0)
                            {
                                y += S(10f);
                            }

                            var label = (SectionLabel)row.Controls[0];
                            label.Bounds = new Rectangle(x0, y, contentW, S(26f));
                            label.UiScale = s;
                            label.BackColor = Theme.Panel;
                            label.Invalidate();
                            y += S(26f) + S(4f);
                        }
                        else if (row.Kind == RightRowKind.Field)
                        {
                            int rowH = S(32f);
                            int ctrlH = S(30f);
                            int labelW = (int)(contentW * 0.36f);
                            row.LabelControl.Font = Theme.Font(12f * s);
                            row.LabelControl.BackColor = Theme.Panel;
                            row.LabelControl.Bounds = new Rectangle(x0, y, labelW, rowH);
                            int cx = x0 + labelW + S(6f);
                            int cw = contentW - labelW - S(6f);
                            LayoutRightControls(row.Controls, row.Weights, cx, y + (rowH - ctrlH) / 2, cw, ctrlH, S(6f));
                            y += rowH + S(6f);
                        }
                        else
                        {
                            int labelH = S(16f);
                            row.LabelControl.Font = Theme.Font(12f * s);
                            row.LabelControl.BackColor = Theme.Panel;
                            row.LabelControl.Bounds = new Rectangle(x0, y, contentW, labelH);
                            int by = y + labelH + S(3f);
                            LayoutRightControls(row.Controls, row.Weights, x0, by, contentW, S(32f), S(6f));
                            y += labelH + S(3f) + S(32f) + S(8f);
                        }
                    }

                    _rightScroll.AutoScrollMinSize = new Size(0, (int)Math.Ceiling(total));
                    _rightScroll.PerformLayout();
                    if (!scrolling && _rightScroll.VerticalScroll.Visible)
                    {
                        scrolling = true;
                        continue;
                    }

                    break;
                }
            }
            finally
            {
                _rightScroll.ResumeLayout(true);
                _inRightLayout = false;
            }
        }

        private void LayoutRightControls(Control[] controls, float[] weights, int x, int y, int width, int height, int gap)
        {
            float totalWeight = 0f;
            foreach (float weight in weights)
            {
                totalWeight += Math.Max(0.01f, weight);
            }

            int available = width - gap * (controls.Length - 1);
            int cursor = x;
            float s = _s;
            for (int i = 0; i < controls.Length; i++)
            {
                int w = i == controls.Length - 1
                    ? x + width - cursor
                    : (int)Math.Round(available * (Math.Max(0.01f, weights[i]) / totalWeight));
                w = Math.Max(8, w);
                Control control = controls[i];
                control.Bounds = new Rectangle(cursor, y, w, height);

                var button = control as HmiButton;
                if (button != null)
                {
                    button.Font = Theme.Font(11.5f * s);
                    button.UiScale = s;
                    button.IconScale = 0.36f;
                    button.BackColor = Theme.Panel;
                }

                var select = control as HmiSelect;
                if (select != null)
                {
                    select.Font = Theme.Font(12f * s);
                    select.UiScale = s;
                    select.BackColor = Theme.Panel;
                }

                var textBox = control as HmiTextBox;
                if (textBox != null)
                {
                    textBox.Font = Theme.Font(12f * s);
                    textBox.UiScale = s;
                    textBox.BackColor = Theme.Panel;
                }

                var slider = control as HmiSlider;
                if (slider != null)
                {
                    slider.Font = Theme.Font(11.5f * s);
                    slider.UiScale = s;
                    slider.BackColor = Theme.Panel;
                }

                var label = control as HmiLabel;
                if (label != null)
                {
                    label.Font = Theme.Font(12f * s);
                    label.BackColor = Theme.PanelRaised;
                }

                cursor += w + gap;
            }
        }

        // =====================================================================
        // 主绘制
        // =====================================================================

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);

            DrawTopBar(g);
            DrawSerialCard(g);
            DrawTelemetry(g);
            DrawDeckDecoration(g);
            DrawCardBackground(g, _rcRightCard);
            DrawCardBackground(g, _rcLogCard);
        }

        private void DrawCardBackground(Graphics g, RectangleF rect)
        {
            if (rect.Width <= 2 || rect.Height <= 2)
            {
                return;
            }

            float radius = 4f * _s;
            Theme.FillRoundRect(g, rect, radius, Theme.Panel);
            Theme.DrawRoundRect(g, rect, radius, Theme.Border, 1f);
        }

        private void GetLinkState(out string text, out string sub, out Color color, out Color led)
        {
            bool open = _link != null && _link.IsOpen;
            if (!open)
            {
                led = Theme.TextMute;
                color = Theme.TextDim;
                text = "串口已关闭";
                sub = string.IsNullOrEmpty(_serialError) ? "默认 115200 · 8N1" : _serialError;
                if (!string.IsNullOrEmpty(_serialError))
                {
                    color = Theme.Danger;
                    led = Theme.Danger;
                }

                return;
            }

            if (!string.IsNullOrEmpty(_serialError))
            {
                text = "链路异常";
                color = Theme.Danger;
                led = Theme.Danger;
                sub = _serialError;
                return;
            }

            if (_lastRxUtc != DateTime.MinValue)
            {
                if (_invertedEchoSeen)
                {
                    text = "串口已打开 · 应答异常";
                    color = Theme.Danger;
                    led = Theme.Danger;
                    sub = "收到反相回波 · 检查 RS485 A/B 接线";
                    return;
                }

                bool recentUnparsed = _unparsedBytes > 0
                    && _lastUnparsedUtc > _lastRxUtc
                    && (DateTime.UtcNow - _lastUnparsedUtc).TotalSeconds < 10;
                if (recentUnparsed)
                {
                    text = "串口已打开 · 应答异常";
                    color = Theme.Warn;
                    led = Theme.Warn;
                    sub = "收到无法解析的数据 · 查看诊断日志";
                    return;
                }

                text = "串口已打开 · 在线";
                color = Theme.Success;
                led = Theme.Success;
                sub = _serialSettings.PortName + " · " + _serialSettings.BaudRate + " · " + _serialSettings.FrameFormat;
                return;
            }

            if (_unparsedBytes > 0)
            {
                text = "串口已打开 · 接收异常";
                color = _invertedEchoSeen ? Theme.Danger : Theme.Warn;
                led = color;
                sub = _invertedEchoSeen
                    ? "收到反相回波 · 检查 RS485 A/B 接线"
                    : "收到 " + _unparsedBytes + " 字节非协议数据 · 查接线/波特率";
                return;
            }

            text = "串口已打开 · 等待应答";
            color = Theme.Warn;
            led = Theme.Warn;
            sub = "等待握手帧 · 可查询姿态";
        }

        private string GetHubValue(out Color color)
        {
            if (_link == null || !_link.IsOpen)
            {
                color = Theme.TextMute;
                return "未连接";
            }

            if (!_hubMode.HasValue)
            {
                color = Theme.TextMute;
                return "未收到握手帧";
            }

            byte mode = _hubMode.Value;
            if (mode == 0x01)
            {
                color = Theme.Success;
                return "串口模式";
            }

            // 空闲模式是链路刚建立、等待控制输入的正常状态，不是故障；PWM / S-BUS 才需要提示。
            color = mode == 0x00 ? Theme.TextDim : Theme.Danger;
            return FeedbackCatalog.BootModeName(mode);
        }

        private void DrawTopBar(Graphics g)
        {
            float s = _s;
            int w = ClientSize.Width;
            float lineY = _rcTopBar.Bottom - S(4f);
            using (var pen = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(pen, S(14f), lineY, w - S(14f), lineY);
            }

            // 品牌标记与标题
            int markSize = S(30f);
            int markX = S(16f);
            int markY = (int)((lineY - markSize) / 2f);
            var markRect = new RectangleF(markX, markY, markSize, markSize);
            Theme.FillRoundRect(g, markRect, 4f * s, Theme.AccentDark);
            Theme.DrawRoundRect(g, markRect, 4f * s, Theme.AccentBorder, 1f);
            float iconInset = markSize * 0.22f;
            HmiIconPainter.Draw(g, HmiIcon.Target, new RectangleF(markX + iconInset, markY + iconInset, markSize - iconInset * 2, markSize - iconInset * 2), Theme.Accent, Math.Max(1.3f, 1.7f * s));

            int titleX = markX + markSize + S(10f);
            int brandMaxW = Math.Max(S(60f), (int)_rcTopModelChip.X - S(12f) - titleX);
            Font titleFont = Theme.Font(20f * s, FontStyle.Bold);
            Font subFont = Theme.Font(9f * s);
            Theme.DrawText(g, "云台控制测试台", titleFont, new Rectangle(titleX, S(4f), brandMaxW, S(26f)), Theme.Text, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, "UAVCAM // GIMBAL TEST BENCH  ·  作者：老家伙", subFont, new Rectangle(titleX, S(28f), brandMaxW, S(14f)), Theme.TextMute, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            // 型号卡片
            DrawChipBase(g, _rcTopModelChip, false);
            int pad = S(10f);
            Theme.DrawText(g, "当前型号", Theme.Font(9.5f * s), new Rectangle((int)_rcTopModelChip.X + pad, (int)_rcTopModelChip.Y + S(3f), (int)_rcTopModelChip.Width - pad * 2, S(12f)), Theme.TextMute, Theme.LeftCenter);
            Theme.DrawText(g, _model.Name, Theme.Font(14f * s, FontStyle.Bold), new Rectangle((int)_rcTopModelChip.X + pad, (int)_rcTopModelChip.Y + S(14f), (int)_rcTopModelChip.Width - pad * 2, S(19f)), Theme.Accent, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            // 链路状态
            string linkText, linkSub;
            Color linkColor, ledColor;
            GetLinkState(out linkText, out linkSub, out linkColor, out ledColor);
            DrawChipBase(g, _rcTopLinkChip, false);
            float ledSize = Math.Max(5f, 6.5f * s);
            float ledX = _rcTopLinkChip.X + S(10f);
            float ledY = _rcTopLinkChip.Y + S(9f);
            if (_link != null && _link.IsOpen && !string.IsNullOrEmpty(_serialError))
            {
                ledY = _rcTopLinkChip.Y + S(9f);
            }

            using (var glow = new SolidBrush(Theme.WithAlpha(ledColor, 45)))
            using (var core = new SolidBrush(ledColor))
            {
                g.FillEllipse(glow, ledX - ledSize * 0.55f, ledY - ledSize * 0.55f, ledSize * 2.1f, ledSize * 2.1f);
                g.FillEllipse(core, ledX, ledY, ledSize, ledSize);
            }

            int linkTextX = (int)(_rcTopLinkChip.X + S(23f));
            int linkTextW = Math.Max(S(40f), (int)_rcTopLinkChip.Width - S(23f) - pad);
            Theme.DrawText(g, linkText, Theme.Font(11.5f * s, FontStyle.Bold), new Rectangle(linkTextX, (int)_rcTopLinkChip.Y + S(3f), linkTextW, S(16f)), linkColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, linkSub, Theme.Font(9.5f * s), new Rectangle(linkTextX, (int)_rcTopLinkChip.Y + S(19f), linkTextW, S(13f)), string.IsNullOrEmpty(_serialError) ? Theme.TextMute : Theme.Danger, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            // 集线盒状态
            Color hubColor;
            string hubValue = GetHubValue(out hubColor);
            DrawChipBase(g, _rcTopHubChip, false);
            Theme.DrawText(g, "集线盒状态", Theme.Font(9.5f * s), new Rectangle((int)_rcTopHubChip.X + pad, (int)_rcTopHubChip.Y + S(3f), (int)_rcTopHubChip.Width - pad * 2, S(12f)), Theme.TextMute, Theme.LeftCenter);
            Theme.DrawText(g, hubValue, Theme.Font(12f * s, FontStyle.Bold), new Rectangle((int)_rcTopHubChip.X + pad, (int)_rcTopHubChip.Y + S(15f), (int)_rcTopHubChip.Width - pad * 2, S(17f)), hubColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            // 时钟
            DrawChipBase(g, _rcTopClock, false);
            DateTime now = DateTime.Now;
            Theme.DrawText(g, now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), Theme.Font(15f * s, FontStyle.Bold), new Rectangle((int)_rcTopClock.X + S(4f), (int)_rcTopClock.Y + S(3f), (int)_rcTopClock.Width - S(8f), S(18f)), Theme.Text, Theme.CenterCenter);
            Theme.DrawText(g, now.ToString("MM-dd", CultureInfo.InvariantCulture), Theme.Font(9.5f * s), new Rectangle((int)_rcTopClock.X + S(4f), (int)_rcTopClock.Y + S(20f), (int)_rcTopClock.Width - S(8f), S(12f)), Theme.TextMute, Theme.CenterCenter);
        }

        private void DrawChipBase(Graphics g, RectangleF rect, bool active)
        {
            if (rect.Width <= 2 || rect.Height <= 2)
            {
                return;
            }

            Theme.FillRoundRect(g, rect, 3f * _s, Theme.Panel);
            Theme.DrawRoundRect(g, rect, 3f * _s, active ? Theme.Accent : Theme.Border, 1f);
        }

        private void DrawSerialCard(Graphics g)
        {
            float s = _s;
            DrawCardBackground(g, _rcSerialCard);

            Font captionFont = Theme.Font(10.5f * s);
            DrawCaption(g, _rcSerialLabelBaud, "波特率", captionFont);
            DrawCaption(g, _rcSerialLabelData, "数据位", captionFont);
            DrawCaption(g, _rcSerialLabelStop, "停止位", captionFont);
            DrawCaption(g, _rcSerialLabelParity, "校验位", captionFont);

            if (_rcSerialStatus.Width <= 2 || _rcSerialStatus.Height <= 4)
            {
                return;
            }

            string stateText, stateSub;
            Color stateColor, ledColor;
            GetLinkState(out stateText, out stateSub, out stateColor, out ledColor);
            int x = (int)_rcSerialStatus.X;
            int y = (int)_rcSerialStatus.Y;
            int w = (int)_rcSerialStatus.Width;
            int h = (int)_rcSerialStatus.Height;

            float dot = Math.Max(5f, 6.5f * s);
            float dotX = x + S(2f);
            float dotY = y + S(6f);
            using (var glow = new SolidBrush(Theme.WithAlpha(ledColor, 42)))
            using (var core = new SolidBrush(ledColor))
            {
                g.FillEllipse(glow, dotX - dot * 0.5f, dotY - dot * 0.5f, dot * 2f, dot * 2f);
                g.FillEllipse(core, dotX, dotY, dot, dot);
            }

            int textX = x + S(17f);
            int countersW = S(92f);
            Theme.DrawText(g, stateText, Theme.Font(12.5f * s, FontStyle.Bold), new Rectangle(textX, y, Math.Max(20, w - S(17f) - countersW), S(18f)), stateColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            string counters = "TX " + Interlocked.Read(ref _txFrames).ToString(CultureInfo.InvariantCulture) + " · RX " + Interlocked.Read(ref _rxFrames).ToString(CultureInfo.InvariantCulture);
            Theme.DrawText(g, counters, Theme.Font(9.5f * s), new Rectangle(x + w - countersW, y, countersW, S(18f)), Theme.TextMute, Theme.RightCenter | TextFormatFlags.Right);

            int subH = Math.Max(10, h - S(18f));
            Theme.DrawText(g, stateSub, Theme.Font(10.5f * s), new Rectangle(textX, y + S(18f), Math.Max(20, w - S(17f)), subH),
                string.IsNullOrEmpty(_serialError) ? Theme.TextDim : Theme.Danger,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void DrawCaption(Graphics g, RectangleF rect, string text, Font font)
        {
            if (rect.Width <= 2)
            {
                return;
            }

            Theme.DrawText(g, text, font, new Rectangle((int)rect.X + S(1f), (int)rect.Y, (int)rect.Width, (int)rect.Height), Theme.TextDim, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawTelemetry(Graphics g)
        {
            float s = _s;
            DrawCardBackground(g, _rcTelemetryCard);
            DrawAngleBox(g, _rcYawBox, "方位 / YAW", true);
            DrawAngleBox(g, _rcPitchBox, "俯仰 / PITCH", false);

            // 范围 / 输入错误提示
            string hint;
            Color hintColor;
            if (!string.IsNullOrEmpty(_angleInputError))
            {
                hint = _angleInputError;
                hintColor = Theme.Danger;
            }
            else
            {
                hint = string.Format(
                    CultureInfo.InvariantCulture,
                    "方位 {0:0.#}°~{1:0.#}° · 俯仰 {2:0.#}°~{3:0.#}° · 步进 {4:0.#}°",
                    _model.YawMin, _model.YawMax, _model.PitchMin, _model.PitchMax, _model.AngleResolutionDeg);
                hintColor = Theme.TextMute;
            }

            if (_rcAngleHint.Width > 2)
            {
                Theme.DrawText(g, hint, Theme.Font(10.5f * s), new Rectangle((int)_rcAngleHint.X, (int)_rcAngleHint.Y, (int)_rcAngleHint.Width, (int)_rcAngleHint.Height),
                    hintColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            }

            DrawCaption(g, _rcYawLabel, "方位角 (°)", Theme.Font(10.5f * s));
            DrawCaption(g, _rcPitchLabel, "俯仰角 (°)", Theme.Font(10.5f * s));
        }

        private void DrawAngleBox(Graphics g, RectangleF rect, string caption, bool isYaw)
        {
            if (rect.Width <= 4 || rect.Height <= 4)
            {
                return;
            }

            float s = _s;
            Theme.FillRoundRect(g, rect, 3f * s, Theme.PanelRaised);
            bool has = _hasAngle;
            double age = has ? (DateTime.UtcNow - _angleUtc).TotalSeconds : double.MaxValue;
            bool fresh = has && age >= 0 && age < 2.0;
            Color border = fresh ? Theme.Accent : Theme.Border;
            Theme.DrawRoundRect(g, rect, 3f * s, border, 1f);

            int pad = S(9f);
            int innerW = Math.Max(10, (int)rect.Width - pad * 2);
            Theme.DrawText(g, caption, Theme.Font(10.5f * s), new Rectangle((int)rect.X + pad, (int)rect.Y + S(5f), innerW, S(14f)), Theme.TextDim, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            string valueText = has
                ? string.Format(CultureInfo.InvariantCulture, "{0:+0.00;-0.00;0.00}°", isYaw ? _yawDeg : _pitchDeg)
                : "— —";
            Font valueFont = FitFont(valueText, 27f * s, innerW, FontStyle.Bold);
            Color valueColor = !has ? Theme.TextMute : (fresh ? Theme.Accent : Theme.Text);
            Theme.DrawText(g, valueText, valueFont, new Rectangle((int)rect.X + pad, (int)rect.Y + S(20f), innerW, S(32f)), valueColor, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            string foot;
            if (!has)
            {
                foot = _angleWaitWarned ? "已查询 · 无应答" : "等待查询";
            }
            else if (_angleWaitWarned)
            {
                foot = "查询无应答 · 检查接线";
            }
            else if (age < 60)
            {
                foot = string.Format(CultureInfo.InvariantCulture, "更新 {0:0.0}s 前", Math.Max(0, age));
            }
            else
            {
                foot = "已过期 · 点击查询";
            }

            Theme.DrawText(g, foot, Theme.Font(9.5f * s), new Rectangle((int)rect.X + pad, (int)rect.Bottom - S(19f), innerW, S(13f)),
                fresh ? Theme.Accent : (_angleWaitWarned ? Theme.Warn : Theme.TextMute), Theme.LeftCenter | TextFormatFlags.EndEllipsis);
        }

        private static Font FitFont(string text, float desiredPx, float maxWidth, FontStyle style)
        {
            float px = Math.Max(10f, desiredPx);
            while (px > 10f)
            {
                Font candidate = Theme.Font(px, style);
                if (Theme.MeasureText(text, candidate).Width <= maxWidth)
                {
                    return candidate;
                }

                px -= 0.5f;
            }

            return Theme.Font(10f, style);
        }

        private void DrawDeckDecoration(Graphics g)
        {
            float s = _s;
            DrawCardBackground(g, _rcDeckCard);

            using (var sep = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(sep, _deckSep1X, _deckSepTop, _deckSep1X, _deckSepBottom);
                g.DrawLine(sep, _deckSep2X, _deckSepTop, _deckSep2X, _deckSepBottom);
            }

            Font captionFont = Theme.Font(10.5f * s, FontStyle.Bold);
            Theme.DrawText(g, "云台速度", Theme.Font(10.5f * s), new Rectangle((int)_rcSpeedCaption.X, (int)_rcSpeedCaption.Y, (int)_rcSpeedCaption.Width, (int)_rcSpeedCaption.Height), Theme.TextDim, Theme.LeftCenter);

            bool zoomOk = _model.Has(GimbalCapability.ZoomRate);
            bool focusOk = _model.Has(GimbalCapability.Focus);
            Theme.DrawText(g, zoomOk ? "变焦 / ZOOM" : "变焦 · 该型号不支持", captionFont,
                new Rectangle((int)_rcZoomCaption.X, (int)_rcZoomCaption.Y, (int)_rcZoomCaption.Width, (int)_rcZoomCaption.Height),
                zoomOk ? Theme.Accent : Theme.TextMute, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, focusOk ? "对焦 / FOCUS" : "对焦 · 该型号不支持", captionFont,
                new Rectangle((int)_rcFocusCaption.X, (int)_rcFocusCaption.Y, (int)_rcFocusCaption.Width, (int)_rcFocusCaption.Height),
                focusOk ? Theme.Accent : Theme.TextMute, Theme.LeftCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
