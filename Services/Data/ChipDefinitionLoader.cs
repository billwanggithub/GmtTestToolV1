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
        private const string ChipDefinitionFile = "chips/MXXXX.json";

        public List<DeviceInfo> LoadDefinitions()
        {
            var assembly = Assembly.GetExecutingAssembly();
            // 嘗試從嵌入式資源讀取，如果失敗則讀取檔案
            // 根據專案結構，JSON 檔設為嵌入式資源與複製到輸出目錄
            
            // 優先讀取檔案系統 (方便開發時熱更動)
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ChipDefinitionFile);
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                return deviceData?.Devices ?? new List<DeviceInfo>();
            }

            return new List<DeviceInfo>();
        }
    }
}
