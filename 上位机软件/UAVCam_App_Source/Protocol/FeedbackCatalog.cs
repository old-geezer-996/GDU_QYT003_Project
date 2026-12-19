using System;
using System.Globalization;
using UAVCam.Core;

namespace UAVCam.Protocol
{
    /// <summary>把反馈帧翻译成可读中文，供界面状态与日志使用。</summary>
    public static class FeedbackCatalog
    {
        private static readonly string[] PseudoColors =
        {
            "白热", "熔岩", "铁红", "热铁", "医疗", "北极", "彩虹 1", "彩虹 2", "描红", "黑热"
        };

        public static string BootModeName(byte mode)
        {
            switch (mode)
            {
                case 0x00: return "空闲模式";
                case 0x01: return "串口模式";
                case 0x02: return "PWM 模式";
                case 0x03: return "S-BUS 模式";
                default: return "未知模式";
            }
        }

        public static string Describe(GimbalModelInfo model, FeedbackFrame frame)
        {
            if (frame == null)
            {
                return string.Empty;
            }

            switch (frame.Kind)
            {
                case FeedbackKind.Boot:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "集线盒握手 · {0} · 云台版本 0x{1:X2} · 集线盒版本 0x{2:X2}",
                        BootModeName(frame.BootMode), frame.GimbalVersion, frame.HubVersion);

                case FeedbackKind.Ack:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "指令确认 0x{0:X2} · {1}",
                        frame.AckCode, DescribeAck(model, frame.AckCode));

                case FeedbackKind.InvalidCommand:
                    return "无效指令（BB FF FF FF FF 44）";

                case FeedbackKind.Angle:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "姿态反馈 · 方位 {0:+0.00;-0.00;0.00}° / 俯仰 {1:+0.00;-0.00;0.00}°",
                        frame.YawDeg, frame.PitchDeg);

                case FeedbackKind.Zoom:
                    if (model != null && model.Id == GimbalModelId.GTZMHD10X)
                    {
                        return string.Format(
                            CultureInfo.InvariantCulture,
                            "倍率反馈 · {0:0.#}×（GTZMHD-10X 直接返回倍率）",
                            (double)frame.RawValue);
                    }

                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "倍率反馈 · {0:0.0}×（原始值 {1} = 倍率 × 5）",
                        frame.RawValue / 5.0, frame.RawValue);

                case FeedbackKind.LaserDistance:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "激光测距 · {0:0.0} m（原始值 {1} dm）",
                        frame.LaserDistanceMeters, frame.RawValue);

                default:
                    return "未识别反馈";
            }
        }

        public static string DescribeAck(GimbalModelInfo model, byte code)
        {
            // 分辨率 ACK 与伪彩 ACK 共用部分编码，按型号能力消歧（QYT003：1E/20/21/22 是分辨率）。
            if (code >= 0x1D && code <= 0x26)
            {
                ResolutionPreset preset = model != null ? model.FindResolutionByAck(code) : null;
                if (preset != null)
                {
                    return "分辨率 · " + preset.Label;
                }

                return "伪彩 · " + PseudoColors[code - 0x1D];
            }

            // 说明书第 19-20 页图像模式反馈码为不连续的 27、28、29、30，需单独映射。
            switch (code)
            {
                case 0x27: return "图像模式 · 红外";
                case 0x28: return "图像模式 · 红外画中画";
                case 0x29: return "图像模式 · 可见光";
                case 0x30: return "图像模式 · 可见光画中画";
            }

            if (code >= 0x5A && code <= 0x60)
            {
                int ev = (code - 0x5A) - 3;
                return string.Format(CultureInfo.InvariantCulture, "EV · {0:+0.0;-0.0;0.0}", ev);
            }

            switch (code)
            {
                case 0x01: return "方位右转";
                case 0x02: return "方位左转";
                case 0x03: return "俯仰向上";
                case 0x04: return "俯仰向下";
                case 0x05: return "云台停止";
                case 0x06: return "云台回中";
                case 0x07: return "暂停放大/缩小";
                case 0x08: return "缩小 W";
                case 0x09: return "放大 T";
                case 0x0A: return "聚焦停止";
                case 0x0B: return "朝近 −";
                case 0x0C: return "朝远 +";
                case 0x0D: return "一键聚焦";
                case 0x0E: return "拍照";
                case 0x0F: return "停止录像";
                case 0x10: return "开始录像";
                case 0x11: return "拍照模式";
                case 0x12: return "视频模式";
                case 0x13:
                    if (model != null)
                    {
                        ResolutionPreset preset = model.FindResolutionByAck(0x13);
                        if (preset != null)
                        {
                            return "分辨率 · " + preset.Label;
                        }
                    }

                    return "录像分辨率切换";
                case 0x14: return "分辨率 · 3840×2160 30FPS";
                case 0x15: return "分辨率 · 4096×2160 30FPS";
                case 0x16: return "OSD 关闭";
                case 0x17: return "OSD 打开";
                case 0x18: return "经纬度注入";
                case 0x19: return "指定云台角度";
                case 0x1A: return "指定相机变倍";
                case 0x1B: return "HDMI · 1080P30";
                case 0x1C: return "HDMI · 720P60";
                case 0x31: return "调光算法 · 线性";
                case 0x32: return "调光算法 · 直方图";
                case 0x33: return "调光算法 · 混合";
                case 0x34: return "快门补偿";
                case 0x35: return "授时同步";
                case 0x37:
                    return model != null && model.Id == GimbalModelId.TMS7120A ? "去噪关闭" : "测温关闭";
                case 0x38:
                    return model != null && model.Id == GimbalModelId.TMS7120A ? "去噪打开" : "测温打开";
                case 0x39: return "叠加 · 关闭温度";
                case 0x3A: return "叠加 · 打开温度";
                case 0x3B: return "叠加 · 关闭经纬度";
                case 0x3C: return "叠加 · 打开经纬度";
                case 0x43: return "亮度设置";
                case 0x44: return "对比度设置";
                case 0x45: return "场景补偿";
                case 0x46: return "电子放大 · 无放大";
                case 0x47: return "电子放大 · 2×";
                case 0x48: return "电子放大 · 4×";
                case 0x49: return "电子放大 · 8×";
                case 0x50: return "已发送停止校漂";
                case 0x51: return "已发送开始校漂";
                case 0x52: return "正在校漂";
                case 0x53: return "校漂成功";
                case 0x54: return "校漂失败";
                case 0x55: return "校漂被中止";
                case 0x58: return "自动快门关闭";
                case 0x59: return "自动快门打开";
                default:
                    return "厂商保留 / 未定义";
            }
        }
    }
}
