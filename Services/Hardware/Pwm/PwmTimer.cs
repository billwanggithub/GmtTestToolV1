using System;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Hardware.Pwm
{
    /// <summary>
    /// 通用 MCU Timer PWM 實作
    /// 透過 IMcuService 控制 MCU 內建 PWM
    /// </summary>
    public class PwmTimer : IPwm
    {
        private readonly IMcuService _mcuService;
        private readonly int _pwmIndex;

        public string Name { get; set; }
        public int Channel { get; set; } = 0;
        public decimal Frequency { get; set; } = 25000;
        public decimal Duty { get; set; } = 0;
        public bool IsInverted { get; set; } = false;

        public PwmTimer(IMcuService mcuService, int pwmIndex)
        {
            _mcuService = mcuService ?? throw new ArgumentNullException(nameof(mcuService));
            _pwmIndex = pwmIndex;
            Name = $"MCU Timer {_pwmIndex}";
        }

        public async Task InitializeAsync(decimal frequency, decimal duty, bool inverted = false)
        {
            Frequency = frequency;
            Duty = duty;
            IsInverted = inverted;

            decimal finalDuty = inverted ? (100 - duty) : duty;

            // 呼叫 MCU 服務初始化 PWM (PWM:init)
            await _mcuService.InitPwmAsync(_pwmIndex, Channel, frequency, finalDuty);
        }

        public async Task SetAsync(decimal frequency, decimal duty, bool inverted = false)
        {
            Frequency = frequency;
            Duty = duty;
            IsInverted = inverted;

            decimal finalDuty = inverted ? (100 - duty) : duty;
            
            // 呼叫 MCU 服務設定 PWM
            await _mcuService.SetPwmAsync(_pwmIndex, Channel, frequency, finalDuty);
        }

        public async Task StopAsync()
        {
            // 設定 Duty 為 0 來停止
            await SetAsync(Frequency, 0, IsInverted);
        }
    }
}
