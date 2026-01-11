using System;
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
        public bool PreventSleepMode { get; set; } = true;
        public MxxxxSettings Mxxxx { get; set; } = new();
        public int CheckAppUpdate { get; set; } = 0;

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
}
