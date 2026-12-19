using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;
using UAVCam.Core;
using UAVCam.Protocol;
using UAVCam.Services;
using UAVCam.UI;

namespace UAVCam.Forms
{
    /// <summary>
    /// 云台控制测试台主窗口：串口链路、姿态遥测、UVC 视频、方向 / 变焦 / 对焦 / 拍摄操控、
    /// 型号专属功能面板与通信日志。布局与字号随窗口尺寸按比例重排。
    /// </summary>
    public sealed partial class MainForm : Form
    {
        private enum HoldGroup
        {
            None,
            Move,
            Zoom,
            Focus
        }

        private enum RightRowKind
        {
            Section,
            Field,
            ButtonRow
        }

        private sealed class RightRow
        {
            public RightRowKind Kind;
            public HmiLabel LabelControl;
            public Control[] Controls = Array.Empty<Control>();
            public float[] Weights = Array.Empty<float>();
        }

        // ---- 服务与型号 ----
        private readonly SerialLink _link;
        private readonly CameraService _camera = new CameraService();
        private GimbalModelInfo _model;

        // ---- 串口状态 ----
        private SerialSettings _serialSettings;
        private string[] _ports = Array.Empty<string>();
        private bool _suppressSerialEvents;
        private byte? _hubMode;
        private DateTime _lastRxUtc = DateTime.MinValue;
        private long _rxFrames;
        private long _txFrames;
        private long _rxBytes;
        private long _txBytes;
        private string _serialError = string.Empty;
        private string _lastFeedbackText = "尚无反馈";
        private DateTime _lastFeedbackUtc = DateTime.MinValue;
        private bool _lastFeedbackError;
        private byte[] _lastTxFrame = Array.Empty<byte>();
        private long _unparsedBytes;
        private long _unparsedBytesAtQuery;
        private DateTime _lastUnparsedUtc = DateTime.MinValue;
        private DateTime _lastUnparsedLogUtc = DateTime.MinValue;
        private bool _invertedEchoSeen;
        private bool _invertedEchoWarned;
        private DateTime _lastAngleQueryUtc = DateTime.MinValue;
        private bool _angleWaitWarned;

        // ---- 遥测与指令状态 ----
        private bool _hasAngle;
        private double _yawDeg;
        private double _pitchDeg;
        private DateTime _angleUtc = DateTime.MinValue;
        private string _angleInputError = string.Empty;
        private bool _autoQuery;
        private DateTime _lastAutoQueryUtc = DateTime.MinValue;
        private CameraMode? _cameraMode;
        private bool _isRecording;
        private bool _hasRecordState;
        private string _calibStatus = "校漂状态：—";
        private Color _calibStatusColor = Theme.TextDim;

        // ---- 按住不放控制 ----
        private readonly Timer _holdTimer = new Timer { Interval = 70 };
        private HoldGroup _holdGroup = HoldGroup.None;
        private int _holdYawDir;
        private int _holdPitchDir;
        private ZoomAction _holdZoomAction;
        private FocusAction _holdFocusAction;
        private DateTime _holdStartedUtc;
        private DateTime? _holdReleaseAtUtc;
        private HmiButton _holdButton;

        // ---- 相机状态 ----
        private List<CameraDeviceInfo> _cameras = new List<CameraDeviceInfo>();
        private CameraDeviceInfo _selectedCamera;
        private bool _cameraRunning;
        private bool _suppressCameraEvents;
        private bool _shownOnce;

        // ---- UI 标尺与状态 ----
        private readonly Timer _uiTimer = new Timer { Interval = 33 };
        private int _uiTick;
        private float _s = 1f;
        private bool _layoutBusy;
        private bool _inRightLayout;
        private bool _modelPickerOpen;

        // ---- 左侧 / 顶部 / 中间控件 ----
        private readonly HmiButton _btnSwitchModel;
        private readonly SectionLabel _secSerial;
        private readonly HmiSelect _selPort;
        private readonly HmiButton _btnRefreshPorts;
        private readonly HmiSelect _selBaud;
        private readonly HmiSelect _selDataBits;
        private readonly HmiSelect _selStopBits;
        private readonly HmiSelect _selParity;
        private readonly HmiButton _btnSerialToggle;
        private readonly SectionLabel _secTelemetry;
        private readonly HmiButton _btnQueryAngle;
        private readonly HmiButton _btnAutoQuery;
        private readonly HmiTextBox _txtYaw;
        private readonly HmiTextBox _txtPitch;
        private readonly HmiButton _btnSetAngle;

        private readonly SectionLabel _secVideo;
        private readonly HmiSelect _selCamera;
        private readonly HmiButton _btnRefreshCam;
        private readonly VideoView _videoView;
        private HmiButton[,] _dpad;
        private HmiSlider _sliderSpeed;
        private HmiButton _btnHome;
        private HmiButton _btnStop;
        private HmiButton _btnPhoto;
        private HmiButton _btnRecStart;
        private HmiButton _btnRecStop;
        private HmiButton _btnModePhoto;
        private HmiButton _btnModeVideo;
        private HmiButton _btnZoomOut;
        private HmiButton _btnZoomIn;
        private HmiButton _btnZoomStop;
        private HmiButton _btnFocusNear;
        private HmiButton _btnFocusFar;
        private HmiButton _btnFocusStop;
        private HmiButton _btnFocusAuto;

        // ---- 右侧面板 ----
        private readonly SectionLabel _secRight;
        private readonly BufferedPanel _rightScroll;
        private readonly List<RightRow> _rightRows = new List<RightRow>();
        private int _rightSectionIndex;
        private HmiLabel _lblZoomValue;
        private HmiLabel _lblCalibValue;
        private HmiLabel _lblLaserValue;

        // ---- 日志 ----
        private readonly SectionLabel _secLog;
        private readonly HmiButton _btnClearLog;
        private readonly LogView _logView;

        // ---- 布局矩形（绘制用） ----
        private RectangleF _rcTopBar, _rcTopModelChip, _rcTopLinkChip, _rcTopHubChip, _rcTopClock;
        private RectangleF _rcSerialCard, _rcTelemetryCard, _rcDeckCard, _rcRightCard, _rcLogCard;
        private RectangleF _rcSerialStatus, _rcYawBox, _rcPitchBox, _rcAngleHint;
        private RectangleF _rcSpeedCaption, _rcZoomCaption, _rcFocusCaption;
        private float _deckSep1X, _deckSep2X, _deckSepTop, _deckSepBottom;

        public MainForm(StartupResult startup)
        {
            if (startup == null || startup.Model == null)
            {
                throw new ArgumentNullException(nameof(startup));
            }

            _model = startup.Model;
            _link = startup.Link ?? new SerialLink();
            _serialSettings = startup.Settings != null ? startup.Settings.Clone() : SerialSettings.CreateDefault();

            Text = "UAVCam · 云台控制测试台";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            MinimumSize = new Size(1120, 640);

            // 顶部
            _btnSwitchModel = new HmiButton
            {
                Text = "切换型号",
                AccessibleName = "切换云台型号",
                Icon = HmiIcon.SwitchModel,
                Kind = HmiButtonKind.Ghost,
                BackColor = Theme.Bg
            };
            _btnSwitchModel.Click += (sender, args) => SwitchModel();
            Controls.Add(_btnSwitchModel);

            // 01 串口链路
            _secSerial = new SectionLabel { Index = "01", Title = "串口链路", Hint = "USB · 3.3V TTL", ShowTopLine = false };
            Controls.Add(_secSerial);

            _selPort = new HmiSelect { Placeholder = "未检测到串口" };
            _selPort.SelectedIndexChanged += SerialSelectorChanged;
            Controls.Add(_selPort);

            _btnRefreshPorts = CreateButton("刷新", "刷新串口列表", HmiIcon.Refresh, HmiButtonKind.Secondary, (sender, args) => RefreshPortsInMain());
            _selBaud = new HmiSelect();
            _selBaud.SetItems(new[] { "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600" }, 4);
            _selBaud.SelectedIndexChanged += SerialSelectorChanged;
            Controls.Add(_selBaud);

            _selDataBits = new HmiSelect();
            _selDataBits.SetItems(new[] { "5", "6", "7", "8" }, 3);
            _selDataBits.SelectedIndexChanged += SerialSelectorChanged;
            Controls.Add(_selDataBits);

            _selStopBits = new HmiSelect();
            _selStopBits.SetItems(new[] { "1", "1.5", "2" }, 0);
            _selStopBits.SelectedIndexChanged += SerialSelectorChanged;
            Controls.Add(_selStopBits);

            _selParity = new HmiSelect();
            _selParity.SetItems(new[] { "无校验 (N)", "奇校验 (O)", "偶校验 (E)", "标记 (M)", "空格 (S)" }, 0);
            _selParity.SelectedIndexChanged += SerialSelectorChanged;
            Controls.Add(_selParity);

            _btnSerialToggle = CreateButton("打开串口", "打开或关闭串口", HmiIcon.Power, HmiButtonKind.Primary, (sender, args) => ToggleSerial());

            // 02 姿态遥测
            _secTelemetry = new SectionLabel { Index = "02", Title = "姿态遥测", Hint = "0.01° 分辨率", ShowTopLine = false };
            Controls.Add(_secTelemetry);

            _btnQueryAngle = CreateButton("查询姿态", "查询云台角度", HmiIcon.Target, HmiButtonKind.Secondary,
                (sender, args) => SendQueryAngle());
            _btnAutoQuery = CreateButton("自动查询", "自动查询云台角度（每 500ms）", HmiIcon.Sync, HmiButtonKind.Secondary,
                (sender, args) => ToggleAutoQuery());

            _txtYaw = new HmiTextBox { Placeholder = "方位°", MaxLength = 10 };
            _txtYaw.InputKeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter)
                {
                    args.Handled = true;
                    args.SuppressKeyPress = true;
                    SendSetAngle();
                }
            };
            Controls.Add(_txtYaw);

            _txtPitch = new HmiTextBox { Placeholder = "俯仰°", MaxLength = 10 };
            _txtPitch.InputKeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter)
                {
                    args.Handled = true;
                    args.SuppressKeyPress = true;
                    SendSetAngle();
                }
            };
            Controls.Add(_txtPitch);

            _btnSetAngle = CreateButton("设定", "设定云台角度", HmiIcon.Send, HmiButtonKind.Secondary, (sender, args) => SendSetAngle());

            // 03 实时画面
            _secVideo = new SectionLabel { Index = "03", Title = "实时画面", Hint = "", ShowTopLine = false, BackColor = Theme.Bg };
            Controls.Add(_secVideo);

            _selCamera = new HmiSelect { Placeholder = "正在枚举 UVC 相机…" };
            _selCamera.SelectedIndexChanged += CameraSelectorChanged;
            Controls.Add(_selCamera);

            _btnRefreshCam = CreateButton("刷新", "刷新 UVC 相机列表", HmiIcon.Refresh, HmiButtonKind.Secondary, (sender, args) => RefreshCameras(false));

            _videoView = new VideoView();
            Controls.Add(_videoView);

            InitializeDeckControls();

            // 04 型号功能
            _secRight = new SectionLabel { Index = "04", Title = "型号功能", Hint = "仅显示该型号支持的指令", ShowTopLine = false };
            Controls.Add(_secRight);

            _rightScroll = new BufferedPanel
            {
                BackColor = Theme.Panel,
                AutoScroll = true,
                TabStop = false
            };
            _rightScroll.Resize += (sender, args) =>
            {
                if (!_inRightLayout && _rightRows.Count > 0)
                {
                    LayoutRightPanel();
                }
            };
            Controls.Add(_rightScroll);

            // 05 通信日志
            _secLog = new SectionLabel { Index = "05", Title = "通信日志", Hint = "TX 发送 · RX 接收 · 滚轮翻看 / 双击回到底部", ShowTopLine = false };
            Controls.Add(_secLog);

            _btnClearLog = CreateButton("清空", "清空通信日志", HmiIcon.None, HmiButtonKind.Ghost, (sender, args) => _logView.Clear());
            _logView = new LogView { BackColor = Theme.Panel };
            Controls.Add(_logView);

            // 事件绑定
            _holdTimer.Tick += (sender, args) => OnHoldTick();
            _uiTimer.Tick += (sender, args) => OnUiTick();
            _camera.FrameReady += OnCameraFrame;
            _camera.StateChanged += OnCameraState;
            _link.FrameTransmitted += OnLinkFrameTransmitted;
            _link.RawReceived += OnLinkRawReceived;
            _link.UnparsedReceived += OnLinkUnparsedReceived;
            _link.FramesReceived += OnLinkFramesReceived;
            _link.LinkError += OnLinkError;

            PopulateSerialSelectors();
            if (_link.IsOpen)
            {
                _serialError = string.Empty;
                Log("SYS", "串口已打开：" + _serialSettings.Describe(), LogLevel.Info);
            }
            else
            {
                Log("SYS", "欢迎使用 UAVCam 云台控制测试台 · 已选型号 " + _model.Name, LogLevel.Info);
                Log("SYS", "串口保持关闭 · 默认 115200 / 8N1 · 在左侧「串口链路」中打开", LogLevel.Info);
            }

            ApplyModelDependentUi(true);
            UpdateSerialUi();
            _uiTimer.Start();
        }

        private HmiButton CreateButton(string text, string accessibleName, HmiIcon icon, HmiButtonKind kind, EventHandler click)
        {
            var button = new HmiButton
            {
                Text = text,
                AccessibleName = string.IsNullOrEmpty(accessibleName) ? text : accessibleName,
                Icon = icon,
                Kind = kind
            };
            if (click != null)
            {
                button.Click += click;
            }

            Controls.Add(button);
            return button;
        }

        private void InitializeDeckControls()
        {
            _dpad = new HmiButton[3, 3];
            HmiIcon[,] icons =
            {
                { HmiIcon.ArrowUpLeft, HmiIcon.ArrowUp, HmiIcon.ArrowUpRight },
                { HmiIcon.ArrowLeft, HmiIcon.Stop, HmiIcon.ArrowRight },
                { HmiIcon.ArrowDownLeft, HmiIcon.ArrowDown, HmiIcon.ArrowDownRight }
            };
            string[,] names =
            {
                { "向左上移动", "向上移动", "向右上移动" },
                { "向左移动", "停止全部运动", "向右移动" },
                { "向左下移动", "向下移动", "向右下移动" }
            };
            int[,] dirX = { { -1, 0, 1 }, { -1, 0, 1 }, { -1, 0, 1 } };
            int[,] dirY = { { 1, 1, 1 }, { 0, 0, 0 }, { -1, -1, -1 } };

            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    bool center = row == 1 && col == 1;
                    var button = new HmiButton
                    {
                        Icon = icons[row, col],
                        IconOnly = true,
                        Kind = center ? HmiButtonKind.Secondary : HmiButtonKind.DPad,
                        AccessibleName = names[row, col],
                        HoldMode = !center,
                        CornerRadius = 3f
                    };

                    if (center)
                    {
                        button.Click += (sender, args) => StopAllMotion();
                    }
                    else
                    {
                        int dx = dirX[row, col];
                        int dy = dirY[row, col];
                        HmiButton captured = button;
                        button.PressStarted += (sender, args) => StartMoveHold(dx, dy, captured);
                        button.PressEnded += (sender, args) => EndHold(HoldGroup.Move);
                    }

                    _dpad[row, col] = button;
                    Controls.Add(button);
                }
            }

            _sliderSpeed = new HmiSlider
            {
                Minimum = 10,
                Maximum = 100,
                Step = 5,
                ShowValue = true,
                ValueFormat = "{0}%"
            };
            _sliderSpeed.SetValueSilent(60);
            Controls.Add(_sliderSpeed);

            _btnHome = CreateButton("回中", "云台回中", HmiIcon.Home, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Home(), "云台回中"));
            _btnStop = CreateButton("停止", "停止全部运动", HmiIcon.Stop, HmiButtonKind.Danger,
                (sender, args) => StopAllMotion());
            _btnPhoto = CreateButton("拍照", "拍照", HmiIcon.Camera, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.TakePhoto(), "拍照"));
            _btnRecStart = CreateButton("开始录像", "开始录像", HmiIcon.Record, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Record(true), "开始录像"));
            _btnRecStop = CreateButton("停止录像", "停止录像", HmiIcon.RecordStop, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Record(false), "停止录像"));
            _btnModePhoto = CreateButton("拍照模式", "切换为拍照模式", HmiIcon.None, HmiButtonKind.Secondary,
                (sender, args) =>
                {
                    if (Send(GimbalCommands.SetCameraMode(CameraMode.Photo), "拍照模式"))
                    {
                        _cameraMode = CameraMode.Photo;
                        UpdateModeButtons();
                    }
                });
            _btnModeVideo = CreateButton("视频模式", "切换为视频模式", HmiIcon.None, HmiButtonKind.Secondary,
                (sender, args) =>
                {
                    if (Send(GimbalCommands.SetCameraMode(CameraMode.Video), "视频模式"))
                    {
                        _cameraMode = CameraMode.Video;
                        UpdateModeButtons();
                    }
                });

            _btnZoomOut = CreateButton("缩小 −", "变焦缩小", HmiIcon.Minus, HmiButtonKind.Secondary, null);
            _btnZoomIn = CreateButton("放大 +", "变焦放大", HmiIcon.Plus, HmiButtonKind.Secondary, null);
            _btnZoomStop = CreateButton("变倍停止", "暂停变倍", HmiIcon.Stop, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Zoom(ZoomAction.Stop), "暂停变倍"));

            _btnZoomIn.HoldMode = true;
            _btnZoomOut.HoldMode = true;
            _btnZoomIn.PressStarted += (sender, args) => StartZoomHold(ZoomAction.In, _btnZoomIn);
            _btnZoomIn.PressEnded += (sender, args) => EndHold(HoldGroup.Zoom);
            _btnZoomOut.PressStarted += (sender, args) => StartZoomHold(ZoomAction.Out, _btnZoomOut);
            _btnZoomOut.PressEnded += (sender, args) => EndHold(HoldGroup.Zoom);

            _btnFocusNear = CreateButton("近焦 −", "朝近调焦", HmiIcon.FocusNear, HmiButtonKind.Secondary, null);
            _btnFocusFar = CreateButton("远焦 +", "朝远调焦", HmiIcon.FocusFar, HmiButtonKind.Secondary, null);
            _btnFocusStop = CreateButton("对焦停止", "聚焦停止", HmiIcon.Stop, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Focus(FocusAction.Stop), "聚焦停止"));
            _btnFocusAuto = CreateButton("一键聚焦", "一键聚焦", HmiIcon.FocusAuto, HmiButtonKind.Secondary,
                (sender, args) => Send(GimbalCommands.Focus(FocusAction.OneKey), "一键聚焦"));

            _btnFocusNear.HoldMode = true;
            _btnFocusFar.HoldMode = true;
            _btnFocusNear.PressStarted += (sender, args) => StartFocusHold(FocusAction.Near, _btnFocusNear);
            _btnFocusNear.PressEnded += (sender, args) => EndHold(HoldGroup.Focus);
            _btnFocusFar.PressStarted += (sender, args) => StartFocusHold(FocusAction.Far, _btnFocusFar);
            _btnFocusFar.PressEnded += (sender, args) => EndHold(HoldGroup.Focus);
        }

        // =====================================================================
        // 生命周期
        // =====================================================================

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBarTheme(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            float dpi = Math.Max(1f, DeviceDpi / 96f);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int desiredW = (int)Math.Round(1440 * dpi);
            int desiredH = (int)Math.Round(900 * dpi);
            int w = Math.Min(desiredW, wa.Width - (int)(24 * dpi));
            int h = Math.Min(desiredH, wa.Height - (int)(48 * dpi));
            int minW = (int)Math.Round(1100 * dpi);
            int minH = (int)Math.Round(640 * dpi);
            MinimumSize = new Size(Math.Min(minW, Math.Max(600, wa.Width - 8)), Math.Min(minH, Math.Max(400, wa.Height - 8)));
            w = Math.Max(MinimumSize.Width, w);
            h = Math.Max(MinimumSize.Height, h);
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
            LayoutAll();
            LayoutRightPanel();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_shownOnce)
            {
                return;
            }

            _shownOnce = true;
            BeginInvoke(new Action(() => RefreshCameras(true)));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated)
            {
                LayoutAll();
                LayoutRightPanel();
            }
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            LayoutAll();
            LayoutRightPanel();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_holdGroup != HoldGroup.None)
            {
                EndHoldNow(true);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            try
            {
                _uiTimer.Stop();
                _holdTimer.Stop();
            }
            catch
            {
                // 忽略计时器停止异常。
            }

            CancelHoldWithoutStop();
            try
            {
                if (_link.IsOpen)
                {
                    // 关闭前下发停止指令，避免云台保持运动状态。
                    if (_link.IsOpen)
                    {
                        _link.Write(GimbalCommands.Stop());
                        if (_model.Has(GimbalCapability.ZoomRate))
                        {
                            _link.Write(GimbalCommands.Zoom(ZoomAction.Stop));
                        }

                        if (_model.Has(GimbalCapability.Focus))
                        {
                            _link.Write(GimbalCommands.Focus(FocusAction.Stop));
                        }
                    }
                }
            }
            catch
            {
                // 退出阶段忽略发送停止指令的异常。
            }

            try
            {
                _link.Close();
                _link.Dispose();
            }
            catch
            {
                // 忽略串口关闭异常。
            }

            try
            {
                _camera.StopNow();
                _camera.Dispose();
            }
            catch
            {
                // 忽略相机关闭异常。
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && _holdGroup == HoldGroup.None)
            {
                StopAllMotion();
            }
        }

        // =====================================================================
        // 日志与 UI 线程调度
        // =====================================================================

        private void Log(string channel, string message, LogLevel level)
        {
            if (IsDisposed || _logView == null || _logView.IsDisposed)
            {
                return;
            }

            _logView.Add(new LogEntry
            {
                Time = DateTime.Now,
                Channel = channel,
                Message = message,
                Level = level
            });
        }

        private void SafeUi(Action action)
        {
            if (action == null || IsDisposed || Disposing)
            {
                return;
            }

            try
            {
                if (IsHandleCreated && InvokeRequired)
                {
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗口正在销毁。
            }
            catch (InvalidOperationException)
            {
                // 句柄尚未创建或窗口已关闭。
            }
        }

        // =====================================================================
        // 串口链路
        // =====================================================================

        private void PopulateSerialSelectors()
        {
            _ports = SerialLink.GetAvailablePortNames();
            if (!string.IsNullOrEmpty(_serialSettings.PortName) && !_ports.Contains(_serialSettings.PortName, StringComparer.OrdinalIgnoreCase))
            {
                var merged = new List<string> { _serialSettings.PortName };
                merged.AddRange(_ports);
                _ports = merged.ToArray();
            }

            _suppressSerialEvents = true;
            _selPort.SetItems(_ports, -1);
            int portIndex = Array.FindIndex(_ports, p => string.Equals(p, _serialSettings.PortName, StringComparison.OrdinalIgnoreCase));
            if (portIndex < 0 && _ports.Length > 0)
            {
                portIndex = 0;
            }

            _selPort.SelectedIndex = portIndex;
            _selPort.Placeholder = _ports.Length == 0 ? "未检测到串口 · 点击刷新" : "选择串口";
            if (portIndex >= 0)
            {
                _serialSettings.PortName = _ports[portIndex];
            }
            else
            {
                _serialSettings.PortName = string.Empty;
            }

            _selBaud.SelectedIndex = FindOrAddBaudIndex(_serialSettings.BaudRate);
            _selDataBits.SelectedIndex = FindDataBitsIndex(_serialSettings.DataBits);
            _selStopBits.SelectedIndex = StopBitsToIndex(_serialSettings.StopBits);
            _selParity.SelectedIndex = ParityToIndex(_serialSettings.Parity);
            _suppressSerialEvents = false;
        }

        private static readonly int[] StandardBaudRates = { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };

        private int FindOrAddBaudIndex(int baudRate)
        {
            var current = _selBaud.Items.ToList();
            int index = current.IndexOf(baudRate.ToString(CultureInfo.InvariantCulture));
            if (index >= 0)
            {
                return index;
            }

            var rates = StandardBaudRates.ToList();
            rates.Add(baudRate);
            rates.Sort();
            _selBaud.SetItems(rates.Select(r => r.ToString(CultureInfo.InvariantCulture)).ToArray(), -1);
            return rates.IndexOf(baudRate);
        }

        private static int FindDataBitsIndex(int dataBits)
        {
            switch (dataBits)
            {
                case 5: return 0;
                case 6: return 1;
                case 7: return 2;
                default: return 3;
            }
        }

        private static int StopBitsToIndex(StopBits stopBits)
        {
            switch (stopBits)
            {
                case StopBits.OnePointFive: return 1;
                case StopBits.Two: return 2;
                default: return 0;
            }
        }

        private static int ParityToIndex(Parity parity)
        {
            switch (parity)
            {
                case Parity.Odd: return 1;
                case Parity.Even: return 2;
                case Parity.Mark: return 3;
                case Parity.Space: return 4;
                default: return 0;
            }
        }

        private SerialSettings ReadSettingsFromSelectors()
        {
            int baud;
            if (!int.TryParse(_selBaud.SelectedItem, NumberStyles.Integer, CultureInfo.InvariantCulture, out baud) || baud <= 0)
            {
                baud = SerialSettings.DefaultBaudRate;
            }

            int dataBits;
            if (!int.TryParse(_selDataBits.SelectedItem, NumberStyles.Integer, CultureInfo.InvariantCulture, out dataBits))
            {
                dataBits = SerialSettings.DefaultDataBits;
            }

            StopBits stopBits = StopBits.One;
            switch (_selStopBits.SelectedIndex)
            {
                case 1: stopBits = StopBits.OnePointFive; break;
                case 2: stopBits = StopBits.Two; break;
            }

            Parity parity = Parity.None;
            switch (_selParity.SelectedIndex)
            {
                case 1: parity = Parity.Odd; break;
                case 2: parity = Parity.Even; break;
                case 3: parity = Parity.Mark; break;
                case 4: parity = Parity.Space; break;
            }

            return new SerialSettings
            {
                PortName = _selPort.SelectedItem ?? string.Empty,
                BaudRate = baud,
                DataBits = dataBits,
                StopBits = stopBits,
                Parity = parity
            };
        }

        private void SerialSelectorChanged(object sender, EventArgs e)
        {
            if (_suppressSerialEvents)
            {
                return;
            }

            _serialSettings = ReadSettingsFromSelectors();
            if (!_link.IsOpen)
            {
                _serialError = string.Empty;
            }

            UpdateSerialUi();
            Invalidate();
        }

        private void RefreshPortsInMain()
        {
            if (_link.IsOpen)
            {
                Log("SYS", "串口已打开，请先关闭串口再刷新列表", LogLevel.Warn);
                return;
            }

            string previous = _selPort.SelectedItem ?? _serialSettings.PortName;
            _ports = SerialLink.GetAvailablePortNames();
            if (!string.IsNullOrEmpty(previous) && !_ports.Contains(previous, StringComparer.OrdinalIgnoreCase) && _ports.Length > 0)
            {
                previous = null;
            }

            _suppressSerialEvents = true;
            _selPort.SetItems(_ports, -1);
            int index = string.IsNullOrEmpty(previous) ? -1 : Array.FindIndex(_ports, p => string.Equals(p, previous, StringComparison.OrdinalIgnoreCase));
            if (index < 0 && _ports.Length > 0)
            {
                index = 0;
            }

            _selPort.SelectedIndex = index;
            _selPort.Placeholder = _ports.Length == 0 ? "未检测到串口 · 点击刷新" : "选择串口";
            _serialSettings.PortName = index >= 0 ? _ports[index] : string.Empty;
            _suppressSerialEvents = false;
            _serialError = string.Empty;
            Log("SYS", _ports.Length == 0 ? "未发现可用串口 · 请检查 USB 转串口与驱动" : "串口列表已刷新 · 发现 " + _ports.Length + " 个端口：" + string.Join(" / ", _ports),
                _ports.Length == 0 ? LogLevel.Warn : LogLevel.Info);
            UpdateSerialUi();
            Invalidate();
        }

        private void UpdateSerialUi()
        {
            bool open = _link != null && _link.IsOpen;
            bool canOpen = _selPort.SelectedItem != null;

            _selPort.Enabled = !open;
            _selBaud.Enabled = !open;
            _selDataBits.Enabled = !open;
            _selStopBits.Enabled = !open;
            _selParity.Enabled = !open;
            _btnRefreshPorts.Enabled = !open;
            _btnSerialToggle.Enabled = open || canOpen;

            if (open)
            {
                _btnSerialToggle.Text = "关闭串口";
                _btnSerialToggle.AccessibleName = "关闭串口";
                _btnSerialToggle.Kind = HmiButtonKind.Danger;
            }
            else
            {
                _btnSerialToggle.Text = "打开串口";
                _btnSerialToggle.AccessibleName = "打开串口";
                _btnSerialToggle.Kind = HmiButtonKind.Primary;
            }

            _btnSerialToggle.Invalidate();
        }

        private void ToggleSerial()
        {
            if (_link.IsOpen)
            {
                CloseSerial();
            }
            else
            {
                OpenSerialFromMain();
            }
        }

        private void OpenSerialFromMain()
        {
            SerialSettings settings = ReadSettingsFromSelectors();
            if (string.IsNullOrWhiteSpace(settings.PortName))
            {
                _serialError = "未选择串口 · 请插入 USB 转串口后点击「刷新」";
                Log("ERR", _serialError, LogLevel.Error);
                Invalidate();
                return;
            }

            try
            {
                _link.Open(settings);
            }
            catch (Exception ex)
            {
                _serialError = ex.Message;
                Log("ERR", "打开串口失败：" + ex.Message, LogLevel.Error);
                Invalidate();
                return;
            }

            _serialSettings = settings.Clone();
            _serialError = string.Empty;
            _hubMode = null;
            _lastRxUtc = DateTime.MinValue;
            _rxFrames = 0;
            _txFrames = 0;
            _rxBytes = 0;
            _txBytes = 0;
            _lastAutoQueryUtc = DateTime.MinValue;
            ResetLinkDiagnostics();
            Log("SYS", "串口已打开：" + settings.Describe() + " · 等待集线盒握手帧 BB EE GG HH II 44", LogLevel.Info);
            UpdateSerialUi();
            Invalidate();
        }

        private void ResetLinkDiagnostics()
        {
            _lastTxFrame = Array.Empty<byte>();
            _unparsedBytes = 0;
            _unparsedBytesAtQuery = 0;
            _lastUnparsedUtc = DateTime.MinValue;
            _lastUnparsedLogUtc = DateTime.MinValue;
            _invertedEchoSeen = false;
            _invertedEchoWarned = false;
            _lastAngleQueryUtc = DateTime.MinValue;
            _angleWaitWarned = false;
        }

        private void CloseSerial()
        {
            if (!_link.IsOpen)
            {
                return;
            }

            if (_holdGroup != HoldGroup.None)
            {
                EndHoldNow(true);
            }

            // 先下发停止指令，再关闭端口，避免云台停在运动状态。
            StopAllMotion();
            try
            {
                _link.Close();
            }
            catch (Exception ex)
            {
                Log("ERR", "关闭串口异常：" + ex.Message, LogLevel.Error);
            }

            _hubMode = null;
            _lastRxUtc = DateTime.MinValue;
            _serialError = string.Empty;
            _lastFeedbackText = "尚无反馈";
            _lastFeedbackUtc = DateTime.MinValue;
            ResetLinkDiagnostics();
            Log("SYS", "串口已关闭", LogLevel.Info);
            UpdateSerialUi();
            Invalidate();
        }

        private void OnLinkFrameTransmitted(byte[] frame)
        {
            Interlocked.Increment(ref _txFrames);
            if (frame != null)
            {
                Interlocked.Add(ref _txBytes, frame.Length);
                _lastTxFrame = frame;
            }
        }

        private void OnLinkRawReceived(byte[] chunk)
        {
            if (chunk != null)
            {
                Interlocked.Add(ref _rxBytes, chunk.Length);
            }
        }

        private void OnLinkUnparsedReceived(byte[] chunk)
        {
            if (chunk == null || chunk.Length == 0)
            {
                return;
            }

            var copy = (byte[])chunk.Clone();
            SafeUi(() => HandleUnparsed(copy));
        }

        /// <summary>
        /// 收到无法解析为协议帧的字节：记录到日志并识别「本机指令的反相回波」。
        /// 实测中 RS485 的 A/B 与集线盒 RS422 复用管脚接错时，指令会反相回送，
        /// 日志在这里给出明确的接线诊断，而不是只显示「等待应答」。
        /// </summary>
        private void HandleUnparsed(byte[] bytes)
        {
            if (IsDisposed || bytes == null || bytes.Length == 0)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            _unparsedBytes += bytes.Length;
            _lastUnparsedUtc = now;

            bool invertedEcho = LineDiagnostics.LooksLikeInvertedEcho(_lastTxFrame, bytes);
            if (invertedEcho)
            {
                _invertedEchoSeen = true;
            }

            if (invertedEcho && !_invertedEchoWarned)
            {
                _invertedEchoWarned = true;
                _lastUnparsedLogUtc = now;
                foreach (string hintLine in LineDiagnostics.InvertedEchoHints)
                {
                    Log("ERR", hintLine, LogLevel.Error);
                }

                Log("RX?", "收到 " + bytes.Length + " 字节无法解析：" + UnparsedPreview(bytes) + "（本机指令的反相回波）", LogLevel.Warn);
                Invalidate();
                return;
            }

            // 限流：连发指令时每 800 ms 最多记录一条。
            if ((now - _lastUnparsedLogUtc).TotalMilliseconds < 800)
            {
                return;
            }

            _lastUnparsedLogUtc = now;
            string hint = invertedEcho
                ? "本机指令的反相回波"
                : "非协议数据 · 可能原因：RS485 A/B 极性或接线、未接参考地、波特率不匹配";
            Log("RX?", "收到 " + bytes.Length + " 字节无法解析：" + UnparsedPreview(bytes) + "（" + hint + "）", LogLevel.Warn);
            Invalidate();
        }

        private static string UnparsedPreview(byte[] bytes)
        {
            int count = Math.Min(bytes.Length, 24);
            var preview = new byte[count];
            Buffer.BlockCopy(bytes, 0, preview, 0, count);
            string hex = HexUtil.ToHex(preview);
            return bytes.Length > count ? hex + " …" : hex;
        }

        private void SendQueryAngle()
        {
            _angleWaitWarned = false;
            _lastAngleQueryUtc = DateTime.UtcNow;
            _unparsedBytesAtQuery = _unparsedBytes;
            Send(GimbalCommands.QueryAngle(), "查询云台角度");
        }

        /// <summary>查询姿态后 1.2 s 仍无角度帧时给出明确提示（区分「无应答」与「收到乱码」）。</summary>
        private void CheckAngleResponseTimeout()
        {
            if (!_link.IsOpen || _angleWaitWarned || _lastAngleQueryUtc == DateTime.MinValue)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if ((now - _lastAngleQueryUtc).TotalSeconds < 1.2 || _angleUtc >= _lastAngleQueryUtc)
            {
                return;
            }

            _angleWaitWarned = true;
            long unparsed = _unparsedBytes - _unparsedBytesAtQuery;
            if (unparsed > 0)
            {
                Log("ERR", "查询姿态后 1.2 s 内未收到可解析的角度应答，但串口收到 " + unparsed + " 字节无法解析的数据：问题在物理层（接线极性 / 共地 / 波特率），不是指令格式，请查看 RX? 诊断日志", LogLevel.Warn);
            }
            else
            {
                Log("SYS", "查询姿态后 1.2 s 内未收到任何应答：请检查串口接线、波特率，以及集线盒是否处于串口模式", LogLevel.Warn);
            }

            Invalidate();
        }

        private void OnLinkFramesReceived(IReadOnlyList<FeedbackFrame> frames)
        {
            if (frames == null || frames.Count == 0)
            {
                return;
            }

            var copy = new List<FeedbackFrame>(frames);
            SafeUi(() => HandleFrames(copy));
        }

        private void OnLinkError(string message)
        {
            SafeUi(() =>
            {
                _serialError = message;
                Log("ERR", message, LogLevel.Error);
                Invalidate();
            });
        }

        private bool Send(byte[] frame, string actionName)
        {
            if (_link == null || !_link.IsOpen)
            {
                _serialError = "串口未打开 · 未发送「" + actionName + "」";
                Log("ERR", _serialError, LogLevel.Error);
                Invalidate();
                return false;
            }

            try
            {
                _link.Write(frame);
                _serialError = string.Empty;
                Log("TX", actionName + "  ·  " + HexUtil.ToHex(frame), LogLevel.Tx);
                return true;
            }
            catch (Exception ex)
            {
                _serialError = ex.Message;
                Log("ERR", actionName + " 发送失败：" + ex.Message, LogLevel.Error);
                Invalidate();
                return false;
            }
        }

        private bool WriteSilent(byte[] frame)
        {
            if (_link == null || !_link.IsOpen)
            {
                return false;
            }

            try
            {
                _link.Write(frame);
                return true;
            }
            catch (Exception ex)
            {
                _serialError = ex.Message;
                Log("ERR", "后台发送失败：" + ex.Message, LogLevel.Error);
                Invalidate();
                return false;
            }
        }

        private void HandleFrames(IList<FeedbackFrame> frames)
        {
            if (frames == null || frames.Count == 0 || IsDisposed)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            foreach (FeedbackFrame frame in frames)
            {
                _rxFrames++;
                _lastRxUtc = now;
                _lastFeedbackUtc = now;
                _lastFeedbackError = frame.Kind == FeedbackKind.InvalidCommand;
                string description = FeedbackCatalog.Describe(_model, frame);
                _lastFeedbackText = description;

                LogLevel level = LogLevel.Rx;
                if (frame.Kind == FeedbackKind.InvalidCommand)
                {
                    level = LogLevel.Error;
                }
                else if (frame.Kind == FeedbackKind.Boot && frame.BootMode >= 0x02)
                {
                    level = LogLevel.Warn;
                }

                Log("RX", description + "  ·  " + HexUtil.ToHex(frame.Raw), level);

                switch (frame.Kind)
                {
                    case FeedbackKind.Boot:
                        _hubMode = frame.BootMode;
                        string versions = " · 云台版本 0x" + frame.GimbalVersion.ToString("X2") + " · 集线盒版本 0x" + frame.HubVersion.ToString("X2");
                        if (frame.BootMode == 0x01)
                        {
                            Log("SYS", "集线盒握手成功：串口模式" + versions, LogLevel.Info);
                        }
                        else if (frame.BootMode == 0x00)
                        {
                            // 说明书的「空闲模式」是链路刚建立、尚未收到控制输入时的正常状态，
                            // 随后下发串口指令即可进入串口控制，不是故障。
                            Log("SYS", "集线盒握手成功：空闲模式（等待串口指令进入串口控制）" + versions, LogLevel.Info);
                        }
                        else
                        {
                            Log("ERR", "集线盒当前为「" + FeedbackCatalog.BootModeName(frame.BootMode) + "」，外部接收机（PWM / S-BUS）优先级高于串口，串口控制可能不生效：请断开外部接收机或切换开关后重新上电", LogLevel.Error);
                        }

                        break;

                    case FeedbackKind.Ack:
                        if (_hubMode.HasValue && _hubMode.Value == 0x00)
                        {
                            // 空闲模式下的集线盒已确认串口指令，说明串口控制已生效。
                            _hubMode = 0x01;
                            Log("SYS", "集线盒已确认串口指令 → 串口模式", LogLevel.Info);
                        }

                        HandleAck(frame.AckCode);
                        break;

                    case FeedbackKind.Angle:
                        _hasAngle = true;
                        _yawDeg = frame.YawDeg;
                        _pitchDeg = frame.PitchDeg;
                        _angleUtc = now;
                        _angleWaitWarned = false;
                        break;

                    case FeedbackKind.Zoom:
                        if (_lblZoomValue != null && !_lblZoomValue.IsDisposed)
                        {
                            double factor = _model.Id == GimbalModelId.GTZMHD10X ? frame.RawValue : frame.RawValue / 5.0;
                            _lblZoomValue.Text = string.Format(CultureInfo.InvariantCulture, "当前 {0:0.0}×", factor);
                            _lblZoomValue.TextColor = Theme.Accent;
                        }

                        break;

                    case FeedbackKind.LaserDistance:
                        if (_lblLaserValue != null && !_lblLaserValue.IsDisposed)
                        {
                            _lblLaserValue.Text = string.Format(CultureInfo.InvariantCulture, "当前 {0:0.0} m", frame.LaserDistanceMeters);
                            _lblLaserValue.TextColor = Theme.Accent;
                        }

                        break;
                }
            }

            Invalidate();
        }

        private void HandleAck(byte code)
        {
            switch (code)
            {
                case 0x11:
                    _cameraMode = CameraMode.Photo;
                    UpdateModeButtons();
                    break;
                case 0x12:
                    _cameraMode = CameraMode.Video;
                    UpdateModeButtons();
                    break;
                case 0x10:
                    _isRecording = true;
                    _hasRecordState = true;
                    UpdateRecordButtons();
                    break;
                case 0x0F:
                    _isRecording = false;
                    _hasRecordState = true;
                    UpdateRecordButtons();
                    break;
                case 0x50:
                    SetCalibrationStatus("已发送停止校漂指令", Theme.TextDim);
                    break;
                case 0x51:
                    SetCalibrationStatus("已发送开始校漂指令", Theme.Warn);
                    break;
                case 0x52:
                    SetCalibrationStatus("正在校漂… 请保持云台静止", Theme.Warn);
                    break;
                case 0x53:
                    SetCalibrationStatus("校漂成功", Theme.Success);
                    break;
                case 0x54:
                    SetCalibrationStatus("校漂失败", Theme.Danger);
                    break;
                case 0x55:
                    SetCalibrationStatus("校漂已被中止", Theme.TextDim);
                    break;
            }
        }

        private void SetCalibrationStatus(string text, Color color)
        {
            _calibStatus = "校漂状态：" + text;
            _calibStatusColor = color;
            if (_lblCalibValue != null && !_lblCalibValue.IsDisposed)
            {
                _lblCalibValue.Text = _calibStatus;
                _lblCalibValue.TextColor = color;
            }
        }

        private void UpdateModeButtons()
        {
            bool canSwitch = _model.Has(GimbalCapability.ModeSwitch);
            _btnModePhoto.IsActive = false;
            _btnModeVideo.IsActive = false;
            if (canSwitch && _cameraMode.HasValue)
            {
                _btnModePhoto.IsActive = _cameraMode.Value == CameraMode.Photo;
                _btnModeVideo.IsActive = _cameraMode.Value == CameraMode.Video;
            }

            _btnModePhoto.Enabled = canSwitch;
            _btnModeVideo.Enabled = canSwitch;
        }

        private void UpdateRecordButtons()
        {
            _btnRecStart.IsActive = _hasRecordState && _isRecording;
            _btnRecStop.IsActive = _hasRecordState && !_isRecording;
        }

        private void ToggleAutoQuery()
        {
            _autoQuery = !_autoQuery;
            _btnAutoQuery.IsActive = _autoQuery;
            if (_autoQuery)
            {
                _lastAutoQueryUtc = DateTime.MinValue;
                Log("SYS", _link.IsOpen ? "自动查询已开启：每 500 ms 发送一次查询云台角度指令" : "自动查询已开启：串口打开后每 500 ms 查询一次云台角度", LogLevel.Info);
            }
            else
            {
                Log("SYS", "自动查询已关闭", LogLevel.Info);
            }

            Invalidate();
        }

        // =====================================================================
        // 姿态遥测与角度设定
        // =====================================================================

        private void SendSetAngle()
        {
            double yaw;
            double pitch;
            if (!TryParseNumber(_txtYaw.Text, out yaw) || !TryParseNumber(_txtPitch.Text, out pitch))
            {
                _angleInputError = "请输入有效的方位角与俯仰角数值（十进制度）";
                _txtYaw.HasError = true;
                _txtPitch.HasError = true;
                Log("ERR", "设定角度失败：" + _angleInputError, LogLevel.Error);
                Invalidate();
                return;
            }

            byte[] frame;
            string error;
            if (!GimbalCommands.TrySetAngle(_model, yaw, pitch, out frame, out error))
            {
                _angleInputError = error;
                _txtYaw.HasError = true;
                _txtPitch.HasError = true;
                Log("ERR", "设定角度被拒绝：" + error, LogLevel.Error);
                Invalidate();
                return;
            }

            _angleInputError = string.Empty;
            _txtYaw.HasError = false;
            _txtPitch.HasError = false;
            if (Send(frame, string.Format(CultureInfo.InvariantCulture, "指定角度 · 方位 {0:0.##}° / 俯仰 {1:0.##}°", yaw, pitch)))
            {
                _lastAutoQueryUtc = DateTime.MinValue;
            }

            Invalidate();
        }

        private static bool TryParseNumber(string text, out double value)
        {
            string normalized = (text ?? string.Empty).Trim()
                .Replace('－', '-')
                .Replace('＋', '+')
                .Replace('．', '.')
                .Replace("°", string.Empty)
                .Replace("，", ",");
            if (normalized.Contains(',') && !normalized.Contains('.'))
            {
                normalized = normalized.Replace(',', '.');
            }

            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        // =====================================================================
        // 按住不放（方向 / 变焦 / 对焦）
        // =====================================================================

        private void StartMoveHold(int yawDir, int pitchDir, HmiButton button)
        {
            if (_holdGroup != HoldGroup.None)
            {
                EndHoldNow(true);
            }

            double speed = _sliderSpeed.Value / 100.0;
            byte[] frame = GimbalCommands.Move(yawDir, pitchDir, speed);
            string action = DescribeMove(yawDir, pitchDir);
            if (!Send(frame, action))
            {
                return;
            }

            _holdGroup = HoldGroup.Move;
            _holdYawDir = yawDir;
            _holdPitchDir = pitchDir;
            _holdButton = button;
            _holdStartedUtc = DateTime.UtcNow;
            _holdReleaseAtUtc = null;
            button.IsActive = true;
            _holdTimer.Start();
        }

        private static string DescribeMove(int yawDir, int pitchDir)
        {
            string vertical = pitchDir > 0 ? "上" : (pitchDir < 0 ? "下" : string.Empty);
            string horizontal = yawDir > 0 ? "右" : (yawDir < 0 ? "左" : string.Empty);
            return "方向控制 · " + vertical + horizontal;
        }

        private void StartZoomHold(ZoomAction action, HmiButton button)
        {
            if (!_model.Has(GimbalCapability.ZoomRate))
            {
                return;
            }

            if (_holdGroup != HoldGroup.None)
            {
                EndHoldNow(true);
            }

            string actionName = action == ZoomAction.In ? "变焦放大 +" : "变焦缩小 −";
            if (!Send(GimbalCommands.Zoom(action), actionName))
            {
                return;
            }

            _holdGroup = HoldGroup.Zoom;
            _holdZoomAction = action;
            _holdButton = button;
            _holdStartedUtc = DateTime.UtcNow;
            _holdReleaseAtUtc = null;
            button.IsActive = true;
            _holdTimer.Start();
        }

        private void StartFocusHold(FocusAction action, HmiButton button)
        {
            if (!_model.Has(GimbalCapability.Focus))
            {
                return;
            }

            if (_holdGroup != HoldGroup.None)
            {
                EndHoldNow(true);
            }

            string actionName = action == FocusAction.Near ? "朝近调焦 −" : "朝远调焦 +";
            if (!Send(GimbalCommands.Focus(action), actionName))
            {
                return;
            }

            _holdGroup = HoldGroup.Focus;
            _holdFocusAction = action;
            _holdButton = button;
            _holdStartedUtc = DateTime.UtcNow;
            _holdReleaseAtUtc = null;
            button.IsActive = true;
            _holdTimer.Start();
        }

        /// <summary>按钮释放：保证至少 220ms 的脉冲宽度，轻点也能产生可观察的运动。</summary>
        private void EndHold(HoldGroup group)
        {
            if (_holdGroup != group)
            {
                return;
            }

            TimeSpan minPulse = TimeSpan.FromMilliseconds(220);
            TimeSpan elapsed = DateTime.UtcNow - _holdStartedUtc;
            if (elapsed < minPulse)
            {
                _holdReleaseAtUtc = DateTime.UtcNow + (minPulse - elapsed);
            }
            else
            {
                EndHoldNow(true);
            }
        }

        private void OnHoldTick()
        {
            if (_holdGroup == HoldGroup.None)
            {
                _holdTimer.Stop();
                return;
            }

            if (!_link.IsOpen)
            {
                EndHoldNow(false);
                return;
            }

            if (_holdReleaseAtUtc.HasValue && DateTime.UtcNow >= _holdReleaseAtUtc.Value)
            {
                EndHoldNow(true);
                return;
            }

            byte[] repeatFrame;
            switch (_holdGroup)
            {
                case HoldGroup.Move:
                    repeatFrame = GimbalCommands.Move(_holdYawDir, _holdPitchDir, _sliderSpeed.Value / 100.0);
                    break;
                case HoldGroup.Zoom:
                    repeatFrame = GimbalCommands.Zoom(_holdZoomAction);
                    break;
                case HoldGroup.Focus:
                    repeatFrame = GimbalCommands.Focus(_holdFocusAction);
                    break;
                default:
                    repeatFrame = null;
                    break;
            }

            if (repeatFrame != null && !WriteSilent(repeatFrame))
            {
                EndHoldNow(false);
            }
        }

        private void EndHoldNow(bool sendStop)
        {
            if (_holdGroup == HoldGroup.None)
            {
                return;
            }

            HoldGroup group = _holdGroup;
            HmiButton button = _holdButton;
            CancelHoldWithoutStop();

            if (!sendStop || !_link.IsOpen)
            {
                return;
            }

            switch (group)
            {
                case HoldGroup.Move:
                    Send(GimbalCommands.Stop(), "云台停止");
                    break;
                case HoldGroup.Zoom:
                    Send(GimbalCommands.Zoom(ZoomAction.Stop), "暂停变倍");
                    break;
                case HoldGroup.Focus:
                    Send(GimbalCommands.Focus(FocusAction.Stop), "聚焦停止");
                    break;
            }
        }

        private void CancelHoldWithoutStop()
        {
            _holdTimer.Stop();
            _holdGroup = HoldGroup.None;
            _holdReleaseAtUtc = null;
            if (_holdButton != null)
            {
                _holdButton.IsActive = false;
                _holdButton = null;
            }
        }

        private void StopAllMotion()
        {
            if (_holdGroup != HoldGroup.None)
            {
                CancelHoldWithoutStop();
            }

            if (!_link.IsOpen)
            {
                _serialError = "串口未打开 · 无法发送停止指令";
                Log("ERR", _serialError, LogLevel.Error);
                Invalidate();
                return;
            }

            Send(GimbalCommands.Stop(), "云台停止");
            if (_model.Has(GimbalCapability.ZoomRate))
            {
                Send(GimbalCommands.Zoom(ZoomAction.Stop), "暂停变倍");
            }

            if (_model.Has(GimbalCapability.Focus))
            {
                Send(GimbalCommands.Focus(FocusAction.Stop), "聚焦停止");
            }
        }

        // =====================================================================
        // 型号切换
        // =====================================================================

        private void SwitchModel()
        {
            if (_modelPickerOpen)
            {
                return;
            }

            _modelPickerOpen = true;
            try
            {
                if (_holdGroup != HoldGroup.None)
                {
                    EndHoldNow(true);
                }

                using (var picker = new ModelPickerForm(_model))
                {
                    if (picker.ShowDialog(this) == DialogResult.OK && picker.Result != null)
                    {
                        GimbalModelInfo next = picker.Result;
                        if (next.Id != _model.Id)
                        {
                            _model = next;
                            Log("SYS", "切换云台型号 → " + _model.Name + "（" + _model.Category + "）· 可用控制功能已按型号刷新", LogLevel.Info);
                            ApplyModelDependentUi(true);
                            Invalidate();
                        }
                    }
                }
            }
            finally
            {
                _modelPickerOpen = false;
            }
        }

        private void ApplyModelDependentUi(bool resetState)
        {
            _btnZoomOut.Enabled = _model.Has(GimbalCapability.ZoomRate);
            _btnZoomIn.Enabled = _model.Has(GimbalCapability.ZoomRate);
            _btnZoomStop.Enabled = _model.Has(GimbalCapability.ZoomRate);
            _btnFocusNear.Enabled = _model.Has(GimbalCapability.Focus);
            _btnFocusFar.Enabled = _model.Has(GimbalCapability.Focus);
            _btnFocusStop.Enabled = _model.Has(GimbalCapability.Focus);
            _btnFocusAuto.Enabled = _model.Has(GimbalCapability.Focus);
            _btnZoomOut.IsActive = false;
            _btnZoomIn.IsActive = false;
            _btnFocusNear.IsActive = false;
            _btnFocusFar.IsActive = false;

            if (resetState)
            {
                _cameraMode = null;
                _isRecording = false;
                _hasRecordState = false;
                _angleInputError = string.Empty;
                _txtYaw.HasError = false;
                _txtPitch.HasError = false;
                _calibStatus = "校漂状态：—";
                _calibStatusColor = Theme.TextDim;
            }

            UpdateModeButtons();
            UpdateRecordButtons();
            RebuildRightPanel();
        }

        // =====================================================================
        // 右侧型号功能面板
        // =====================================================================

        private void RebuildRightPanel()
        {
            if (_rightScroll == null)
            {
                return;
            }

            // 切换型号后内容高度会变化，重建前先回到顶部，避免沿用上一个型号的滚动偏移。
            _rightScroll.AutoScrollPosition = new Point(0, 0);
            var old = _rightScroll.Controls.Cast<Control>().ToArray();
            _rightScroll.Controls.Clear();
            foreach (Control control in old)
            {
                control.Dispose();
            }

            _rightRows.Clear();
            _rightSectionIndex = 0;
            _lblZoomValue = null;
            _lblCalibValue = null;
            _lblLaserValue = null;

            BuildOutputSection();
            BuildZoomSection();
            BuildThermalSection();
            BuildCalibrationSection();

            LayoutRightPanel();
        }

        private string NextSectionIndex()
        {
            string index = ((char)('A' + _rightSectionIndex)).ToString();
            _rightSectionIndex++;
            return index;
        }

        private void AddSectionRow(string title, string hint = null)
        {
            var label = new SectionLabel
            {
                Index = NextSectionIndex(),
                Title = title,
                Hint = hint ?? string.Empty,
                ShowTopLine = true,
                BackColor = Theme.Panel,
                UiScale = _s
            };
            _rightScroll.Controls.Add(label);
            _rightRows.Add(new RightRow
            {
                Kind = RightRowKind.Section,
                Controls = new Control[] { label },
                Weights = new float[] { 1f }
            });
        }

        private void AddWeightedRow(RightRowKind kind, string labelText, Control[] controls, float[] weights)
        {
            if (weights == null || weights.Length != controls.Length)
            {
                weights = Enumerable.Repeat(1f, controls.Length).ToArray();
            }

            var label = new HmiLabel
            {
                Text = labelText,
                TextColor = Theme.TextDim,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Theme.Panel
            };
            _rightScroll.Controls.Add(label);
            foreach (Control control in controls)
            {
                if (!(control is HmiLabel))
                {
                    control.BackColor = Theme.Panel;
                }

                _rightScroll.Controls.Add(control);
            }

            _rightRows.Add(new RightRow
            {
                Kind = kind,
                LabelControl = label,
                Controls = controls,
                Weights = weights
            });
        }

        private void AddFieldRow(string label, params Control[] controls)
        {
            AddWeightedRow(RightRowKind.Field, label, controls, null);
        }

        private void AddFieldRow(string label, Control[] controls, float[] weights)
        {
            AddWeightedRow(RightRowKind.Field, label, controls, weights);
        }

        private void AddButtonRow(string label, params Control[] controls)
        {
            AddWeightedRow(RightRowKind.ButtonRow, label, controls, null);
        }

        private void AddButtonRow(string label, Control[] controls, float[] weights)
        {
            AddWeightedRow(RightRowKind.ButtonRow, label, controls, weights);
        }

        private HmiButton RButton(string text, string accessibleName, HmiIcon icon, HmiButtonKind kind, Action onClick)
        {
            var button = new HmiButton
            {
                Text = text,
                AccessibleName = string.IsNullOrEmpty(accessibleName) ? text : accessibleName,
                Icon = icon,
                Kind = kind,
                BackColor = Theme.Panel,
                UiScale = _s,
                IconScale = 0.38f
            };
            if (onClick != null)
            {
                button.Click += (sender, args) => onClick();
            }

            return button;
        }

        private HmiSelect RSelect(string[] items, Action<int> onChanged)
        {
            var select = new HmiSelect { BackColor = Theme.Panel, UiScale = _s };
            select.SetItems(items, -1);
            if (onChanged != null)
            {
                select.SelectedIndexChanged += (sender, args) =>
                {
                    if (select.SelectedIndex >= 0)
                    {
                        onChanged(select.SelectedIndex);
                    }
                };
            }

            return select;
        }

        private HmiSlider RSlider(int min, int max, int value, string format, Action<int> onCommit)
        {
            var slider = new HmiSlider
            {
                BackColor = Theme.Panel,
                UiScale = _s,
                Minimum = min,
                Maximum = max,
                Step = 1,
                ShowValue = true,
                ValueFormat = format
            };
            slider.SetValueSilent(value);
            if (onCommit != null)
            {
                slider.ValueCommitted += (sender, args) => onCommit(slider.Value);
            }

            return slider;
        }

        private HmiTextBox RText(string placeholder)
        {
            return new HmiTextBox
            {
                BackColor = Theme.Panel,
                UiScale = _s,
                Placeholder = placeholder,
                MaxLength = 24
            };
        }

        private HmiLabel RReadout(string text)
        {
            return new HmiLabel
            {
                Text = text,
                TextColor = Theme.TextDim,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Theme.PanelRaised
            };
        }

        private void SendAndMark(byte[] frame, string actionName, HmiButton activeButton, params HmiButton[] group)
        {
            if (Send(frame, actionName))
            {
                foreach (HmiButton button in group)
                {
                    if (button != null)
                    {
                        button.IsActive = ReferenceEquals(button, activeButton);
                    }
                }
            }
        }

        private void BuildOutputSection()
        {
            bool hasResolution = _model.Has(GimbalCapability.Resolution);
            bool hasHdmi = _model.Has(GimbalCapability.HdmiOutput);
            bool hasEv = _model.Has(GimbalCapability.Ev);
            bool hasOsd = _model.Has(GimbalCapability.OsdSwitch);
            if (!hasResolution && !hasHdmi && !hasEv && !hasOsd)
            {
                return;
            }

            AddSectionRow("拍摄与输出");
            if (hasResolution)
            {
                ResolutionPreset[] presets = _model.Resolutions;
                HmiSelect select = RSelect(presets.Select(p => p.Label).ToArray(), index =>
                {
                    ResolutionPreset preset = presets[index];
                    Send(GimbalCommands.Resolution(preset.DataHigh), "录像分辨率 · " + preset.Label);
                });
                AddFieldRow("录像分辨率", select);
            }

            if (hasHdmi)
            {
                HmiSelect select = RSelect(new[] { "1080P30", "720P60" }, index =>
                {
                    HdmiOutputMode mode = index == 0 ? HdmiOutputMode.P1080P30 : HdmiOutputMode.P720P60;
                    Send(GimbalCommands.Hdmi(mode), "HDMI 输出 · " + (index == 0 ? "1080P30" : "720P60"));
                });
                AddFieldRow("HDMI 输出", select);
            }

            if (hasEv)
            {
                string[] items = { "-3.0 EV", "-2.0 EV", "-1.0 EV", "0.0 EV", "+1.0 EV", "+2.0 EV", "+3.0 EV" };
                HmiSelect select = RSelect(items, index => Send(GimbalCommands.Ev((byte)index), "曝光补偿 · " + items[index]));
                AddFieldRow("曝光补偿 EV", select);
            }

            if (hasOsd)
            {
                HmiButton on = RButton("打开", "打开 OSD", HmiIcon.None, HmiButtonKind.Secondary, null);
                HmiButton off = RButton("关闭", "关闭 OSD", HmiIcon.None, HmiButtonKind.Secondary, null);
                on.Click += (sender, args) => SendAndMark(GimbalCommands.OsdSwitch(true), "OSD 显示 · 打开", on, on, off);
                off.Click += (sender, args) => SendAndMark(GimbalCommands.OsdSwitch(false), "OSD 显示 · 关闭", off, on, off);
                AddButtonRow("OSD 显示", on, off);
            }
        }

        private void BuildZoomSection()
        {
            bool canSet = _model.Has(GimbalCapability.ZoomSet);
            bool canQuery = _model.Has(GimbalCapability.ZoomQuery);
            if (!canSet && !canQuery)
            {
                return;
            }

            AddSectionRow(
                "变倍设定",
                string.Format(CultureInfo.InvariantCulture, "范围 {0:0.0}×–{1:0.0}×", _model.ZoomMinX, _model.ZoomMaxX));
            if (canSet)
            {
                string example = _model.Id == GimbalModelId.GTZMHD10X ? "倍率，如 5" : "倍率，如 15";
                HmiTextBox input = RText(example);
                HmiButton apply = RButton("设定", "设定变倍倍率", HmiIcon.Send, HmiButtonKind.Secondary, null);
                apply.Click += (sender, args) => ApplySetZoom(input);
                input.InputKeyDown += (sender, args) =>
                {
                    if (args.KeyCode == Keys.Enter && args is KeyEventArgs)
                    {
                        args.Handled = true;
                        args.SuppressKeyPress = true;
                        ApplySetZoom(input);
                    }
                };
                AddFieldRow("指定变倍", new Control[] { input, apply }, new[] { 1f, 0.62f });
            }

            if (canQuery)
            {
                HmiButton query = RButton("查询倍率", "查询相机变倍", HmiIcon.Target, HmiButtonKind.Secondary, null);
                query.Click += (sender, args) => Send(GimbalCommands.QueryZoom(), "查询相机变倍");
                _lblZoomValue = RReadout("当前 —×");
                AddButtonRow("倍率查询", new Control[] { query, _lblZoomValue }, new[] { 0.62f, 1f });
            }
        }

        private void ApplySetZoom(HmiTextBox input)
        {
            string text = (input.Text ?? string.Empty).Trim().TrimEnd('×', 'x', 'X');
            double factor;
            if (!TryParseNumber(text, out factor))
            {
                input.HasError = true;
                Log("ERR", "指定变倍输入无效：请输入倍率数值（如 10 或 10.5）", LogLevel.Error);
                input.FocusInput();
                return;
            }

            byte[] frame;
            string error;
            if (!GimbalCommands.TrySetZoom(_model, factor, out frame, out error))
            {
                input.HasError = true;
                Log("ERR", "指定变倍被拒绝：" + error, LogLevel.Error);
                input.FocusInput();
                return;
            }

            input.HasError = false;
            Send(frame, string.Format(CultureInfo.InvariantCulture, "指定相机变倍 · {0:0.0}×", factor));
        }

        private void BuildThermalSection()
        {
            bool hasImageMode = _model.Has(GimbalCapability.ImageMode);
            bool hasPseudo = _model.Has(GimbalCapability.PseudoColor);
            bool hasBrightness = _model.Has(GimbalCapability.Brightness);
            bool hasContrast = _model.Has(GimbalCapability.Contrast);
            bool hasEZoom = _model.Has(GimbalCapability.EZoom);
            bool hasAgc = _model.Has(GimbalCapability.Agc);
            bool hasShutter = _model.Has(GimbalCapability.ShutterComp);
            bool hasScene = _model.Has(GimbalCapability.SceneComp);
            bool hasAutoShutter = _model.Has(GimbalCapability.AutoShutter);
            bool hasTempSwitch = _model.Has(GimbalCapability.TempSwitch);
            bool hasNoise = _model.Has(GimbalCapability.NoiseReduction);
            bool hasOverlay = _model.Has(GimbalCapability.Overlay);
            if (!(hasImageMode || hasPseudo || hasBrightness || hasContrast || hasEZoom || hasAgc || hasShutter || hasScene || hasAutoShutter || hasTempSwitch || hasNoise || hasOverlay))
            {
                return;
            }

            AddSectionRow("红外与图像");

            if (hasImageMode)
            {
                string[] names = { "红外", "红外画中画", "可见光", "可见光画中画" };
                var buttons = new HmiButton[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    buttons[i] = RButton(names[i], "图像模式：" + names[i], HmiIcon.None, HmiButtonKind.Secondary, null);
                    buttons[i].Click += (sender, args) =>
                        SendAndMark(GimbalCommands.ImageMode((ImageSourceMode)index), "图像模式 · " + names[index], buttons[index], buttons);
                }

                AddButtonRow("图像模式", buttons);
            }

            if (hasPseudo)
            {
                string[] colors = { "白热", "熔岩", "铁红", "热铁", "医疗", "北极", "彩虹 1", "彩虹 2", "描红", "黑热" };
                HmiSelect select = RSelect(colors, index => Send(GimbalCommands.PseudoColor((byte)index), "伪彩切换 · " + colors[index]));
                AddFieldRow("伪彩色", select);
            }

            if (hasBrightness)
            {
                AddFieldRow("亮度 (0–99)", RSlider(0, 99, 50, "{0}", value => Send(GimbalCommands.Brightness(value), "亮度设置 · " + value)));
            }

            if (hasContrast)
            {
                AddFieldRow("对比度 (0–99)", RSlider(0, 99, 50, "{0}", value => Send(GimbalCommands.Contrast(value), "对比度设置 · " + value)));
            }

            if (hasEZoom)
            {
                string[] names = { "1×", "2×", "4×", "8×" };
                string[] actions = { "无放大", "2×", "4×", "8×" };
                var buttons = new HmiButton[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    buttons[i] = RButton(names[i], "电子放大 " + actions[index], HmiIcon.None, HmiButtonKind.Secondary, null);
                    buttons[i].Click += (sender, args) =>
                        SendAndMark(GimbalCommands.ElectronicZoom((byte)index), "电子放大 · " + actions[index], buttons[index], buttons);
                }

                AddButtonRow("电子放大", buttons);
            }

            if (hasAgc)
            {
                string[] names = { "线性", "直方图", "混合" };
                var buttons = new HmiButton[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    buttons[i] = RButton(names[i], "调光算法：" + names[i], HmiIcon.None, HmiButtonKind.Secondary, null);
                    buttons[i].Click += (sender, args) =>
                        SendAndMark(GimbalCommands.Agc((AgcMode)index), "调光算法 · " + names[index], buttons[index], buttons);
                }

                AddButtonRow("调光算法", buttons);
            }

            if (hasShutter || hasScene)
            {
                var controls = new List<Control>();
                if (hasShutter)
                {
                    controls.Add(RButton("快门补偿", "快门补偿", HmiIcon.None, HmiButtonKind.Secondary,
                        () => Send(GimbalCommands.ShutterCompensation(), "快门补偿")));
                }

                if (hasScene)
                {
                    controls.Add(RButton("场景补偿", "场景补偿", HmiIcon.None, HmiButtonKind.Secondary,
                        () => Send(GimbalCommands.SceneCompensation(), "场景补偿")));
                }

                AddButtonRow("图像补偿", controls.ToArray());
            }

            if (hasAutoShutter)
            {
                HmiButton on = RButton("打开", "打开自动快门", HmiIcon.None, HmiButtonKind.Secondary, null);
                HmiButton off = RButton("关闭", "关闭自动快门", HmiIcon.None, HmiButtonKind.Secondary, null);
                on.Click += (sender, args) => SendAndMark(GimbalCommands.AutoShutter(true), "自动打快门 · 开", on, on, off);
                off.Click += (sender, args) => SendAndMark(GimbalCommands.AutoShutter(false), "自动打快门 · 关", off, on, off);
                AddButtonRow("自动快门", on, off);
            }

            if (hasTempSwitch)
            {
                HmiButton on = RButton("打开", "打开测温总开关", HmiIcon.None, HmiButtonKind.Secondary, null);
                HmiButton off = RButton("关闭", "关闭测温总开关", HmiIcon.None, HmiButtonKind.Secondary, null);
                on.Click += (sender, args) => SendAndMark(GimbalCommands.TemperatureSwitch(true), "测温总开关 · 开", on, on, off);
                off.Click += (sender, args) => SendAndMark(GimbalCommands.TemperatureSwitch(false), "测温总开关 · 关", off, on, off);
                AddButtonRow("测温总开关", on, off);
            }

            if (hasNoise)
            {
                HmiButton on = RButton("打开", "打开去噪", HmiIcon.None, HmiButtonKind.Secondary, null);
                HmiButton off = RButton("关闭", "关闭去噪", HmiIcon.None, HmiButtonKind.Secondary, null);
                on.Click += (sender, args) => SendAndMark(GimbalCommands.NoiseReduction(true), "去噪开关 · 开", on, on, off);
                off.Click += (sender, args) => SendAndMark(GimbalCommands.NoiseReduction(false), "去噪开关 · 关", off, on, off);
                AddButtonRow("去噪开关", on, off);
            }

            if (hasOverlay)
            {
                string[] names = { "温度开", "温度关", "经纬度开", "经纬度关" };
                OverlayMode[] modes = { OverlayMode.OnTemperature, OverlayMode.OffTemperature, OverlayMode.OnLatLon, OverlayMode.OffLatLon };
                var buttons = new HmiButton[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    buttons[i] = RButton(names[i], "叠加开关：" + names[i], HmiIcon.None, HmiButtonKind.Secondary, null);
                    buttons[i].Click += (sender, args) =>
                        SendAndMark(GimbalCommands.Overlay(modes[index]), "叠加开关 · " + names[index], buttons[index], buttons);
                }

                AddButtonRow("OSD 叠加", buttons);
            }
        }

        private void BuildCalibrationSection()
        {
            AddSectionRow("标定与辅助", _model.Has(GimbalCapability.Calibration) ? "校漂时保持云台静止" : null);

            if (_model.Has(GimbalCapability.Calibration))
            {
                HmiButton start = RButton("开始校漂", "开始云台校漂", HmiIcon.Calibrate, HmiButtonKind.Secondary, null);
                HmiButton stop = RButton("停止校漂", "停止云台校漂", HmiIcon.Stop, HmiButtonKind.Secondary, null);
                start.Click += (sender, args) =>
                {
                    if (Send(GimbalCommands.CalibrationStart(), "开始校漂"))
                    {
                        SetCalibrationStatus("已发送开始指令，等待反馈…", Theme.Warn);
                    }
                };
                stop.Click += (sender, args) =>
                {
                    if (Send(GimbalCommands.CalibrationStop(), "停止校漂"))
                    {
                        SetCalibrationStatus("已发送停止指令，等待反馈…", Theme.TextDim);
                    }
                };
                _lblCalibValue = RReadout(_calibStatus);
                _lblCalibValue.TextColor = _calibStatusColor;
                AddButtonRow("云台校漂", start, stop);
                AddButtonRow("校漂状态", new Control[] { _lblCalibValue }, new[] { 1f });
            }

            if (_model.Has(GimbalCapability.TimeSync))
            {
                HmiButton sync = RButton("同步系统时间", "同步系统时间到相机", HmiIcon.Sync, HmiButtonKind.Secondary, null);
                sync.Click += (sender, args) =>
                {
                    DateTime now = DateTime.Now;
                    Send(GimbalCommands.TimeSync(now), "授时 · " + now.ToString("yyyy-MM-dd HH:mm:ss"));
                };
                AddButtonRow("相机授时", sync);
            }

            if (_model.Has(GimbalCapability.LatLon))
            {
                HmiTextBox lon = RText("经度, 如 113.9");
                HmiTextBox lat = RText("纬度, 如 22.5");
                HmiTextBox alt = RText("海拔 m, 如 50");
                HmiButton inject = RButton("注入", "注入经纬度", HmiIcon.Send, HmiButtonKind.Secondary, null);
                inject.Click += (sender, args) => ApplyLatLon(lon, lat, alt);
                AddFieldRow("经纬度 (° · WGS84)", new Control[] { lon, lat }, new[] { 1f, 1f });
                AddFieldRow("海拔 / 注入", new Control[] { alt, inject }, new[] { 1f, 0.62f });
            }

            if (_model.Has(GimbalCapability.LaserRange))
            {
                HmiButton query = RButton("查询距离", "查询激光测距距离", HmiIcon.Laser, HmiButtonKind.Secondary, null);
                query.Click += (sender, args) => Send(GimbalCommands.LaserRangeQuery(), "查询激光测距距离");
                _lblLaserValue = RReadout("当前 — m");
                AddButtonRow("激光测距", new Control[] { query, _lblLaserValue }, new[] { 0.62f, 1f });
            }
        }

        private void ApplyLatLon(HmiTextBox lonBox, HmiTextBox latBox, HmiTextBox altBox)
        {
            double lon, lat, alt;
            bool okLon = TryParseNumber(lonBox.Text, out lon);
            bool okLat = TryParseNumber(latBox.Text, out lat);
            bool okAlt = TryParseNumber(altBox.Text, out alt);
            lonBox.HasError = !okLon;
            latBox.HasError = !okLat;
            altBox.HasError = !okAlt;
            if (!okLon || !okLat || !okAlt)
            {
                Log("ERR", "经纬度注入失败：经度、纬度、海拔均须为有效数字", LogLevel.Error);
                return;
            }

            try
            {
                byte[] frame = GimbalCommands.LatLon(lon, lat, alt);
                lonBox.HasError = false;
                latBox.HasError = false;
                altBox.HasError = false;
                Send(frame, string.Format(CultureInfo.InvariantCulture, "经纬度注入 · 经度 {0:0.000000}° / 纬度 {1:0.000000}° / 海拔 {2:0.0} m", lon, lat, alt));
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException || ex is OverflowException)
            {
                Log("ERR", "经纬度注入失败：" + ex.Message, LogLevel.Error);
                if (ex.Message.Contains("经度"))
                {
                    lonBox.HasError = true;
                }
                else if (ex.Message.Contains("纬度"))
                {
                    latBox.HasError = true;
                }
                else if (ex.Message.Contains("海拔"))
                {
                    altBox.HasError = true;
                }
            }
        }

        // =====================================================================
        // UVC 相机
        // =====================================================================

        private void RefreshCameras(bool initial)
        {
            List<CameraDeviceInfo> list;
            try
            {
                list = _camera.Enumerate();
            }
            catch (Exception ex)
            {
                Log("ERR", "枚举 UVC 相机失败：" + ex.Message, LogLevel.Error);
                _videoView.ShowMessage("无法枚举相机", ex.Message);
                return;
            }

            if (list.Count == 0)
            {
                _suppressCameraEvents = true;
                _cameras = list;
                _selCamera.SetItems(Array.Empty<string>(), -1);
                _selCamera.Placeholder = "未检测到 UVC 相机";
                _suppressCameraEvents = false;
                _selectedCamera = null;
                _cameraRunning = false;
                _camera.StopAsync();
                _videoView.ShowMessage("未检测到 UVC 相机", "请连接 UVC 相机后点击「刷新」");
                if (!initial)
                {
                    Log("SYS", "未发现 UVC 相机", LogLevel.Warn);
                }
                else
                {
                    Log("SYS", "未发现 UVC 相机 · 可连接相机后点击「刷新」", LogLevel.Warn);
                }

                return;
            }

            string previousMoniker = _selectedCamera != null ? _selectedCamera.MonikerString : null;
            int index = previousMoniker == null ? -1 : list.FindIndex(c => c.MonikerString == previousMoniker);
            if (index < 0)
            {
                index = 0;
            }

            CameraDeviceInfo chosen = list[index];
            bool same = _selectedCamera != null && _selectedCamera.MonikerString == chosen.MonikerString;
            _suppressCameraEvents = true;
            _cameras = list;
            _selCamera.Placeholder = "选择 USB 相机";
            _selCamera.SetItems(list.Select(c => c.Name).ToArray(), index);
            _suppressCameraEvents = false;
            _selectedCamera = chosen;

            if (!same || !_cameraRunning || initial)
            {
                StartCameraSwitch(chosen, initial ? "打开相机" : "重新打开相机");
            }
            else
            {
                Log("SYS", "相机列表已刷新 · 保持当前画面：" + chosen.Name + "（共 " + list.Count + " 台）", LogLevel.Info);
            }
        }

        private void CameraSelectorChanged(object sender, EventArgs e)
        {
            if (_suppressCameraEvents)
            {
                return;
            }

            int index = _selCamera.SelectedIndex;
            if (index < 0 || index >= _cameras.Count)
            {
                return;
            }

            CameraDeviceInfo chosen = _cameras[index];
            if (_selectedCamera != null && _selectedCamera.MonikerString == chosen.MonikerString)
            {
                return;
            }

            _selectedCamera = chosen;
            StartCameraSwitch(chosen, "切换相机");
        }

        private void StartCameraSwitch(CameraDeviceInfo camera, string verb)
        {
            _cameraRunning = false;
            Log("SYS", verb + " → " + camera.Name, LogLevel.Info);
            _videoView.ShowMessage("正在打开相机", camera.Name);
            _camera.SwitchAsync(camera);
        }

        private void OnCameraFrame(Bitmap frame)
        {
            if (frame == null)
            {
                return;
            }

            if (IsDisposed || Disposing || _videoView.IsDisposed)
            {
                frame.Dispose();
                return;
            }

            _videoView.SetFrame(frame);
        }

        private void OnCameraState(CameraState state)
        {
            if (state == null)
            {
                return;
            }

            CameraDeviceInfo selected = _selectedCamera;
            if (selected != null && state.Device != null && !string.Equals(state.Device.MonikerString, selected.MonikerString, StringComparison.Ordinal))
            {
                // 忽略已切换走的旧相机状态。
                return;
            }

            SafeUi(() =>
            {
                _cameraRunning = state.IsRunning;
                string name = state.Device != null ? state.Device.Name : (selected != null ? selected.Name : "USB 相机");
                if (state.IsRunning)
                {
                    if (!_videoView.HasFrame)
                    {
                        _videoView.ShowMessage("正在接收视频流", name + " · 等待画面…", name);
                    }

                    Log("SYS", state.Message, LogLevel.Info);
                }
                else if (state.Message != null && state.Message.StartsWith("正在打开", StringComparison.Ordinal))
                {
                    _videoView.ShowMessage("正在打开相机", name + " · 请稍候…");
                }
                else if (state.Device != null)
                {
                    _videoView.ShowMessage("视频不可用", state.Message);
                    Log("ERR", state.Message, LogLevel.Error);
                }
                else
                {
                    _videoView.ShowMessage("视频未运行", state.Message);
                }
            });
        }

        // =====================================================================
        // 定时器
        // =====================================================================

        private void OnUiTick()
        {
            bool needPaint = _videoView.ConsumeNewFrame();
            if (needPaint && !IsDisposed && !_videoView.IsDisposed)
            {
                // VideoView 是独立子窗口，仅 Invalidate 主窗体不会触发它的重绘。
                _videoView.Invalidate();
            }

            CheckAngleResponseTimeout();

            _uiTick++;
            if (_uiTick >= 15)
            {
                _uiTick = 0;
                if (!IsDisposed)
                {
                    Invalidate();
                }

                // 自动查询（仅在串口打开时下发，不逐条记录 TX，RX 反馈照常显示）。
                if (_autoQuery && _link.IsOpen && _holdGroup != HoldGroup.Zoom && _holdGroup != HoldGroup.Focus)
                {
                    DateTime now = DateTime.UtcNow;
                    if ((now - _lastAutoQueryUtc).TotalMilliseconds >= 500)
                    {
                        _lastAutoQueryUtc = now;
                        if (!_angleWaitWarned)
                        {
                            _lastAngleQueryUtc = now;
                            _unparsedBytesAtQuery = _unparsedBytes;
                        }

                        WriteSilent(GimbalCommands.QueryAngle());
                    }
                }
            }
        }
    }
}
