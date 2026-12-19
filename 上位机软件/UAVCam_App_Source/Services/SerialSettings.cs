using System;
using System.Globalization;
using System.IO.Ports;

namespace UAVCam.Services
{
    /// <summary>串口连接参数，默认值遵循集线盒协议：115200、8 数据位、1 停止位、无校验。</summary>
    public sealed class SerialSettings
    {
        public const int DefaultBaudRate = 115200;
        public const int DefaultDataBits = 8;

        public string PortName { get; set; } = string.Empty;
        public int BaudRate { get; set; } = DefaultBaudRate;
        public int DataBits { get; set; } = DefaultDataBits;
        public StopBits StopBits { get; set; } = StopBits.One;
        public Parity Parity { get; set; } = Parity.None;

        public static SerialSettings CreateDefault()
        {
            return new SerialSettings();
        }

        public SerialSettings Clone()
        {
            return new SerialSettings
            {
                PortName = PortName,
                BaudRate = BaudRate,
                DataBits = DataBits,
                StopBits = StopBits,
                Parity = Parity
            };
        }

        public static string StopBitsToDisplay(StopBits stopBits)
        {
            switch (stopBits)
            {
                case StopBits.One: return "1";
                case StopBits.OnePointFive: return "1.5";
                case StopBits.Two: return "2";
                default: return stopBits.ToString();
            }
        }

        public static string ParityToDisplay(Parity parity)
        {
            switch (parity)
            {
                case Parity.None: return "无校验 (N)";
                case Parity.Odd: return "奇校验 (O)";
                case Parity.Even: return "偶校验 (E)";
                case Parity.Mark: return "标记 (M)";
                case Parity.Space: return "空格 (S)";
                default: return parity.ToString();
            }
        }

        public static string ParityToLetter(Parity parity)
        {
            switch (parity)
            {
                case Parity.None: return "N";
                case Parity.Odd: return "O";
                case Parity.Even: return "E";
                case Parity.Mark: return "M";
                case Parity.Space: return "S";
                default: return "?";
            }
        }

        /// <summary>例如 8N1。</summary>
        public string FrameFormat
        {
            get
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}{1}{2}",
                    DataBits,
                    ParityToLetter(Parity),
                    StopBitsToDisplay(StopBits));
            }
        }

        public string Describe()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} · {1} bps · {2}",
                string.IsNullOrEmpty(PortName) ? "未选择串口" : PortName,
                BaudRate,
                FrameFormat);
        }
    }
}
