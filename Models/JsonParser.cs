using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using GmtTestTool.Helpers;
using GmtTestTool.Services;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace GmtTestTool.Models;

/// <summary>
/// JSON 格式暫存器定義檔案解析器
/// 支援完整設備格式 { devices[] } 和單一晶片格式
/// </summary>
public class JsonParser
{
    private readonly ILogger _logger;

    /// <summary>
    /// JSON 序列化/反序列化設定（使用 camelCase）
    /// </summary>
    private readonly JsonSerializerSettings _jsonSettings = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver()
    };

    /// <summary>
    /// 建構函式，注入 ILogger
    /// </summary>
    public JsonParser(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 取得 JSON 檔案中所有可用的 Chip 清單
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <returns>Chip 資訊清單</returns>
    public List<ChipInfo> GetAvailableChips(string jsonFilePath)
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
    private List<ChipInfo> GetAvailableChipsFromJson(string jsonFilePath)
    {
        var chips = new List<ChipInfo>();

        string json = EmbeddedResourceHelper.LoadJsonFile(jsonFilePath);

        // 嘗試解析為完整設備資料
        DeviceData? deviceData = null;
        ChipData? singleChip = null;

        try
        {
            deviceData = JsonConvert.DeserializeObject<DeviceData>(json, _jsonSettings);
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
                singleChip = JsonConvert.DeserializeObject<ChipData>(json, _jsonSettings);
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
                        Address = chip.Address,
                        ChainId = chip.ChainId,
                        AddressSize = chip.AddressSize,
                        ValueSize = chip.ValueSize,
                        VendorId = chip.VendorId,
                        ProductId = chip.ProductId,
                        AuthCommand = chip.AuthCommand,
                        AuthResponse = chip.AuthResponse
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
                Address = singleChip.Address,
                ChainId = singleChip.ChainId,
                AddressSize = singleChip.AddressSize,
                ValueSize = singleChip.ValueSize,
                VendorId = singleChip.VendorId,
                ProductId = singleChip.ProductId,
                AuthCommand = singleChip.AuthCommand,
                AuthResponse = singleChip.AuthResponse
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
    public List<PeripheralModel> ParseJsonFile(string jsonFilePath, string? chipName = null)
    {
        try
        {
            if (!jsonFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"不支援的檔案格式，請使用 .json 檔案");
            }

            var peripherals = new List<PeripheralModel>();

            string json = EmbeddedResourceHelper.LoadJsonFile(jsonFilePath);

            // 嘗試解析為完整設備資料
            DeviceData? deviceData = null;
            ChipData? targetChipData = null;

            try
            {
                deviceData = JsonConvert.DeserializeObject<DeviceData>(json, _jsonSettings);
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
                    targetChipData = JsonConvert.DeserializeObject<ChipData>(json, _jsonSettings);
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

            _logger.Information($"載入 Chip: {targetChipData.Name}");

            // 轉換 PeripheralData 為 PeripheralModel
            foreach (var pData in targetChipData.Peripherals)
            {
                var peripheral = new PeripheralModel
                {
                    Name = pData.Name,
                    Tag = pData.Tag,
                    Description = pData.Description,
                    GroupName = pData.GroupName,
                    BaseAddress = pData.BaseAddress,
                    I2cDeviceAddress = pData.I2cDeviceAddress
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
                        ResetValue = rData.ResetValue
                        // 注意：不在這裡設定 Value，等所有 Field 添加完成後再設定
                    };

                    foreach (var fData in rData.Fields)
                    {
                        var field = new FieldModel
                        {
                            Name = fData.Name,
                            Tag = fData.Tag,
                            Description = NormalizeDescription(fData.Description),
                            BitOffset = fData.BitOffset,
                            BitWidth = fData.BitWidth
                        };

                        // 處理選項列表（優先級：OptionsMap > OptionsFormula > Options）
                        if (fData.OptionsMap != null && fData.OptionsMap.Length > 0)
                        {
                            // 使用非順序映射
                            field.ComboBoxList = fData.OptionsMap
                                .Select(item => new ComboBoxDataModel(item.Index, item.Value))
                                .ToList();
                        }
                        else if (fData.OptionsFormula != null)
                        {
                            // 使用公式生成選項
                            field.ItemList = GenerateOptionsFromFormula(fData.OptionsFormula);
                        }
                        else if (fData.Options != null && fData.Options.Length > 0)
                        {
                            // 使用順序選項列表
#pragma warning disable CS8601
                            field.ItemList = new List<object?>(fData.Options!);
#pragma warning restore CS8601
                        }

                        register.Fields.Add(field);
                    }

                    // 所有 Field 添加完成後，才設定 Value
                    // 這樣會正確觸發 UpdateFieldsFromValue() 並同步所有欄位值
                    register.Value = rData.ResetValue;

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

    /// <summary>
    /// 根據公式生成選項列表
    /// </summary>
    /// <param name="formula">公式資料</param>
    /// <returns>生成的選項列表</returns>
    private List<object?> GenerateOptionsFromFormula(OptionsFormulaData formula)
    {
        // 優先使用 C# 表達式
        if (!string.IsNullOrWhiteSpace(formula.Expression))
        {
            return EvaluateExpressionFormula(formula.Expression);
        }

        // 使用傳統公式生成
        var options = new List<object?>();

        for (int i = formula.Start; i < formula.Start + formula.Count; i++)
        {
            // 計算當前值：index * step + offset
            decimal value = i * formula.Step + formula.Offset;

            // 根據格式字串進行格式化
            string formattedValue = value.ToString(formula.Format);

            options.Add(formattedValue);
        }

        return options;
    }

    /// <summary>
    /// 快取的 ScriptOptions，避免重複建立
    /// </summary>
    private ScriptOptions? _scriptOptions;
    private bool _scriptOptionsInitialized = false;
    private readonly object _scriptOptionsLock = new object();

    /// <summary>
    /// 取得 ScriptOptions，如果初始化失敗則返回 null
    /// </summary>
    private ScriptOptions? GetScriptOptions()
    {
        if (_scriptOptionsInitialized)
        {
            return _scriptOptions;
        }

        lock (_scriptOptionsLock)
        {
            if (_scriptOptionsInitialized)
            {
                return _scriptOptions;
            }

            try
            {
                // 檢查關鍵組件的位置
                var assemblies = new[]
                {
                    typeof(object).Assembly,
                    typeof(Enumerable).Assembly,
                    typeof(List<>).Assembly
                };

                var validAssemblies = new List<System.Reflection.Assembly>();
                foreach (var asm in assemblies)
                {
                    if (!string.IsNullOrWhiteSpace(asm.Location))
                    {
                        validAssemblies.Add(asm);
                    }
                    else
                    {
                        _logger.Warning($"Scripting dependency '{asm.GetName().Name}' has no location (Single-File publish?). Scripting may fail.");
                    }
                }

                _scriptOptions = ScriptOptions.Default
                    .AddReferences(validAssemblies)
                    .AddImports("System", "System.Linq", "System.Collections.Generic");
            }
            catch (Exception ex)
            {
                // 初始化失敗，記錄錯誤但不要拋出異常，以免導致整個 JsonParser 類別無法使用
                _logger.Error($"ScriptOptions initialization failed: {ex.Message}");
                _logger.Debug(ex.ToString());
                _scriptOptions = null;
            }
            finally
            {
                _scriptOptionsInitialized = true;
            }

            return _scriptOptions;
        }
    }

    /// <summary>
    /// 使用 Roslyn 評估 C# 表達式生成選項列表
    /// </summary>
    /// <param name="expression">C# 表達式字串</param>
    /// <returns>生成的選項列表</returns>
    private List<object?> EvaluateExpressionFormula(string expression)
    {
        try
        {
            var options = GetScriptOptions();
            if (options == null)
            {
                _logger.Warning($"ScriptOptions not initialized, trying manual evaluation for: {expression}");
                return TryEvaluateExpressionManually(expression);
            }

            // 同步執行表達式評估
            var task = CSharpScript.EvaluateAsync<List<object?>>(expression, options);
            var result = task.GetAwaiter().GetResult();
            
            if (result != null)
            {
                return result;
            }
            
            _logger.Warning($"Expression returned null: {expression}");
            return new List<object?>();
        }
        catch (CompilationErrorException ex)
        {
            _logger.Error($"Expression compilation error: {string.Join(Environment.NewLine, ex.Diagnostics)}");
            // 嘗試手動解析
            return TryEvaluateExpressionManually(expression);
        }
        catch (Exception ex)
        {
            _logger.Error($"Expression evaluation error: {ex.Message}");
            // 嘗試手動解析
            return TryEvaluateExpressionManually(expression);
        }
    }

    /// <summary>
    /// 嘗試手動解析常見的 Enumerable.Range 表達式
    /// 用於當 Roslyn 無法使用時 (例如 Single-File Publish)
    /// </summary>
    private List<object?> TryEvaluateExpressionManually(string expression)
    {
        try
        {
            // 匹配模式: Enumerable.Range(start, count).Select(i => (object?)$"{i * step + offset:format}").ToList()
            // 簡化 Regex 以匹配核心部分
            var rangeMatch = System.Text.RegularExpressions.Regex.Match(expression, 
                @"Enumerable\.Range\(\s*(?<start>\d+)\s*,\s*(?<count>\d+)\s*\)");
            
            if (!rangeMatch.Success)
            {
                _logger.Warning($"Manual evaluation failed: Range pattern not found in '{expression}'");
                return new List<object?>();
            }

            int start = int.Parse(rangeMatch.Groups["start"].Value);
            int count = int.Parse(rangeMatch.Groups["count"].Value);

            // 解析計算公式
            // 匹配: {i * step + offset:format} 或 {i * step:format} 或 {i * step}
            var calcMatch = System.Text.RegularExpressions.Regex.Match(expression, 
                @"\{i\s*\*\s*(?<step>[\d\.]+)(\s*\+\s*(?<offset>[\d\.]+))?(:((?<format>[^}]+)))?\}");

            if (!calcMatch.Success)
            {
                _logger.Warning($"Manual evaluation failed: Calculation pattern not found in '{expression}'");
                return new List<object?>();
            }

            decimal step = decimal.Parse(calcMatch.Groups["step"].Value);
            decimal offset = 0;
            if (calcMatch.Groups["offset"].Success)
            {
                offset = decimal.Parse(calcMatch.Groups["offset"].Value);
            }

            string? format = null;
            if (calcMatch.Groups["format"].Success)
            {
                format = calcMatch.Groups["format"].Value;
            }

            var results = new List<object?>();
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                decimal value = index * step + offset;
                
                string formattedValue;
                if (!string.IsNullOrEmpty(format))
                {
                    formattedValue = value.ToString(format);
                }
                else
                {
                    formattedValue = value.ToString();
                }

                results.Add(formattedValue);
            }

            _logger.Information($"Manual evaluation successful: Generated {results.Count} items.");
            return results;
        }
        catch (Exception ex)
        {
            _logger.Error($"Manual evaluation failed for '{expression}': {ex.Message}");
            return new List<object?>();
        }
    }

    /// <summary>
    /// 標準化 description 欄位，將空字串或 "none" 轉換為 null
    /// </summary>
    /// <param name="description">原始 description 字串</param>
    /// <returns>標準化後的 description，可能為 null</returns>
    private string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        if (description.Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
            return null;

        return description.Trim();
    }

    // ==================== Async 版本（支援進度回報）====================

    /// <summary>
    /// 非同步取得 JSON 檔案中所有可用的 Chip 清單（支援進度回報）
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <param name="progress">進度回報</param>
    /// <returns>Chip 資訊清單</returns>
    public async Task<List<ChipInfo>> GetAvailableChipsAsync(string jsonFilePath, IProgress<string>? progress = null)
    {
        return await Task.Run(() =>
        {
            progress?.Report("開始讀取檔案...");

            if (!jsonFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"不支援的檔案格式，請使用 .json 檔案");
            }

            progress?.Report("正在解析 JSON...");
            var result = GetAvailableChipsFromJson(jsonFilePath);

            progress?.Report($"找到 {result.Count} 個晶片");
            return result;
        });
    }

    /// <summary>
    /// 非同步解析指定 Chip 的周邊模組列表（支援進度回報）
    /// </summary>
    /// <param name="jsonFilePath">JSON 檔案路徑</param>
    /// <param name="chipName">Chip 名稱（例如：M8322AB）</param>
    /// <param name="progress">進度回報</param>
    /// <returns>周邊模組列表</returns>
    public async Task<List<PeripheralModel>> ParseJsonFileAsync(string jsonFilePath, string? chipName = null, IProgress<string>? progress = null)
    {
        return await Task.Run(async () =>
        {
            try
            {
                progress?.Report("開始讀取檔案...");

                if (!jsonFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception($"不支援的檔案格式，請使用 .json 檔案");
                }

                var peripherals = new List<PeripheralModel>();

                progress?.Report("正在讀取 JSON 檔案...");
                string json = await EmbeddedResourceHelper.LoadJsonFileAsync(jsonFilePath);

                progress?.Report("正在解析 JSON 結構...");

                // 嘗試解析為完整設備資料
                DeviceData? deviceData = null;
                ChipData? targetChipData = null;

                try
                {
                    deviceData = JsonConvert.DeserializeObject<DeviceData>(json, _jsonSettings);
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
                        targetChipData = JsonConvert.DeserializeObject<ChipData>(json, _jsonSettings);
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
                    progress?.Report($"正在尋找晶片 {chipName}...");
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

                _logger.Information($"載入 Chip: {targetChipData.Name}");
                progress?.Report($"正在載入晶片 {targetChipData.Name}...");

                int totalPeripherals = targetChipData.Peripherals.Count;
                int currentPeripheral = 0;

                // 轉換 PeripheralData 為 PeripheralModel
                foreach (var pData in targetChipData.Peripherals)
                {
                    currentPeripheral++;
                    progress?.Report($"正在載入周邊 {currentPeripheral}/{totalPeripherals}: {pData.Name}");

                    var peripheral = new PeripheralModel
                    {
                        Name = pData.Name,
                        Tag = pData.Tag,
                        Description = pData.Description,
                        GroupName = pData.GroupName,
                        BaseAddress = pData.BaseAddress,
                        I2cDeviceAddress = pData.I2cDeviceAddress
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
                            ResetValue = rData.ResetValue
                            // 注意：不在這裡設定 Value，等所有 Field 添加完成後再設定
                        };

                        foreach (var fData in rData.Fields)
                        {
                            var field = new FieldModel
                            {
                                Name = fData.Name,
                                Tag = fData.Tag,
                                Description = NormalizeDescription(fData.Description),
                                BitOffset = fData.BitOffset,
                                BitWidth = fData.BitWidth
                            };

                            // 處理選項列表（優先級：OptionsMap > OptionsFormula > Options）
                            if (fData.OptionsMap != null && fData.OptionsMap.Length > 0)
                            {
                                // 使用非順序映射
                                field.ComboBoxList = fData.OptionsMap
                                    .Select(item => new ComboBoxDataModel(item.Index, item.Value))
                                    .ToList();
                            }
                            else if (fData.OptionsFormula != null)
                            {
                                // 使用公式生成選項
                                field.ItemList = GenerateOptionsFromFormula(fData.OptionsFormula);
                            }
                            else if (fData.Options != null && fData.Options.Length > 0)
                            {
                                // 使用順序選項列表
#pragma warning disable CS8601
                                field.ItemList = new List<object?>(fData.Options!);
#pragma warning restore CS8601
                            }

                            register.Fields.Add(field);
                        }

                        // 所有 Field 添加完成後，才設定 Value
                        // 這樣會正確觸發 UpdateFieldsFromValue() 並同步所有欄位值
                        register.Value = rData.ResetValue;

                        peripheral.Registers.Add(register);
                    }

                    peripherals.Add(peripheral);

                    // 每載入 10 個周邊模組，延遲一下讓 UI 有機會更新
                    if (currentPeripheral % 10 == 0)
                    {
                        await Task.Delay(1);
                    }
                }

                progress?.Report($"載入完成！共 {peripherals.Count} 個周邊模組");
                return peripherals;
            }
            catch (Exception ex)
            {
                throw new Exception($"解析 JSON 檔案失敗: {ex.Message}", ex);
            }
        });
    }
}
