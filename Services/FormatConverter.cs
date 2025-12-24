using System.IO;
using Newtonsoft.Json;
using System.Xml.Linq;
using GmtTestTool.Models;

namespace GmtTestTool.Services;

/// <summary>
/// 格式轉換服務：支援 XML 和 JSON 格式之間的相互轉換
/// </summary>
public class FormatConverter
{
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.Indented,
        ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
        NullValueHandling = NullValueHandling.Ignore
    };

    /// <summary>
    /// 將 XML 格式轉換為 JSON 格式
    /// </summary>
    /// <param name="xmlFilePath">XML 檔案路徑</param>
    /// <param name="jsonFilePath">輸出的 JSON 檔案路徑</param>
    /// <param name="chipName">可選：指定要轉換的晶片名稱，若為 null 則轉換所有晶片</param>
    public static void ConvertXmlToJson(string xmlFilePath, string jsonFilePath, string? chipName = null)
    {
        try
        {
            // 除錯訊息
            string mode = string.IsNullOrEmpty(chipName) ? "所有晶片" : $"單一晶片: {chipName}";
            System.Diagnostics.Debug.WriteLine($"[ConvertXmlToJson] 轉換模式: {mode}");

            if (string.IsNullOrEmpty(chipName))
            {
                // 轉換所有晶片
                var allChips = SvdParser.GetAvailableChips(xmlFilePath);
                System.Diagnostics.Debug.WriteLine($"[ConvertXmlToJson] 找到 {allChips.Count} 個晶片");
                var deviceData = new DeviceData
                {
                    Devices = new List<DeviceInfo>()
                };

                // 按 Device 分組
                var deviceGroups = allChips.GroupBy(c => c.DeviceName);

                foreach (var deviceGroup in deviceGroups)
                {
                    var device = new DeviceInfo
                    {
                        Name = deviceGroup.Key,
                        Chips = new List<ChipData>()
                    };

                    foreach (var chip in deviceGroup)
                    {
                        var peripherals = SvdParser.ParseSvdFile(xmlFilePath, chip.Name);
                        var chipData = GetChipDataFromXml(xmlFilePath, chip.Name);
                        chipData.Peripherals = ConvertPeripheralsToData(peripherals);
                        LoadPeripheralTagsFromXml(xmlFilePath, chip.Name, chipData.Peripherals);
                        device.Chips.Add(chipData);
                    }

                    deviceData.Devices.Add(device);
                }

                string json = JsonConvert.SerializeObject(deviceData, JsonSettings);
                File.WriteAllText(jsonFilePath, json);
            }
            else
            {
                // 只轉換指定晶片
                var peripherals = SvdParser.ParseSvdFile(xmlFilePath, chipName);
                var chipData = GetChipDataFromXml(xmlFilePath, chipName);
                chipData.Peripherals = ConvertPeripheralsToData(peripherals);
                LoadPeripheralTagsFromXml(xmlFilePath, chipName, chipData.Peripherals);

                string json = JsonConvert.SerializeObject(chipData, JsonSettings);
                File.WriteAllText(jsonFilePath, json);
            }
        }
        catch (Exception ex)
        {
            throw new Exception($"XML 轉 JSON 失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 將 JSON 格式轉換為 XML 格式
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <param name="xmlFilePath">輸出的 XML 檔案路徑</param>
    public static void ConvertJsonToXml(string jsonFilePath, string xmlFilePath)
    {
        try
        {
            string json = File.ReadAllText(jsonFilePath);

            // 嘗試解析為完整設備資料
            DeviceData? deviceData = null;
            ChipData? singleChip = null;

            try
            {
                deviceData = JsonConvert.DeserializeObject<DeviceData>(json);
                // 檢查是否真的是完整設備格式
                if (deviceData == null || deviceData.Devices == null || deviceData.Devices.Count == 0)
                {
                    deviceData = null; // 標記為無效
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
                    // 檢查是否有必要的資料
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

            XDocument doc = new XDocument(new XDeclaration("1.0", "utf-8", "no"));
            XElement root = new XElement("devices");

            if (deviceData != null)
            {
                // 完整設備資料
                foreach (var device in deviceData.Devices)
                {
                    XElement deviceElement = new XElement("device");
                    deviceElement.Add(new XElement("name", device.Name));

                    foreach (var chip in device.Chips)
                    {
                        deviceElement.Add(CreateChipElement(chip));
                    }

                    root.Add(deviceElement);
                }
            }
            else if (singleChip != null)
            {
                // 單一晶片資料
                XElement deviceElement = new XElement("device");
                deviceElement.Add(new XElement("name", "Unknown"));
                deviceElement.Add(CreateChipElement(singleChip));
                root.Add(deviceElement);
            }
            else
            {
                throw new Exception("無法解析 JSON 檔案格式：JSON 格式不正確或缺少必要欄位");
            }

            doc.Add(root);
            doc.Save(xmlFilePath);
        }
        catch (Exception ex)
        {
            throw new Exception($"JSON 轉 XML 失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 從 XML 檔案獲取完整的 Chip 資料（包含 tag 等欄位）
    /// </summary>
    private static ChipData GetChipDataFromXml(string xmlFilePath, string chipName)
    {
        try
        {
            XDocument doc = XDocument.Load(xmlFilePath);
            XElement? root = doc.Root;

            if (root == null)
                return new ChipData { Name = chipName };

            // 尋找指定的 chip 元素
            var devices = root.Elements("device");
            foreach (var device in devices)
            {
                var chipElements = device.Elements("chip");
                var chipElement = chipElements.FirstOrDefault(c =>
                    c.Element("name")?.Value == chipName);

                if (chipElement != null)
                {
                    return new ChipData
                    {
                        Name = chipElement.Element("name")?.Value ?? "",
                        Protocol = chipElement.Element("protocol")?.Value ?? "",
                        Address = chipElement.Element("address")?.Value ?? "",
                        HardwareVersion = chipElement.Element("hardwareversion")?.Value ?? "",
                        RegisterVersion = chipElement.Element("registerversion")?.Value ?? "0",
                        Description = chipElement.Element("description")?.Value ?? ""
                    };
                }
            }

            return new ChipData { Name = chipName };
        }
        catch
        {
            return new ChipData { Name = chipName };
        }
    }

    /// <summary>
    /// 從 XML 解析 Peripheral 的額外資訊（包含 tag）
    /// </summary>
    private static void LoadPeripheralTagsFromXml(string xmlFilePath, string chipName, List<PeripheralData> peripherals)
    {
        try
        {
            XDocument doc = XDocument.Load(xmlFilePath);
            XElement? root = doc.Root;

            if (root == null)
                return;

            // 尋找指定的 chip
            var devices = root.Elements("device");
            foreach (var device in devices)
            {
                var chipElements = device.Elements("chip");
                var chipElement = chipElements.FirstOrDefault(c =>
                    c.Element("name")?.Value == chipName);

                if (chipElement != null)
                {
                    var peripheralElements = chipElement.Descendants("peripheral");

                    foreach (var pElement in peripheralElements)
                    {
                        string pName = pElement.Element("name")?.Value ?? "";
                        var peripheral = peripherals.FirstOrDefault(p => p.Name == pName);

                        if (peripheral != null)
                        {
                            peripheral.Tag = pElement.Element("tag")?.Value ?? "";

                            // 載入 Register 的 tag
                            var registerElements = pElement.Descendants("register");
                            foreach (var rElement in registerElements)
                            {
                                string rName = rElement.Element("name")?.Value ?? "";
                                var register = peripheral.Registers.FirstOrDefault(r => r.Name == rName);

                                if (register != null)
                                {
                                    register.Tag = rElement.Element("tag")?.Value ?? "";

                                    // 載入 Field 的 tag
                                    var fieldElements = rElement.Descendants("field");
                                    foreach (var fElement in fieldElements)
                                    {
                                        string fName = fElement.Element("name")?.Value ?? "";
                                        var field = register.Fields.FirstOrDefault(f => f.Name == fName);

                                        if (field != null)
                                        {
                                            field.Tag = fElement.Element("tag")?.Value ?? "";
                                        }
                                    }
                                }
                            }
                        }
                    }

                    break;
                }
            }
        }
        catch
        {
            // 失敗時不處理，保持原有資料
        }
    }

    /// <summary>
    /// 將 PeripheralModel 列表轉換為 PeripheralData 列表
    /// </summary>
    private static List<PeripheralData> ConvertPeripheralsToData(List<PeripheralModel> peripherals)
    {
        var result = new List<PeripheralData>();

        foreach (var p in peripherals)
        {
            var pData = new PeripheralData
            {
                Name = p.Name,
                Description = p.Description,
                GroupName = p.GroupName,
                BaseAddress = p.BaseAddress,
                Registers = new List<RegisterData>()
            };

            foreach (var r in p.Registers)
            {
                var rData = new RegisterData
                {
                    Name = r.Name,
                    DisplayName = r.DisplayName,
                    Description = r.Description,
                    AddressOffset = r.AddressOffset,
                    Size = r.Size,
                    Access = r.Access,
                    ResetValue = r.ResetValue,
                    Fields = new List<FieldData>()
                };

                foreach (var f in r.Fields)
                {
                    rData.Fields.Add(new FieldData
                    {
                        Name = f.Name,
                        Tag = f.Tag,
                        Description = f.Description,
                        BitOffset = f.BitOffset,
                        BitWidth = f.BitWidth
                        // Access 不再從 FieldModel 複製,因為 Field 層級不需要 Access 屬性
                    });
                }

                pData.Registers.Add(rData);
            }

            result.Add(pData);
        }

        return result;
    }

    /// <summary>
    /// 建立 Chip XML 元素
    /// </summary>
    private static XElement CreateChipElement(ChipData chip)
    {
        XElement chipElement = new XElement("chip");

        // 按照 XML 原始順序：protocol, address, name, hardwareversion, registerversion, description
        if (!string.IsNullOrEmpty(chip.Protocol))
            chipElement.Add(new XElement("protocol", chip.Protocol));

        if (!string.IsNullOrEmpty(chip.Address))
            chipElement.Add(new XElement("address", chip.Address));

        if (!string.IsNullOrEmpty(chip.Name))
            chipElement.Add(new XElement("name", chip.Name));

        if (!string.IsNullOrEmpty(chip.HardwareVersion))
            chipElement.Add(new XElement("hardwareversion", chip.HardwareVersion));

        chipElement.Add(new XElement("registerversion", chip.RegisterVersion ?? "0"));

        if (!string.IsNullOrEmpty(chip.Description))
            chipElement.Add(new XElement("description", chip.Description));

        XElement peripheralsElement = new XElement("peripherals");

        foreach (var peripheral in chip.Peripherals)
        {
            XElement pElement = new XElement("peripheral");
            pElement.Add(new XElement("name", peripheral.Name));

            if (!string.IsNullOrEmpty(peripheral.Tag))
                pElement.Add(new XElement("tag", peripheral.Tag));

            if (!string.IsNullOrEmpty(peripheral.Description))
                pElement.Add(new XElement("description", peripheral.Description));

            if (!string.IsNullOrEmpty(peripheral.GroupName))
                pElement.Add(new XElement("groupName", peripheral.GroupName));

            XElement registersElement = new XElement("registers");

            foreach (var register in peripheral.Registers)
            {
                XElement rElement = new XElement("register");
                rElement.Add(new XElement("name", register.Name));

                if (!string.IsNullOrEmpty(register.Tag))
                    rElement.Add(new XElement("tag", register.Tag));

                if (!string.IsNullOrEmpty(register.DisplayName))
                    rElement.Add(new XElement("displayName", register.DisplayName));

                if (!string.IsNullOrEmpty(register.Description))
                    rElement.Add(new XElement("description", register.Description));

                rElement.Add(new XElement("addressOffset", $"0x{register.AddressOffset:X}"));
                rElement.Add(new XElement("size", $"0x{register.Size:X}"));
                rElement.Add(new XElement("access", register.Access));
                rElement.Add(new XElement("resetValue", $"0x{register.ResetValue:X8}"));

                if (register.Fields.Count > 0)
                {
                    XElement fieldsElement = new XElement("fields");

                    foreach (var field in register.Fields)
                    {
                        XElement fElement = new XElement("field");
                        fElement.Add(new XElement("name", field.Name));

                        if (!string.IsNullOrEmpty(field.Tag))
                            fElement.Add(new XElement("tag", field.Tag));

                        if (!string.IsNullOrEmpty(field.Description))
                            fElement.Add(new XElement("description", field.Description));

                        fElement.Add(new XElement("bitOffset", field.BitOffset));
                        fElement.Add(new XElement("bitWidth", field.BitWidth));

                        // Field 層級不再需要 access 屬性

                        fieldsElement.Add(fElement);
                    }

                    rElement.Add(fieldsElement);
                }

                registersElement.Add(rElement);
            }

            pElement.Add(registersElement);
            peripheralsElement.Add(pElement);
        }

        chipElement.Add(peripheralsElement);
        return chipElement;
    }
}

#region 資料傳輸物件 (DTO)

/// <summary>
/// 完整設備資料結構
/// </summary>
public class DeviceData
{
    public List<DeviceInfo> Devices { get; set; } = new();
}

/// <summary>
/// 設備資訊
/// </summary>
public class DeviceInfo
{
    public string Name { get; set; } = string.Empty;
    public List<ChipData> Chips { get; set; } = new();
}

/// <summary>
/// 晶片資料
/// </summary>
public class ChipData
{
    public string Name { get; set; } = string.Empty;
    public string Protocol { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string HardwareVersion { get; set; } = string.Empty;
    public string RegisterVersion { get; set; } = "0";
    public string Description { get; set; } = string.Empty;
    public List<PeripheralData> Peripherals { get; set; } = new();
}

/// <summary>
/// 周邊模組資料
/// </summary>
public class PeripheralData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public uint BaseAddress { get; set; }
    public List<RegisterData> Registers { get; set; } = new();
}

/// <summary>
/// 暫存器資料
/// </summary>
public class RegisterData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public uint AddressOffset { get; set; }
    public uint Size { get; set; }
    public string Access { get; set; } = "read-write";
    public uint ResetValue { get; set; }
    public List<FieldData> Fields { get; set; } = new();
}

/// <summary>
/// 欄位資料
/// </summary>
public class FieldData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int BitOffset { get; set; }
    public int BitWidth { get; set; }
    // Access 屬性已移除,因為 Field 層級不需要 Access 控制
}

#endregion
