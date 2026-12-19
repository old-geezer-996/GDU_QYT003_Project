using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using UAVCam.Protocol;

namespace UAVCam.Services
{
    /// <summary>
    /// USB 转串口链路：封装 SerialPort 的打开 / 关闭 / 发送 / 异步接收与协议解析。
    /// 所有事件都可能在工作线程触发，界面层需自行切回 UI 线程。
    /// </summary>
    public sealed class SerialLink : IDisposable
    {
        private readonly object _sync = new object();
        private readonly object _writeSync = new object();
        private SerialPort _port;
        private FeedbackParser _parser;
        private SerialSettings _settings;
        private int _session;
        private Action<IReadOnlyList<FeedbackFrame>> _framesReceivedHandler;
        private readonly List<FeedbackFrame> _pendingFrames = new List<FeedbackFrame>();

        /// <summary>成功发送一帧后触发（参数为完整帧）。</summary>
        public event Action<byte[]> FrameTransmitted;

        /// <summary>收到原始字节后触发（按读取块）。</summary>
        public event Action<byte[]> RawReceived;

        /// <summary>
        /// 收到无法解析为协议帧的字节时触发（按读取块）。正常通信时不会触发；
        /// 接线极性错误、未共地或波特率不匹配时会产生大量此类字节，供界面日志做诊断。
        /// </summary>
        public event Action<byte[]> UnparsedReceived;

        /// <summary>
        /// 解析出一条或多条反馈帧后触发。若订阅前已有反馈到达（例如启动向导已打开串口、
        /// 主窗口尚未接管期间收到的握手帧），会在订阅时补发，避免丢失上电握手信息。
        /// </summary>
        public event Action<IReadOnlyList<FeedbackFrame>> FramesReceived
        {
            add
            {
                if (value == null)
                {
                    return;
                }

                IReadOnlyList<FeedbackFrame> pending = null;
                lock (_sync)
                {
                    _framesReceivedHandler += value;
                    if (_pendingFrames.Count > 0)
                    {
                        pending = _pendingFrames.ToArray();
                        _pendingFrames.Clear();
                    }
                }

                if (pending != null)
                {
                    try
                    {
                        value(pending);
                    }
                    catch
                    {
                        // 忽略订阅者异常。
                    }
                }
            }
            remove
            {
                lock (_sync)
                {
                    _framesReceivedHandler -= value;
                }
            }
        }

        /// <summary>读取过程中出现异常时触发。</summary>
        public event Action<string> LinkError;

        public bool IsOpen
        {
            get
            {
                lock (_sync)
                {
                    return _port != null && _port.IsOpen;
                }
            }
        }

        public SerialSettings Settings
        {
            get
            {
                lock (_sync)
                {
                    return _settings != null ? _settings.Clone() : null;
                }
            }
        }

        public static string[] GetAvailablePortNames()
        {
            try
            {
                return SerialPort.GetPortNames()
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(ParsePortNumber)
                    .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        private static int ParsePortNumber(string portName)
        {
            if (string.IsNullOrEmpty(portName))
            {
                return int.MaxValue;
            }

            int number;
            if (int.TryParse(new string(portName.Where(char.IsDigit).ToArray()), out number))
            {
                return number;
            }

            return int.MaxValue;
        }

        /// <summary>打开串口；失败时抛出带中文说明的异常，原串口状态保持不变。</summary>
        public void Open(SerialSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (string.IsNullOrWhiteSpace(settings.PortName))
            {
                throw new InvalidOperationException("未选择串口，请先选择 USB 转串口对应的 COM 端口。");
            }

            SerialPort port = null;
            int session;
            lock (_sync)
            {
                if (_port != null)
                {
                    throw new InvalidOperationException("串口已打开，请先关闭当前串口。");
                }

                try
                {
                    port = new SerialPort(settings.PortName.Trim(), settings.BaudRate, settings.Parity, settings.DataBits, settings.StopBits)
                    {
                        Handshake = Handshake.None,
                        DtrEnable = false,
                        RtsEnable = false,
                        ReadTimeout = 200,
                        WriteTimeout = 800,
                        ReadBufferSize = 4096,
                        WriteBufferSize = 2048
                    };
                    port.DataReceived += OnDataReceived;
                    port.ErrorReceived += OnErrorReceived;
                    port.Open();
                    try
                    {
                        port.DiscardInBuffer();
                        port.DiscardOutBuffer();
                    }
                    catch
                    {
                        // 某些 USB 转串口驱动不支持清空缓冲区，可忽略。
                    }
                }
                catch (UnauthorizedAccessException ex)
                {
                    SafeDispose(port);
                    throw new InvalidOperationException("无法打开 " + settings.PortName + "：串口被其他程序占用或无访问权限。", ex);
                }
                catch (ArgumentException ex)
                {
                    SafeDispose(port);
                    throw new InvalidOperationException("串口参数组合无效：" + ex.Message + "（例如 1.5 停止位仅适用于 5 数据位）", ex);
                }
                catch (IOException ex)
                {
                    SafeDispose(port);
                    throw new InvalidOperationException("无法打开 " + settings.PortName + "：" + ex.Message + "。请检查 USB 转串口是否已插入，或刷新串口列表。", ex);
                }
                catch (Exception ex)
                {
                    SafeDispose(port);
                    throw new InvalidOperationException("无法打开 " + settings.PortName + "：" + ex.Message, ex);
                }

                _session++;
                session = _session;
                _parser = new FeedbackParser();
                _pendingFrames.Clear();
                _settings = settings.Clone();
                _settings.PortName = settings.PortName.Trim();
                _port = port;
            }
        }

        /// <summary>关闭串口，可重复调用。</summary>
        public void Close()
        {
            SerialPort port;
            lock (_sync)
            {
                port = _port;
                _port = null;
                _settings = null;
                _parser = null;
                _pendingFrames.Clear();
                _session++;
            }

            if (port == null)
            {
                return;
            }

            try
            {
                port.DataReceived -= OnDataReceived;
                port.ErrorReceived -= OnErrorReceived;
            }
            catch
            {
                // 忽略解除事件绑定时的异常。
            }

            try
            {
                if (port.IsOpen)
                {
                    port.Close();
                }
            }
            catch
            {
                // 关闭阶段忽略驱动层异常。
            }

            SafeDispose(port);
        }

        /// <summary>发送一帧指令；失败时抛出带中文说明的异常。</summary>
        public void Write(byte[] frame)
        {
            if (frame == null || frame.Length == 0)
            {
                throw new ArgumentException("待发送帧不能为空。", nameof(frame));
            }

            SerialPort port;
            lock (_sync)
            {
                port = _port;
                if (port == null || !port.IsOpen)
                {
                    throw new InvalidOperationException("串口未打开，指令未发送。");
                }
            }

            try
            {
                lock (_writeSync)
                {
                    port.Write(frame, 0, frame.Length);
                }
            }
            catch (TimeoutException ex)
            {
                throw new InvalidOperationException("串口发送超时，请检查连接。", ex);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
            {
                throw new InvalidOperationException("串口发送失败：" + ex.Message, ex);
            }

            var handler = FrameTransmitted;
            if (handler != null)
            {
                try
                {
                    handler(frame);
                }
                catch
                {
                    // 日志订阅者异常不应影响串口收发。
                }
            }
        }

        private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            SerialPort port;
            FeedbackParser parser;
            int session;
            lock (_sync)
            {
                port = _port;
                parser = _parser;
                session = _session;
            }

            if (port == null || parser == null)
            {
                return;
            }

            try
            {
                // DataReceived 在线程池线程触发；循环读取当前可用字节，避免残留。
                int guard = 0;
                while (guard++ < 64)
                {
                    if (!IsCurrent(port, session) || !port.IsOpen)
                    {
                        return;
                    }

                    int available = port.BytesToRead;
                    if (available <= 0)
                    {
                        return;
                    }

                    var buffer = new byte[Math.Min(available, 4096)];
                    int read = port.Read(buffer, 0, buffer.Length);
                    if (read <= 0)
                    {
                        return;
                    }

                    var chunk = new byte[read];
                    Buffer.BlockCopy(buffer, 0, chunk, 0, read);

                    var rawHandler = RawReceived;
                    if (rawHandler != null)
                    {
                        try
                        {
                            rawHandler(chunk);
                        }
                        catch
                        {
                            // 忽略订阅者异常。
                        }
                    }

                    // 解析器仅在本串口会话的读取线程 / 事件中串行使用。
                    var discarded = new List<byte>();
                    var frames = parser.Push(chunk, 0, read, discarded);
                    if (frames.Count > 0)
                    {
                        DispatchFrames(frames);
                    }

                    if (discarded.Count > 0)
                    {
                        // 整块都没有有效帧时按原样上报整块（含仍留在解析器缓冲里的尾字节），
                        // 这样反相回波的特征头不会被截断；否则只上报被丢弃的字节。
                        byte[] unparsed = frames.Count == 0 ? chunk : discarded.ToArray();
                        var unparsedHandler = UnparsedReceived;
                        if (unparsedHandler != null)
                        {
                            try
                            {
                                unparsedHandler(unparsed);
                            }
                            catch
                            {
                                // 忽略订阅者异常。
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is ObjectDisposedException)
            {
                if (IsCurrent(port, session))
                {
                    var errorHandler = LinkError;
                    if (errorHandler != null)
                    {
                        try
                        {
                            errorHandler("读取串口数据失败：" + ex.Message);
                        }
                        catch
                        {
                            // 忽略订阅者异常。
                        }
                    }
                }
            }
        }

        private bool IsCurrent(SerialPort port, int session)
        {
            lock (_sync)
            {
                return ReferenceEquals(_port, port) && _session == session;
            }
        }

        private void DispatchFrames(IReadOnlyList<FeedbackFrame> frames)
        {
            Action<IReadOnlyList<FeedbackFrame>> handler;
            lock (_sync)
            {
                handler = _framesReceivedHandler;
                if (handler == null)
                {
                    // 尚无订阅者时暂存（最多保留 32 帧），等界面接管后补发。
                    foreach (FeedbackFrame frame in frames)
                    {
                        _pendingFrames.Add(frame);
                    }

                    if (_pendingFrames.Count > 32)
                    {
                        _pendingFrames.RemoveRange(0, _pendingFrames.Count - 32);
                    }

                    return;
                }
            }

            try
            {
                handler(frames);
            }
            catch
            {
                // 忽略订阅者异常。
            }
        }

        private void OnErrorReceived(object sender, SerialErrorReceivedEventArgs e)
        {
            if (!IsOpen)
            {
                return;
            }

            var handler = LinkError;
            if (handler != null)
            {
                try
                {
                    handler("串口硬件错误：" + e.EventType);
                }
                catch
                {
                    // 忽略订阅者异常。
                }
            }
        }

        private static void SafeDispose(SerialPort port)
        {
            if (port == null)
            {
                return;
            }

            try
            {
                port.Dispose();
            }
            catch
            {
                // 忽略释放异常。
            }
        }

        public void Dispose()
        {
            Close();
        }
    }
}
