using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using GmtTestTool.Models;
using GmtTestTool.Services.Hardware.Pwm;
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 統一硬體控制服務實作
    /// 整合了 McuService (系統控制), PwmService (資源管理) 與 HardwareServiceFactory (協議創建)
    /// </summary>
    public class HardwareControlService : IHardwareControlService
    {
        private readonly ITransportLayer _transport;
        private readonly UsbDeviceManager _usbDeviceManager;
        private readonly ILogger _logger;
        private readonly UartChannelLock _uartChannelLock;
        private readonly Guid _instanceId = Guid.NewGuid();

        // Cache protocol instances to avoid duplicate creations (keyed by protocol/useMock/deviceAddress)
        private readonly object _protocolLock = new object();
        private readonly System.Collections.Generic.Dictionary<string, IHardwareInterface> _protocolCache = new(System.StringComparer.OrdinalIgnoreCase);

        private readonly List<IPwm> _pwms = new List<IPwm>();

        public IEnumerable<IPwm> Pwms => _pwms;

        public HardwareControlService(
            ITransportLayer transport,
            UsbDeviceManager usbDeviceManager,
            ILogger logger,
            UartChannelLock uartChannelLock)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _uartChannelLock = uartChannelLock ?? throw new ArgumentNullException(nameof(uartChannelLock));

            _logger.Debug($"HardwareControlService ctor InstanceId={_instanceId}");

            InitializePwms();
        }

        private void InitializePwms()
        {
            // 初始化 MCU Timer PWMs
            // 傳入 this 因為本類別實作了 IMcuService
            _pwms.Add(new PwmTimer(this, 0) { Name = "MCU Timer 0" });
            _pwms.Add(new PwmTimer(this, 1) { Name = "MCU Timer 1" });

            // 初始化 Mxxxx Chip PWM
            try 
            {
                // 使用內部方法創建 Mxxxx 需要的介面
                var hardware = CreateProtocolService(
                    ProtocolType.UART, 
                    useMock: false
                );
                
                _pwms.Add(new PwmMxxxx(hardware) { Name = "Mxxxx Chip PWM" });
                _logger.Debug("HardwareControlService: 已初始化 Mxxxx Chip PWM");
            }
            catch (Exception ex)
            {
                _logger.Error($"HardwareControlService: 無法初始化 Mxxxx Chip PWM: {ex.Message}");
            }
        }

        #region Protocol Factory 實作 (原 HardwareServiceFactory 邏輯)

        public IHardwareInterface CreateProtocolService(
            ProtocolType protocol,
            bool useMock = true,
            string? deviceAddress = null)
        {
            // Use cache key to deduplicate identical protocol instances
            string key = deviceAddress == null ? $"{protocol}:{useMock}" : $"{protocol}:{useMock}:{deviceAddress}";

            lock (_protocolLock)
            {
                if (_protocolCache.TryGetValue(key, out var cached))
                {
                    _logger.Debug($"Reusing cached hardware service for {protocol} (Mock={useMock}) - HWCtlInstance={_instanceId}");
                    return cached;
                }
            }

            // Log caller stack trace for diagnostics
            try
            {
                var stack = Environment.StackTrace;
                _logger.Debug($"CreateProtocolService called from:\n{stack}");
            }
            catch { }

            _logger.Information($"創建硬體服務: 協議={protocol.ToDisplayString()}, Mock={useMock}, HWCtlInstance={_instanceId}");

            var created = protocol switch
            {
                ProtocolType.UART => useMock
                    ? new MockHardwareService(_logger)
                    : CreateRealUartOverHidService(),

                ProtocolType.I2C => useMock
                    ? new MockHardwareService(_logger)
                    : CreateRealI2cOverHidService(deviceAddress ?? "0x00"),

                ProtocolType.USB_HID => useMock
                    ? new MockHardwareService(_logger)
                    : CreateRealUsbHidService(),

                ProtocolType.Unknown => new MockHardwareService(_logger),

                _ => throw new NotSupportedException($"不支援的協議類型: {protocol}")
            };

            lock (_protocolLock)
            {
                if (!_protocolCache.ContainsKey(key))
                {
                    _protocolCache[key] = created;
                    _logger.Debug($"Cached hardware service for {protocol} (Mock={useMock}) - HWCtlInstance={_instanceId}");
                }
            }

            return created;
        }

        private IHardwareInterface CreateRealUsbHidService()
        {
            _logger.Debug("創建 UsbHidService");
            return new UsbHidService(_usbDeviceManager, _logger);
        }

        private IHardwareInterface CreateRealUartOverHidService()
        {
            _logger.Debug("創建 UartOverHidService + UsbHidTransport (shared UART channel lock)");
            // 創建新的 USB HID 傳輸層實例 (Transient)
            var transport = new UsbHidTransport(_usbDeviceManager, _logger);
            // 創建 UART 協議層，傳入共享鎖以與 MxxxxProtocolService 序列化
            return new UartOverHidService(transport, _logger, _usbDeviceManager, _uartChannelLock);
        }

        private IHardwareInterface CreateRealI2cOverHidService(string deviceAddress)
        {
            _logger.Debug($"創建 I2cOverHidService + UsbHidTransport，設備地址: {deviceAddress}");
            
            var transport = new UsbHidTransport(_usbDeviceManager, _logger);
            var i2cService = new I2cOverHidService(transport, _logger);

            // 載入 I2C 配置 (移植自 Factory)
            try
            {
                var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json");
                var config = I2cConfig.LoadFromFile(configPath);

                i2cService.AddressSize = config.AddressSize;
                i2cService.ValueSize = config.ValueSize;
                i2cService.DefaultReadDelay = config.ReadDelay;
                i2cService.DefaultReadTimeout = config.ReadTimeout;
                i2cService.DefaultWriteDelay = config.WriteDelay;
                i2cService.DefaultWriteTimeout = config.WriteTimeout;
                i2cService.BytesPerPage = config.BytesPerPage;

                if (deviceAddress != "0x00")
                {
                    if (deviceAddress.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                        i2cService.DeviceAddress = Convert.ToByte(deviceAddress, 16);
                    else
                        i2cService.DeviceAddress = byte.Parse(deviceAddress);
                }
                else
                {
                    i2cService.DeviceAddress = config.DeviceAddress;
                }
            }
            catch (Exception ex)
            {
                _logger.Warning($"載入 i2cconfig.json 失敗，使用預設值: {ex.Message}");
                if (deviceAddress.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    i2cService.DeviceAddress = Convert.ToByte(deviceAddress, 16);
                else
                    i2cService.DeviceAddress = byte.Parse(deviceAddress);
            }

            return i2cService;
        }

        #endregion

        #region IMcuService 實作

        public async Task SetGpioPinAsync(int port, int pin, int value, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:set:{port}:{pin}:{value}\n";
            _logger.Debug($"Sending GPIO Set: {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task<bool?> ReadGpioPinAsync(int port, int pin, CancellationToken cancellationToken = default)
        {
            // 注意：命令必須是 "GPIO:get?:" (帶問號) 才會有回應
            string command = $"GPIO:get?:{port}:{pin}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

            string response = await _transport.ReceiveResponseAsync(cancellationToken);
            _logger.Debug($"GPIO Read Response: '{response}'");

            // 回應格式：單一數字 "0" 或 "1"
            string cleanResponse = response.Replace("\n", "").Trim();
            return cleanResponse switch
            {
                "1" => true,
                "0" => false,
                _ => null,
            };
        }

        public async Task SetGpioModeAsync(int port, int pin, int mode, int initialState, CancellationToken cancellationToken = default)
        {
            // GPIO:mode1:[port]:[pin]:[mode]:[state]
            string command = $"GPIO:mode1:{port}:{pin}:{mode}:{initialState}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetGpioPortAsync(int port, byte value, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:setport:{port}:{value:X2}\n";
            _logger.Debug($"Sending GPIO SetPort: {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetGpioModeLegacyAsync(int port, int pin, int mode, int initialState, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:mode:{port}:{pin}:{mode}:{initialState}\n";
            _logger.Debug($"Sending GPIO Mode (legacy): {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task ToggleGpioPinAsync(int port, int pin, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:toggle:{port}:{pin}\n";
            _logger.Debug($"Sending GPIO Toggle: {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task TriggerPulseAsync(int port, int pin, int durationMs, int invert = 0, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:pulse:{port}:{pin}:{durationMs}:{invert}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetIspHvAsync(int mode, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:hv:{mode}\n";
            _logger.Debug($"Sending ISP HV: {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetIspPwrAsync(int mode, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:pwr:{mode}\n";
            _logger.Debug($"Sending ISP PWR: {command.Trim()}");
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task InitPwmAsync(int index, int channel, decimal frequency, decimal duty, CancellationToken cancellationToken = default)
        {
            // 格式: PWM:init:[index]:[ch]:[duty]:[frequency]\n
            string command = $"PWM:init:{index}:{channel}:{duty}:{frequency}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task InitPwmAsync(int index, CancellationToken cancellationToken = default)
        {
            // 格式: PWM:init:[index]\n (使用預設值)
            string command = $"PWM:init:{index}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetPwmAsync(int index, int channel, decimal frequency, decimal duty, CancellationToken cancellationToken = default)
        {
            string command = $"PWM:set:{index}:{duty}:{frequency}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task SetRelayAsync(bool enable, CancellationToken cancellationToken = default)
        {
            string command = $"RELAY:set:{(enable ? 1 : 0)}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
        }

        public async Task ResetAsync(CancellationToken cancellationToken = default)
        {
            await _transport.SendCommandAsync("*RST\n", cancellationToken: cancellationToken);
        }

        public async Task WriteMcuBufferAsync(byte[] data, uint startAddress, CancellationToken cancellationToken = default)
        {
            string command = $"MEMORY:set:{startAddress}\0"; 
            await _transport.SendMixedDataAsync(command, data, cancellationToken);
        }

        public async Task<byte[]> ReadFlashAsync(uint address, int length, CancellationToken cancellationToken = default)
        {
            string command = $"MEMORY:get?:{address}:{length}\n";
            await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
            return await _transport.ReceiveDataAsync(cancellationToken);
        }

        #endregion
    }
}