using System;
using System.Collections.Generic;
using System.Linq;

namespace UAVCam.Core
{
    /// <summary>集线盒说明书 / 串口协议中出现的云台型号。</summary>
    public enum GimbalModelId
    {
        GTIR800,
        GTZMHD30X,
        GTZMHD10X,
        GTZMHD35X,
        QYT003,
        TMS7120A
    }

    /// <summary>
    /// 由《集线盒说明书》6.3 节“集线盒串口协议”支持云台号列归纳出的能力位。
    /// 每个功能是否可用严格按协议表逐行判断，而不是按型号系列猜测。
    /// </summary>
    [Flags]
    public enum GimbalCapability
    {
        None = 0,
        PtzMove = 1 << 0,        // 序号 1-6：方向控制 / 停止
        ZoomRate = 1 << 1,       // 序号 8-10：缩小 / 放大 / 暂停
        ZoomSet = 1 << 2,        // 序号 23：指定相机变倍
        ZoomQuery = 1 << 3,      // 序号 24：查询相机变倍
        Focus = 1 << 4,          // 序号 11-14：聚焦停止 / 朝近 / 朝远 / 一键聚焦
        Home = 1 << 5,           // 序号 7：云台回中
        ModeSwitch = 1 << 6,     // 序号 18-19：拍照模式 / 视频模式
        Resolution = 1 << 7,     // 序号 20：录像分辨率切换
        SetAngle = 1 << 8,       // 序号 21：指定云台角度
        QueryAngle = 1 << 9,     // 序号 22：查询云台角度
        HdmiOutput = 1 << 10,    // 序号 25：HDMI 输出设置
        ImageMode = 1 << 11,     // 序号 26：图像模式
        PseudoColor = 1 << 12,   // 序号 27：伪彩切换
        AutoShutter = 1 << 13,   // 序号 28：自动打快门开关
        Agc = 1 << 14,           // 序号 29：调光算法
        ShutterComp = 1 << 15,   // 序号 30：快门补偿
        SceneComp = 1 << 16,     // 序号 31：场景补偿
        TempSwitch = 1 << 17,    // 序号 32：测温总开关
        Overlay = 1 << 18,       // 序号 33：叠加开关
        Brightness = 1 << 19,    // 序号 34：亮度设置
        Contrast = 1 << 20,      // 序号 35：对比度设置
        EZoom = 1 << 21,         // 序号 36：电子放大
        TimeSync = 1 << 22,      // 序号 37：授时
        LatLon = 1 << 23,        // 序号 38：经纬度
        Calibration = 1 << 24,   // 序号 39：云台校漂
        Ev = 1 << 25,            // 序号 40：EV
        NoiseReduction = 1 << 26,// 序号 41：去噪开关
        OsdSwitch = 1 << 27,     // 序号 42：OSD 开关
        LaserRange = 1 << 28     // 序号 46：查询激光测距距离
    }

    /// <summary>某个型号支持的一档录像分辨率。</summary>
    public sealed class ResolutionPreset
    {
        public ResolutionPreset(byte dataHigh, byte ackCode, string label)
        {
            DataHigh = dataHigh;
            AckCode = ackCode;
            Label = label;
        }

        /// <summary>命令 AA 05 08 GG 00 00 00 check 55 中的 GG。</summary>
        public byte DataHigh { get; }

        /// <summary>集线盒反馈 BB 00 00 00 XX 44 中的 XX。</summary>
        public byte AckCode { get; }

        public string Label { get; }
    }

    /// <summary>型号静态信息与能力矩阵。</summary>
    public sealed class GimbalModelInfo
    {
        public GimbalModelInfo(
            GimbalModelId id,
            string name,
            string category,
            string tagline,
            string summary,
            string[] highlights,
            GimbalCapability capabilities,
            double yawMin,
            double yawMax,
            double pitchMin,
            double pitchMax,
            double angleResolutionDeg,
            ResolutionPreset[] resolutions)
        {
            Id = id;
            Name = name;
            Category = category;
            Tagline = tagline;
            Summary = summary;
            Highlights = highlights ?? Array.Empty<string>();
            Capabilities = capabilities;
            YawMin = yawMin;
            YawMax = yawMax;
            PitchMin = pitchMin;
            PitchMax = pitchMax;
            AngleResolutionDeg = angleResolutionDeg;
            Resolutions = resolutions ?? Array.Empty<ResolutionPreset>();
        }

        public GimbalModelId Id { get; }
        public string Name { get; }
        public string Category { get; }
        public string Tagline { get; }
        public string Summary { get; }
        public string[] Highlights { get; }
        public GimbalCapability Capabilities { get; }
        public double YawMin { get; }
        public double YawMax { get; }
        public double PitchMin { get; }
        public double PitchMax { get; }
        public double AngleResolutionDeg { get; }
        public ResolutionPreset[] Resolutions { get; }

        public bool Has(GimbalCapability capability)
        {
            return (Capabilities & capability) == capability;
        }

        /// <summary>光学变倍最小倍率（支持指定变倍的型号均为 1×）。</summary>
        public double ZoomMinX
        {
            get { return 1.0; }
        }

        /// <summary>光学变倍最大倍率：GTZMHD-10X 为 10×，GTZMHD-30X / TMS7120A 为 30×。</summary>
        public double ZoomMaxX
        {
            get { return Id == GimbalModelId.GTZMHD10X ? 10.0 : 30.0; }
        }

        public ResolutionPreset FindResolutionByAck(byte ackCode)
        {
            return Resolutions.FirstOrDefault(r => r.AckCode == ackCode);
        }

        public string AngleRangeText
        {
            get
            {
                return string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "方位 {0:0.#}° ~ {1:0.#}° · 俯仰 {2:0.#}° ~ {3:0.#}° · 步进 {4:0.#}°",
                    YawMin, YawMax, PitchMin, PitchMax, AngleResolutionDeg);
            }
        }

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>
    /// 型号目录。数据来源：资料《集线盒说明书.pdf》第 13-25 页（6.3 集线盒串口协议）。
    /// 说明：说明书 1.1 节列出 5 个支持型号，6.3 节支持表及“ALL”说明还包含 GTZMHD-35X，故一并纳入。
    /// </summary>
    public static class GimbalModelCatalog
    {
        private static readonly GimbalModelInfo[] Models =
        {
            new GimbalModelInfo(
                GimbalModelId.GTIR800,
                "GTIR800",
                "红外相机云台",
                "红外热成像 · 固定视场",
                "红外相机云台。支持红外 / 红外画中画 / 可见光 / 可见光画中画四种图像模式，10 种伪彩、自动快门、测温开关、叠加信息、调光算法、亮度对比度、电子放大与对焦；不支持变焦、模式切换与分辨率切换。",
                new[] { "红外/可见光", "10 种伪彩", "测温/调光", "角度 1°" },
                GimbalCapability.PtzMove | GimbalCapability.Home | GimbalCapability.Focus |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle |
                GimbalCapability.ImageMode | GimbalCapability.PseudoColor |
                GimbalCapability.AutoShutter | GimbalCapability.Agc | GimbalCapability.ShutterComp |
                GimbalCapability.SceneComp | GimbalCapability.TempSwitch | GimbalCapability.Overlay |
                GimbalCapability.Brightness | GimbalCapability.Contrast | GimbalCapability.EZoom |
                GimbalCapability.TimeSync | GimbalCapability.LatLon | GimbalCapability.Calibration,
                -180, 180, -90, 30, 1.0, null),

            new GimbalModelInfo(
                GimbalModelId.GTZMHD30X,
                "GTZMHD-30X",
                "可见光相机云台",
                "30× 光学变焦 · 4K",
                "可见光变焦云台。支持 30× 速率变焦与 1×–30× 指定变倍、自动/手动对焦、1080P60 / 4K30 分辨率切换、HDMI 输出、OSD 开关、拍照/视频模式与 0.1° 角度控制。",
                new[] { "30× 变焦", "4K30 / 1080P60", "HDMI 输出", "0.1° 角度" },
                GimbalCapability.PtzMove | GimbalCapability.Home |
                GimbalCapability.ZoomRate | GimbalCapability.ZoomSet | GimbalCapability.ZoomQuery |
                GimbalCapability.Focus | GimbalCapability.ModeSwitch | GimbalCapability.Resolution |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle | GimbalCapability.HdmiOutput |
                GimbalCapability.OsdSwitch | GimbalCapability.TimeSync | GimbalCapability.LatLon |
                GimbalCapability.Calibration,
                -270, 270, -90, 30, 0.1,
                new[]
                {
                    new ResolutionPreset(0x00, 0x13, "1920×1080 60FPS"),
                    new ResolutionPreset(0x01, 0x14, "3840×2160 30FPS"),
                    new ResolutionPreset(0x02, 0x15, "4096×2160 30FPS")
                }),

            new GimbalModelInfo(
                GimbalModelId.GTZMHD10X,
                "GTZMHD-10X",
                "可见光相机云台",
                "10× 光学变焦 · 自动对焦",
                "可见光变焦云台。支持 10× 速率变焦、指定变倍与倍率查询（0x000A 即 10 倍）、自动/手动对焦、1080P30 录像分辨率、EV 曝光补偿（-3.0 ~ +3.0）、经纬度注入与拍照/视频模式。",
                new[] { "10× 变焦", "倍率查询", "EV 曝光", "0.1° 角度" },
                GimbalCapability.PtzMove | GimbalCapability.Home |
                GimbalCapability.ZoomRate | GimbalCapability.ZoomSet | GimbalCapability.ZoomQuery |
                GimbalCapability.Focus | GimbalCapability.ModeSwitch | GimbalCapability.Resolution |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle | GimbalCapability.TimeSync |
                GimbalCapability.LatLon | GimbalCapability.Calibration | GimbalCapability.Ev,
                -25, 25, -90, 20, 0.1,
                new[]
                {
                    new ResolutionPreset(0x00, 0x13, "1920×1080 30FPS")
                }),

            new GimbalModelInfo(
                GimbalModelId.GTZMHD35X,
                "GTZMHD-35X",
                "可见光相机云台",
                "35× 光学变焦 · 1080P60",
                "可见光变焦云台。依据集线盒串口协议支持表，支持 35× 速率变焦、对焦控制、拍照/视频模式、1080P60 分辨率与 0.1° 角度控制；不支持指定变倍、倍率查询、HDMI、EV 与经纬度。",
                new[] { "35× 变焦", "1080P60", "对焦控制", "0.1° 角度" },
                GimbalCapability.PtzMove | GimbalCapability.Home |
                GimbalCapability.ZoomRate | GimbalCapability.Focus |
                GimbalCapability.ModeSwitch | GimbalCapability.Resolution |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle |
                GimbalCapability.TimeSync | GimbalCapability.Calibration,
                -270, 270, -90, 30, 0.1,
                new[]
                {
                    new ResolutionPreset(0x00, 0x13, "1920×1080 60FPS")
                }),

            new GimbalModelInfo(
                GimbalModelId.QYT003,
                "QYT003",
                "4K 相机云台",
                "4K 录制 · 拍照/录像",
                "4K 相机云台。支持 1080P60 / 3840×2160 30FPS / 4096×2160 24FPS / 4096×2160 30FPS 四档分辨率、拍照与视频模式切换、拍照/录像控制、1° 步进角度控制与校漂；不支持变焦、对焦、EV 与经纬度。",
                new[] { "4K 录制", "四档分辨率", "1° 角度", "拍照/录像" },
                GimbalCapability.PtzMove | GimbalCapability.Home |
                GimbalCapability.ModeSwitch | GimbalCapability.Resolution |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle |
                GimbalCapability.TimeSync | GimbalCapability.Calibration,
                -30, 30, -90, 20, 1.0,
                new[]
                {
                    new ResolutionPreset(0x01, 0x1E, "1920×1080 60FPS"),
                    new ResolutionPreset(0x03, 0x20, "3840×2160 30FPS"),
                    new ResolutionPreset(0x04, 0x21, "4096×2160 24FPS"),
                    new ResolutionPreset(0x05, 0x22, "4096×2160 30FPS")
                }),

            new GimbalModelInfo(
                GimbalModelId.TMS7120A,
                "TMS7120A",
                "三光吊舱",
                "红外 + 可见光 + 激光测距",
                "三光吊舱。支持三光图像与画中画切换、10 种伪彩、30× 变倍控制与指定变倍、对焦、调光算法、亮度/对比度、电子放大、EV 曝光、去噪开关、校漂与激光测距查询；不支持模式切换、分辨率切换与倍率查询。",
                new[] { "三光切换", "30× 变倍", "激光测距", "EV / 去噪" },
                GimbalCapability.PtzMove | GimbalCapability.Home |
                GimbalCapability.ZoomRate | GimbalCapability.ZoomSet |
                GimbalCapability.Focus | GimbalCapability.ModeSwitch |
                GimbalCapability.SetAngle | GimbalCapability.QueryAngle |
                GimbalCapability.ImageMode | GimbalCapability.PseudoColor |
                GimbalCapability.Agc | GimbalCapability.ShutterComp |
                GimbalCapability.SceneComp | GimbalCapability.Overlay |
                GimbalCapability.Brightness | GimbalCapability.Contrast |
                GimbalCapability.EZoom | GimbalCapability.TimeSync |
                GimbalCapability.Calibration | GimbalCapability.Ev |
                GimbalCapability.NoiseReduction | GimbalCapability.LaserRange,
                -300, 300, -90, 30, 1.0, null)
        };

        public static IReadOnlyList<GimbalModelInfo> All
        {
            get { return Models; }
        }

        public static GimbalModelInfo Get(GimbalModelId id)
        {
            foreach (var model in Models)
            {
                if (model.Id == id)
                {
                    return model;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(id));
        }
    }
}
