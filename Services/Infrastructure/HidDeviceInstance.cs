using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HidSharp;

namespace GmtTestTool.Services
{
    /// <summary>
    /// HID 輸入接收事件參數
    /// </summary>
    public class HidInputReceivedEventArgs : EventArgs
    {
        /// <summary>
        /// 從裝置接收的原始 HID 報告資料
        /// </summary>
        public byte[] Data { get; }

        /// <summary>
        /// 報告中的位元組數
        /// </summary>
        public int Length { get; }

        public HidInputReceivedEventArgs(byte[] data, int length)
        {
            Data = data;
            Length = length;
        }
    }

    /// <summary>
    /// HID 裝置實例配置
    /// </summary>
    public class HidDeviceConfig
    {
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public string? AuthenticationCommand { get; set; }
        public string? ExpectedAuthResponse { get; set; }
        public int AuthenticationTimeout { get; set; } = 1000;
        public int ReadTimeout { get; set; } = 100;
        public int MonitorInterval { get; set; } = 500;
        public int ReportSize { get; set; } = 64;

        /// <summary>
        /// 當裝置成功開啟並認證時觸發的可選非同步回調
        /// </summary>
        public Func<Task>? OnDeviceConnected { get; set; }

        /// <summary>
        /// 當裝置物理移除/斷開時觸發的可選非同步回調
        /// </summary>
        public Func<Task>? OnDeviceRemoved { get; set; }

        /// <summary>
        /// 是否啟用背景 HID 輸入讀取
        /// 啟用時，裝置會持續讀取 HID 報告並觸發 HidInputReceived 事件
        /// 預設值：false（停用）
        /// </summary>
        public bool EnableBackgroundReading { get; set; } = false;

        /// <summary>
        /// 是否使用 HID 報告標頭格式 (預設: true)
        /// true: 發送時添加 3 字節標頭 (Header=0xA1, Length, Reserved)，接收時從 buffer[1] 開始解析
        /// false: 直接發送/接收原始數據，不使用報告標頭
        /// </summary>
        public bool UseReportHeader { get; set; } = true;

        /// <summary>
        /// 是否啟用詳細日誌 (預設: false)
        /// </summary>
        public bool EnableLogging { get; set; } = false;
    }

    /// <summary>
    /// HID 裝置連接狀態
    /// </summary>
    public enum HidConnectionState
    {
        Disconnected,  // 未找到裝置或開啟失敗
        Detected,      // 裝置成功開啟但認證失敗
        Connected      // 裝置成功開啟並認證
    }

    /// <summary>
    /// HID 裝置資訊（用於裝置列表顯示）
    /// </summary>
    public class HidDeviceInfo
    {
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public string? Manufacturer { get; set; }
        public string? ProductName { get; set; }
        public string? SerialNumber { get; set; }
        public string DevicePath { get; set; } = string.Empty;

        public string DisplayName => $"{ProductName ?? "Unknown"} (VID:0x{VendorId:X4} PID:0x{ProductId:X4})";
    }

    /// <summary>
    /// 可重用的 HID 裝置實例，包含自動檢測、連接管理和認證功能
    /// </summary>
    public class HidDeviceInstance : IDisposable
    {
        private readonly HidDeviceConfig _config;
        private readonly SemaphoreSlim _hidLock = new SemaphoreSlim(1, 1);
        private HidDevice? _device;
        private HidStream? _stream;
        private Timer? _monitorTimer;
        private bool _lastKnownConnectionState = false;
        private bool _isAuthenticated = false;
        private bool _disposed = false;

        private bool _isAutoConnectEnabled = true;
        private bool _enableBackgroundReading = false;
        private CancellationTokenSource? _backgroundReadCts;
        private Task? _backgroundReadTask;
        private static int _backgroundReadLoopCounter = 0;
        private int _currentLoopId = 0;

        public event EventHandler<HidConnectionState>? ConnectionStateChanged;
        public event EventHandler<string>? AuthenticationFailed;
        public event EventHandler<string>? LogMessageReceived;

        /// <summary>
        /// 從裝置接收到 HID 輸入報告時觸發的事件
        /// 提供原始報告資料（位元組陣列）和長度
        /// </summary>
        public event EventHandler<HidInputReceivedEventArgs>? HidInputReceived;

        /// <summary>
        /// HID 報告解析器
        /// 自動解析所有接收的 HID 報告並將資料分類到不同的佇列
        /// </summary>
        public HidReportParser ReportParser { get; } = new HidReportParser();

        /// <summary>
        /// 當裝置已連接並認證時返回 true（可執行命令）
        /// 使用此屬性在呼叫 SendCommandAsync() 前檢查裝置是否就緒
        /// </summary>
        public bool IsConnected => _stream != null && _isAuthenticated;

        /// <summary>
        /// 當裝置串流已開啟但認證失敗時返回 true
        /// 表示裝置存在但不是預期的裝置
        /// </summary>
        public bool IsDetected => _stream != null && !_isAuthenticated;

        /// <summary>
        /// 當裝置物理存在於 USB 上時返回 true（通過輪詢檢測）
        /// 這不表示裝置是否已開啟或認證
        /// </summary>
        public bool IsPhysicallyConnected => _lastKnownConnectionState;

        /// <summary>
        /// 返回完整的連接狀態列舉
        /// - Disconnected：未找到裝置或串流未開啟
        /// - Detected：裝置已開啟但認證失敗
        /// - Connected：裝置已開啟並成功認證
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
        /// 返回此裝置實例使用的配置
        /// </summary>
        public HidDeviceConfig Config => _config;

        /// <summary>
        /// 獲取或設定是否啟用自動連接
        /// 停用時，裝置監控不會在插入裝置時自動連接
        /// </summary>
        public bool IsAutoConnectEnabled
        {
            get => _isAutoConnectEnabled;
            set => _isAutoConnectEnabled = value;
        }

        public HidDeviceInstance(HidDeviceConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));

            // 設置 ReportParser 的報告格式
            ReportParser.UseReportHeader = _config.UseReportHeader;

            // 訂閱 ReportParser 的除錯訊息事件，轉發到日誌系統
            ReportParser.DebugBufferReceived += OnReportParserDebugMessage;
        }

        /// <summary>
        /// 開始監控裝置連接/斷開
        /// </summary>
        public void StartMonitoring()
        {
            ThrowIfDisposed();

            // 停止現有的計時器
            _monitorTimer?.Dispose();

            // 檢查初始狀態
            var deviceList = DeviceList.Local;
            var device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();
            _lastKnownConnectionState = device != null;

            // 建立新計時器以檢查連接狀態
            _monitorTimer = new Timer(CheckConnectionStatus, null, 0, _config.MonitorInterval);

            LogMessage($"開始監控 VID=0x{_config.VendorId:X4}, PID=0x{_config.ProductId:X4}");
        }

        /// <summary>
        /// 停止監控裝置連接/斷開
        /// </summary>
        public void StopMonitoring()
        {
            _monitorTimer?.Dispose();
            _monitorTimer = null;
            LogMessage("停止監控");
        }

        /// <summary>
        /// 手動連接到裝置
        /// </summary>
        public bool Connect()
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
                _lastKnownConnectionState = true;
                _isAuthenticated = false; // 重置認證狀態
                _isAutoConnectEnabled = true; // 手動連接時啟用自動連接

                LogMessage("裝置已連接，開始認證...");

                // 非同步執行認證
                Task.Run(async () => await AuthenticateDeviceAsync());

                return true;
            }
            catch (Exception ex)
            {
                LogMessage($"連接失敗：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 手動斷開與裝置的連接
        /// </summary>
        public void Disconnect()
        {
            _stream?.Close();
            _stream = null;
            _device = null;
            _lastKnownConnectionState = false;
            _isAuthenticated = false;
            _isAutoConnectEnabled = false; // 手動斷開時停用自動連接
            LogMessage("裝置已斷開");

            // 通知監聽器斷開連接
            ConnectionStateChanged?.Invoke(this, HidConnectionState.Disconnected);
        }

        /// <summary>
        /// 檢查裝置是否物理可用（不開啟連接）
        /// </summary>
        public bool CheckDeviceAvailable()
        {
            ThrowIfDisposed();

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

        /// <summary>
        /// 掃描可用的 HID 裝置
        /// </summary>
        /// <param name="filterDevices">
        /// 可選的裝置過濾列表。如果提供，只會掃描列表中指定的 VID/PID 組合，
        /// 避免嘗試存取系統保護的裝置（如鍵盤、滑鼠、觸控板）。
        /// 如果為 null，則掃描所有 HID 裝置。
        /// </param>
        /// <returns>找到的 HID 裝置列表</returns>
        public static async Task<List<HidDeviceInfo>> ScanDevicesAsync(List<(int vid, int pid)>? filterDevices = null)
        {
            return await Task.Run(() =>
            {
                var deviceList = DeviceList.Local;
                var devices = new List<HidDeviceInfo>();

                // 如果提供了過濾列表，只掃描特定的 VID/PID 組合
                if (filterDevices != null && filterDevices.Count > 0)
                {
                    foreach (var (vid, pid) in filterDevices)
                    {
                        var targetDevices = deviceList.GetHidDevices(vid, pid);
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
                                // 裝置需要管理員權限，靜默跳過
                                continue;
                            }
                            catch (Exception ex) when (ex.GetType().Name == "DeviceIOException")
                            {
                                // HID 裝置無法存取（系統保護或權限不足），靜默跳過
                                continue;
                            }
                            catch (Exception)
                            {
                                // 其他未預期的異常，靜默跳過
                                continue;
                            }
                        }
                    }
                }
                else
                {
                    // 沒有過濾列表，掃描所有 HID 裝置（原始行為）
                    foreach (var device in deviceList.GetHidDevices())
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
                            // 裝置需要管理員權限，靜默跳過
                            continue;
                        }
                        catch (Exception ex) when (ex.GetType().Name == "DeviceIOException")
                        {
                            // HID 裝置無法存取（系統保護或權限不足），靜默跳過
                            // 這通常發生在鍵盤、滑鼠、觸控板等系統保護的裝置
                            continue;
                        }
                        catch (Exception)
                        {
                            // 其他未預期的異常，靜默跳過但不記錄
                            // （因為 ScanDevicesAsync 是靜態方法，沒有 logger 實例）
                            continue;
                        }
                    }
                }

                return devices;
            });
        }

        /// <summary>
        /// 發送原始 HID 報告到裝置而不讀取回應
        /// 用於不需要回覆的僅寫入操作
        /// 通過 semaphore 鎖實現執行緒安全
        /// </summary>
        /// <param name="reportData">HID 報告資料（可以是 64 位元組或 65 位元組，包含 Report ID）</param>
        public async Task SendReportAsync(byte[] reportData, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_stream == null)
                throw new InvalidOperationException("裝置未連接");

            if (!_isAuthenticated)
                throw new InvalidOperationException("裝置未認證");

            // 支援 64 位元組（不含 Report ID）或 65 位元組（含 Report ID）
            if (reportData == null || (reportData.Length != _config.ReportSize && reportData.Length != _config.ReportSize + 1))
                throw new ArgumentException($"報告資料必須是 {_config.ReportSize} 或 {_config.ReportSize + 1} 位元組", nameof(reportData));

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                await _stream.WriteAsync(reportData, 0, reportData.Length, cancellationToken);
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 發送 Flash 資料（用於韌體更新）
        /// 使用 Header = 0xA2
        /// </summary>
        public async Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_stream == null)
                throw new InvalidOperationException("裝置未連接");

            if (!_isAuthenticated)
                throw new InvalidOperationException("裝置未認證");

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                if (_config.UseReportHeader)
                {
                    // 使用報告頭格式（標準模式）
                    const int maxDataPerPacket = 61; // 64 位元組 - Header(1) - Length(1) - Reserved(1) = 61 位元組用於資料
                    int offset = 0;
                    int remaining = data.Length;

                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(remaining, maxDataPerPacket);
                        var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID

                        dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
                        dataOut[1] = 0xA2; // Header (Flash Data)
                        dataOut[2] = (byte)chunkSize;
                        dataOut[3] = 0x00; // Reserved

                        Array.Copy(data, offset, dataOut, 4, chunkSize);

                        await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                        offset += chunkSize;
                        remaining -= chunkSize;
                    }
                }
                else
                {
                    // 簡單格式（無報告頭，如 Bootloader 模式）
                    // 直接發送原始數據，必須是 64 字節（或自動補足）
                    var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID
                    dataOut[0] = 0x00; // Report ID
                    
                    int lengthToCopy = Math.Min(data.Length, _config.ReportSize);
                    Array.Copy(data, 0, dataOut, 1, lengthToCopy);
                    
                    // 如果不足 64 位元組，其餘保持 0x00 (或依需求補 0xFF)
                    await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
                }
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 發送命令字串到裝置而不讀取回應
        /// 用於不需要回覆的僅寫入命令
        /// 自動格式化命令為 HID 封包標頭（如果啟用）
        /// 支援超過 61 位元組的命令的多封包傳輸（僅在使用報告頭時）
        /// 通過 semaphore 鎖實現執行緒安全
        /// 支持十六進制值：GMTboot:0x05 會將 0x05 轉換為字節 0x05
        /// </summary>
        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_stream == null)
                throw new InvalidOperationException("裝置未連接");

            if (!_isAuthenticated)
                throw new InvalidOperationException("裝置未認證");

            // 準備命令為位元組
            // 支持命令字符串中的十六進制值（例如：GMTboot:0x05）
            var cmdBytes = ParseCommandWithHexValues(command);

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                if (_config.UseReportHeader)
                {
                    // 使用報告頭格式（標準模式）
                    const int maxDataPerPacket = 61; // 64 位元組 - Header(1) - Length(1) - Reserved(1) = 61 位元組用於資料
                    int offset = 0;
                    int remaining = cmdBytes.Length;

                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(remaining, maxDataPerPacket);
                        var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID

                        dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
                        dataOut[1] = 0xA1; // Header
                        dataOut[2] = (byte)chunkSize;
                        dataOut[3] = 0x00; // Reserved

                        Array.Copy(cmdBytes, offset, dataOut, 4, chunkSize);

                        await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                        offset += chunkSize;
                        remaining -= chunkSize;
                    }
                }
                else
                {
                    // 簡單格式（無報告頭）
                    // 直接發送原始數據，限制為 64 字節
                    if (cmdBytes.Length > _config.ReportSize)
                        throw new ArgumentException($"命令長度 ({cmdBytes.Length}) 超過報告大小 ({_config.ReportSize})，無報告頭模式不支持多包傳輸");

                    var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID
                    dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
                    Array.Copy(cmdBytes, 0, dataOut, 1, cmdBytes.Length);

                    await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
                }
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 發送混合數據（命令 + 二進位資料）
        /// Header = 0xA1, Type = 0x01
        /// 用於 WriteMcuBuffer 等操作
        /// </summary>
        public async Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_stream == null)
                throw new InvalidOperationException("裝置未連接");

            if (!_isAuthenticated)
                throw new InvalidOperationException("裝置未認證");

            // 準備數據：Command (ASCII) + Data (Binary)
            var cmdBytes = Encoding.ASCII.GetBytes(command);
            var totalPayload = new byte[cmdBytes.Length + data.Length];
            Array.Copy(cmdBytes, 0, totalPayload, 0, cmdBytes.Length);
            Array.Copy(data, 0, totalPayload, cmdBytes.Length, data.Length);

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                if (_config.UseReportHeader)
                {
                    // 64 Bytes: [ReportID(0)] [Header(1)] [Length(2)] [Type(3)] [Payload(4..63)]
                    // 有效負載空間 = 60 Bytes
                    const int maxDataPerPacket = 60; 
                    int offset = 0;
                    int remaining = totalPayload.Length;

                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(remaining, maxDataPerPacket);
                        var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID

                        dataOut[0] = 0x00; // Report ID (由 HID 驅動處理)
                        dataOut[1] = 0xA1; // Header
                        dataOut[2] = (byte)chunkSize;
                        dataOut[3] = 0x01; // Type = 0x01 (Mixed/Memory Data)

                        Array.Copy(totalPayload, offset, dataOut, 4, chunkSize);

                        await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                        offset += chunkSize;
                        remaining -= chunkSize;
                    }
                }
                else
                {
                    throw new NotSupportedException("混合數據傳輸僅支援 ReportHeader 模式");
                }
            }
            finally
            {
                _hidLock.Release();
            }
        }

        /// <summary>
        /// 讀取原始 HID 報告而不先發送命令
        /// 用於低階讀取操作以獲取完整的原始報告資料
        /// 通過 semaphore 鎖實現執行緒安全
        /// </summary>
        public async Task<byte[]> ReadReportAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_stream == null)
                throw new InvalidOperationException("裝置未連接");

            if (!_isAuthenticated)
                throw new InvalidOperationException("裝置未認證");

            await _hidLock.WaitAsync(cancellationToken);
            try
            {
                // 使用超時讀取原始報告
                var dataIn = new byte[_config.ReportSize];
                using var timeoutCts = new CancellationTokenSource(_config.ReadTimeout);
                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

                try
                {
                    await _stream.ReadAtLeastAsync(dataIn, dataIn.Length, false, linkedCts.Token);
                }
                catch (OperationCanceledException)
                {
                    if (timeoutCts.IsCancellationRequested)
                        throw new TimeoutException("HID 讀取超時");
                    throw;
                }

                return dataIn;
            }
            finally
            {
                _hidLock.Release();
            }
        }

        private async Task AuthenticateDeviceAsync()
        {
            try
            {
                // 如果未配置認證，自動認證
                if (string.IsNullOrWhiteSpace(_config.AuthenticationCommand) ||
                    string.IsNullOrWhiteSpace(_config.ExpectedAuthResponse))
                {
                    _isAuthenticated = true;
                    LogMessage("跳過認證（無認證配置）");
                    ConnectionStateChanged?.Invoke(this, HidConnectionState.Connected);

                    // 如果配置中啟用，自動開始背景讀取
                    if (_config.EnableBackgroundReading)
                    {
                        StartBackgroundReading();
                    }

                    // 觸發使用者定義的成功連接非同步回調
                    if (_config.OnDeviceConnected != null)
                    {
                        await _config.OnDeviceConnected();
                    }
                    return;
                }

                // 執行認證
                bool isAuthentic = await PerformAuthenticationAsync();
                _isAuthenticated = isAuthentic;

                if (!isAuthentic)
                {
                    // 連接了錯誤的裝置 - 保持串流開啟但標記為已檢測（未認證）
                    AuthenticationFailed?.Invoke(this, "裝置認證失敗：回應不正確");
                    LogMessage("認證失敗 - 裝置已檢測但未認證");

                    // 保持串流開啟，通知為 Detected 狀態
                    ConnectionStateChanged?.Invoke(this, HidConnectionState.Detected);
                }
                else
                {
                    LogMessage("認證成功");
                    // 認證成功 - 觸發連接狀態為 Connected
                    ConnectionStateChanged?.Invoke(this, HidConnectionState.Connected);

                    // 如果配置中啟用，自動開始背景讀取
                    if (_config.EnableBackgroundReading)
                    {
                        StartBackgroundReading();
                    }

                    // 觸發使用者定義的成功連接非同步回調
                    if (_config.OnDeviceConnected != null)
                    {
                        await _config.OnDeviceConnected();
                    }
                }
            }
            catch (Exception ex)
            {
                _isAuthenticated = false;
                AuthenticationFailed?.Invoke(this, $"認證錯誤：{ex.Message}");
                LogMessage($"認證錯誤：{ex.Message}");

                // 保持串流開啟，報告為 Detected 狀態
                ConnectionStateChanged?.Invoke(this, HidConnectionState.Detected);
            }
        }

        private async Task<bool> PerformAuthenticationAsync()
        {
            if (_stream == null || string.IsNullOrWhiteSpace(_config.AuthenticationCommand))
                return false;

            await _hidLock.WaitAsync();
            try
            {
                // 準備認證命令
                // 支持命令字符串中的十六進制值（例如：GMTboot:0x05）
                var cmdBytes = ParseCommandWithHexValues(_config.AuthenticationCommand);

                // 發送命令
                if (_config.UseReportHeader)
                {
                    // 使用報告頭格式（標準模式）
                    const int maxDataPerPacket = 61; // 64 位元組 - Header(1) - Length(1) - Reserved(1) = 61 位元組用於資料
                    int offset = 0;
                    int remaining = cmdBytes.Length;

                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(remaining, maxDataPerPacket);
                        var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID

                        dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
                        dataOut[1] = 0xA1; // Header
                        dataOut[2] = (byte)chunkSize;
                        dataOut[3] = 0x00; // Reserved

                        Array.Copy(cmdBytes, offset, dataOut, 4, chunkSize);

                        await _stream.WriteAsync(dataOut, 0, dataOut.Length);

                        offset += chunkSize;
                        remaining -= chunkSize;
                    }
                }
                else
                {
                    // 簡單格式（無報告頭）
                    if (cmdBytes.Length > _config.ReportSize)
                        throw new ArgumentException($"認證命令長度 ({cmdBytes.Length}) 超過報告大小 ({_config.ReportSize})");

                    var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID
                    dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
                    Array.Copy(cmdBytes, 0, dataOut, 1, cmdBytes.Length);

                    await _stream.WriteAsync(dataOut, 0, dataOut.Length);
                }

                // 使用超時讀取回應
                var dataIn = new byte[_config.ReportSize];
                using var timeoutCts = new CancellationTokenSource(_config.AuthenticationTimeout);

                try
                {
                    await _stream.ReadAtLeastAsync(dataIn, dataIn.Length, false, timeoutCts.Token);
                }
                catch (OperationCanceledException)
                {
                    LogMessage("認證超時");
                    return false; // 超時
                }

                // 解碼回應
                string response;
                if (_config.UseReportHeader)
                {
                    // 標準格式：從 buffer[1] 開始解析（跳過 Report ID）
                    response = Encoding.ASCII.GetString(dataIn, 1, dataIn.Length - 1).TrimEnd('\0');
                }
                else
                {
                    // 簡單格式：從 buffer[0] 開始解析
                    response = Encoding.ASCII.GetString(dataIn, 0, dataIn.Length).TrimEnd('\0');
                }

                // 檢查回應是否包含預期字串
                bool isValid = !string.IsNullOrWhiteSpace(_config.ExpectedAuthResponse) &&
                               response.Contains(_config.ExpectedAuthResponse);

                if (!isValid)
                {
                    LogMessage($"認證回應不匹配。預期：'{_config.ExpectedAuthResponse}'，實際：'{response}'");
                }

                return isValid;
            }
            catch (Exception ex)
            {
                LogMessage($"認證異常：{ex.Message}");
                return false;
            }
            finally
            {
                _hidLock.Release();
            }
        }

        private void CheckConnectionStatus(object? state)
        {
            // Timer 回調不能是 async，所以使用 Task.Run 處理非同步工作
            _ = Task.Run(async () => await CheckConnectionStatusAsync());
        }

        private async Task CheckConnectionStatusAsync()
        {
            try
            {
                var deviceList = DeviceList.Local;
                var device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();
                bool isCurrentlyConnected = device != null;

                // 檢查狀態是否改變
                if (isCurrentlyConnected != _lastKnownConnectionState)
                {
                    _lastKnownConnectionState = isCurrentlyConnected;

                    // 如果裝置斷開，清理內部狀態
                    if (!isCurrentlyConnected)
                    {
                        // 關閉串流前停止背景讀取
                        if (_backgroundReadTask != null)
                        {
                            await StopBackgroundReadingAsync();
                        }

                        _stream?.Close();
                        _stream = null;
                        _device = null;
                        _isAuthenticated = false; // 重置認證旗標

                        LogMessage("裝置物理斷開");
                        // 通知監聽器斷開連接
                        ConnectionStateChanged?.Invoke(this, HidConnectionState.Disconnected);

                        // 觸發使用者定義的裝置移除非同步回調
                        if (_config.OnDeviceRemoved != null)
                        {
                            await _config.OnDeviceRemoved();
                        }
                    }
                    else
                    {
                        LogMessage("裝置物理連接");
                        // 裝置連接 - 如果啟用自動連接，則自動開啟並認證
                        if (_isAutoConnectEnabled)
                        {
                            try
                            {
                                if (Connect())
                                {
                                    // Connect() 會自動觸發認證
                                    // 認證結果將由 AuthenticateDeviceAsync() 處理
                                }
                            }
                            catch (Exception ex)
                            {
                                LogMessage($"自動連接錯誤：{ex.Message}");
                            }
                        }
                        else
                        {
                            LogMessage("自動連接已停用，裝置已檢測但不連接");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"監控錯誤：{ex.Message}");
            }
        }

        /// <summary>
        /// 開始背景 HID 報告讀取
        /// 使用 async/await 模式
        /// </summary>
        public void StartBackgroundReading()
        {
            ThrowIfDisposed();

            if (!IsConnected)
            {
                LogMessage("無法開始背景讀取：裝置未連接");
                return;
            }

            if (_backgroundReadTask != null && !_backgroundReadTask.IsCompleted)
            {
                LogMessage($"背景讀取已在執行（迴圈 ID: {_currentLoopId}）");
                return;
            }

            _currentLoopId = System.Threading.Interlocked.Increment(ref _backgroundReadLoopCounter);
            _enableBackgroundReading = true;
            _backgroundReadCts = new CancellationTokenSource();

            // 設置無限超時，事件驅動模式不需要輪詢
            _stream!.ReadTimeout = System.Threading.Timeout.Infinite;

            // 啟動異步讀取循環
            _backgroundReadTask = Task.Run(async () => await BackgroundReadLoopAsync(_backgroundReadCts.Token));
            LogMessage($"背景讀取已開始（Async 模式，迴圈 ID: {_currentLoopId}）");
        }

        /// <summary>
        /// 停止背景 HID 報告讀取
        /// </summary>
        public async Task StopBackgroundReadingAsync()
        {
            if (_backgroundReadTask == null)
            {
                return;
            }

            int stoppingLoopId = _currentLoopId;
            LogMessage($"正在停止背景讀取（迴圈 ID: {stoppingLoopId}）...");

            _enableBackgroundReading = false;
            _backgroundReadCts?.Cancel();

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // 等待任務完成
                await _backgroundReadTask.ConfigureAwait(false);
                stopwatch.Stop();
                LogMessage($"背景讀取迴圈已停止（迴圈 ID: {stoppingLoopId}，等待時間: {stopwatch.ElapsedMilliseconds}ms）");
            }
            catch (OperationCanceledException)
            {
                // 取消時預期的異常
                stopwatch.Stop();
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogMessage($"停止背景讀取時發生錯誤（迴圈 ID: {stoppingLoopId}）：{ex.Message}");
            }
            finally
            {
                _backgroundReadCts?.Dispose();
                _backgroundReadCts = null;
                _backgroundReadTask = null;
            }
        }

        /// <summary>
        /// 同步停止背景讀取（用於 Dispose）
        /// 使用超時機制避免無限等待
        /// </summary>
        private void StopBackgroundReadingSync()
        {
            if (_backgroundReadTask == null)
            {
                return;
            }

            try
            {
                _enableBackgroundReading = false;
                _backgroundReadCts?.Cancel();

                // 等待背景任務完成，但設置 3 秒超時避免死鎖
                if (!_backgroundReadTask.Wait(TimeSpan.FromSeconds(3)))
                {
                    LogMessage("警告：停止背景讀取超時（3秒），強制繼續清理");
                }
            }
            catch (AggregateException ex)
            {
                // 忽略取消異常
                if (ex.InnerException is not OperationCanceledException)
                {
                    LogMessage($"停止背景讀取時發生錯誤：{ex.InnerException?.Message ?? ex.Message}");
                }
            }
            catch (Exception ex)
            {
                 LogMessage($"停止背景讀取時發生錯誤：{ex.Message}");
            }
            finally
            {
                _backgroundReadCts?.Dispose();
                _backgroundReadCts = null;
                _backgroundReadTask = null;
            }
        }

        /// <summary>
        /// 背景讀取異步循環
        /// </summary>
        private async Task BackgroundReadLoopAsync(CancellationToken cancellationToken)
        {
            int loopId = _currentLoopId;
            byte[] buffer = new byte[_config.ReportSize];

            try
            {
                while (!cancellationToken.IsCancellationRequested && _enableBackgroundReading && _stream != null)
                {
                    try
                    {
                        // 使用 ReadAsync 進行讀取
                        // 注意：如果底層驅動不支援取消，這可能會一直等待直到資料到達或串流關閉
                        int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

                        if (bytesRead > 0)
                        {
                            // 複製資料
                            byte[] dataReceived = new byte[bytesRead];
                            Array.Copy(buffer, dataReceived, bytesRead);

                            LogMessage($"[迴圈 {loopId}] 接收到 {bytesRead} 位元組 HID 報告");

                            // 解析 HID 報告
                            ReportParser.ParseHidReport(dataReceived);

                            // 觸發事件
                            HidInputReceived?.Invoke(this, new HidInputReceivedEventArgs(dataReceived, bytesRead));
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        LogMessage($"背景讀取迴圈停止：串流已關閉 (ID: {loopId})");
                        break;
                    }
                    catch (System.IO.IOException ex)
                    {
                         LogMessage($"背景讀取 IO 錯誤（ID: {loopId}）：{ex.Message}");
                         // 可能是裝置拔除
                         break;
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"背景讀取錯誤（ID: {loopId}）：{ex.Message}");
                        // 發生錯誤後延遲重試，避免無窮迴圈
                        try {
                            await Task.Delay(100, cancellationToken);
                        } catch (OperationCanceledException) { break; }
                    }
                }
            }
            finally
            {
                LogMessage($"背景讀取迴圈已退出 (ID: {loopId})");
                _enableBackgroundReading = false;
            }
        }

        /// <summary>
        /// HID 報告解析器除錯訊息處理器
        /// 將解析器的訊息轉發到日誌系統
        /// </summary>
        private void OnReportParserDebugMessage(object? sender, string message)
        {
            LogMessage($"[HID Parser] {message}");
        }

        /// <summary>
        /// 解析命令字符串中的十六進制值
        /// 支持格式：GMTboot:0x05 → [G][M][T][b][o][o][t][:][0x05]
        /// </summary>
        private byte[] ParseCommandWithHexValues(string command)
        {
            var result = new System.Collections.Generic.List<byte>();
            int i = 0;

            while (i < command.Length)
            {
                // 檢查是否為 0x 開頭的十六進制值
                if (i + 3 < command.Length && command[i] == '0' && (command[i + 1] == 'x' || command[i + 1] == 'X'))
                {
                    // 嘗試解析接下來的兩個字符為十六進制數
                    string hexString = command.Substring(i + 2, Math.Min(2, command.Length - i - 2));

                    // 如果只有一個字符，也嘗試解析
                    if (hexString.Length == 1 && i + 3 < command.Length)
                    {
                        char nextChar = command[i + 3];
                        if (!Uri.IsHexDigit(nextChar))
                        {
                            // 只有一個十六進制字符，例如 0x5
                            if (byte.TryParse(hexString, System.Globalization.NumberStyles.HexNumber, null, out byte hexValue))
                            {
                                result.Add(hexValue);
                                i += 3; // 跳過 "0x5"
                                continue;
                            }
                        }
                    }

                    // 嘗試解析兩個十六進制字符
                    if (hexString.Length >= 1 && byte.TryParse(hexString, System.Globalization.NumberStyles.HexNumber, null, out byte hexByte))
                    {
                        result.Add(hexByte);
                        i += 2 + hexString.Length; // 跳過 "0x" + 十六進制數字
                        continue;
                    }
                }

                // 普通字符，使用 ISO-8859-1 編碼
                byte[] charBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(new char[] { command[i] });
                result.AddRange(charBytes);
                i++;
            }

            return result.ToArray();
        }

        private void LogMessage(string message)
        {
            // 如果未啟用日誌且不是錯誤訊息，則不發送
            // 這裡簡單判斷：如果未啟用 EnableLogging，則只允許關鍵訊息
            // 但為了簡化，如果 EnableLogging 為 false，則完全不發送調試訊息
            // 實際上錯誤通常會通過異常拋出，這裡主要處理流程日誌
            
            if (_config.EnableLogging)
            {
                LogMessageReceived?.Invoke(this, message);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(HidDeviceInstance));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            // 停止背景讀取（使用同步版本避免死鎖）
            StopBackgroundReadingSync();

            // 取消訂閱 ReportParser 事件
            ReportParser.DebugBufferReceived -= OnReportParserDebugMessage;
            ReportParser.Dispose();

            StopMonitoring();
            Disconnect();
            _hidLock?.Dispose();
            _disposed = true;
        }
    }
}
