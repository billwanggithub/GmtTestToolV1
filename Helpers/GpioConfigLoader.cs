using System;
using System.Collections.Generic;
using System.IO;
using GmtTestTool.Models;
using Newtonsoft.Json;

namespace GmtTestTool.Helpers
{
    public static class GpioConfigLoader
    {
        public static List<GpioConfigItem> Load()
        {
            var systemSettings = SystemSettings.Load();
            string configFileName = GetConfigFileName(systemSettings);

            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", configFileName);

            if (File.Exists(configPath))
            {
                try
                {
                    string json = File.ReadAllText(configPath);
                    return JsonConvert.DeserializeObject<List<GpioConfigItem>>(json) ?? new List<GpioConfigItem>();
                }
                catch
                {
                    // Fallback to empty list or let caller handle empty
                    return new List<GpioConfigItem>();
                }
            }

            return new List<GpioConfigItem>();
        }

        public static void Save(List<GpioConfigItem> items)
        {
             var systemSettings = SystemSettings.Load();
             string configFileName = GetConfigFileName(systemSettings);

             string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", configFileName);
             
             try
             {
                 string json = JsonConvert.SerializeObject(items, Formatting.Indented);
                 File.WriteAllText(configPath, json);
             }
             catch
             {
                 // Ignore
             }
        }

        private static string GetConfigFileName(SystemSettings settings)
        {
            if (!string.IsNullOrWhiteSpace(settings.GpioConfigFile))
            {
                return settings.GpioConfigFile;
            }

            // Fallback logic based on ChipFamily
            // For GXXXX, use gpioconfig_gxxxx.json
            if (string.Equals(settings.ChipFamily, "GXXXX", StringComparison.OrdinalIgnoreCase))
            {
                return "gpioconfig_gxxxx.json";
            }

            // For MXXXX or others, default to gpioconfig.json
            return "gpioconfig.json";
        }
    }
}
