using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace GmtTestTool.Services;

/// <summary>
/// JSON 匯出服務
/// 負責將暫存器定義匯出為 JSON 格式
/// </summary>
public class JsonExportService
{
    private readonly ILogger _logger;
    private readonly JsonSerializerSettings _jsonSettings;

    public JsonExportService(ILogger logger)
    {
        _logger = logger;

        // 統一的 JSON 序列化設定
        _jsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        };
    }

    /// <summary>
    /// 儲存所有 devices 到 JSON 檔案
    /// </summary>
    /// <param name="filePath">輸出檔案路徑</param>
    /// <param name="originalFilePath">原始 JSON 檔案路徑（用於讀取完整的 device 結構）</param>
    /// <param name="selectedChipName">當前選中的晶片名稱（用於更新該晶片的資料）</param>
    /// <param name="registerTree">當前暫存器樹狀結構</param>
    /// <returns>成功訊息</returns>
    /// <exception cref="Exception">當原始檔案無法解析時拋出</exception>
    public string SaveAllDevicesToJson(
        string filePath,
        string originalFilePath,
        string selectedChipName,
        ObservableCollection<RegisterItemViewModel> registerTree)
    {
        _logger.Information($"儲存所有 devices 至 {filePath}");

        // 讀取原始 JSON 檔案（可能是嵌入式資源）
        if (string.IsNullOrEmpty(originalFilePath))
        {
            throw new Exception("找不到原始檔案，無法儲存所有 devices");
        }

        string originalJson = EmbeddedResourceHelper.LoadJsonFile(originalFilePath);
        var deviceData = JsonConvert.DeserializeObject<DeviceData>(originalJson);

        if (deviceData == null || deviceData.Devices == null)
        {
            throw new Exception("原始檔案格式不正確，無法解析為完整 device 格式");
        }

        // 更新當前選中的 chip 的資料
        bool chipUpdated = false;
        foreach (var device in deviceData.Devices)
        {
            foreach (var chip in device.Chips)
            {
                if (chip.Name == selectedChipName)
                {
                    // 收集目前的 peripherals 資料
                    var peripherals = ExtractPeripheralsFromTree(registerTree);

                    // 更新這個 chip 的資料
                    chip.Peripherals = ConvertPeripheralsToData(peripherals);
                    chipUpdated = true;
                    break;
                }
            }
            if (chipUpdated) break;
        }

        // 序列化並儲存
        string json = JsonConvert.SerializeObject(deviceData, _jsonSettings);
        File.WriteAllText(filePath, json);

        int totalChips = deviceData.Devices.Sum(d => d.Chips.Count);
        string successMsg = $"成功儲存所有 devices（共 {deviceData.Devices.Count} 個 devices，{totalChips} 個 chips）至 {Path.GetFileName(filePath)}";
        _logger.Notice($"所有 devices 已儲存至 {filePath}");

        return successMsg;
    }

    /// <summary>
    /// 只儲存當前 chip 到 JSON 檔案
    /// </summary>
    /// <param name="filePath">輸出檔案路徑</param>
    /// <param name="chipInfo">晶片資訊</param>
    /// <param name="registerTree">當前暫存器樹狀結構</param>
    /// <returns>成功訊息</returns>
    public string SaveCurrentChipToJson(
        string filePath,
        ChipInfo chipInfo,
        ObservableCollection<RegisterItemViewModel> registerTree)
    {
        _logger.Information($"儲存晶片 {chipInfo.Name} 至 {filePath}");

        // 收集目前的 peripherals 資料
        var peripherals = ExtractPeripheralsFromTree(registerTree);

        // 建立 ChipData
        var chipData = new ChipData
        {
            Name = chipInfo.Name,
            Protocol = chipInfo.Protocol,
            Address = chipInfo.Address,
            HardwareVersion = chipInfo.HardwareVersion,
            RegisterVersion = chipInfo.RegisterVersion,
            IsUartPolarityLatched = chipInfo.IsUartPolarityLatched,
            Description = chipInfo.Description,
            Peripherals = ConvertPeripheralsToData(peripherals)
        };

        // 序列化並儲存
        string json = JsonConvert.SerializeObject(chipData, _jsonSettings);
        File.WriteAllText(filePath, json);

        string successMsg = $"成功儲存晶片 {chipInfo.Name} 至 {Path.GetFileName(filePath)}";
        _logger.Notice($"晶片定義已儲存至 {filePath}");

        return successMsg;
    }

    /// <summary>
    /// 從暫存器樹中提取 PeripheralModel 列表
    /// </summary>
    private List<PeripheralModel> ExtractPeripheralsFromTree(ObservableCollection<RegisterItemViewModel> tree)
    {
        var peripherals = new List<PeripheralModel>();
        foreach (var item in tree)
        {
            if (item.Peripheral != null)
            {
                peripherals.Add(item.Peripheral);
            }
        }
        return peripherals;
    }

    /// <summary>
    /// 將 PeripheralModel 列表轉換為 PeripheralData 列表（用於序列化）
    /// </summary>
    private List<PeripheralData> ConvertPeripheralsToData(List<PeripheralModel> peripherals)
    {
        var result = new List<PeripheralData>();

        foreach (var p in peripherals)
        {
            var pData = new PeripheralData
            {
                Name = p.Name,
                Tag = p.Tag,
                Description = p.Description,
                GroupName = p.GroupName,
                BaseAddress = p.BaseAddress,
                I2cDeviceAddress = p.I2cDeviceAddress,
                Registers = ConvertRegistersToData(p.Registers)
            };

            result.Add(pData);
        }

        return result;
    }

    /// <summary>
    /// 將 RegisterModel 列表轉換為 RegisterData 列表
    /// </summary>
    private List<RegisterData> ConvertRegistersToData(List<RegisterModel> registers)
    {
        var result = new List<RegisterData>();

        foreach (var r in registers)
        {
            var rData = new RegisterData
            {
                Name = r.Name,
                Tag = r.Tag,
                DisplayName = r.DisplayName,
                Description = r.Description,
                AddressOffset = r.AddressOffset,
                // Size 由 chip 層級的 valueSize 決定，不需要在此序列化
                Access = r.Access,
                ResetValue = r.ResetValue,
                Fields = ConvertFieldsToData(r.Fields)
            };

            result.Add(rData);
        }

        return result;
    }

    /// <summary>
    /// 將 FieldModel 列表轉換為 FieldData 列表
    /// </summary>
    private List<FieldData> ConvertFieldsToData(List<FieldModel> fields)
    {
        var result = new List<FieldData>();

        foreach (var f in fields)
        {
            result.Add(new FieldData
            {
                Name = f.Name,
                Tag = f.Tag,
                Description = f.Description,
                BitOffset = f.BitOffset,
                BitWidth = f.BitWidth
            });
        }

        return result;
    }
}
