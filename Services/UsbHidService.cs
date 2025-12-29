using System;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB HID 硬體服務（向後兼容包裝）
    /// 內部使用 UartProtocolService + UsbHidTransport 實現分層架構
    ///
    /// 新架構：
    /// UsbHidService (向後兼容層)
    ///   ↓
    /// UartProtocolService (UART 協議層)
    ///   ↓
    /// UsbHidTransport (USB/HID 傳輸層)
    ///   ↓
    /// HidDeviceInstance (底層 HID 操作)
    /// </summary>
    public class UsbHidService : IHardwareInterface
    {
        private readonly UartProtocolService _uartProtocol;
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
            _uartProtocol = new UartProtocolService(transport, logger);

            _logger.Debug("UsbHidService 已初始化（使用分層架構：UART over USB/HID）");
        }

        /// <summary>
        /// 讀取暫存器值（委託給 UART 協議層）
        /// </summary>
        public uint ReadRegister(uint address)
        {
            return _uartProtocol.ReadRegister(address);
        }

        /// <summary>
        /// 寫入暫存器值（委託給 UART 協議層）
        /// </summary>
        public void WriteRegister(uint address, uint value)
        {
            _uartProtocol.WriteRegister(address, value);
        }

        /// <summary>
        /// 連接到硬體（委託給協議層）
        /// </summary>
        public bool Connect()
        {
            return _uartProtocol.Connect();
        }

        /// <summary>
        /// 斷開連接（委託給協議層）
        /// </summary>
        public void Disconnect()
        {
            _uartProtocol.Disconnect();
        }

        /// <summary>
        /// 讀取多個暫存器（委託給協議層）
        /// </summary>
        public uint[] ReadMultipleRegisters(uint startAddress, int count)
        {
            return _uartProtocol.ReadMultipleRegisters(startAddress, count);
        }

        /// <summary>
        /// 寫入多個暫存器（委託給協議層）
        /// </summary>
        public void WriteMultipleRegisters(uint startAddress, uint[] values)
        {
            _uartProtocol.WriteMultipleRegisters(startAddress, values);
        }

        /// <summary>
        /// 讀取位址範圍內的所有暫存器（委託給協議層）
        /// </summary>
        public Dictionary<uint, uint> ReadRegisterRange(uint startAddress, uint endAddress)
        {
            return _uartProtocol.ReadRegisterRange(startAddress, endAddress);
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
