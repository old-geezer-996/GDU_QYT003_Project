using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>
    /// UVC 视频显示控件：线程安全地接收最新帧，等比居中（letterbox）绘制，叠加 LIVE / 相机名 / 分辨率帧率，
    /// 无画面时显示极简待机提示与网格。
    /// </summary>
    public class VideoView : Control
    {
        private readonly object _frameLock = new object();
        private Bitmap _frame;
        private long _frameSerial;
        private long _consumedSerial;
        private int _fps;
        private DateTime _fpsWindowStart = DateTime.UtcNow;
        private int _fpsCounter;
        private int _sourceWidth;
        private int _sourceHeight;
        private string _statusTitle = "等待视频信号";
        private string _statusDetail = "正在枚举系统 UVC 相机…";
        private string _cameraName = string.Empty;
        private float _uiScale = 1f;

        public VideoView()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.VideoBg;
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = "UVC 视频画面";
            TabStop = false;
        }

        public float UiScale
        {
            get { return _uiScale; }
            set { _uiScale = Math.Max(0.5f, value); Invalidate(); }
        }

        /// <summary>当前是否已有可显示的视频帧。</summary>
        public bool HasFrame
        {
            get
            {
                lock (_frameLock)
                {
                    return _frame != null;
                }
            }
        }

        /// <summary>工作线程调用：替换最新帧并接管位图所有权（旧帧被释放）。</summary>
        public void SetFrame(Bitmap frame)
        {
            if (frame == null)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            lock (_frameLock)
            {
                if (_frame != null)
                {
                    _frame.Dispose();
                }

                _frame = frame;
                _sourceWidth = frame.Width;
                _sourceHeight = frame.Height;
                _frameSerial++;
                _fpsCounter++;
                double elapsed = (now - _fpsWindowStart).TotalMilliseconds;
                if (elapsed >= 1000.0)
                {
                    _fps = (int)Math.Round(_fpsCounter * 1000.0 / elapsed);
                    _fpsCounter = 0;
                    _fpsWindowStart = now;
                }
            }
        }

        /// <summary>UI 线程调用：是否有新帧需要重绘（同时重置标记）。</summary>
        public bool ConsumeNewFrame()
        {
            lock (_frameLock)
            {
                if (_frameSerial != _consumedSerial)
                {
                    _consumedSerial = _frameSerial;
                    return true;
                }

                return false;
            }
        }

        /// <summary>UI 线程调用：清空当前帧并显示待机 / 错误 / 加载提示。</summary>
        public void ShowMessage(string title, string detail, string cameraName = "")
        {
            lock (_frameLock)
            {
                if (_frame != null)
                {
                    _frame.Dispose();
                    _frame = null;
                }

                _statusTitle = title ?? string.Empty;
                _statusDetail = detail ?? string.Empty;
                _cameraName = cameraName ?? string.Empty;
                _fps = 0;
                _fpsCounter = 0;
                _fpsWindowStart = DateTime.UtcNow;
                _sourceWidth = 0;
                _sourceHeight = 0;
                _frameSerial++;
                _consumedSerial = _frameSerial;
            }

            if (IsHandleCreated && !IsDisposed)
            {
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.VideoBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = _uiScale;
            Bitmap frame;
            int fps;
            int srcW;
            int srcH;
            string title;
            string detail;
            string cameraName;

            lock (_frameLock)
            {
                frame = _frame;
                fps = _fps;
                srcW = _sourceWidth;
                srcH = _sourceHeight;
                title = _statusTitle;
                detail = _statusDetail;
                cameraName = _cameraName;

                if (frame != null)
                {
                    DrawFrame(g, frame);
                }
            }

            if (frame != null)
            {
                DrawLiveOverlays(g, s, fps, srcW, srcH, cameraName);
            }
            else
            {
                DrawStandby(g, s, title, detail);
            }

            using (var pen = new Pen(Theme.Border, 1f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void DrawFrame(Graphics g, Bitmap frame)
        {
            float scale = Math.Min(Width / (float)frame.Width, Height / (float)frame.Height);
            float dw = frame.Width * scale;
            float dh = frame.Height * scale;
            float dx = (Width - dw) / 2f;
            float dy = (Height - dh) / 2f;
            var dest = new RectangleF(dx, dy, dw, dh);
            var src = new RectangleF(0, 0, frame.Width, frame.Height);

            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(frame, dest, src, GraphicsUnit.Pixel);

            // 上下留黑区域补充极淡的边线，避免 letterbox 与边框混在一起。
            if (dy > 1f)
            {
                using (var pen = new Pen(Color.FromArgb(36, 44, 54), 1f))
                {
                    g.DrawLine(pen, 0, dy - 0.5f, Width, dy - 0.5f);
                    g.DrawLine(pen, 0, dy + dh + 0.5f, Width, dy + dh + 0.5f);
                }
            }
        }

        private void DrawLiveOverlays(Graphics g, float s, int fps, int srcW, int srcH, string cameraName)
        {
            Font labelFont = Theme.Font(12f * s, FontStyle.Bold);
            string liveText = string.IsNullOrEmpty(cameraName) ? "LIVE" : "LIVE  ·  " + cameraName;
            Size liveSize = Theme.MeasureText(liveText, labelFont);
            int padX = (int)Math.Round(9f * s);
            int chipH = Math.Max((int)Math.Round(26f * s), liveSize.Height + (int)Math.Round(8f * s));
            int dot = (int)Math.Round(7f * s);
            int gap = (int)Math.Round(7f * s);
            int margin = (int)Math.Round(12f * s);
            int chipW = Math.Min(Width - margin * 2, padX * 2 + dot + gap + liveSize.Width);
            var chip = new Rectangle(margin, margin, chipW, chipH);
            Theme.FillRoundRect(g, chip, 2f * s, Theme.Overlay);
            using (var dotBrush = new SolidBrush(Theme.VideoLiveDot))
            {
                g.FillEllipse(dotBrush, chip.X + padX, chip.Y + (chipH - dot) / 2f, dot, dot);
            }

            var liveRect = new Rectangle(chip.X + padX + dot + gap, chip.Y, Math.Max(1, chip.Width - padX * 2 - dot - gap), chipH);
            Theme.DrawText(g, liveText, labelFont, liveRect, Theme.VideoOverlayText, Theme.LeftCenter | TextFormatFlags.EndEllipsis);

            if (srcW > 0 && srcH > 0)
            {
                Font infoFont = Theme.Font(11f * s);
                string info = string.Format("{0}×{1}  ·  {2} FPS", srcW, srcH, Math.Max(0, fps));
                Size infoSize = Theme.MeasureText(info, infoFont);
                int infoW = infoSize.Width + padX * 2;
                var infoChip = new Rectangle(Width - margin - infoW, margin, infoW, chipH);
                Theme.FillRoundRect(g, infoChip, 2f * s, Theme.Overlay);
                Theme.DrawText(g, info, infoFont, new Rectangle(infoChip.X + padX, infoChip.Y, infoSize.Width + 2, chipH), Theme.VideoOverlayText, Theme.LeftCenter);
            }
        }

        private void DrawStandby(Graphics g, float s, string title, string detail)
        {
            // 工程网格背景
            int grid = Math.Max(24, (int)Math.Round(46f * s));
            using (var gridPen = new Pen(Color.FromArgb(15, 22, 30), 1f))
            {
                for (int x = (Width / 2) % grid; x < Width; x += grid)
                {
                    g.DrawLine(gridPen, x, 0, x, Height);
                }

                for (int y = (Height / 2) % grid; y < Height; y += grid)
                {
                    g.DrawLine(gridPen, 0, y, Width, y);
                }
            }

            // 中心十字标记
            float cx = Width / 2f;
            float cy = Height / 2f;
            using (var markPen = new Pen(Color.FromArgb(38, 56, 66), 1f))
            {
                float arm = 26f * s;
                float gap = 10f * s;
                g.DrawLine(markPen, cx - arm, cy, cx - gap, cy);
                g.DrawLine(markPen, cx + gap, cy, cx + arm, cy);
                g.DrawLine(markPen, cx, cy - arm, cx, cy - gap);
                g.DrawLine(markPen, cx, cy + gap, cx, cy + arm);
            }

            Font kickerFont = Theme.Font(10f * s, FontStyle.Bold);
            Font titleFont = Theme.Font(20f * s, FontStyle.Bold);
            Font detailFont = Theme.Font(12f * s);
            Size titleSize = Theme.MeasureText(title, titleFont);
            Size detailSize = Theme.MeasureText(detail, detailFont);
            float iconSize = 46f * s;
            int totalH = (int)(iconSize + 14f * s + titleSize.Height + 8f * s + detailSize.Height);
            int top = Math.Max((int)(8f * s), (Height - totalH) / 2 - (int)(10f * s));

            var iconBox = new RectangleF(cx - iconSize / 2f, top, iconSize, iconSize);
            HmiIconPainter.Draw(g, HmiIcon.CameraOff, iconBox, Color.FromArgb(92, 110, 126), Math.Max(1.5f, 2f * s));

            int ty = top + (int)iconSize + (int)(14f * s);
            var titleRect = new Rectangle(10, ty, Math.Max(1, Width - 20), titleSize.Height + 2);
            // 视频待机区始终是深色底，文字使用固定的浅色而非主题文字色。
            Theme.DrawText(g, title, titleFont, titleRect, Color.FromArgb(205, 214, 224), Theme.CenterCenter | TextFormatFlags.EndEllipsis);

            int dy = ty + titleSize.Height + (int)(8f * s);
            var detailRect = new Rectangle((int)(24f * s), dy, Math.Max(1, Width - (int)(48f * s)), detailSize.Height + 2);
            Theme.DrawText(g, detail, detailFont, detailRect, Color.FromArgb(136, 150, 166), Theme.CenterCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (_frameLock)
                {
                    if (_frame != null)
                    {
                        _frame.Dispose();
                        _frame = null;
                    }
                }
            }

            base.Dispose(disposing);
        }
    }
}
