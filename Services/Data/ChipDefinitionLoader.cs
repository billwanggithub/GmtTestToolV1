using GmtTestTool.Models;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GmtTestTool.Services.Data
{
    public class ChipDefinitionLoader
    {
        public virtual List<DeviceInfo> LoadDefinitions(string? fileName = null)
        {
            var allDevices = new List<DeviceInfo>();
            var chipsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");

            if (!Directory.Exists(chipsDir))
            {
                return allDevices;
            }

            // Determine which files to load
            string[] files;
            if (!string.IsNullOrEmpty(fileName))
            {
                // Ensure extension is included
                if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    fileName += ".json";
                
                string specificPath = Path.Combine(chipsDir, fileName);
                files = File.Exists(specificPath) ? new[] { specificPath } : Array.Empty<string>();
            }
            else
            {
                files = Directory.GetFiles(chipsDir, "*.json");
            }

            foreach (var file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                    if (deviceData?.Devices != null)
                    {
                        allDevices.AddRange(deviceData.Devices);
                    }
                }
                catch
                {
                    // Log or ignore malformed files
                }
            }

            return allDevices;
        }
    }
}
