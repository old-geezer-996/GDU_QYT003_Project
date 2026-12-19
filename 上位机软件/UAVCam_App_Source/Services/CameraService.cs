using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AForge.Video;
using AForge.Video.DirectShow;

namespace UAVCam.Services
{
    /// <summary>一个系统 UVC / DirectShow 视频输入设备。</summary>
    public sealed class CameraDeviceInfo
    {
        public CameraDeviceInfo(string name, string monikerString)
        {
            Name = name;
            MonikerString = monikerString;
        }

        public string Name { get; }
        public string MonikerString { get; }

        public override string ToString()
        {
            return Name;
        }
    }

    public sealed class CameraState
    {
        public CameraState(bool isRunning, string message, CameraDeviceInfo device)
        {
            IsRunning = isRunning;
            Message = message ?? string.Empty;
            Device = device;
        }

        public bool IsRunning { get; }
        public string Message { get; }
        public CameraDeviceInfo Device { get; }
    }

    /// <summary>
    /// UVC 相机服务：通过 AForge.Video.DirectShow 枚举系统 USB 相机，按需启动 / 停止 / 切换取流。
    /// 取流、切换操作在后台串行执行，不阻塞 UI 线程。
    /// </summary>
    public sealed class CameraService : IDisposable
    {
        private readonly object _stateLock = new object();
        private readonly object _queueLock = new object();
        private Task _queueTail = Task.CompletedTask;
        private VideoCaptureDevice _device;
        private int _generation;

        /// <summary>新帧回调（工作线程触发，位图所有权移交订阅者，由订阅者负责 Dispose）。</summary>
        public event Action<Bitmap> FrameReady;

        /// <summary>相机状态变化（工作线程触发）。</summary>
        public event Action<CameraState> StateChanged;

        /// <summary>枚举当前系统 USB 视频输入设备；失败时抛出带说明的异常。</summary>
        public List<CameraDeviceInfo> Enumerate()
        {
            var result = new List<CameraDeviceInfo>();
            try
            {
                var collection = new FilterInfoCollection(FilterCategory.VideoInputDevice);
                var nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (FilterInfo info in collection)
                {
                    if (info == null || string.IsNullOrWhiteSpace(info.MonikerString))
                    {
                        continue;
                    }

                    string baseName = string.IsNullOrWhiteSpace(info.Name) ? "USB 相机" : info.Name.Trim();
                    int count;
                    nameCounts.TryGetValue(baseName, out count);
                    count++;
                    nameCounts[baseName] = count;
                    string displayName = count == 1 ? baseName : baseName + " #" + count;
                    result.Add(new CameraDeviceInfo(displayName, info.MonikerString));
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("枚举 USB 相机失败：" + ex.Message, ex);
            }

            return result;
        }

        /// <summary>切换到指定相机；会自动停止当前相机。返回的任务在切换流程结束后完成。</summary>
        public Task SwitchAsync(CameraDeviceInfo camera)
        {
            if (camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }

            int generation = NextGeneration();
            return Enqueue(() =>
            {
                StopCurrentDevice();
                if (generation != CurrentGeneration())
                {
                    return;
                }

                StartDevice(camera, generation);
            });
        }

        /// <summary>停止当前相机并清空画面。</summary>
        public Task StopAsync()
        {
            NextGeneration();
            return Enqueue(() =>
            {
                StopCurrentDevice();
                RaiseState(new CameraState(false, "相机已停止", null));
            });
        }

        /// <summary>同步停止（用于窗口关闭时清理资源）。</summary>
        public void StopNow()
        {
            NextGeneration();
            StopCurrentDevice();
        }

        private int NextGeneration()
        {
            lock (_stateLock)
            {
                _generation++;
                return _generation;
            }
        }

        private int CurrentGeneration()
        {
            lock (_stateLock)
            {
                return _generation;
            }
        }

        private Task Enqueue(Action work)
        {
            lock (_queueLock)
            {
                _queueTail = _queueTail.ContinueWith(
                    _ =>
                    {
                        try
                        {
                            work();
                        }
                        catch (Exception ex)
                        {
                            RaiseState(new CameraState(false, "相机操作异常：" + ex.Message, null));
                        }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
                return _queueTail;
            }
        }

        private void StartDevice(CameraDeviceInfo camera, int generation)
        {
            VideoCaptureDevice device = null;
            try
            {
                RaiseState(new CameraState(false, "正在打开相机：" + camera.Name, camera));
                device = new VideoCaptureDevice(camera.MonikerString);
                TryApplyPreferredFormat(device);

                int capturedGeneration = generation;
                device.NewFrame += (sender, args) =>
                {
                    if (capturedGeneration != CurrentGeneration())
                    {
                        return;
                    }

                    Bitmap frame = args.Frame;
                    if (frame == null)
                    {
                        return;
                    }

                    Bitmap copy = null;
                    try
                    {
                        Rectangle rect = new Rectangle(0, 0, frame.Width, frame.Height);
                        copy = frame.Clone(rect, frame.PixelFormat);
                    }
                    catch
                    {
                        try
                        {
                            copy = new Bitmap(frame);
                        }
                        catch
                        {
                            copy = null;
                        }
                    }

                    if (copy == null)
                    {
                        return;
                    }

                    if (capturedGeneration != CurrentGeneration())
                    {
                        copy.Dispose();
                        return;
                    }

                    var handler = FrameReady;
                    if (handler == null)
                    {
                        copy.Dispose();
                        return;
                    }

                    try
                    {
                        handler(copy);
                    }
                    catch
                    {
                        copy.Dispose();
                    }
                };

                device.VideoSourceError += (sender, args) =>
                {
                    if (capturedGeneration == CurrentGeneration())
                    {
                        RaiseState(new CameraState(false, "相机错误：" + args.Description, camera));
                    }
                };

                device.PlayingFinished += (sender, args) =>
                {
                    if (capturedGeneration == CurrentGeneration())
                    {
                        RaiseState(new CameraState(false, "相机画面已停止（" + args + "）", camera));
                    }
                };

                lock (_stateLock)
                {
                    if (generation != _generation)
                    {
                        SafeStopDevice(device);
                        return;
                    }

                    _device = device;
                }

                device.Start();

                if (generation == CurrentGeneration())
                {
                    RaiseState(new CameraState(true, "正在预览：" + camera.Name, camera));
                }
            }
            catch (Exception ex)
            {
                lock (_stateLock)
                {
                    if (ReferenceEquals(_device, device))
                    {
                        _device = null;
                    }
                }

                SafeStopDevice(device);
                if (generation == CurrentGeneration())
                {
                    RaiseState(new CameraState(false, "无法启动相机：" + ex.Message, camera));
                }
            }
        }

        private static void TryApplyPreferredFormat(VideoCaptureDevice device)
        {
            try
            {
                VideoCapabilities[] capabilities = device.VideoCapabilities;
                if (capabilities == null || capabilities.Length == 0)
                {
                    return;
                }

                // 优先 720p 中帧率最高的一档；若相机不支持 720p，则取像素最多的默认档位。
                VideoCapabilities preferred = capabilities
                    .Where(c => c.FrameSize.Width == 1280 && c.FrameSize.Height == 720)
                    .OrderByDescending(c => c.AverageFrameRate)
                    .FirstOrDefault();
                if (preferred == null)
                {
                    preferred = capabilities
                        .OrderByDescending(c => (long)c.FrameSize.Width * c.FrameSize.Height)
                        .ThenByDescending(c => c.AverageFrameRate)
                        .FirstOrDefault();
                }

                if (preferred == null)
                {
                    return;
                }

                device.VideoResolution = preferred;
            }
            catch
            {
                // 某些驱动不报告能力列表，保持默认格式即可。
            }
        }

        private void StopCurrentDevice()
        {
            VideoCaptureDevice device;
            lock (_stateLock)
            {
                device = _device;
                _device = null;
            }

            SafeStopDevice(device);
        }

        private static void SafeStopDevice(VideoCaptureDevice device)
        {
            if (device == null)
            {
                return;
            }

            try
            {
                if (device.IsRunning)
                {
                    device.SignalToStop();
                }
            }
            catch
            {
                // 忽略停止信令异常。
            }

            try
            {
                device.WaitForStop();
            }
            catch
            {
                // 忽略等待停止异常。
            }
        }

        private void RaiseState(CameraState state)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                try
                {
                    handler(state);
                }
                catch
                {
                    // 忽略订阅者异常。
                }
            }
        }

        public void Dispose()
        {
            StopNow();
        }
    }
}
