using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB HID 硬體服務（向後兼容包裝）
    /// 內部使用 UartOverHidService + UsbHidTransport 實現分層架構（完全異步）
    ///
    /// 新架構：
    /// UsbHidService (向後兼容層)
    ///   ↓
    /// UartOverHidService (UART 協議層)
    ///   ↓
    /// UsbHidTransport (USB/HID 傳輸層)
    ///   ↓
    /// HidDeviceInstance (底層 HID 操作)
    /// </summary>
    public class UsbHidService : IHardwareInterface
    {
        private readonly UartOverHidService _uartProtocol;
        private readonly ILogger _logger;
        private bool _disposed;

        /// <summary>
        /// 位址寬度（位元數）
        /// </summary>
        public uint AddressSize
        {
            get => _uartProtocol.AddressSize;
            set => _uartProtocol.AddressSize = value;
        }

        /// <summary>
        /// 數值寬度（位元數）
        /// </summary>
        public uint ValueSize
        {
            get => _uartProtocol.ValueSize;
            set => _uartProtocol.ValueSize = value;
        }

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _uartProtocol.IsConnected;

        /// <summary>
        /// 建構函式（使用新的分層架構）
        /// </summary>
        public UsbHidService(UsbDeviceManager deviceManager, ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            // 創建傳輸層（USB/HID）
            var transport = new UsbHidTransport(deviceManager, logger);

            // 創建協議層（UART）
            _uartProtocol = new UartOverHidService(transport, logger, deviceManager);

            _logger.Debug("UsbHidService 已初始化（使用分層架構：UART over USB/HID）");
        }

        /// <summary>
        /// 異步讀取暫存器值（委託給 UART 協議層）
        /// </summary>
        public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            return await _uartProtocol.ReadRegisterAsync(address, cancellationToken);
        }

        /// <summary>
        /// 異步寫入暫存器值（委託給 UART 協議層）
        /// </summary>
        public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
        {
            await _uartProtocol.WriteRegisterAsync(address, value, cancellationToken);
        }

        /// <summary>
        /// 異步連接到硬體（委託給協議層）
        /// </summary>
        public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            return await _uartProtocol.ConnectAsync(cancellationToken);
        }

        /// <summary>
        /// 異步斷開連接（委託給協議層）
        /// </summary>
        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await _uartProtocol.DisconnectAsync(cancellationToken);
        }

        /// <summary>
        /// 異步讀取多個暫存器（委託給協議層）
        /// </summary>
        public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
        {
            return await _uartProtocol.ReadMultipleRegistersAsync(startAddress, count, cancellationToken);
        }

        /// <summary>
        /// 異步寫入多個暫存器（委託給協議層）
        /// </summary>
        public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            await _uartProtocol.WriteMultipleRegistersAsync(startAddress, values, cancellationToken);
        }

        /// <summary>
        /// 異步讀取位址範圍內的所有暫存器（委託給協議層）
        /// </summary>
        public async Task<Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default)
        {
            return await _uartProtocol.ReadRegisterRangeAsync(startAddress, endAddress, cancellationToken);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _uartProtocol?.Dispose();
            _disposed = true;
        }
    }
}
