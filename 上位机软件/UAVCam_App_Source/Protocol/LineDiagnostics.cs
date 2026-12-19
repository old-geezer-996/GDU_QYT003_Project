using System;
using System.Collections.Generic;

namespace UAVCam.Protocol
{
    /// <summary>
    /// 串口物理层异常的软件诊断。
    ///
    /// 实测（集线盒 RS422/RS485 复用管脚 + 两线制 USB 转 485）中遇到一种典型接线错误：
    /// 上位机发出的指令被以「反相极性」回送到本机接收端，115200 8N1 的 USB 转串口芯片
    /// 会把反相波形解成一串固定特征的乱码（例如 AA 05 0B … 55 → 95 5F EF … 55）。
    /// 本类按 8N1 波形模型预测反相回波的字节序列，用来在日志中把这种乱码识别为
    /// 「本机指令的反相回波」，从而直接指出是接线极性 / 管脚复用问题，而不是软件解析问题。
    /// </summary>
    public static class LineDiagnostics
    {
        // 波形时间分辨率：每个 bit 64 个采样点，足以精确模拟常用 UART 的位中心采样。
        private const int TicksPerBit = 64;

        /// <summary>
        /// 预测一帧 8N1 指令在「电平被反相」后，被正常的 8N1 接收器（起始位下降沿触发、
        /// 位中心采样）解出来的字节序列。序列末尾的 00 是反相信号空闲/break 造成的伪字节。
        /// </summary>
        public static byte[] PredictInvertedEcho(byte[] txFrame)
        {
            if (txFrame == null || txFrame.Length == 0)
            {
                return Array.Empty<byte>();
            }

            // 接收引脚看到的电平（已反相）：真实空闲为 1 → 反相为 0；起始位 0 → 1；数据位取反；停止位 1 → 0。
            var wave = new List<byte>((4 + txFrame.Length * 10 + 8) * TicksPerBit);
            AppendLevel(wave, 0, 4);
            foreach (byte b in txFrame)
            {
                AppendLevel(wave, 1, 1); // 起始位（反相）
                for (int i = 0; i < 8; i++)
                {
                    AppendLevel(wave, ((b >> i) & 1) == 0 ? (byte)1 : (byte)0, 1);
                }

                AppendLevel(wave, 0, 1); // 停止位（反相）
            }

            AppendLevel(wave, 0, 8);

            // 8N1 接收器模型：等待 1→0 下降沿；起始位中心须为低；数据位与停止位在各自位中心采样。
            var result = new List<byte>();
            int n = wave.Count;
            int k = 1;
            while (k < n)
            {
                if (wave[k - 1] == 1 && wave[k] == 0)
                {
                    if (k + TicksPerBit / 2 >= n)
                    {
                        break;
                    }

                    if (wave[k + TicksPerBit / 2] != 0)
                    {
                        k++;
                        continue;
                    }

                    int value = 0;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        int p = k + TicksPerBit / 2 + (bit + 1) * TicksPerBit;
                        if (p >= n)
                        {
                            break;
                        }

                        if (wave[p] != 0)
                        {
                            value |= 1 << bit;
                        }
                    }

                    // 停止位中心采样点之后接收器回到空闲态，继续寻找下一个下降沿。
                    int stopSample = k + TicksPerBit / 2 + 9 * TicksPerBit;
                    result.Add((byte)value);
                    k = Math.Max(k + 1, stopSample + 1);
                }
                else
                {
                    k++;
                }
            }

            return result.ToArray();
        }

        /// <summary>
        /// 判断收到的无法解析字节是否以「最近一次发送帧的反相回波」开头。
        /// 命中即说明接收到了极性相反的信号（USB-485 的 A/B 与集线盒 RS422 复用管脚接错）。
        /// </summary>
        public static bool LooksLikeInvertedEcho(byte[] txFrame, byte[] rxBytes)
        {
            if (txFrame == null || txFrame.Length < 2 || rxBytes == null || rxBytes.Length < 4)
            {
                return false;
            }

            byte[] predicted = PredictInvertedEcho(txFrame);
            if (predicted.Length < 4)
            {
                return false;
            }

            // 末尾的 00 是反相信号回到空闲（低电平）后的伪字节；实际总线上随后紧跟集线盒应答，
            // 该位置的字节会被应答的首字节替换，因此不计入比较。
            int len = predicted[predicted.Length - 1] == 0x00 ? predicted.Length - 1 : predicted.Length;
            if (len < 4)
            {
                return false;
            }

            int compare = Math.Min(len, rxBytes.Length);
            if (compare < 4)
            {
                return false;
            }

            for (int i = 0; i < compare; i++)
            {
                if (predicted[i] != rxBytes[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static void AppendLevel(List<byte> wave, byte level, int bits)
        {
            int ticks = bits * TicksPerBit;
            for (int i = 0; i < ticks; i++)
            {
                wave.Add(level);
            }
        }

        /// <summary>供日志使用的接线提示（仅在检测到反相回波时显示）。拆成短行，避免被日志视图截断。</summary>
        public static readonly string[] InvertedEchoHints =
        {
            "线路诊断：收到本机指令的反相回波 → 接收极性接反（RS485 接到了集线盒 RS422 复用管脚）",
            "同相端：F(RS485TX/Y)、J(RS485RX/B)；反相端：H(RS422Z)、L(RS422A)",
            "两线制 USB-485：A↔F+J、B↔H+L、GND↔K；或改用 3.3V TTL：RXD↔B(TTL_TX)、TXD↔D(TTL_RX)、GND↔C"
        };
    }
}
