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
        private readonly ILogger _logger;

        /// <summary>
        /// 建構函式 - 注入日誌服務
        /// </summary>
        /// <param name="logger">日誌服務</param>
        public ChipDefinitionLoader(ILogger logger)
        {
            _logger = logger;
        }

        public virtual List<DeviceInfo> LoadDefinitions(string? fileName = null)
        {
            var allDevices = new List<DeviceInfo>();
            var chipsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");

            if (!Directory.Exists(chipsDir))
            {
                _logger.Debug($"晶片定義資料夾不存在（將使用嵌入式資源）: {chipsDir}");
                
                // 如果指定了特定檔案,嘗試從嵌入式資源載入
                if (!string.IsNullOrEmpty(fileName))
                {
                    var familyName = fileName.Replace(".json", "", StringComparison.OrdinalIgnoreCase);
                    return LoadFromEmbeddedResource(familyName);
                }
                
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
                
                // 如果檔案不存在,記錄除錯訊息（嵌入式資源回退是正常路徑）
                if (files.Length == 0)
                {
                    _logger.Debug($"指定的晶片定義檔不存在: {fileName}");
                }
            }
            else
            {
                files = Directory.GetFiles(chipsDir, "*.json");
                _logger.Debug($"找到 {files.Length} 個晶片定義檔");
            }

            foreach (var file in files)
            {
                try
                {
                    _logger.Debug($"正在載入晶片定義檔: {Path.GetFileName(file)}");
                    string json = File.ReadAllText(file);
                    var deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                    
                    if (deviceData?.Devices != null)
                    {
                        allDevices.AddRange(deviceData.Devices);
                        _logger.Information($"成功載入 {deviceData.Devices.Count} 個裝置定義 from {Path.GetFileName(file)}");
                    }
                    else
                    {
                        _logger.Warning($"晶片定義檔格式異常（無裝置資料）: {Path.GetFileName(file)}");
                    }
                }
                catch (JsonException ex)
                {
                    _logger.Error($"JSON 解析失敗: {Path.GetFileName(file)} - {ex.Message}");
                }
                catch (IOException ex)
                {
                    _logger.Error($"檔案讀取失敗: {Path.GetFileName(file)} - {ex.Message}");
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger.Error($"檔案存取權限不足: {Path.GetFileName(file)} - {ex.Message}");
                }
                catch (Exception ex)
                {
                    _logger.Error($"載入晶片定義時發生未預期錯誤: {Path.GetFileName(file)} - {ex.Message}");
                }
            }

            // 如果指定了檔案名稱但沒有載入任何裝置,嘗試從嵌入式資源載入
            if (allDevices.Count == 0 && !string.IsNullOrEmpty(fileName))
            {
                _logger.Debug($"檔案系統中未找到或無法載入 {fileName}，嘗試使用嵌入式資源");
                var familyName = fileName.Replace(".json", "", StringComparison.OrdinalIgnoreCase);
                allDevices = LoadFromEmbeddedResource(familyName);
            }

            return allDevices;
        }

        /// <summary>
        /// 從嵌入式資源載入晶片定義檔（回退機制）
        /// </summary>
        /// <param name="familyName">晶片家族名稱（不含 .json 副檔名）</param>
        /// <returns>裝置資訊列表</returns>
        private List<DeviceInfo> LoadFromEmbeddedResource(string familyName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = $"GmtTestTool.chips.{familyName}.json";

            try
            {
                _logger.Debug($"嘗試從嵌入式資源載入: {resourceName}");
                
                using (Stream? stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        _logger.Warning($"嵌入式資源未找到: {resourceName}");
                        return new List<DeviceInfo>();
                    }

                    using (StreamReader reader = new StreamReader(stream))
                    {
                        string json = reader.ReadToEnd();
                        var deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                        
                        if (deviceData?.Devices != null)
                        {
                            _logger.Information($"成功從嵌入式資源載入 {deviceData.Devices.Count} 個裝置定義");
                            return deviceData.Devices;
                        }
                        else
                        {
                            _logger.Warning($"嵌入式資源格式異常: {resourceName}");
                            return new List<DeviceInfo>();
                        }
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.Error($"嵌入式資源 JSON 解析失敗: {resourceName} - {ex.Message}");
                return new List<DeviceInfo>();
            }
            catch (Exception ex)
            {
                _logger.Error($"載入嵌入式資源時發生錯誤: {resourceName} - {ex.Message}");
                return new List<DeviceInfo>();
            }
        }
    }
}
