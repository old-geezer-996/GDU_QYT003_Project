using System;
using UAVCam.Core;

namespace UAVCam.Protocol
{
    public enum ZoomAction : byte
    {
        Stop = 0x00,
        Out = 0x01, // 缩小 W
        In = 0x02   // 放大 T
    }

    public enum FocusAction : byte
    {
        Stop = 0x00,
        Near = 0x01,  // 朝近 -
        Far = 0x02,   // 朝远 +
        OneKey = 0x03 // 一键聚焦
    }

    public enum CameraMode : byte
    {
        Photo = 0x00,
        Video = 0x01
    }

    public enum HdmiOutputMode : byte
    {
        P1080P30 = 0x00,
        P720P60 = 0x01
    }

    public enum ImageSourceMode : byte
    {
        Thermal = 0x00,
        ThermalPip = 0x01,
        Visible = 0x02,
        VisiblePip = 0x03
    }

    public enum OverlayMode : byte
    {
        OffTemperature = 0x00,
        OnTemperature = 0x01,
        OffLatLon = 0x02,
        OnLatLon = 0x03
    }

    public enum AgcMode : byte
    {
        Linear = 0x00,
        Histogram = 0x01,
        Hybrid = 0x02
    }

    /// <summary>
    /// 集线盒串口下行协议（上位机 → 集线盒）。
    /// 标准帧：AA 05 CMD D3 D4 D5 D6 CHECK 55，CHECK = CMD ^ D3 ^ D4 ^ D5 ^ D6。
    /// 多字节角度字段采用高字节在前；经纬度帧为低字节在前。
    /// </summary>
    public static class GimbalCommands
    {
        public const byte FrameHeader = 0xAA;
        public const byte FrameFooter = 0x55;
        public const byte StopAxis = 0x80;

        /// <summary>变倍设定值上限 0x0096（150 = 30× × 5）。</summary>
        public const int MaxZoomRaw = 0x0096;
        public const int MinZoomRaw = 0x0005;

        public static byte ComputeChecksum(byte[] frame, int startIndex, int endIndexInclusive)
        {
            byte checksum = 0;
            for (int i = startIndex; i <= endIndexInclusive; i++)
            {
                checksum ^= frame[i];
            }

            return checksum;
        }

        /// <summary>构造标准 9 字节指令：AA 05 CMD + 4 字节数据 + CHECK + 55。</summary>
        public static byte[] BuildStandard(byte command, byte d0 = 0, byte d1 = 0, byte d2 = 0, byte d3 = 0)
        {
            var frame = new byte[9];
            frame[0] = FrameHeader;
            frame[1] = 0x05;
            frame[2] = command;
            frame[3] = d0;
            frame[4] = d1;
            frame[5] = d2;
            frame[6] = d3;
            frame[7] = ComputeChecksum(frame, 2, 6);
            frame[8] = FrameFooter;
            return frame;
        }

        /// <summary>构造变长指令：AA LEN CMD payload... CHECK 55，LEN = 1 + payload.Length。</summary>
        public static byte[] BuildVariable(byte command, byte[] payload)
        {
            payload = payload ?? Array.Empty<byte>();
            var frame = new byte[payload.Length + 5];
            frame[0] = FrameHeader;
            frame[1] = (byte)(payload.Length + 1);
            frame[2] = command;
            Buffer.BlockCopy(payload, 0, frame, 3, payload.Length);
            frame[frame.Length - 2] = ComputeChecksum(frame, 2, frame.Length - 3);
            frame[frame.Length - 1] = FrameFooter;
            return frame;
        }

        /// <summary>单轴速度值：方向 +1 为右/上（&lt;128），-1 为左/下（&gt;128），0 为停止（128）。</summary>
        public static byte AxisValue(int direction, double speed)
        {
            if (direction == 0)
            {
                return StopAxis;
            }

            speed = Math.Max(0.05, Math.Min(1.0, speed));
            if (direction > 0)
            {
                return (byte)Math.Round(128 - 128 * speed, MidpointRounding.AwayFromZero);
            }

            return (byte)Math.Min(255, Math.Round(128 + 127 * speed, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// 云台方向 / 速度控制（序号 5）：AA 05 01 PP QQ 00 00 check 55。
        /// yawDirection：+1 右转，-1 左转，0 停止；pitchDirection：+1 向上，-1 向下，0 停止。
        /// 可同时给两个方向实现对角线运动。
        /// </summary>
        public static byte[] Move(int yawDirection, int pitchDirection, double speed)
        {
            if (yawDirection < -1 || yawDirection > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(yawDirection));
            }

            if (pitchDirection < -1 || pitchDirection > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(pitchDirection));
            }

            byte pp = AxisValue(yawDirection, speed);
            byte qq = AxisValue(pitchDirection, speed);
            return BuildStandard(0x01, pp, qq, 0x00, 0x00);
        }

        /// <summary>云台停止：AA 05 01 80 80 00 00 01 55。</summary>
        public static byte[] Stop()
        {
            return BuildStandard(0x01, StopAxis, StopAxis, 0x00, 0x00);
        }

        /// <summary>云台回中：AA 05 02 01 00 00 00 03 55。</summary>
        public static byte[] Home()
        {
            return BuildStandard(0x02, 0x01);
        }

        /// <summary>变倍控制（序号 8-10）。</summary>
        public static byte[] Zoom(ZoomAction action)
        {
            return BuildStandard(0x03, (byte)action);
        }

        /// <summary>微调焦 / 一键聚焦（序号 11-14）。</summary>
        public static byte[] Focus(FocusAction action)
        {
            return BuildStandard(0x04, (byte)action);
        }

        /// <summary>拍照（序号 15）。</summary>
        public static byte[] TakePhoto()
        {
            return BuildStandard(0x05, 0x01);
        }

        /// <summary>录像开始 / 停止（序号 16-17）。</summary>
        public static byte[] Record(bool start)
        {
            return BuildStandard(0x06, (byte)(start ? 1 : 0));
        }

        /// <summary>拍照 / 视频模式切换（序号 18-19）。</summary>
        public static byte[] SetCameraMode(CameraMode mode)
        {
            return BuildStandard(0x07, (byte)mode);
        }

        /// <summary>录像分辨率切换（序号 20）：数据放在 D3（高字节）。</summary>
        public static byte[] Resolution(byte dataHigh)
        {
            return BuildStandard(0x08, dataHigh, 0x00, 0x00, 0x00);
        }

        /// <summary>直接按原始 16 位有符号整数构造指定角度帧（序号 21）。</summary>
        public static byte[] SetAngleRaw(short yawRaw, short pitchRaw)
        {
            unchecked
            {
                return BuildStandard(
                    0x0A,
                    (byte)((yawRaw >> 8) & 0xFF),
                    (byte)(yawRaw & 0xFF),
                    (byte)((pitchRaw >> 8) & 0xFF),
                    (byte)(pitchRaw & 0xFF));
            }
        }

        /// <summary>按型号限位与角度步进构造指定角度指令，失败时返回可展示的原因。</summary>
        public static bool TrySetAngle(GimbalModelInfo model, double yawDeg, double pitchDeg, out byte[] frame, out string error)
        {
            frame = null;
            error = null;
            if (double.IsNaN(yawDeg) || double.IsInfinity(yawDeg) || double.IsNaN(pitchDeg) || double.IsInfinity(pitchDeg))
            {
                error = "角度必须是有效数字";
                return false;
            }

            if (yawDeg < model.YawMin - 1e-9 || yawDeg > model.YawMax + 1e-9)
            {
                error = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "方位角超出 {0} 可控范围 {1:0.#}° ~ {2:0.#}°", model.Name, model.YawMin, model.YawMax);
                return false;
            }

            if (pitchDeg < model.PitchMin - 1e-9 || pitchDeg > model.PitchMax + 1e-9)
            {
                error = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "俯仰角超出 {0} 可控范围 {1:0.#}° ~ {2:0.#}°", model.Name, model.PitchMin, model.PitchMax);
                return false;
            }

            double yawScaled = Math.Round(yawDeg / model.AngleResolutionDeg, MidpointRounding.AwayFromZero);
            double pitchScaled = Math.Round(pitchDeg / model.AngleResolutionDeg, MidpointRounding.AwayFromZero);
            if (yawScaled < short.MinValue || yawScaled > short.MaxValue || pitchScaled < short.MinValue || pitchScaled > short.MaxValue)
            {
                error = "角度换算后超出 16 位有符号整数范围";
                return false;
            }

            frame = SetAngleRaw((short)yawScaled, (short)pitchScaled);
            return true;
        }

        /// <summary>查询云台角度（序号 22）：AA 05 0B 00 00 00 00 0B 55。</summary>
        public static byte[] QueryAngle()
        {
            return BuildStandard(0x0B);
        }

        /// <summary>指定相机变倍（序号 23）：AA 05 0C GG HH 00 00 check 55，原始值 = 倍率 × 5。</summary>
        public static byte[] SetZoomRaw(ushort raw)
        {
            return BuildStandard(0x0C, (byte)((raw >> 8) & 0xFF), (byte)(raw & 0xFF), 0x00, 0x00);
        }

        /// <summary>
        /// 按型号能力构造指定变倍指令（原始值 = 倍率 × 5，步进 0.2×）。
        /// 倍率上限按型号区分：GTZMHD-10X 为 1×–10×，GTZMHD-30X / TMS7120A 为 1×–30×；
        /// 超出相机范围时相机会忽略并返回无效指令，因此此处先行校验。
        /// </summary>
        public static bool TrySetZoom(GimbalModelInfo model, double factor, out byte[] frame, out string error)
        {
            frame = null;
            error = null;
            if (!model.Has(GimbalCapability.ZoomSet))
            {
                error = model.Name + " 不支持指定相机变倍";
                return false;
            }

            if (double.IsNaN(factor) || double.IsInfinity(factor))
            {
                error = "倍率必须是有效数字";
                return false;
            }

            double raw = Math.Round(factor * 5.0, MidpointRounding.AwayFromZero);
            double minRaw = model.ZoomMinX * 5.0;
            double maxRaw = Math.Min(MaxZoomRaw, model.ZoomMaxX * 5.0);
            if (raw < minRaw || raw > maxRaw)
            {
                error = string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "变倍范围 {0:0.0}×–{1:0.0}×（协议步进 0.2×）",
                    model.ZoomMinX,
                    model.ZoomMaxX);
                return false;
            }

            frame = SetZoomRaw((ushort)raw);
            return true;
        }

        /// <summary>查询相机变倍（序号 24）。</summary>
        public static byte[] QueryZoom()
        {
            return BuildStandard(0x0D);
        }

        /// <summary>HDMI 输出设置（序号 25）。</summary>
        public static byte[] Hdmi(HdmiOutputMode mode)
        {
            return BuildStandard(0x0F, (byte)mode);
        }

        /// <summary>伪彩切换（序号 27），index 0-9。</summary>
        public static byte[] PseudoColor(byte index)
        {
            if (index > 9)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return BuildStandard(0x10, index);
        }

        /// <summary>图像模式（序号 26）。</summary>
        public static byte[] ImageMode(ImageSourceMode mode)
        {
            return BuildStandard(0x11, (byte)mode);
        }

        /// <summary>调光算法（序号 29）。</summary>
        public static byte[] Agc(AgcMode mode)
        {
            return BuildStandard(0x12, (byte)mode);
        }

        /// <summary>快门补偿（序号 30）。</summary>
        public static byte[] ShutterCompensation()
        {
            return BuildStandard(0x13);
        }

        /// <summary>自动打快门开关（序号 28）。</summary>
        public static byte[] AutoShutter(bool on)
        {
            return BuildStandard(0x20, (byte)(on ? 1 : 0));
        }

        /// <summary>测温总开关（序号 32，GTIR800）。</summary>
        public static byte[] TemperatureSwitch(bool on)
        {
            return BuildStandard(0x14, (byte)(on ? 1 : 0));
        }

        /// <summary>去噪开关（序号 41，TMS7120A；与测温开关共用 0x14）。</summary>
        public static byte[] NoiseReduction(bool on)
        {
            return BuildStandard(0x14, (byte)(on ? 1 : 0));
        }

        /// <summary>叠加开关（序号 33）。</summary>
        public static byte[] Overlay(OverlayMode mode)
        {
            return BuildStandard(0x15, (byte)mode);
        }

        /// <summary>亮度设置（序号 34），0-99。</summary>
        public static byte[] Brightness(int value)
        {
            if (value < 0 || value > 99)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "亮度范围 0–99");
            }

            return BuildStandard(0x16, (byte)value);
        }

        /// <summary>对比度设置（序号 35），0-99。</summary>
        public static byte[] Contrast(int value)
        {
            if (value < 0 || value > 99)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "对比度范围 0–99");
            }

            return BuildStandard(0x17, (byte)value);
        }

        /// <summary>场景补偿（序号 31）。</summary>
        public static byte[] SceneCompensation()
        {
            return BuildStandard(0x18);
        }

        /// <summary>电子放大（序号 36）：0 无放大，1 2×，2 4×，3 8×。</summary>
        public static byte[] ElectronicZoom(byte index)
        {
            if (index > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return BuildStandard(0x19, index);
        }

        /// <summary>OSD 开关（序号 42，GTZMHD-30X）。</summary>
        public static byte[] OsdSwitch(bool on)
        {
            return BuildStandard(0x09, (byte)(on ? 1 : 0));
        }

        /// <summary>云台校漂停止（序号 39）：AA 05 DD 00 00 00 00 DD 55。</summary>
        public static byte[] CalibrationStop()
        {
            return BuildStandard(0xDD, 0x00);
        }

        /// <summary>云台校漂开始（序号 39）：AA 05 DD 01 00 00 00 DC 55。</summary>
        public static byte[] CalibrationStart()
        {
            return BuildStandard(0xDD, 0x01);
        }

        /// <summary>EV 曝光补偿（序号 40）：level 0..6 对应 -3.0..+3.0，步进 1.0。</summary>
        public static byte[] Ev(byte level)
        {
            if (level > 6)
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }

            return BuildStandard(0x21, level);
        }

        /// <summary>查询激光测距距离（序号 46，TMS7120A）。</summary>
        public static byte[] LaserRangeQuery()
        {
            return BuildStandard(0x24);
        }

        /// <summary>授时（序号 37）：AA 07 EF YY MM DD hh mm ss check 55，YY = 年份 - 2000。</summary>
        public static byte[] TimeSync(DateTime time)
        {
            int year = time.Year - 2000;
            year = Math.Max(0, Math.Min(255, year));
            var payload = new[]
            {
                (byte)year,
                (byte)Math.Max(1, Math.Min(12, time.Month)),
                (byte)Math.Max(1, Math.Min(31, time.Day)),
                (byte)Math.Max(0, Math.Min(23, time.Hour)),
                (byte)Math.Max(0, Math.Min(59, time.Minute)),
                (byte)Math.Max(0, Math.Min(59, time.Second))
            };
            return BuildVariable(0xEF, payload);
        }

        /// <summary>
        /// 经纬度（序号 38）：AA 0B F0 Lo1..Lo4 La1..La4 H1 H2 check 55。
        /// 经度、纬度均为有符号 int32，WGS84 × 1E7，低字节在前；高度为 uint16，米 × 10，低字节在前。
        /// </summary>
        public static byte[] LatLon(double longitudeDeg, double latitudeDeg, double altitudeMeters)
        {
            if (double.IsNaN(longitudeDeg) || longitudeDeg < -180 || longitudeDeg > 180)
            {
                throw new ArgumentOutOfRangeException(nameof(longitudeDeg), "经度范围 -180° ~ 180°");
            }

            if (double.IsNaN(latitudeDeg) || latitudeDeg < -90 || latitudeDeg > 90)
            {
                throw new ArgumentOutOfRangeException(nameof(latitudeDeg), "纬度范围 -90° ~ 90°");
            }

            if (double.IsNaN(altitudeMeters) || altitudeMeters < 0 || altitudeMeters > 6553.5)
            {
                throw new ArgumentOutOfRangeException(nameof(altitudeMeters), "海拔范围 0 ~ 6553.5 m");
            }

            int lon = checked((int)Math.Round(longitudeDeg * 1e7, MidpointRounding.AwayFromZero));
            int lat = checked((int)Math.Round(latitudeDeg * 1e7, MidpointRounding.AwayFromZero));
            ushort alt = (ushort)Math.Round(altitudeMeters * 10.0, MidpointRounding.AwayFromZero);

            // 低字节在前
            var payload = new byte[10];
            payload[0] = (byte)(lon & 0xFF);
            payload[1] = (byte)((lon >> 8) & 0xFF);
            payload[2] = (byte)((lon >> 16) & 0xFF);
            payload[3] = (byte)((lon >> 24) & 0xFF);
            payload[4] = (byte)(lat & 0xFF);
            payload[5] = (byte)((lat >> 8) & 0xFF);
            payload[6] = (byte)((lat >> 16) & 0xFF);
            payload[7] = (byte)((lat >> 24) & 0xFF);
            payload[8] = (byte)(alt & 0xFF);
            payload[9] = (byte)((alt >> 8) & 0xFF);
            return BuildVariable(0xF0, payload);
        }
    }
}
