using System;
using System.Collections.Generic;

namespace UAVCam.Protocol
{
    public enum FeedbackKind
    {
        Unknown,
        Boot,
        Ack,
        InvalidCommand,
        Angle,
        Zoom,
        LaserDistance
    }

    /// <summary>集线盒上行反馈帧（均为 6 字节，以 44 结尾）。</summary>
    public sealed class FeedbackFrame
    {
        public FeedbackKind Kind { get; internal set; }
        public byte[] Raw { get; internal set; } = Array.Empty<byte>();

        /// <summary>ACK 指令码（BB 00 00 00 XX 44 的 XX）。</summary>
        public byte AckCode { get; internal set; }

        /// <summary>握手帧：集线盒工作模式 00 空闲 / 01 串口 / 02 PWM / 03 S-BUS。</summary>
        public byte BootMode { get; internal set; }

        /// <summary>握手帧：云台版本号字节。</summary>
        public byte GimbalVersion { get; internal set; }

        /// <summary>握手帧：集线盒版本号字节。</summary>
        public byte HubVersion { get; internal set; }

        /// <summary>角度反馈：方位 / 俯仰，单位度。</summary>
        public double YawDeg { get; internal set; }
        public double PitchDeg { get; internal set; }

        /// <summary>倍率 / 激光测距反馈的原始 16 位无符号值。</summary>
        public int RawValue { get; internal set; }

        /// <summary>倍率反馈：真实倍率（原始值 ÷ 5，适用于 30X / TMS7120A）。</summary>
        public double ZoomFactor { get; internal set; }

        /// <summary>激光测距：距离（米），原始值单位为分米。</summary>
        public double LaserDistanceMeters { get; internal set; }
    }

    /// <summary>
    /// 集线盒串口反馈流解析器。支持粘包、拆包与噪声字节跳过，仅识别 6 字节定长反馈帧。
    /// 识别范围：
    ///   BB EE GG HH II 44          上电握手（GG 为工作模式 00–03）
    ///   BB 00 00 00 CC 44          指令确认
    ///   BB FF FF FF FF 44          无效指令
    ///   BB/55 GG HH II JJ 44       角度反馈（GGHH 方位 ×100；IIJJ 俯仰 ×100，有符号 16 位大端）
    ///   EE GG HH 00 00 44          变倍反馈（数值 = 倍率 × 5）
    ///   EE GG HH 00 03 44          激光测距（单位 dm）
    /// </summary>
    public sealed class FeedbackParser
    {
        private const byte Footer = 0x44;
        private readonly List<byte> _buffer = new List<byte>(64);

        /// <summary>因噪声或残帧被丢弃的字节总数。</summary>
        public int DiscardedBytes { get; private set; }

        public int BufferedCount
        {
            get { return _buffer.Count; }
        }

        public void Reset()
        {
            _buffer.Clear();
        }

        public IReadOnlyList<FeedbackFrame> Push(byte[] data, int offset, int count)
        {
            return Push(data, offset, count, null);
        }

        /// <summary>
        /// 推入接收字节并解析。传入 discarded 时，本批被判定为噪声 / 残帧而丢弃的字节会按顺序追加到其中，
        /// 供界面日志做接线与极性诊断（正常通信时该列表应为空）。
        /// </summary>
        public IReadOnlyList<FeedbackFrame> Push(byte[] data, int offset, int count, List<byte> discarded)
        {
            var frames = new List<FeedbackFrame>();
            if (data == null || count <= 0)
            {
                return frames;
            }

            for (int i = 0; i < count; i++)
            {
                _buffer.Add(data[offset + i]);
            }

            while (_buffer.Count >= 6)
            {
                int headerIndex = FindNextHeader(0);
                if (headerIndex < 0)
                {
                    DiscardFront(_buffer.Count, discarded);
                    break;
                }

                if (headerIndex > 0)
                {
                    DiscardFront(headerIndex, discarded);
                }

                if (_buffer.Count < 6)
                {
                    break;
                }

                if (_buffer[5] != Footer)
                {
                    DiscardFront(1, discarded);
                    continue;
                }

                var candidate = new byte[6];
                _buffer.CopyTo(0, candidate, 0, 6);
                FeedbackFrame frame = TryParseFrame(candidate);
                if (frame == null)
                {
                    DiscardFront(1, discarded);
                    continue;
                }

                frames.Add(frame);
                _buffer.RemoveRange(0, 6);
            }

            return frames;
        }

        private void DiscardFront(int count, List<byte> discarded)
        {
            if (count <= 0)
            {
                return;
            }

            DiscardedBytes += count;
            if (discarded != null)
            {
                for (int i = 0; i < count && i < _buffer.Count; i++)
                {
                    discarded.Add(_buffer[i]);
                }
            }

            _buffer.RemoveRange(0, Math.Min(count, _buffer.Count));
        }

        private int FindNextHeader(int startIndex)
        {
            for (int i = startIndex; i < _buffer.Count; i++)
            {
                byte b = _buffer[i];
                if (b == 0xBB || b == 0xEE || b == 0x55)
                {
                    return i;
                }
            }

            return -1;
        }

        private static FeedbackFrame TryParseFrame(byte[] b)
        {
            if (b.Length != 6 || b[5] != Footer)
            {
                return null;
            }

            byte head = b[0];
            if (head == 0xBB)
            {
                // 握手帧：BB EE GG HH II 44，GG 仅取 00–03。若 GG 超出范围则按角度帧解析。
                if (b[1] == 0xEE && b[2] <= 0x03)
                {
                    return new FeedbackFrame
                    {
                        Kind = FeedbackKind.Boot,
                        Raw = b,
                        BootMode = b[2],
                        GimbalVersion = b[3],
                        HubVersion = b[4]
                    };
                }

                if (b[1] == 0x00 && b[2] == 0x00 && b[3] == 0x00)
                {
                    return new FeedbackFrame
                    {
                        Kind = FeedbackKind.Ack,
                        Raw = b,
                        AckCode = b[4]
                    };
                }

                if (b[1] == 0xFF && b[2] == 0xFF && b[3] == 0xFF && b[4] == 0xFF)
                {
                    return new FeedbackFrame
                    {
                        Kind = FeedbackKind.InvalidCommand,
                        Raw = b
                    };
                }

                return ParseAngle(b);
            }

            if (head == 0x55)
            {
                return ParseAngle(b);
            }

            if (head == 0xEE)
            {
                int raw = (b[1] << 8) | b[2];
                if (b[3] == 0x00 && b[4] == 0x03)
                {
                    return new FeedbackFrame
                    {
                        Kind = FeedbackKind.LaserDistance,
                        Raw = b,
                        RawValue = raw,
                        LaserDistanceMeters = raw / 10.0
                    };
                }

                if (b[3] == 0x00 && b[4] == 0x00)
                {
                    return new FeedbackFrame
                    {
                        Kind = FeedbackKind.Zoom,
                        Raw = b,
                        RawValue = raw,
                        ZoomFactor = raw / 5.0
                    };
                }
            }

            return null;
        }

        private static FeedbackFrame ParseAngle(byte[] b)
        {
            short yawRaw = unchecked((short)((b[1] << 8) | b[2]));
            short pitchRaw = unchecked((short)((b[3] << 8) | b[4]));
            return new FeedbackFrame
            {
                Kind = FeedbackKind.Angle,
                Raw = b,
                YawDeg = yawRaw / 100.0,
                PitchDeg = pitchRaw / 100.0
            };
        }
    }
}
