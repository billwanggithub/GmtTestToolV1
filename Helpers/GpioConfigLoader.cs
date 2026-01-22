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
            string configFileName = !string.IsNullOrWhiteSpace(systemSettings.GpioConfigFile) 
                ? systemSettings.GpioConfigFile 
                : "gpioconfig.json";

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
            string configFileName = !string.IsNullOrWhiteSpace(systemSettings.GpioConfigFile) 
                ? systemSettings.GpioConfigFile 
                : "gpioconfig.json";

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
    }
}
