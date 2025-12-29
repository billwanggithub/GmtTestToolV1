namespace GmtTestTool.Services;

/// <summary>
/// 硬體服務工廠
/// 根據協議類型創建對應的硬體通訊服務
/// </summary>
public class HardwareServiceFactory
{
    private readonly ILogger _logger;

    public HardwareServiceFactory(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 創建硬體服務實例
    /// </summary>
    /// <param name="protocol">協議類型</param>
    /// <param name="useMock">是否使用 Mock 服務（用於測試）</param>
    /// <param name="deviceAddress">設備地址（用於 I2C）</param>
    /// <param name="portName">串列埠名稱</param>
    /// <param name="baudRate">鮑率</param>
    /// <param name="usbDeviceManager">USB 裝置管理器（用於 USB_HID）</param>
    /// <returns>硬體服務實例</returns>
    public IHardwareInterface CreateService(
        ProtocolType protocol,
        bool useMock = true,
        string? deviceAddress = null,
        string portName = "COM1",
        int baudRate = 115200,
        UsbDeviceManager? usbDeviceManager = null)
    {
        _logger.Information($"創建硬體服務: 協議={protocol.ToDisplayString()}, Mock={useMock}");

        return protocol switch
        {
            ProtocolType.UART => useMock
                ? CreateMockUartService()
                : CreateRealUartOverHidService(usbDeviceManager),

            ProtocolType.I2C => useMock
                ? CreateMockI2cService(deviceAddress ?? "0x00")
                : CreateRealI2cOverHidService(deviceAddress ?? "0x00", usbDeviceManager),

            ProtocolType.USB_HID => useMock
                ? CreateMockUsbHidService()
                : CreateRealUsbHidService(usbDeviceManager),

            ProtocolType.Unknown => CreateMockUartService(), // 預設使用 Mock UART

            _ => throw new NotSupportedException($"不支援的協議類型: {protocol}")
        };
    }

    /// <summary>
    /// 創建模擬 UART 服務
    /// </summary>
    private IHardwareInterface CreateMockUartService()
    {
        _logger.Debug("創建 MockHardwareService (UART)");
        return new MockHardwareService(_logger);
    }

    /// <summary>
    /// 創建真實 UART 服務
    /// </summary>
    private IHardwareInterface CreateRealUartService(string portName, int baudRate)
    {
        _logger.Debug($"創建 SerialPortService: {portName}, {baudRate} bps");
        return new SerialPortService(_logger)
        {
            PortName = portName,
            BaudRate = baudRate
        };
    }

    /// <summary>
    /// 創建模擬 I2C 服務
    /// </summary>
    private IHardwareInterface CreateMockI2cService(string deviceAddress)
    {
        _logger.Debug($"創建 MockI2cService: 設備地址={deviceAddress}");
        return new MockI2cService(_logger)
        {
            DeviceAddress = deviceAddress
        };
    }

    /// <summary>
    /// 創建真實 I2C 服務
    /// </summary>
    private IHardwareInterface CreateRealI2cService(string deviceAddress, string portName, int baudRate)
    {
        _logger.Debug($"創建 I2cService: 設備地址={deviceAddress}, {portName}, {baudRate} bps");
        return new I2cService(_logger)
        {
            DeviceAddress = deviceAddress,
            PortName = portName,
            BaudRate = baudRate
        };
    }

    /// <summary>
    /// 創建模擬 USB HID 服務
    /// </summary>
    private IHardwareInterface CreateMockUsbHidService()
    {
        _logger.Debug("創建 MockHardwareService (USB HID)");
        return new MockHardwareService(_logger);
    }

    /// <summary>
    /// 創建真實 USB HID 服務
    /// </summary>
    private IHardwareInterface CreateRealUsbHidService(UsbDeviceManager? usbDeviceManager)
    {
        if (usbDeviceManager == null)
        {
            _logger.Error("創建 USB HID 服務失敗：UsbDeviceManager 為 null");
            throw new ArgumentNullException(nameof(usbDeviceManager), "創建 USB HID 服務需要 UsbDeviceManager");
        }

        _logger.Debug("創建 UsbHidService");
        return new UsbHidService(usbDeviceManager, _logger);
    }

    /// <summary>
    /// 創建真實 UART over USB HID 服務（使用分層架構）
    /// </summary>
    private IHardwareInterface CreateRealUartOverHidService(UsbDeviceManager? usbDeviceManager)
    {
        if (usbDeviceManager == null)
        {
            _logger.Error("創建 UART over HID 服務失敗：UsbDeviceManager 為 null");
            throw new ArgumentNullException(nameof(usbDeviceManager), "創建 UART over HID 服務需要 UsbDeviceManager");
        }

        _logger.Debug("創建 UartProtocolService + UsbHidTransport");

        // 創建 USB HID 傳輸層
        var transport = new UsbHidTransport(usbDeviceManager, _logger);

        // 創建 UART 協議層
        var uartService = new UartProtocolService(transport, _logger);

        return uartService;
    }

    /// <summary>
    /// 創建真實 I2C over USB HID 服務（使用分層架構）
    /// </summary>
    private IHardwareInterface CreateRealI2cOverHidService(string deviceAddress, UsbDeviceManager? usbDeviceManager)
    {
        if (usbDeviceManager == null)
        {
            _logger.Error("創建 I2C over HID 服務失敗：UsbDeviceManager 為 null");
            throw new ArgumentNullException(nameof(usbDeviceManager), "創建 I2C over HID 服務需要 UsbDeviceManager");
        }

        _logger.Debug($"創建 I2cProtocolService + UsbHidTransport，設備地址: {deviceAddress}");

        // 創建 USB HID 傳輸層
        var transport = new UsbHidTransport(usbDeviceManager, _logger);

        // 創建 I2C 協議層
        var i2cService = new I2cProtocolService(transport, _logger);

        // 解析並設定 I2C 設備地址
        if (deviceAddress.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            i2cService.DeviceAddress = Convert.ToByte(deviceAddress, 16);
        }
        else
        {
            i2cService.DeviceAddress = byte.Parse(deviceAddress);
        }

        return i2cService;
    }
}
