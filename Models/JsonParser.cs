using System.IO;
using Newtonsoft.Json;

namespace GmtTestTool.Models;

/// <summary>
/// JSON 格式暫存器定義檔案解析器
/// 支援完整設備格式 { devices[] } 和單一晶片格式
/// </summary>
public class JsonParser
{
    /// <summary>
    /// 取得 JSON 檔案中所有可用的 Chip 清單
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <returns>Chip 資訊清單</returns>
    public static List<ChipInfo> GetAvailableChips(string jsonFilePath)
    {
        try
        {
            if (!jsonFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"不支援的檔案格式，請使用 .json 檔案");
            }

            return GetAvailableChipsFromJson(jsonFilePath);
        }
        catch (Exception ex)
        {
            throw new Exception($"取得 Chip 清單失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 從 JSON 檔案取得所有可用的 Chip 清單
    /// </summary>
    private static List<ChipInfo> GetAvailableChipsFromJson(string jsonFilePath)
    {
        var chips = new List<ChipInfo>();

        string json = File.ReadAllText(jsonFilePath);

        // 嘗試解析為完整設備資料
        DeviceData? deviceData = null;
        ChipData? singleChip = null;

        try
        {
            deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
            if (deviceData == null || deviceData.Devices == null || deviceData.Devices.Count == 0)
            {
                deviceData = null;
            }
        }
        catch
        {
            deviceData = null;
        }

        // 如果不是完整設備格式，嘗試解析為單一晶片
        if (deviceData == null)
        {
            try
            {
                singleChip = JsonConvert.DeserializeObject<ChipData>(json);
                if (singleChip == null || string.IsNullOrEmpty(singleChip.Name))
                {
                    singleChip = null;
                }
            }
            catch
            {
                singleChip = null;
            }
        }

        if (deviceData != null)
        {
            // 完整設備資料
            foreach (var device in deviceData.Devices)
            {
                foreach (var chip in device.Chips)
                {
                    chips.Add(new ChipInfo
                    {
                        Name = chip.Name,
                        HardwareVersion = chip.HardwareVersion,
                        RegisterVersion = chip.RegisterVersion,
                        Description = chip.Description,
                        DeviceName = device.Name,
                        Protocol = chip.Protocol,
                        Address = chip.Address
                    });
                }
            }
        }
        else if (singleChip != null)
        {
            // 單一晶片資料
            chips.Add(new ChipInfo
            {
                Name = singleChip.Name,
                HardwareVersion = singleChip.HardwareVersion,
                RegisterVersion = singleChip.RegisterVersion,
                Description = singleChip.Description,
                DeviceName = "Unknown",
                Protocol = singleChip.Protocol,
                Address = singleChip.Address
            });
        }
        else
        {
            throw new Exception("無法解析 JSON 檔案格式");
        }

        return chips;
    }

    /// <summary>
    /// 解析指定 Chip 的周邊模組列表
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <param name="chipName">Chip 名稱（例如：M8322AB）</param>
    /// <returns>周邊模組列表</returns>
    public static List<PeripheralModel> ParseJsonFile(string jsonFilePath, string? chipName = null)
    {
        try
        {
            if (!jsonFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"不支援的檔案格式，請使用 .json 檔案");
            }

            var peripherals = new List<PeripheralModel>();

            string json = File.ReadAllText(jsonFilePath);

            // 嘗試解析為完整設備資料
            DeviceData? deviceData = null;
            ChipData? targetChipData = null;

            try
            {
                deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                if (deviceData == null || deviceData.Devices == null || deviceData.Devices.Count == 0)
                {
                    deviceData = null;
                }
            }
            catch
            {
                deviceData = null;
            }

            // 如果不是完整設備格式，嘗試解析為單一晶片
            if (deviceData == null)
            {
                try
                {
                    targetChipData = JsonConvert.DeserializeObject<ChipData>(json);
                    if (targetChipData == null || string.IsNullOrEmpty(targetChipData.Name))
                    {
                        targetChipData = null;
                    }
                }
                catch
                {
                    targetChipData = null;
                }
            }

            if (deviceData != null)
            {
                // 完整設備資料，尋找指定的晶片
                foreach (var device in deviceData.Devices)
                {
                    foreach (var chip in device.Chips)
                    {
                        if (string.IsNullOrEmpty(chipName) || chip.Name == chipName)
                        {
                            targetChipData = chip;
                            break;
                        }
                    }
                    if (targetChipData != null)
                        break;
                }

                if (targetChipData == null)
                {
                    throw new Exception($"找不到指定的 Chip: {chipName}");
                }
            }
            else if (targetChipData == null)
            {
                throw new Exception("無法解析 JSON 檔案格式");
            }

            Console.WriteLine($"載入 Chip: {targetChipData.Name}");

            // 轉換 PeripheralData 為 PeripheralModel
            foreach (var pData in targetChipData.Peripherals)
            {
                var peripheral = new PeripheralModel
                {
                    Name = pData.Name,
                    Tag = pData.Tag,
                    Description = pData.Description,
                    GroupName = pData.GroupName,
                    BaseAddress = pData.BaseAddress
                };

                foreach (var rData in pData.Registers)
                {
                    var register = new RegisterModel
                    {
                        Name = rData.Name,
                        Tag = rData.Tag,
                        DisplayName = rData.DisplayName,
                        Description = rData.Description,
                        AddressOffset = rData.AddressOffset,
                        Size = rData.Size,
                        Access = rData.Access,
                        ResetValue = rData.ResetValue,
                        Value = rData.ResetValue
                    };

                    foreach (var fData in rData.Fields)
                    {
                        register.Fields.Add(new FieldModel
                        {
                            Name = fData.Name,
                            Tag = fData.Tag,
                            Description = fData.Description,
                            BitOffset = fData.BitOffset,
                            BitWidth = fData.BitWidth
                        });
                    }

                    peripheral.Registers.Add(register);
                }

                peripherals.Add(peripheral);
            }

            return peripherals;
        }
        catch (Exception ex)
        {
            throw new Exception($"解析 JSON 檔案失敗: {ex.Message}", ex);
        }
    }
}
