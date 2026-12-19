using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>极简工业 HMI 主题（白色配色）：浅灰蓝底、白色卡片、细描边、深青色主强调；全界面统一黑体（SimHei）。</summary>
    public static class Theme
    {
        // 背景与面板
        public static readonly Color Bg = Color.FromArgb(241, 244, 248);           // 窗口底色（浅灰蓝）
        public static readonly Color Panel = Color.FromArgb(255, 255, 255);        // 卡片底色（纯白）
        public static readonly Color PanelRaised = Color.FromArgb(247, 249, 252);  // 控件底色（近白）
        public static readonly Color PanelHover = Color.FromArgb(236, 241, 246);
        public static readonly Color PanelPressed = Color.FromArgb(224, 232, 240);
        public static readonly Color Border = Color.FromArgb(214, 222, 231);
        public static readonly Color BorderStrong = Color.FromArgb(170, 183, 198);

        // 文本
        public static readonly Color Text = Color.FromArgb(24, 33, 44);
        public static readonly Color TextDim = Color.FromArgb(78, 92, 107);
        public static readonly Color TextMute = Color.FromArgb(128, 141, 155);
        public static readonly Color DisabledText = Color.FromArgb(158, 169, 182);

        // 主强调色（深青，保证白底上的可读对比度）
        public static readonly Color Accent = Color.FromArgb(10, 128, 116);
        public static readonly Color AccentHover = Color.FromArgb(8, 102, 92);
        public static readonly Color AccentPressed = Color.FromArgb(7, 84, 76);
        public static readonly Color AccentDark = Color.FromArgb(221, 243, 240);   // 选中 / 按下的浅青底
        public static readonly Color AccentDeep = Color.FromArgb(234, 248, 246);   // 选中卡片浅青底
        public static readonly Color AccentHoverTint = Color.FromArgb(203, 236, 231);
        public static readonly Color AccentBorder = Color.FromArgb(140, 204, 197);
        public static readonly Color OnAccent = Color.FromArgb(255, 255, 255);     // 强调色上的文字

        // 语义色
        public static readonly Color Warn = Color.FromArgb(178, 102, 0);
        public static readonly Color Danger = Color.FromArgb(205, 42, 52);
        public static readonly Color DangerDark = Color.FromArgb(253, 235, 236);
        public static readonly Color DangerBorder = Color.FromArgb(236, 164, 168);
        public static readonly Color Success = Color.FromArgb(15, 138, 78);

        // 视频区域保持深色底（画面 letterbox 与 LIVE 叠加层）
        public static readonly Color VideoBg = Color.FromArgb(12, 16, 22);
        public static readonly Color Overlay = Color.FromArgb(170, 6, 9, 12);
        public static readonly Color VideoOverlayText = Color.FromArgb(240, 244, 248);
        public static readonly Color VideoLiveDot = Color.FromArgb(255, 92, 98);

        public const TextFormatFlags LeftCenter = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags RightCenter = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags CenterCenter = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags LeftTop = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags WrapLeftTop = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        private static readonly string FontFamilyName;
        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly object FontSync = new object();

        static Theme()
        {
            FontFamilyName = ResolveFontFamily("SimHei", "黑体", "Microsoft YaHei UI", "Microsoft YaHei", "SimSun");
        }

        private static string ResolveFontFamily(params string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                try
                {
                    using (var family = new FontFamily(candidate))
                    {
                        if (string.Equals(family.Name, candidate, StringComparison.OrdinalIgnoreCase) || candidate == "SimHei")
                        {
                            return family.Name;
                        }
                    }
                }
                catch
                {
                    // 尝试下一个候选字体。
                }
            }

            return SystemFonts.DefaultFont.FontFamily.Name;
        }

        /// <summary>获取指定像素大小的黑体字体（按像素与字形缓存）。</summary>
        public static Font Font(float pixelSize, FontStyle style = FontStyle.Regular)
        {
            int px = Math.Max(9, (int)Math.Round(pixelSize));
            string key = px.ToString() + "|" + (int)style;
            lock (FontSync)
            {
                Font font;
                if (!FontCache.TryGetValue(key, out font))
                {
                    font = new Font(FontFamilyName, px, style, GraphicsUnit.Pixel);
                    FontCache[key] = font;
                }

                return font;
            }
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color WithAlpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }

            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundRect(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (var path = RoundRect(rect, radius))
            using (var brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRoundRect(Graphics g, RectangleF rect, float radius, Color color, float width = 1f)
        {
            using (var path = RoundRect(rect, radius))
            using (var pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text ?? string.Empty, font, bounds, color, flags);
        }

        public static Size MeasureText(string text, Font font)
        {
            return TextRenderer.MeasureText(text ?? string.Empty, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void ConfigureGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        }

        public static string FormatClock(DateTime time)
        {
            return time.ToString("HH:mm:ss");
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>启用与白色主题一致的原生浅色标题栏/边框颜色（Windows 11 可指定标题栏颜色，旧系统保持系统浅色标题栏）。</summary>
        public static void ApplyTitleBarTheme(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                int light = 0;
                int result = DwmSetWindowAttribute(handle, 20, ref light, sizeof(int));
                if (result != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref light, sizeof(int));
                }

                // Windows 11：直接指定标题栏/边框/文字颜色，确保原生边框与 HMI 白色主题一致。
                int caption = ToColorRef(Bg);
                DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
                int text = ToColorRef(Text);
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
                int border = ToColorRef(Border);
                DwmSetWindowAttribute(handle, 34, ref border, sizeof(int));
            }
            catch
            {
                // 低版本 Windows 不支持该属性时保持系统标题栏。
            }
        }

        private static int ToColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }
    }
}
