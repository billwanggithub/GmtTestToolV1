using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HidSharp;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 簡化的 HID 裝置實例
    /// 只負責核心 HID 操作，認證和背景讀取委託給專門的服務
    /// </summary>
    public partial class HidDeviceInstanceSimplified : IDisposable
    {
        private readonly HidDeviceConfig _config;
        private readonly SemaphoreSlim _hidLock = new(1, 1);
        private readonly HidAuthenticator _authenticator;
        private readonly ILogger? _logger;

        private HidDevice? _device;
        private HidStream? _stream;
        private HidReportReader? _reportReader;
        private bool _isAuthenticated;
        private bool _disposed;

        /// <summary>
        /// HID 報告解析器
        /// </summary>
        public HidReportParser ReportParser { get; }

        /// <summary>
        /// 是否已連接並認證
        /// </summary>
        public bool IsConnected => _stream != null && _isAuthenticated;

        /// <summary>
        /// 是否已開啟但未認證
        /// </summary>
        public bool IsDetected => _stream != null && !_isAuthenticated;

        /// <summary>
        /// 連接狀態
        /// </summary>
        public HidConnectionState ConnectionState
        {
            get
            {
                if (_stream == null) return HidConnectionState.Disconnected;
                if (!_isAuthenticated) return HidConnectionState.Detected;
                return HidConnectionState.Connected;
            }
        }

        /// <summary>
        /// 裝置配置
        /// </summary>
        public HidDeviceConfig Config => _config;

        /// <summary>
        /// 連接狀態變更事件
        /// </summary>
        public event EventHandler<HidConnectionState>? ConnectionStateChanged;

        /// <summary>
        /// 認證失敗事件
        /// </summary>
        public event EventHandler<string>? AuthenticationFailed;

        /// <summary>
        /// HID 輸入接收事件
        /// </summary>
        public event EventHandler<HidReportReceivedEventArgs>? HidInputReceived;

        public HidDeviceInstanceSimplified(HidDeviceConfig config, ILogger? logger = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger;
            _authenticator = new HidAuthenticator(logger);

            ReportParser = new HidReportParser
            {
                UseReportHeader = _config.UseReportHeader
            };

            if (_config.EnableLogging)
            {
                ReportParser.DebugBufferReceived += (s, msg) => _logger?.Debug($"[HID Parser] {msg}");
            }
        }

        /// <summary>
        /// 連接到裝置
        /// </summary>
        public async Task<bool> ConnectAsync()
        {
            ThrowIfDisposed();

            try
            {
                var deviceList = DeviceList.Local;
                _device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();

                if (_device == null)
                {
                    LogMessage("未找到裝置");
                    return false;
                }

                _stream = _device.Open();
                _isAuthenticated = false;

                LogMessage("裝置已開啟，開始認證...");

                // 執行認證
                bool authenticated = await AuthenticateAsync();

                if (!authenticated)
                {
                    AuthenticationFailed?.Invoke(this, "認證失敗");
                    ConnectionStateChanged?.Invoke(this, HidConnectionState.Detected);
                    return false;
                }

                _isAuthenticated = true;
                LogMessage("認證成功");
                ConnectionStateChanged?.Invoke(this, HidConnectionState.Connected);

                // 啟動背景讀取（如果啟用）
                if (_config.EnableBackgroundReading)
                {
                    StartBackgroundReading();
                }

                // 觸發連接回調
                if (_config.OnDeviceConnected != null)
                {
                    await _config.OnDeviceConnected();
                }

                return true;
            }
            catch (Exception ex)
            {
                LogMessage($"連接失敗：{ex.Message}");
                _isAuthenticated = false;
                return false;
            }
        }

        /// <summary>
        /// 斷開連接
        /// </summary>
        public async Task DisconnectAsync()
        {
            // 停止背景讀取
            if (_reportReader != null)
            {
                await _reportReader.StopAsync();
                _reportReader.Dispose();
                _reportReader = null;
            }

            _stream?.Close();
            _stream = null;
            _device = null;
            _isAuthenticated = false;

            LogMessage("裝置已斷開");
            ConnectionStateChanged?.Invoke(this, HidConnectionState.Disconnected);

            // 觸發斷開回調
            if (_config.OnDeviceRemoved != null)
            {
                await _config.OnDeviceRemoved();
            }
        }

        /// <summary>
        /// 執行認證
        /// </summary>
        private async Task<bool> AuthenticateAsync()
        {
            // 如果沒有配置認證，則自動通過
            if (!HidAuthenticator.RequiresAuthentication(_config.AuthenticationCommand, _config.ExpectedAuthResponse))
            {
                LogMessage("跳過認證（未配置）");
                return true;
            }

            try
            {
                return await _authenticator.AuthenticateAsync(
                    _stream!,
                    _config.AuthenticationCommand!,
                    _config.ExpectedAuthResponse!,
                    _config.UseReportHeader,
                    _config.ReportSize,
                    _config.AuthenticationTimeout);
            }
            catch (Exception ex)
            {
                LogMessage($"認證錯誤：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 啟動背景讀取
        /// </summary>
        public void StartBackgroundReading()
        {
            ThrowIfDisposed();

            if (!IsConnected)
            {
                LogMessage("無法開始背景讀取：裝置未連接");
                return;
            }

            if (_reportReader != null && _reportReader.IsReading)
            {
                LogMessage("背景讀取已在執行");
                return;
            }

            _reportReader = new HidReportReader(ReportParser, _config.ReportSize, _logger);
            _reportReader.ReportReceived += (s, e) => HidInputReceived?.Invoke(this, e);
            _reportReader.Start(_stream!);

            LogMessage("背景讀取已開始");
        }

        /// <summary>
        /// 停止背景讀取
        /// </summary>
        public async Task StopBackgroundReadingAsync()
        {
            if (_reportReader != null)
            {
                await _reportReader.StopAsync();
                _reportReader.Dispose();
                _reportReader = null;
                LogMessage("背景讀取已停止");
            }
        }

        /// <summary>
        /// 發送命令
        /// </summary>
        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var cmdBytes = ParseCommandWithHexValues(command);

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                await SendDataInternalAsync(cmdBytes, 0xA1, cancellationToken);
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 發送 Flash 資料
        /// </summary>
        public async Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                await SendDataInternalAsync(data, 0xA2, cancellationToken);
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 發送混合資料
        /// </summary>
        public async Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (!_config.UseReportHeader)
                throw new NotSupportedException("混合資料傳輸僅支援 ReportHeader 模式");

            var cmdBytes = Encoding.ASCII.GetBytes(command);
            var totalPayload = new byte[cmdBytes.Length + data.Length];
            Array.Copy(cmdBytes, 0, totalPayload, 0, cmdBytes.Length);
            Array.Copy(data, 0, totalPayload, cmdBytes.Length, data.Length);

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                await SendDataInternalAsync(totalPayload, 0xA1, cancellationToken, type: 0x01);
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 讀取報告
        /// </summary>
        public async Task<byte[]> ReadReportAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                var dataIn = new byte[_config.ReportSize];
                using var timeoutCts = new CancellationTokenSource(_config.ReadTimeout);
                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

                try
                {
                    await _stream!.ReadAtLeastAsync(dataIn, dataIn.Length, false, linkedCts.Token);
                }
                catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
                {
                    throw new TimeoutException($"HID 讀取超時 ({_config.ReadTimeout}ms)");
                }

                return dataIn;
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 內部發送資料方法
        /// </summary>
        private async Task SendDataInternalAsync(byte[] data, byte header, CancellationToken cancellationToken, byte type = 0x00)
        {
            if (_config.UseReportHeader)
            {
                // 使用報告頭格式
                int maxDataPerPacket = type == 0x00 ? 61 : 60;
                int offset = 0;
                int remaining = data.Length;

                while (remaining > 0)
                {
                    int chunkSize = Math.Min(remaining, maxDataPerPacket);
                    var dataOut = new byte[_config.ReportSize + 1];

                    dataOut[0] = 0x00; // Report ID
                    dataOut[1] = header;
                    dataOut[2] = (byte)chunkSize;
                    dataOut[3] = type;

                    Array.Copy(data, offset, dataOut, 4, chunkSize);
                    await _stream!.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                    offset += chunkSize;
                    remaining -= chunkSize;
                }
            }
            else
            {
                // 簡單格式
                if (data.Length > _config.ReportSize)
                    throw new ArgumentException($"資料長度 ({data.Length}) 超過報告大小 ({_config.ReportSize})");

                var dataOut = new byte[_config.ReportSize + 1];
                dataOut[0] = 0x00; // Report ID
                Array.Copy(data, 0, dataOut, 1, Math.Min(data.Length, _config.ReportSize));
                await _stream!.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
            }
        }

        /// <summary>
        /// 掃描可用裝置（靜態方法）
        /// </summary>
        public static async Task<System.Collections.Generic.List<HidDeviceInfo>> ScanDevicesAsync(
            System.Collections.Generic.List<(int vid, int pid)>? filterDevices = null)
        {
            return await Task.Run(() =>
            {
                var deviceList = DeviceList.Local;
                var devices = new System.Collections.Generic.List<HidDeviceInfo>();

                var targetDevices = filterDevices != null && filterDevices.Count > 0
                    ? filterDevices.SelectMany(f => deviceList.GetHidDevices(f.vid, f.pid))
                    : deviceList.GetHidDevices();

                foreach (var device in targetDevices)
                {
                    try
                    {
                        devices.Add(new HidDeviceInfo
                        {
                            VendorId = device.VendorID,
                            ProductId = device.ProductID,
                            Manufacturer = device.GetManufacturer(),
                            ProductName = device.GetProductName(),
                            SerialNumber = device.GetSerialNumber(),
                            DevicePath = device.DevicePath
                        });
                    }
                    catch (UnauthorizedAccessException)
                    {
                        continue; // 跳過無權限的裝置
                    }
                    catch (Exception ex) when (ex.GetType().Name == "DeviceIOException")
                    {
                        continue; // 跳過系統保護的裝置
                    }
                }

                return devices;
            });
        }

        /// <summary>
        /// 檢查裝置是否可用
        /// </summary>
        public bool CheckDeviceAvailable()
        {
            try
            {
                var deviceList = DeviceList.Local;
                var device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();
                return device != null;
            }
            catch
            {
                return false;
            }
        }

        private byte[] ParseCommandWithHexValues(string command)
        {
            var result = new System.Collections.Generic.List<byte>();
            int i = 0;

            while (i < command.Length)
            {
                if (i + 3 < command.Length && command[i] == '0' && (command[i + 1] == 'x' || command[i + 1] == 'X'))
                {
                    string hexString = command.Substring(i + 2, Math.Min(2, command.Length - i - 2));

                    if (byte.TryParse(hexString, System.Globalization.NumberStyles.HexNumber, null, out byte hexByte))
                    {
                        result.Add(hexByte);
                        i += 2 + hexString.Length;
                        continue;
                    }
                }

                byte[] charBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(new char[] { command[i] });
                result.AddRange(charBytes);
                i++;
            }

            return result.ToArray();
        }

        private void LogMessage(string message)
        {
            if (_config.EnableLogging)
            {
                _logger?.Debug($"[HidDevice] {message}");
            }
        }

        private void ThrowIfNotConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("裝置未連接或未認證");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(HidDeviceInstanceSimplified));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            // 同步停止背景讀取
            _reportReader?.Dispose();
            _reportReader = null;

            _stream?.Close();
            _stream = null;
            _device = null;
            _hidLock?.Dispose();
            _disposed = true;
        }
    }
}
