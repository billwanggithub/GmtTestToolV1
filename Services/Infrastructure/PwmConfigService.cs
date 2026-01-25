using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// PWM 配置服務
    /// 負責管理 PWM 測試參數的載入、儲存和變更通知
    /// </summary>
    public class PwmConfigService : BaseConfigService<PwmConfig>
    {
        /// <summary>
        /// 從 SystemSettings 取得 PWM 配置
        /// </summary>
        protected override PwmConfig GetConfigFromSettings(SystemSettings settings)
        {
            var config = settings.Pwm ?? new PwmConfig();

            // 確保列表不為空
            if (config.PresetDuties == null)
            {
                config.PresetDuties = new List<double>();
            }

            if (config.PresetFrequencies == null)
            {
                config.PresetFrequencies = new List<double>();
            }

            return config;
        }

        /// <summary>
        /// 將 PWM 配置寫入 SystemSettings
        /// </summary>
        protected override void SetConfigToSettings(SystemSettings settings, PwmConfig config)
        {
            settings.Pwm = config;
        }

        /// <summary>
        /// 更新頻率
        /// </summary>
        /// <param name="frequency">新的頻率（Hz）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateFrequencyAsync(double frequency, object? sender = null)
        {
            await UpdateConfigAsync(config => config.Frequency = frequency, sender);
        }

        /// <summary>
        /// 更新佔空比
        /// </summary>
        /// <param name="duty">新的佔空比（%）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateDutyAsync(double duty, object? sender = null)
        {
            await UpdateConfigAsync(config => config.Duty = duty, sender);
        }

        /// <summary>
        /// 更新反相輸出設定
        /// </summary>
        /// <param name="isInverted">是否反相輸出</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateIsInvertedAsync(bool isInverted, object? sender = null)
        {
            await UpdateConfigAsync(config => config.IsInverted = isInverted, sender);
        }

        /// <summary>
        /// 更新預設佔空比列表
        /// </summary>
        /// <param name="presetDuties">新的預設佔空比列表</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdatePresetDutiesAsync(List<double> presetDuties, object? sender = null)
        {
            await UpdateConfigAsync(config => config.PresetDuties = new List<double>(presetDuties), sender);
        }

        /// <summary>
        /// 更新頻率步進大小
        /// </summary>
        /// <param name="frequencyStep">新的頻率步進大小（Hz）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateFrequencyStepAsync(double frequencyStep, object? sender = null)
        {
            await UpdateConfigAsync(config => config.FrequencyStep = frequencyStep, sender);
        }

        /// <summary>
        /// 更新預設頻率列表
        /// </summary>
        /// <param name="presetFrequencies">新的預設頻率列表（Hz）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdatePresetFrequenciesAsync(List<double> presetFrequencies, object? sender = null)
        {
            await UpdateConfigAsync(config => config.PresetFrequencies = new List<double>(presetFrequencies), sender);
        }
    }
}
