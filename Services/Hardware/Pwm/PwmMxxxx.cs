using System;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Hardware.Pwm
{
    /// <summary>
    /// Mxxxx 晶片 PWM 實作
    /// 透過 IHardwareInterface 直接寫入晶片暫存器 (Reg 0x87)
    /// </summary>
    public class PwmMxxxx : IPwm
    {
        private readonly IHardwareInterface _hardware;

        public string Name { get; set; } = "Mxxxx Chip PWM";
        public int Channel { get; set; } = 0;
        public decimal Frequency { get; set; } = 25000; // 模擬值，實際頻率由晶片內部時鐘決定
        public decimal Duty { get; set; } = 0;
        public bool IsInverted { get; set; } = false;

        public PwmMxxxx(IHardwareInterface hardware)
        {
            _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        }

        public async Task InitializeAsync(decimal frequency, decimal duty, bool inverted = false)
        {
            // 如果底層硬體是 UART 協議服務，則執行 UART 初始化序列
            // UART:deinit -> UART:handle:0 -> UART:init
            if (_hardware is UartProtocolService uartService)
            {
                // 使用預設參數：Baud 9600, Parity None (0), StopBits 1 (0)
                await uartService.InitAsync(9600, 0, 0);
            }

            // 設定 PWM 數值
            await SetAsync(frequency, duty, inverted);
        }

        public async Task SetAsync(decimal frequency, decimal duty, bool inverted = false)
        {
            Frequency = frequency;
            Duty = duty;
            IsInverted = inverted;

            decimal targetDuty = inverted ? (100 - duty) : duty;
            
            // 計算暫存器值 (0-255)
            // 0x87 Reg: 0 = 0%, 255 = 100%
            byte dutyByte = (byte)Math.Clamp((targetDuty * 255 / 100), 0, 255);

            // 寫入暫存器 0x87
            await _hardware.WriteRegisterAsync(0x87, dutyByte);
        }

        public async Task StopAsync()
        {
            await SetAsync(Frequency, 0, IsInverted);
        }
    }
}
