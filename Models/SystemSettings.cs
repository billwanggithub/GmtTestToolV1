using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace GmtTestTool.Models
{
    /// <summary>
    /// 系統全域設定 - 對應 system.json
    /// </summary>
    public class SystemSettings
    {
        public string FirmwareVersion { get; set; } = "1.0.0";
        public string ChipFamily { get; set; } = string.Empty;
        public string ChipName { get; set; } = string.Empty;

        [JsonProperty("gpioConfigFile")]
        public string GpioConfigFile { get; set; } = string.Empty;
        public bool PreventSleepMode { get; set; } = true;
        public MxxxxSettings Mxxxx { get; set; } = new();
        public int CheckAppUpdate { get; set; } = 0;

        /// <summary>
        /// 多晶片視圖設定 (null 表示單一晶片模式)
        /// </summary>
        public MultiChipViewSettings? MultiChipView { get; set; } = null;

        /// <summary>
        /// 控制台設定
        /// </summary>


        /// <summary>
        /// 控制台設定
        /// </summary>
        public ConsoleSettings Console { get; set; } = new();

        public static SystemSettings Load(string? filePath = null)
        {
            filePath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "system.json");
            if (!File.Exists(filePath))
            {
                var settings = new SystemSettings();
                Save(settings, filePath);
                return settings;
            }

            try
            {
                var json = File.ReadAllText(filePath);
                return JsonConvert.DeserializeObject<SystemSettings>(json) ?? new SystemSettings();
            }
            catch
            {
                return new SystemSettings();
            }
        }

        public static void Save(SystemSettings settings, string? filePath = null)
        {
            filePath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "system.json");
            try
            {
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                File.WriteAllText(filePath, json);
            }
            catch
            {
                // 忽略錯誤
            }
        }
    }

    public class MxxxxSettings
    {
        public int Cascade { get; set; } = 0;
        public int Factory { get; set; } = 0;
    }

    /// <summary>
    /// 多晶片視圖設定
    /// </summary>
    public class MultiChipViewSettings
    {
        /// <summary>
        /// 是否啟用多晶片視圖
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// 要顯示的晶片列表 (例如 ["G8202L", "G8202P"])
        /// </summary>
        public List<string> ChipNames { get; set; } = new();
    }

    /// <summary>
    /// 控制台設定
    /// </summary>
    public class ConsoleSettings
    {
        /// <summary>
        /// 控制台最大行數限制 (預設: 5000)
        /// </summary>
        public int MaxLineCount { get; set; } = 5000;
    }
}
