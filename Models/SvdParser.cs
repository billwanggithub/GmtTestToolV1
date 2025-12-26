using System.IO;
using System.Xml.Linq;
using Newtonsoft.Json;
using GmtTestTool.Services;

namespace GmtTestTool.Models;

/// <summary>
/// SVD (System View Description) 檔案解析器
/// 支援 CMSIS-SVD 1.1 格式和 M8322 多晶片格式
/// </summary>
public class SvdParser
{
    /// <summary>
    /// 取得檔案中所有可用的 Chip 清單
    /// </summary>
    /// <param name="filePath">XML 或 JSON 檔案路徑</param>
    /// <returns>Chip 資訊清單</returns>
    public static List<ChipInfo> GetAvailableChips(string filePath)
    {
        var chips = new List<ChipInfo>();

        try
        {
            // 根據副檔名判斷格式
            string extension = Path.GetExtension(filePath).ToLower();

            if (extension == ".json")
            {
                return GetAvailableChipsFromJson(filePath);
            }
            else if (extension == ".xml")
            {
                return GetAvailableChipsFromXml(filePath);
            }
            else
            {
                throw new Exception($"不支援的檔案格式: {extension}");
            }
        }
        catch (Exception ex)
        {
            throw new Exception($"取得 Chip 清單失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 從 XML 檔案取得所有可用的 Chip 清單
    /// </summary>
    private static List<ChipInfo> GetAvailableChipsFromXml(string xmlFilePath)
    {
        var chips = new List<ChipInfo>();

        XDocument doc = XDocument.Load(xmlFilePath);
        XElement? root = doc.Root;

        if (root == null)
            return chips;

        // 尋找所有 device 和 chip 元素
        var devices = root.Elements("device");

        foreach (var device in devices)
        {
            string deviceName = device.Element("name")?.Value ?? "Unknown";
            var chipElements = device.Elements("chip");

            foreach (var chipElement in chipElements)
            {
                var chip = new ChipInfo
                {
                    Name = chipElement.Element("name")?.Value ?? "",
                    HardwareVersion = chipElement.Element("hardwareversion")?.Value ?? "",
                    RegisterVersion = chipElement.Element("registerversion")?.Value ?? "",
                    Description = chipElement.Element("description")?.Value ?? "",
                    DeviceName = deviceName,
                    Protocol = chipElement.Element("protocol")?.Value ?? "",
                    Address = chipElement.Element("address")?.Value ?? ""
                };

                if (!string.IsNullOrEmpty(chip.Name))
                {
                    chips.Add(chip);
                }
            }
        }

        return chips;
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
    /// <param name="filePath">XML 或 JSON 檔案路徑</param>
    /// <param name="chipName">Chip 名稱（例如：M8322AB）</param>
    /// <returns>周邊模組列表</returns>
    public static List<PeripheralModel> ParseSvdFile(string filePath, string? chipName = null)
    {
        try
        {
            // 根據副檔名判斷格式
            string extension = Path.GetExtension(filePath).ToLower();

            if (extension == ".json")
            {
                return ParseJsonFile(filePath, chipName);
            }
            else if (extension == ".xml")
            {
                return ParseXmlFile(filePath, chipName);
            }
            else
            {
                throw new Exception($"不支援的檔案格式: {extension}");
            }
        }
        catch (Exception ex)
        {
            throw new Exception($"解析檔案失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 解析 XML 檔案中指定 Chip 的周邊模組列表
    /// </summary>
    private static List<PeripheralModel> ParseXmlFile(string xmlFilePath, string? chipName = null)
    {
        var peripherals = new List<PeripheralModel>();

        XDocument doc = XDocument.Load(xmlFilePath);
        XElement? root = doc.Root;

        if (root == null)
            return peripherals;

        XElement? targetChip = null;

        // 尋找指定的 chip
        var devices = root.Elements("device");
        foreach (var device in devices)
        {
            var chipElements = device.Elements("chip");

            if (string.IsNullOrEmpty(chipName))
            {
                // 如果沒有指定 chip，使用第一個
                targetChip = chipElements.FirstOrDefault();
                break;
            }
            else
            {
                // 尋找符合名稱的 chip
                targetChip = chipElements.FirstOrDefault(c =>
                    c.Element("name")?.Value == chipName);

                if (targetChip != null)
                    break;
            }
        }

        if (targetChip == null)
        {
            throw new Exception($"找不到指定的 Chip: {chipName}");
        }

        Console.WriteLine($"載入 Chip: {targetChip.Element("name")?.Value ?? "unknown"}");

        // 獲取所有 peripheral 元素
        var peripheralElements = targetChip.Descendants("peripheral");

        foreach (var pElement in peripheralElements)
        {
            var peripheral = ParsePeripheral(pElement);
            if (peripheral != null)
            {
                peripherals.Add(peripheral);
            }
        }

        // 處理 derivedFrom 繼承
        ResolveDerivedPeripherals(peripherals);

        return peripherals;
    }

    /// <summary>
    /// 解析 JSON 檔案中指定 Chip 的周邊模組列表
    /// </summary>
    private static List<PeripheralModel> ParseJsonFile(string jsonFilePath, string? chipName = null)
    {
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
                    Size = targetChipData.ValueSize, // 從 chip 層級取得 valueSize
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

    /// <summary>
    /// 解析單一周邊模組
    /// </summary>
    private static PeripheralModel? ParsePeripheral(XElement pElement)
    {
        try
        {
            var peripheral = new PeripheralModel
            {
                Name = pElement.Element("name")?.Value ?? "",
                Tag = pElement.Element("tag")?.Value ?? "",
                Description = pElement.Element("description")?.Value?.Trim() ?? "",
                GroupName = pElement.Element("groupName")?.Value ?? "",
                DerivedFrom = pElement.Attribute("derivedFrom")?.Value,
                BaseAddress = 0  // 不再使用 baseAddress，直接使用 addressOffset 作為絕對位址
            };

            // 如果不是 derivedFrom，則解析暫存器
            if (peripheral.DerivedFrom == null)
            {
                var registersElement = pElement.Element("registers");
                if (registersElement != null)
                {
                    foreach (var rElement in registersElement.Elements("register"))
                    {
                        var register = ParseRegister(rElement);
                        if (register != null)
                        {
                            peripheral.Registers.Add(register);
                        }
                    }
                }
            }

            return peripheral;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 解析單一暫存器
    /// </summary>
    private static RegisterModel? ParseRegister(XElement rElement)
    {
        try
        {
            string name = rElement.Element("name")?.Value ?? "";
            string displayName = rElement.Element("displayName")?.Value ?? "";

            var register = new RegisterModel
            {
                Name = name,
                Tag = rElement.Element("tag")?.Value ?? "",
                // 當 displayName 與 name 相同或為空時，使用 name
                DisplayName = string.IsNullOrEmpty(displayName) || displayName == name ? name : displayName,
                Description = rElement.Element("description")?.Value?.Trim() ?? "",
                Access = rElement.Element("access")?.Value ?? "read-write"
            };

            // 解析位址位移
            string? offsetStr = rElement.Element("addressOffset")?.Value;
            if (offsetStr != null)
            {
                register.AddressOffset = ParseHexOrDecimal(offsetStr);
            }

            // 解析大小（預設為 32 位元 = 0x20）
            string? sizeStr = rElement.Element("size")?.Value;
            register.Size = sizeStr != null ? ParseHexOrDecimal(sizeStr) : 0x20;

            // 解析重置值
            string? resetStr = rElement.Element("resetValue")?.Value;
            if (resetStr != null)
            {
                register.ResetValue = ParseHexOrDecimal(resetStr);
                register.Value = register.ResetValue;
            }

            // 解析欄位
            var fieldsElement = rElement.Element("fields");
            if (fieldsElement != null)
            {
                foreach (var fElement in fieldsElement.Elements("field"))
                {
                    var field = ParseField(fElement);
                    if (field != null)
                    {
                        register.Fields.Add(field);
                    }
                }
            }

            return register;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 解析單一位元欄位
    /// </summary>
    private static FieldModel? ParseField(XElement fElement)
    {
        try
        {
            var field = new FieldModel
            {
                Name = fElement.Element("name")?.Value ?? "",
                Tag = fElement.Element("tag")?.Value ?? "",
                Description = fElement.Element("description")?.Value?.Trim() ?? ""
            };

            // 解析位元位移
            string? offsetStr = fElement.Element("bitOffset")?.Value;
            if (offsetStr != null)
            {
                field.BitOffset = (int)ParseHexOrDecimal(offsetStr);
            }

            // 解析位元寬度
            string? widthStr = fElement.Element("bitWidth")?.Value;
            if (widthStr != null)
            {
                field.BitWidth = (int)ParseHexOrDecimal(widthStr);
            }

            return field;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 解析十六進位或十進位字串為數值
    /// </summary>
    private static uint ParseHexOrDecimal(string value)
    {
        value = value.Trim();

        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("0X", StringComparison.OrdinalIgnoreCase))
        {
            // 十六進位格式
            return Convert.ToUInt32(value.Substring(2), 16);
        }
        else
        {
            // 十進位格式
            return Convert.ToUInt32(value);
        }
    }

    /// <summary>
    /// 處理 derivedFrom 繼承關係
    /// </summary>
    private static void ResolveDerivedPeripherals(List<PeripheralModel> peripherals)
    {
        var peripheralDict = peripherals.ToDictionary(p => p.Name, p => p);

        foreach (var peripheral in peripherals.Where(p => p.DerivedFrom != null))
        {
            if (peripheralDict.TryGetValue(peripheral.DerivedFrom!, out var basePeripheral))
            {
                // 複製基底周邊的暫存器
                foreach (var register in basePeripheral.Registers)
                {
                    peripheral.Registers.Add(CloneRegister(register));
                }
            }
        }
    }

    /// <summary>
    /// 複製暫存器物件
    /// </summary>
    private static RegisterModel CloneRegister(RegisterModel source)
    {
        var clone = new RegisterModel
        {
            Name = source.Name,
            Tag = source.Tag,
            DisplayName = source.DisplayName,
            Description = source.Description,
            AddressOffset = source.AddressOffset,
            Size = source.Size,
            Access = source.Access,
            ResetValue = source.ResetValue,
            Value = source.Value
        };

        foreach (var field in source.Fields)
        {
            clone.Fields.Add(new FieldModel
            {
                Name = field.Name,
                Tag = field.Tag,
                Description = field.Description,
                BitOffset = field.BitOffset,
                BitWidth = field.BitWidth,
                Value = field.Value,
                NumericValue = field.NumericValue
            });
        }

        return clone;
    }
}
