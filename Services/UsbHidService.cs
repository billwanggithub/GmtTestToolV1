using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB HID 硬體服務
    /// 實現 IHardwareInterface 介面，將暫存器讀寫協議轉換為 HID 報告
    /// </summary>
    public class UsbHidService : IHardwareInterface
    {
        private readonly UsbDeviceManager _deviceManager;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private bool _disposed;

        /// <summary>
        /// 位址寬度（位元數）
        /// </summary>
        public uint AddressSize { get; set; } = 8;

        /// <summary>
        /// 數值寬度（位元數）
        /// </summary>
        public uint ValueSize { get; set; } = 8;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _deviceManager.IsConnected;

        public UsbHidService(UsbDeviceManager deviceManager, ILogger logger)
        {
            _deviceManager = deviceManager ?? throw new ArgumentNullException(nameof(deviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 讀取暫存器值
        /// </summary>
        public uint ReadRegister(uint address)
        {
            if (!IsConnected)
            {
                _logger.Warning("USB 裝置未連接，無法讀取暫存器");
                throw new InvalidOperationException("USB 裝置未連接");
            }

            _operationLock.Wait();
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立讀取命令（格式：R:ADDR\n）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string command = $"R:{addressHex}\n";

                _logger.Debug($"發送 USB 讀取命令：{command.TrimEnd()}");

                // 發送命令並讀取回應
                var device = _deviceManager.CurrentDevice;
                if (device == null)
                    throw new InvalidOperationException("USB 裝置實例為 null");

                // 使用同步方式等待非同步操作
                var responseTask = SendCommandAndReadResponseAsync(device, command);
                responseTask.Wait();
                string response = responseTask.Result;

                // 解析回應（格式：ADDR:VALUE 或 ERROR:message）
                if (response.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                {
                    string errorMsg = response.Substring(6).Trim();
                    _logger.Error($"USB 讀取錯誤：{errorMsg}");
                    throw new InvalidOperationException($"USB 讀取錯誤：{errorMsg}");
                }

                // 解析 ADDR:VALUE 格式
                var parts = response.Split(':');
                if (parts.Length < 2)
                {
                    _logger.Error($"USB 回應格式錯誤：{response}");
                    throw new InvalidOperationException($"USB 回應格式錯誤：{response}");
                }

                // 解析十六進位值
                if (!uint.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.HexNumber, null, out uint value))
                {
                    _logger.Error($"無法解析 USB 回應值：{parts[1]}");
                    throw new InvalidOperationException($"無法解析 USB 回應值：{parts[1]}");
                }

                string valueHex = value.ToString($"X{valueHexDigits}");
                _logger.Debug($"USB 讀取成功：位址=0x{addressHex}, 值=0x{valueHex}");
                return value;
            }
            catch (Exception ex)
            {
                _logger.Error($"USB 讀取暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 寫入暫存器值
        /// </summary>
        public void WriteRegister(uint address, uint value)
        {
            if (!IsConnected)
            {
                _logger.Warning("USB 裝置未連接，無法寫入暫存器");
                throw new InvalidOperationException("USB 裝置未連接");
            }

            _operationLock.Wait();
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立寫入命令（格式：W:ADDR:VALUE\n）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string valueHex = value.ToString($"X{valueHexDigits}");
                string command = $"W:{addressHex}:{valueHex}\n";

                _logger.Debug($"發送 USB 寫入命令：{command.TrimEnd()}");

                // 發送命令（不等待回應）
                var device = _deviceManager.CurrentDevice;
                if (device == null)
                    throw new InvalidOperationException("USB 裝置實例為 null");

                // 使用同步方式等待非同步操作
                var sendTask = device.SendCommandAsync(command);
                sendTask.Wait();

                _logger.Debug($"USB 寫入成功：位址=0x{addressHex}, 值=0x{valueHex}");
            }
            catch (Exception ex)
            {
                _logger.Error($"USB 寫入暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 連接到硬體（由 UsbDeviceManager 統一管理，此方法僅返回狀態）
        /// </summary>
        public bool Connect()
        {
            // USB 連接由 UsbDeviceManager 統一管理
            // 此方法僅返回當前連接狀態
            return IsConnected;
        }

        /// <summary>
        /// 中斷與硬體的連線（由 UsbDeviceManager 統一管理，此方法為空實現）
        /// </summary>
        public void Disconnect()
        {
            // USB 斷開由 UsbDeviceManager 統一管理
            // 個別的 UsbHidService 不應該斷開全域連接
            _logger.Debug("UsbHidService.Disconnect() 被呼叫，但連接由 UsbDeviceManager 統一管理");
        }

        /// <summary>
        /// 發送命令並讀取回應
        /// </summary>
        private async Task<string> SendCommandAndReadResponseAsync(HidDeviceInstance device, string command)
        {
            // 發送命令
            await device.SendCommandAsync(command);

            // 等待回應（使用較長的超時時間）
            var responseTask = ReadResponseAsync(device);

            // 使用 5 秒超時
            using var cts = new CancellationTokenSource(5000);
            var completedTask = await Task.WhenAny(responseTask, Task.Delay(-1, cts.Token));

            if (completedTask == responseTask)
            {
                return await responseTask;
            }
            else
            {
                throw new TimeoutException("等待 USB 回應超時");
            }
        }

        /// <summary>
        /// 讀取 USB 回應
        /// </summary>
        private async Task<string> ReadResponseAsync(HidDeviceInstance device)
        {
            // 讀取原始 HID 報告
            var reportData = await device.ReadReportAsync();

            // 解析回應（假設回應在報告的第 1 個位元組之後）
            // 格式：[Report ID][Header][Length][Data...]
            if (reportData.Length < 4)
                throw new InvalidOperationException("USB 回應太短");

            byte header = reportData[0];
            byte length = reportData[1];

            if (length == 0 || length > 61)
                throw new InvalidOperationException($"USB 回應長度無效：{length}");

            // 提取資料部分（跳過 Header、Length、Reserved）
            byte[] dataBytes = new byte[length];
            Array.Copy(reportData, 3, dataBytes, 0, length);

            // 轉換為字串
            string response = Encoding.ASCII.GetString(dataBytes).TrimEnd('\0', '\r', '\n');
            return response;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _operationLock?.Dispose();
            _disposed = true;
        }
    }
}
