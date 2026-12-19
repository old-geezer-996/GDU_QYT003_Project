using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UAVCam.Core;
using UAVCam.Protocol;

namespace UAVCam.ProtocolTests
{
    /// <summary>
    /// 零依赖协议自检程序：逐条比对《集线盒说明书》6.3 节的示例报文。
    /// 运行：tests\ProtocolTests\bin\Debug\net472\UAVCam.ProtocolTests.exe
    /// </summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("UAVCam 串口协议自检");
            Console.WriteLine("====================");

            Run("方向控制示例帧", TestMoveFrames);
            Run("基础动作指令帧", TestBasicCommands);
            Run("镜头与拍摄指令帧", TestLensAndCaptureCommands);
            Run("分辨率与角度指令帧", TestResolutionAndAngleCommands);
            Run("变倍与对焦指令帧", TestZoomAndFocusCommands);
            Run("红外/可见光功能指令帧", TestThermalCommands);
            Run("校漂、EV、OSD 与辅助指令帧", TestAuxCommands);
            Run("授时与经纬度长帧", TestTimeAndLatLon);
            Run("型号能力矩阵", TestCapabilityMatrix);
            Run("反馈帧解析与粘包拆包", TestFeedbackParsing);
            Run("反馈帧抗噪与边界", TestFeedbackRobustness);
            Run("反馈文本目录", TestFeedbackCatalog);
            Run("串口线路诊断（反相回波）", TestLineDiagnostics);

            Console.WriteLine();
            Console.WriteLine("通过 {0} 项，失败 {1} 项", _passed, _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            int beforeFailed = _failed;
            try
            {
                test();
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [异常] {0}: {1}", name, ex.Message);
            }

            Console.WriteLine("{0} {1}", _failed == beforeFailed ? "[PASS]" : "[FAIL]", name);
        }

        private static void AssertHex(string expected, byte[] actual, string context)
        {
            string actualHex = HexUtil.ToHex(actual);
            if (!string.Equals(expected, actualHex, StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception(string.Format("{0}: 期望 [{1}]，实际 [{2}]", context, expected, actualHex));
            }

            _passed++;
        }

        private static void AssertTrue(bool condition, string context)
        {
            if (!condition)
            {
                throw new Exception(context);
            }

            _passed++;
        }

        private static void AssertEqual<T>(T expected, T actual, string context)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(string.Format("{0}: 期望 [{1}]，实际 [{2}]", context, expected, actual));
            }

            _passed++;
        }

        private static byte[] Hex(string text)
        {
            byte[] bytes;
            string error;
            if (!HexUtil.TryParse(text, out bytes, out error))
            {
                throw new Exception("测试数据非法: " + text + " " + error);
            }

            return bytes;
        }

        private static void TestMoveFrames()
        {
            AssertHex("AA 05 01 00 80 00 00 81 55", GimbalCommands.Move(1, 0, 1.0), "方位右转");
            AssertHex("AA 05 01 FF 80 00 00 7E 55", GimbalCommands.Move(-1, 0, 1.0), "方位左转");
            AssertHex("AA 05 01 80 00 00 00 81 55", GimbalCommands.Move(0, 1, 1.0), "俯仰向上");
            AssertHex("AA 05 01 80 FF 00 00 7E 55", GimbalCommands.Move(0, -1, 1.0), "俯仰向下");
            AssertHex("AA 05 01 80 80 00 00 01 55", GimbalCommands.Stop(), "云台停止");
            AssertHex("AA 05 01 40 40 00 00 01 55", GimbalCommands.Move(1, 1, 0.5), "右上对角线半速");
            AssertEqual((byte)128, GimbalCommands.AxisValue(0, 0.3), "停止轴值");
            AssertEqual((byte)64, GimbalCommands.AxisValue(1, 0.5), "右半速轴值");
            AssertEqual((byte)0, GimbalCommands.AxisValue(1, 5.0), "速度上限钳制");
        }

        private static void TestBasicCommands()
        {
            AssertHex("AA 05 02 01 00 00 00 03 55", GimbalCommands.Home(), "云台回中");
            AssertHex("AA 05 05 01 00 00 00 04 55", GimbalCommands.TakePhoto(), "拍照");
            AssertHex("AA 05 06 00 00 00 00 06 55", GimbalCommands.Record(false), "停止录像");
            AssertHex("AA 05 06 01 00 00 00 07 55", GimbalCommands.Record(true), "开始录像");
            AssertHex("AA 05 07 00 00 00 00 07 55", GimbalCommands.SetCameraMode(CameraMode.Photo), "拍照模式");
            AssertHex("AA 05 07 01 00 00 00 06 55", GimbalCommands.SetCameraMode(CameraMode.Video), "视频模式");
        }

        private static void TestLensAndCaptureCommands()
        {
            AssertHex("AA 05 03 00 00 00 00 03 55", GimbalCommands.Zoom(ZoomAction.Stop), "暂停放大/缩小");
            AssertHex("AA 05 03 01 00 00 00 02 55", GimbalCommands.Zoom(ZoomAction.Out), "缩小 W");
            AssertHex("AA 05 03 02 00 00 00 01 55", GimbalCommands.Zoom(ZoomAction.In), "放大 T");
            AssertHex("AA 05 04 00 00 00 00 04 55", GimbalCommands.Focus(FocusAction.Stop), "聚焦停止");
            AssertHex("AA 05 04 01 00 00 00 05 55", GimbalCommands.Focus(FocusAction.Near), "朝近 -");
            AssertHex("AA 05 04 02 00 00 00 06 55", GimbalCommands.Focus(FocusAction.Far), "朝远 +");
            AssertHex("AA 05 04 03 00 00 00 07 55", GimbalCommands.Focus(FocusAction.OneKey), "一键聚焦");
        }

        private static void TestResolutionAndAngleCommands()
        {
            AssertHex("AA 05 08 00 00 00 00 08 55", GimbalCommands.Resolution(0x00), "分辨率代码 00");
            AssertHex("AA 05 08 01 00 00 00 09 55", GimbalCommands.Resolution(0x01), "分辨率代码 01");
            AssertHex("AA 05 08 02 00 00 00 0A 55", GimbalCommands.Resolution(0x02), "分辨率代码 02");
            AssertHex("AA 05 08 03 00 00 00 0B 55", GimbalCommands.Resolution(0x03), "分辨率代码 03");
            AssertHex("AA 05 08 04 00 00 00 0C 55", GimbalCommands.Resolution(0x04), "分辨率代码 04");
            AssertHex("AA 05 08 05 00 00 00 0D 55", GimbalCommands.Resolution(0x05), "分辨率代码 05");

            AssertHex("AA 05 0B 00 00 00 00 0B 55", GimbalCommands.QueryAngle(), "查询云台角度");

            // 说明书示例：GTZMHD-30X，方位 90°（×10 = 0x0384），俯仰 0°
            AssertHex("AA 05 0A 03 84 00 00 8D 55", GimbalCommands.SetAngleRaw(0x0384, 0), "30X 方位 90°");
            // 说明书示例：GTZMHD-30X，方位 180°（×10 = 0x0708）
            AssertHex("AA 05 0A 07 08 00 00 05 55", GimbalCommands.SetAngleRaw(0x0708, 0), "30X 方位 180°");
            // 说明书示例：GTZMHD-30X，俯仰 15°（×10 = 0x0096）
            AssertHex("AA 05 0A 00 00 00 96 9C 55", GimbalCommands.SetAngleRaw(0x0000, 0x0096), "30X 俯仰 15°");
            // 说明书示例：4K 云台（QYT003），方位、俯仰各 10°（×1 = 0x000A）
            AssertHex("AA 05 0A 00 0A 00 0A 0A 55", GimbalCommands.SetAngleRaw(10, 10), "QYT003 10°/10°");
            // 说明书示例：方位 -90°（×1 = 0xFFA6），俯仰 20°（0x0014）
            AssertHex("AA 05 0A FF A6 00 14 47 55", GimbalCommands.SetAngleRaw(unchecked((short)0xFFA6), 20), "QYT003 -90°/20°");

            byte[] frame;
            string error;
            var m30 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD30X);
            AssertTrue(GimbalCommands.TrySetAngle(m30, 90, 15, out frame, out error), "30X 合法角度应通过");
            AssertHex("AA 05 0A 03 84 00 96 1B 55", frame, "30X 90°/15° 换算");

            var qyt = GimbalModelCatalog.Get(GimbalModelId.QYT003);
            AssertTrue(GimbalCommands.TrySetAngle(qyt, -30, 20, out frame, out error), "QYT003 合法角度应通过");
            AssertHex("AA 05 0A FF E2 00 14 03 55", frame, "QYT003 -30°/20° 换算");
            // 说明书第 24 页示例给出方位 -90° 的帧，但第 23 页可控范围表规定 QYT003 方位仅 ±30°；
            // 软件按范围表做安全限位，拒绝越界设定，原始帧构造仍由 SetAngleRaw 用例覆盖。
            AssertTrue(!GimbalCommands.TrySetAngle(qyt, -90, 20, out frame, out error), "QYT003 方位 -90° 超出 ±30° 应越界");
            AssertTrue(error.Contains("方位角"), "越界错误应指明方位角");
            AssertTrue(!GimbalCommands.TrySetAngle(qyt, 31, 0, out frame, out error), "QYT003 方位 31° 应越界");
            AssertTrue(error.Contains("方位角"), "越界错误应指明方位角");
            AssertTrue(!GimbalCommands.TrySetAngle(m30, 0, -91, out frame, out error), "30X 俯仰 -91° 应越界");

            var ir = GimbalModelCatalog.Get(GimbalModelId.GTIR800);
            AssertTrue(GimbalCommands.TrySetAngle(ir, -46, 30, out frame, out error), "GTIR800 边界角度应通过");
            AssertHex("AA 05 0A FF D2 00 1E 39 55", frame, "GTIR800 -46°/30°");
        }

        private static void TestZoomAndFocusCommands()
        {
            var m30 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD30X);
            var m10 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD10X);
            var qyt = GimbalModelCatalog.Get(GimbalModelId.QYT003);
            var tms = GimbalModelCatalog.Get(GimbalModelId.TMS7120A);
            byte[] frame;
            string error;

            AssertHex("AA 05 0D 00 00 00 00 0D 55", GimbalCommands.QueryZoom(), "查询相机变倍");
            AssertHex("AA 05 0C 00 32 00 00 3E 55", GimbalCommands.SetZoomRaw(10 * 5), "指定 10 倍");
            AssertHex("AA 05 0C 00 4B 00 00 47 55", GimbalCommands.SetZoomRaw(15 * 5), "指定 15 倍");

            AssertTrue(GimbalCommands.TrySetZoom(m30, 10, out frame, out error), "30X 10× 应通过");
            AssertHex("AA 05 0C 00 32 00 00 3E 55", frame, "30X 10×");
            AssertTrue(GimbalCommands.TrySetZoom(m10, 10, out frame, out error), "10X 10× 应通过");
            AssertHex("AA 05 0C 00 32 00 00 3E 55", frame, "10X 10×");
            AssertTrue(!GimbalCommands.TrySetZoom(m10, 10.2, out frame, out error), "10X 超过 10× 应拒绝");
            AssertTrue(error.Contains("1.0×–10.0×"), "10X 超限提示应标明 10× 上限");
            AssertTrue(GimbalCommands.TrySetZoom(m10, 5, out frame, out error), "10X 5× 应通过");
            AssertHex("AA 05 0C 00 19 00 00 15 55", frame, "10X 5×");
            AssertTrue(GimbalCommands.TrySetZoom(m30, 30, out frame, out error), "30X 30× 应通过");
            AssertHex("AA 05 0C 00 96 00 00 9A 55", frame, "30X 30× 上限");
            AssertTrue(GimbalCommands.TrySetZoom(tms, 30, out frame, out error), "TMS7120A 30× 应通过");
            AssertTrue(!GimbalCommands.TrySetZoom(tms, 30.4, out frame, out error), "TMS7120A 超过 30× 应拒绝");
            AssertTrue(!GimbalCommands.TrySetZoom(m30, 30.2, out frame, out error), "超过 30× 应拒绝");
            AssertTrue(!GimbalCommands.TrySetZoom(m30, 0.8, out frame, out error), "低于 1× 应拒绝");
            AssertTrue(!GimbalCommands.TrySetZoom(qyt, 10, out frame, out error), "QYT003 不支持指定变倍");
            AssertTrue(error.Contains("不支持"), "不支持型号应给出原因");
        }

        private static void TestThermalCommands()
        {
            byte[] expectedPseudo =
            {
                0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19
            };
            string[] expectedHex =
            {
                "AA 05 10 00 00 00 00 10 55", "AA 05 10 01 00 00 00 11 55",
                "AA 05 10 02 00 00 00 12 55", "AA 05 10 03 00 00 00 13 55",
                "AA 05 10 04 00 00 00 14 55", "AA 05 10 05 00 00 00 15 55",
                "AA 05 10 06 00 00 00 16 55", "AA 05 10 07 00 00 00 17 55",
                "AA 05 10 08 00 00 00 18 55", "AA 05 10 09 00 00 00 19 55"
            };
            for (int i = 0; i < expectedPseudo.Length; i++)
            {
                AssertHex(expectedHex[i], GimbalCommands.PseudoColor((byte)i), "伪彩 " + i);
            }

            AssertHex("AA 05 11 00 00 00 00 11 55", GimbalCommands.ImageMode(ImageSourceMode.Thermal), "图像模式 红外");
            AssertHex("AA 05 11 01 00 00 00 10 55", GimbalCommands.ImageMode(ImageSourceMode.ThermalPip), "图像模式 红外画中画");
            AssertHex("AA 05 11 02 00 00 00 13 55", GimbalCommands.ImageMode(ImageSourceMode.Visible), "图像模式 可见光");
            AssertHex("AA 05 11 03 00 00 00 12 55", GimbalCommands.ImageMode(ImageSourceMode.VisiblePip), "图像模式 可见光画中画");

            AssertHex("AA 05 20 01 00 00 00 21 55", GimbalCommands.AutoShutter(true), "自动快门开");
            AssertHex("AA 05 20 00 00 00 00 20 55", GimbalCommands.AutoShutter(false), "自动快门关");
            AssertHex("AA 05 12 00 00 00 00 12 55", GimbalCommands.Agc(AgcMode.Linear), "调光 线性");
            AssertHex("AA 05 12 01 00 00 00 13 55", GimbalCommands.Agc(AgcMode.Histogram), "调光 直方图");
            AssertHex("AA 05 12 02 00 00 00 10 55", GimbalCommands.Agc(AgcMode.Hybrid), "调光 混合");
            AssertHex("AA 05 13 00 00 00 00 13 55", GimbalCommands.ShutterCompensation(), "快门补偿");
            AssertHex("AA 05 18 00 00 00 00 18 55", GimbalCommands.SceneCompensation(), "场景补偿");
            AssertHex("AA 05 14 00 00 00 00 14 55", GimbalCommands.TemperatureSwitch(false), "测温关");
            AssertHex("AA 05 14 01 00 00 00 15 55", GimbalCommands.TemperatureSwitch(true), "测温开");
            AssertHex("AA 05 14 00 00 00 00 14 55", GimbalCommands.NoiseReduction(false), "去噪关");
            AssertHex("AA 05 14 01 00 00 00 15 55", GimbalCommands.NoiseReduction(true), "去噪开");
            AssertHex("AA 05 15 00 00 00 00 15 55", GimbalCommands.Overlay(OverlayMode.OffTemperature), "叠加 关闭温度");
            AssertHex("AA 05 15 01 00 00 00 14 55", GimbalCommands.Overlay(OverlayMode.OnTemperature), "叠加 打开温度");
            AssertHex("AA 05 15 02 00 00 00 17 55", GimbalCommands.Overlay(OverlayMode.OffLatLon), "叠加 关闭经纬度");
            AssertHex("AA 05 15 03 00 00 00 16 55", GimbalCommands.Overlay(OverlayMode.OnLatLon), "叠加 打开经纬度");
            AssertHex("AA 05 16 32 00 00 00 24 55", GimbalCommands.Brightness(50), "亮度 50");
            AssertHex("AA 05 17 32 00 00 00 25 55", GimbalCommands.Contrast(50), "对比度 50");
            AssertHex("AA 05 19 00 00 00 00 19 55", GimbalCommands.ElectronicZoom(0), "电子放大 无");
            AssertHex("AA 05 19 01 00 00 00 18 55", GimbalCommands.ElectronicZoom(1), "电子放大 2×");
            AssertHex("AA 05 19 02 00 00 00 1B 55", GimbalCommands.ElectronicZoom(2), "电子放大 4×");
            AssertHex("AA 05 19 03 00 00 00 1A 55", GimbalCommands.ElectronicZoom(3), "电子放大 8×");
        }

        private static void TestAuxCommands()
        {
            AssertHex("AA 05 0F 00 00 00 00 0F 55", GimbalCommands.Hdmi(HdmiOutputMode.P1080P30), "HDMI 1080P30");
            AssertHex("AA 05 0F 01 00 00 00 0E 55", GimbalCommands.Hdmi(HdmiOutputMode.P720P60), "HDMI 720P60");
            AssertHex("AA 05 09 01 00 00 00 08 55", GimbalCommands.OsdSwitch(true), "OSD 开");
            AssertHex("AA 05 09 00 00 00 00 09 55", GimbalCommands.OsdSwitch(false), "OSD 关");
            AssertHex("AA 05 24 00 00 00 00 24 55", GimbalCommands.LaserRangeQuery(), "查询激光测距");

            AssertHex("AA 05 DD 00 00 00 00 DD 55", GimbalCommands.CalibrationStop(), "停止校漂");
            AssertHex("AA 05 DD 01 00 00 00 DC 55", GimbalCommands.CalibrationStart(), "开始校漂");

            string[] evHex =
            {
                "AA 05 21 00 00 00 00 21 55", "AA 05 21 01 00 00 00 20 55",
                "AA 05 21 02 00 00 00 23 55", "AA 05 21 03 00 00 00 22 55",
                "AA 05 21 04 00 00 00 25 55", "AA 05 21 05 00 00 00 24 55",
                "AA 05 21 06 00 00 00 27 55"
            };
            for (int i = 0; i < evHex.Length; i++)
            {
                AssertHex(evHex[i], GimbalCommands.Ev((byte)i), "EV 档位 " + i);
            }
        }

        private static void TestTimeAndLatLon()
        {
            var time = new DateTime(2016, 10, 1, 12, 13, 14);
            AssertHex("AA 07 EF 10 0A 01 0C 0D 0E FB 55", GimbalCommands.TimeSync(time), "说明书授时示例");

            // 测试帧：经度 10°、纬度 10°、高度 1.0 m（×10 = 0x000A）
            double lon = 10.0, lat = 10.0, alt = 1.0;
            int lonRaw = (int)Math.Round(lon * 1e7, MidpointRounding.AwayFromZero); // 0x00989680
            int latRaw = (int)Math.Round(lat * 1e7, MidpointRounding.AwayFromZero);
            var payload = new List<byte>();
            payload.AddRange(BitConverter.GetBytes(lonRaw));
            payload.AddRange(BitConverter.GetBytes(latRaw));
            payload.AddRange(BitConverter.GetBytes((ushort)10));
            string expectedPayloadHex = HexUtil.ToHex(payload.ToArray());
            AssertTrue(expectedPayloadHex.StartsWith("00 E1 F5 05 00 E1 F5 05 0A 00"), "经纬度应为小端序");
            byte[] frame = GimbalCommands.LatLon(lon, lat, alt);
            AssertEqual(15, frame.Length, "经纬度帧长度");
            AssertEqual((byte)0xAA, frame[0], "经纬度帧头");
            AssertEqual((byte)0x0B, frame[1], "经纬度长度字节");
            AssertEqual((byte)0xF0, frame[2], "经纬度命令字");
            AssertEqual(HexUtil.ToHex(payload.ToArray()), HexUtil.ToHex(frame, 3, 10), "经纬度载荷");
            AssertEqual((byte)0x55, frame[14], "经纬度帧尾");
            byte check = 0;
            for (int i = 2; i <= 12; i++)
            {
                check ^= frame[i];
            }

            AssertEqual(check, frame[13], "经纬度校验");
        }

        private static void TestCapabilityMatrix()
        {
            var all = GimbalModelCatalog.All;
            AssertEqual(6, all.Count, "型号数量");

            var m10 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD10X);
            var m30 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD30X);
            var m35 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD35X);
            var ir = GimbalModelCatalog.Get(GimbalModelId.GTIR800);
            var qyt = GimbalModelCatalog.Get(GimbalModelId.QYT003);
            var tms = GimbalModelCatalog.Get(GimbalModelId.TMS7120A);

            foreach (var model in all)
            {
                AssertTrue(model.Has(GimbalCapability.PtzMove), model.Name + " 应支持方向控制");
                AssertTrue(model.Has(GimbalCapability.Home), model.Name + " 应支持回中");
                AssertTrue(model.Has(GimbalCapability.QueryAngle), model.Name + " 应支持查询角度");
                AssertTrue(model.Has(GimbalCapability.Calibration), model.Name + " 应支持校漂");
                AssertTrue(model.Has(GimbalCapability.TimeSync), model.Name + " 应支持授时");
            }

            AssertTrue(ir.Has(GimbalCapability.PseudoColor) && ir.Has(GimbalCapability.AutoShutter), "GTIR800 红外能力");
            AssertTrue(!ir.Has(GimbalCapability.ZoomRate) && !ir.Has(GimbalCapability.ModeSwitch), "GTIR800 不支持变焦/模式");
            AssertTrue(!ir.Has(GimbalCapability.Ev), "GTIR800 不支持 EV");

            AssertTrue(m30.Has(GimbalCapability.ZoomSet) && m30.Has(GimbalCapability.ZoomQuery), "30X 变倍设定/查询");
            AssertTrue(m30.Has(GimbalCapability.HdmiOutput) && m30.Has(GimbalCapability.OsdSwitch), "30X HDMI/OSD");
            AssertTrue(!m30.Has(GimbalCapability.Ev) && !m30.Has(GimbalCapability.ImageMode), "30X 不支持 EV/红外图像模式");
            AssertEqual(3, m30.Resolutions.Length, "30X 分辨率档数");

            AssertTrue(m10.Has(GimbalCapability.Ev) && m10.Has(GimbalCapability.ZoomQuery), "10X EV/倍率查询");
            AssertTrue(!m10.Has(GimbalCapability.HdmiOutput) && !m10.Has(GimbalCapability.OsdSwitch), "10X 不支持 HDMI/OSD");
            AssertEqual("1920×1080 30FPS", m10.Resolutions.Single().Label, "10X 分辨率");

            AssertTrue(m35.Has(GimbalCapability.ZoomRate) && m35.Has(GimbalCapability.Focus), "35X 变焦/对焦");
            AssertTrue(!m35.Has(GimbalCapability.ZoomSet) && !m35.Has(GimbalCapability.ZoomQuery), "35X 不支持指定变倍/查询");
            AssertTrue(!m35.Has(GimbalCapability.LatLon) && !m35.Has(GimbalCapability.Ev), "35X 不支持经纬度/EV");
            AssertEqual("1920×1080 60FPS", m35.Resolutions.Single().Label, "35X 分辨率");

            AssertTrue(qyt.Has(GimbalCapability.ModeSwitch) && qyt.Has(GimbalCapability.Resolution), "QYT003 模式/分辨率");
            AssertTrue(!qyt.Has(GimbalCapability.ZoomRate) && !qyt.Has(GimbalCapability.Focus), "QYT003 不支持变焦/对焦");
            AssertEqual(4, qyt.Resolutions.Length, "QYT003 分辨率档数");
            AssertEqual((byte)0x1E, qyt.Resolutions[0].AckCode, "QYT003 1080P60 ACK");

            AssertTrue(tms.Has(GimbalCapability.LaserRange) && tms.Has(GimbalCapability.Ev), "TMS7120A 测距/EV");
            AssertTrue(tms.Has(GimbalCapability.NoiseReduction) && tms.Has(GimbalCapability.ZoomSet), "TMS7120A 去噪/变倍设定");
            AssertTrue(!tms.Has(GimbalCapability.ZoomQuery) && !tms.Has(GimbalCapability.Resolution), "TMS7120A 不支持倍率查询/分辨率");
            AssertTrue(!tms.Has(GimbalCapability.TempSwitch) && !tms.Has(GimbalCapability.LatLon), "TMS7120A 不支持测温开关/经纬度");
        }

        private static void TestFeedbackParsing()
        {
            var parser = new FeedbackParser();

            var boot = parser.Push(Hex("BB EE 01 12 34 44"), 0, 6);
            AssertEqual(1, boot.Count, "握手帧数量");
            AssertEqual(FeedbackKind.Boot, boot[0].Kind, "握手帧类型");
            AssertEqual((byte)1, boot[0].BootMode, "串口模式");
            AssertEqual((byte)0x12, boot[0].GimbalVersion, "云台版本");
            AssertEqual((byte)0x34, boot[0].HubVersion, "集线盒版本");

            var ack = parser.Push(Hex("BB 00 00 00 0E 44"), 0, 6);
            AssertEqual(FeedbackKind.Ack, ack[0].Kind, "ACK 类型");
            AssertEqual((byte)0x0E, ack[0].AckCode, "拍照 ACK");

            var invalid = parser.Push(Hex("BB FF FF FF FF 44"), 0, 6);
            AssertEqual(FeedbackKind.InvalidCommand, invalid[0].Kind, "无效指令类型");

            // 说明书示例：BB 03 84 01 C2 44 = 方位 9.0°，俯仰 4.5°
            var angleBb = parser.Push(Hex("BB 03 84 01 C2 44"), 0, 6);
            AssertEqual(FeedbackKind.Angle, angleBb[0].Kind, "BB 头角度帧");
            AssertEqual(9.0, angleBb[0].YawDeg, "方位 9.0°");
            AssertEqual(4.5, angleBb[0].PitchDeg, "俯仰 4.5°");

            // 协议表头：55 GG HH II JJ 44；负角度用有符号 16 位补码
            var angle55 = parser.Push(Hex("55 FF EC 00 00 44"), 0, 6);
            AssertEqual(FeedbackKind.Angle, angle55[0].Kind, "55 头角度帧");
            AssertEqual(-0.2, Math.Round(angle55[0].YawDeg, 3), "方位 -0.20°");
            AssertEqual(0.0, angle55[0].PitchDeg, "俯仰 0°");

            var zoom = parser.Push(Hex("EE 00 32 00 00 44"), 0, 6);
            AssertEqual(FeedbackKind.Zoom, zoom[0].Kind, "变倍帧");
            AssertEqual(50, zoom[0].RawValue, "变倍原始值 50");
            AssertEqual(10.0, zoom[0].ZoomFactor, "30X 倍率 10×");

            var laser = parser.Push(Hex("EE 00 7B 00 03 44"), 0, 6);
            AssertEqual(FeedbackKind.LaserDistance, laser[0].Kind, "激光测距帧");
            AssertEqual(12.3, laser[0].LaserDistanceMeters, "激光测距 12.3m");

            // 粘包 + 拆包：把 3 帧拼在一起按不规则片段喂入
            byte[] stream = Hex("BB 00 00 00 0E 44 55 03 84 01 C2 44 EE 00 32 00 00 44");
            var p2 = new FeedbackParser();
            var got = new List<FeedbackFrame>();
            int[] cuts = { 2, 3, 1, 5, 2, 1, 2 };
            int offset = 0;
            foreach (int cut in cuts)
            {
                got.AddRange(p2.Push(stream, offset, Math.Min(cut, stream.Length - offset)));
                offset += cut;
            }

            if (offset < stream.Length)
            {
                got.AddRange(p2.Push(stream, offset, stream.Length - offset));
            }

            AssertEqual(3, got.Count, "粘包拆包帧数");
            AssertEqual(FeedbackKind.Ack, got[0].Kind, "第 1 帧 ACK");
            AssertEqual(FeedbackKind.Angle, got[1].Kind, "第 2 帧角度");
            AssertEqual(FeedbackKind.Zoom, got[2].Kind, "第 3 帧变倍");
            AssertEqual(0, p2.BufferedCount, "解析后缓冲清空");
        }

        private static void TestFeedbackRobustness()
        {
            var parser = new FeedbackParser();
            // 前导噪声 + 真实 ACK + 干扰 + 真实角度帧
            byte[] noisy = Hex("00 12 7F 33 66 77 88 99 BB 00 00 00 10 44 AA 00 11 22 55 03 E8 FF 9C 44");
            var frames = parser.Push(noisy, 0, noisy.Length);
            AssertEqual(2, frames.Count, "抗噪后有效帧数");
            AssertEqual(FeedbackKind.Ack, frames[0].Kind, "第 1 个有效帧为 ACK");
            AssertEqual((byte)0x10, frames[0].AckCode, "开始录像 ACK");
            AssertEqual(FeedbackKind.Angle, frames[1].Kind, "第 2 个有效帧为角度");
            AssertEqual(10.0, frames[1].YawDeg, "方位 10.0°");
            AssertEqual(-1.0, frames[1].PitchDeg, "俯仰 -1.0°");
            AssertTrue(parser.DiscardedBytes > 0, "应统计丢弃字节");

            // 单个字节逐字节输入
            var p2 = new FeedbackParser();
            byte[] one = Hex("BB 00 00 00 05 44");
            int total = 0;
            for (int i = 0; i < one.Length; i++)
            {
                total += p2.Push(one, i, 1).Count;
            }

            AssertEqual(1, total, "逐字节输入应解析出 1 帧");

            // 角度的 0xBB 头与 -46.08°（原始值 0xEE00）冲突按握手处理，此处验证普通负角度 0xBB 头
            var p3 = new FeedbackParser();
            var neg = p3.Push(Hex("BB FF 9C 00 64 44"), 0, 6);
            AssertEqual(FeedbackKind.Angle, neg[0].Kind, "BB 头负角度");
            AssertEqual(-1.0, neg[0].YawDeg, "BB 头方位 -1.0°");
            AssertEqual(1.0, neg[0].PitchDeg, "BB 头俯仰 1.0°");

            // 丢弃字节采集：实测状态 A（RS485 接错）时收到的乱码块应整块无法解析并上报
            var p4 = new FeedbackParser();
            var discarded = new List<byte>();
            byte[] junk = Hex("95 5F EF FF FF FF E9 55 A8 F9 5A FE EE 00");
            var none = p4.Push(junk, 0, junk.Length, discarded);
            AssertEqual(0, none.Count, "乱码块不应解析出帧");
            AssertHex("95 5F EF FF FF FF E9 55 A8 F9 5A FE", discarded.ToArray(), "被丢弃的字节");
        }

        private static void TestLineDiagnostics()
        {
            // 以下乱码取自状态 A（盒子 RS485TX→USB-485 的 B，RS485RX→A）时串口的原始接收字节。
            byte[] q = GimbalCommands.QueryAngle();
            AssertHex("95 5F EF FF FF FF E9 55 00", LineDiagnostics.PredictInvertedEcho(q), "查询姿态反相回波预测");
            AssertTrue(LineDiagnostics.LooksLikeInvertedEcho(q, Hex("95 5F EF FF FF FF E9 55 A8 F9 5A FE EE 00")), "识别查询姿态反相回波 #1");
            AssertTrue(LineDiagnostics.LooksLikeInvertedEcho(q, Hex("95 5F EF FF FF FF E9 55 50 E5 3A FE EE 00")), "识别查询姿态反相回波 #2");
            AssertTrue(LineDiagnostics.LooksLikeInvertedEcho(q, Hex("95 5F EF FF FF FF E9 55 AB BF E9 55 00")), "识别查询姿态反相回波（连发）");

            byte[] stop = GimbalCommands.Stop();
            AssertHex("95 5F FF FE FF FD 55 00", LineDiagnostics.PredictInvertedEcho(stop), "云台停止反相回波预测");
            AssertTrue(LineDiagnostics.LooksLikeInvertedEcho(stop, Hex("95 5F FF FE FF FD 55 20 C4 FE FE EA EE 00")), "识别云台停止反相回波");

            byte[] cal = GimbalCommands.CalibrationStop();
            AssertHex("95 5F C4 FF FF FF 45 55", LineDiagnostics.PredictInvertedEcho(cal), "停止校漂反相回波预测");
            AssertTrue(LineDiagnostics.LooksLikeInvertedEcho(cal, Hex("95 5F C4 FF FF FF 45 55 22 FE FE BE EE 00")), "识别停止校漂反相回波");

            // 正常应答、正常的（非反相）本地回显、不同指令的回波都不应误判。
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(q, Hex("BB 00 00 00 0E 44")), "正常 ACK 不应判为反相回波");
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(q, q), "非反相的本地回显不应判为反相回波");
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(stop, Hex("95 5F EF FF FF FF E9 55 A8 F9 5A FE EE 00")), "不同指令的回波不应误判");
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(null, Hex("95 5F 00 00")), "空发送帧不误判");
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(q, Hex("95 5F")), "过短数据不误判");

            // 集线盒正常上电握手帧（状态 B 实测）不应被误判为反相回波。
            AssertTrue(!LineDiagnostics.LooksLikeInvertedEcho(q, Hex("BB EE 00 1A CA 44")), "正常握手帧不应误判");
        }

        private static void TestFeedbackCatalog()
        {
            var m30 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD30X);
            var qyt = GimbalModelCatalog.Get(GimbalModelId.QYT003);
            var ir = GimbalModelCatalog.Get(GimbalModelId.GTIR800);
            var tms = GimbalModelCatalog.Get(GimbalModelId.TMS7120A);
            var m10 = GimbalModelCatalog.Get(GimbalModelId.GTZMHD10X);

            AssertEqual("分辨率 · 1920×1080 60FPS", FeedbackCatalog.DescribeAck(m30, 0x13), "30X 0x13");
            AssertEqual("分辨率 · 1920×1080 30FPS", FeedbackCatalog.DescribeAck(m10, 0x13), "10X 0x13");
            AssertEqual("分辨率 · 1920×1080 60FPS", FeedbackCatalog.DescribeAck(qyt, 0x1E), "QYT003 0x1E 为分辨率");
            AssertEqual("伪彩 · 熔岩", FeedbackCatalog.DescribeAck(ir, 0x1E), "GTIR800 0x1E 为伪彩");
            AssertEqual("伪彩 · 黑热", FeedbackCatalog.DescribeAck(tms, 0x26), "TMS7120A 0x26 为伪彩");
            AssertEqual("图像模式 · 红外画中画", FeedbackCatalog.DescribeAck(ir, 0x28), "图像模式 0x28");
            AssertEqual("图像模式 · 可见光画中画", FeedbackCatalog.DescribeAck(tms, 0x30), "图像模式 0x30");
            AssertEqual("EV · +3.0", FeedbackCatalog.DescribeAck(tms, 0x60), "EV 0x60");
            AssertEqual("EV · -3.0", FeedbackCatalog.DescribeAck(m10, 0x5A), "EV 0x5A");
            AssertEqual("EV · 0.0", FeedbackCatalog.DescribeAck(m10, 0x5D), "EV 0x5D");
            AssertEqual("电子放大 · 8×", FeedbackCatalog.DescribeAck(ir, 0x49), "电子放大 0x49");
            AssertEqual("场景补偿", FeedbackCatalog.DescribeAck(ir, 0x45), "场景补偿 0x45");
            AssertEqual("亮度设置", FeedbackCatalog.DescribeAck(ir, 0x43), "亮度 0x43");
            AssertEqual("对比度设置", FeedbackCatalog.DescribeAck(ir, 0x44), "对比度 0x44");
            AssertEqual("自动快门打开", FeedbackCatalog.DescribeAck(ir, 0x59), "自动快门 0x59");
            AssertEqual("去噪打开", FeedbackCatalog.DescribeAck(tms, 0x38), "TMS 去噪 0x38");
            AssertEqual("测温打开", FeedbackCatalog.DescribeAck(ir, 0x38), "GTIR 测温 0x38");
            AssertEqual("校漂成功", FeedbackCatalog.DescribeAck(m30, 0x53), "校漂 0x53");
            AssertEqual("串口模式", FeedbackCatalog.BootModeName(0x01), "模式 01");
            AssertEqual("S-BUS 模式", FeedbackCatalog.BootModeName(0x03), "模式 03");

            var frame10 = new FeedbackParser().Push(Hex("EE 00 0A 00 00 44"), 0, 6);
            AssertEqual(1, frame10.Count, "构造 10X 倍率帧用于文本测试");
            AssertEqual(10, frame10[0].RawValue, "10X 原始值即真实倍率");
            AssertTrue(FeedbackCatalog.Describe(m10, frame10[0]).Contains("10×"), "10X 倍率文本");
            var frame30 = new FeedbackParser().Push(Hex("EE 00 32 00 00 44"), 0, 6);
            AssertTrue(FeedbackCatalog.Describe(m30, frame30[0]).Contains("10.0×"), "30X 倍率文本");
        }
    }
}
