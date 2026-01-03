using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Services.Hardware.Pwm;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 統一硬體控制服務實作
    /// 整合了原本 McuService 的通訊協議與 PwmService 的資源管理
    /// </summary>
    public class HardwareControlService : IHardwareControlService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly List<IPwm> _pwms = new List<IPwm>();

        public IEnumerable<IPwm> Pwms => _pwms;

        public HardwareControlService(
            ITransportLayer transport, 
            HardwareServiceFactory hardwareFactory, 
            UsbDeviceManager usbDeviceManager,
            ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            InitializePwms(hardwareFactory, usbDeviceManager);
        }

        private void InitializePwms(HardwareServiceFactory hardwareFactory, UsbDeviceManager usbDeviceManager)
        {
            // 初始化 MCU Timer PWMs
            // 傳入 this 因為本類別實作了 IMcuService
            _pwms.Add(new PwmTimer(this, 0) { Name = "MCU Timer 0" });
            _pwms.Add(new PwmTimer(this, 1) { Name = "MCU Timer 1" });

            // 初始化 Mxxxx Chip PWM
            try 
            {
                var hardware = hardwareFactory.CreateService(
                    ProtocolType.UART, 
                    useMock: false, 
                    usbDeviceManager: usbDeviceManager
                );
                
                _pwms.Add(new PwmMxxxx(hardware) { Name = "Mxxxx Chip PWM" });
                _logger.Debug("HardwareControlService: 已初始化 Mxxxx Chip PWM");
            }
            catch (Exception ex)
            {
                _logger.Error($"HardwareControlService: 無法初始化 Mxxxx Chip PWM: {ex.Message}");
            }
        }

        #region IMcuService 實作 (原 McuService 邏輯)

        public async Task SetGpioPinAsync(int port, int pin, int value, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:set:{port}:{pin}:{value}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
        }

        public async Task<bool?> ReadGpioPinAsync(int port, int pin, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:get:{port}:{pin}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
            
            string response = await _transport.ReceiveResponseAsync(cancellationToken);
            if (int.TryParse(response.Trim(), out int result))
            {
                return result == 1;
            }
            return null;
        }

        public async Task TriggerPulseAsync(int port, int pin, int durationMs, CancellationToken cancellationToken = default)
        {
            string command = $"GPIO:pulse:{port}:{pin}:{durationMs}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
        }

        public async Task SetPwmAsync(int index, int channel, decimal frequency, decimal duty, CancellationToken cancellationToken = default)
        {
            string command = $"PWM:set:{index}:{duty}:{frequency}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
        }

        public async Task SetRelayAsync(bool enable, CancellationToken cancellationToken = default)
        {
            string command = $"RELAY:set:{(enable ? 1 : 0)}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
        }

        public async Task ResetAsync(CancellationToken cancellationToken = default)
        {
            await _transport.SendCommandAsync("*RST\n", cancellationToken);
        }

        public async Task WriteMcuBufferAsync(byte[] data, uint startAddress, CancellationToken cancellationToken = default)
        {
            // 使用混合模式傳送：MEMORY:set:address
            // 添加 \0 作為命令字串的結束符，確保固件能正確區分命令與數據
            string command = $"MEMORY:set:{startAddress}\0"; 
            await _transport.SendMixedDataAsync(command, data, cancellationToken);
        }

        public async Task<byte[]> ReadFlashAsync(uint address, int length, CancellationToken cancellationToken = default)
        {
            string command = $"MEMORY:get?:{address}:{length}\n";
            await _transport.SendCommandAsync(command, cancellationToken);
            return await _transport.ReceiveDataAsync(cancellationToken);
        }

        #endregion
    }
}
