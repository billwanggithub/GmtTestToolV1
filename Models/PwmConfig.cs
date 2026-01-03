using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;

namespace GmtTestTool.Models
{
    /// <summary>
    /// PWM 配置資料模型
    /// 用於儲存和載入 PWM 測試設定
    /// </summary>
    public class PwmConfig
    {
        /// <summary>
        /// 頻率 (Hz)
        /// 預設：1000 Hz
        /// </summary>
        [JsonProperty("frequency")]
        public double Frequency { get; set; } = 1000.0;

        /// <summary>
        /// 佔空比 (%)
        /// 預設：0%
        /// </summary>
        [JsonProperty("duty")]
        public double Duty { get; set; } = 0.0;

        /// <summary>
        /// 是否反相輸出
        /// 預設：false
        /// </summary>
        [JsonProperty("isInverted")]
        public bool IsInverted { get; set; } = false;

        /// <summary>
        /// 預設佔空比列表
        /// 預設：[10, 20, 30, 40, 50, 60, 70, 80, 90]
        /// </summary>
        [JsonProperty("presetDuties", ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public List<double> PresetDuties { get; set; } = new List<double> { 10, 20, 30, 40, 50, 60, 70, 80, 90 };

        /// <summary>
        /// 頻率步進大小 (Hz)
        /// 用於頻率滑桿的步進控制
        /// 預設：1000.0 Hz
        /// </summary>
        [JsonProperty("frequencyStep")]
        public double FrequencyStep { get; set; } = 1000.0;

        /// <summary>
        /// 預設頻率列表 (Hz)
        /// 預設：[100, 1000, 5000, 10000, 250000]
        /// </summary>
        [JsonProperty("presetFrequencies", ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public List<double> PresetFrequencies { get; set; } = new List<double> { 100, 1000, 5000, 10000, 250000 };

        /// <summary>
        /// 從 JSON 檔案載入配置
        /// </summary>
        public static PwmConfig LoadFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    // 檔案不存在，返回預設配置
                    return new PwmConfig();
                }

                string json = File.ReadAllText(filePath);
                PwmConfig? config = JsonConvert.DeserializeObject<PwmConfig?>(json);

                // 確保列表不為空
                if (config != null)
                {
                    if (config.PresetDuties == null || config.PresetDuties.Count == 0)
                    {
                        config.PresetDuties = new List<double> { 10, 20, 30, 40, 50, 60, 70, 80, 90 };
                    }

                    if (config.PresetFrequencies == null || config.PresetFrequencies.Count == 0)
                    {
                        config.PresetFrequencies = new List<double> { 100, 1000, 5000, 10000, 250000 };
                    }
                }

                return config ?? new PwmConfig();
            }
            catch
            {
                // 載入失敗，返回預設配置
                return new PwmConfig();
            }
        }

        /// <summary>
        /// 儲存配置到 JSON 檔案
        /// </summary>
        public void SaveToFile(string filePath)
        {
            try
            {
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(filePath, json);
            }
            catch
            {
                // 忽略儲存錯誤
            }
        }
    }
}
