using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.ViewModels;
using Newtonsoft.Json;

namespace GmtTestTool.Services.Data;

/// <summary>
/// 暫存器快照服務實作
/// </summary>
public class ChipSnapshotService : IChipSnapshotService
{
    private readonly ILogger _logger;
    private readonly ISnapshotService _baseSnapshotService;

    public ChipSnapshotService(ILogger logger, ISnapshotService baseSnapshotService)
    {
        _logger = logger;
        _baseSnapshotService = baseSnapshotService;
    }

    public string GenerateSuggestedFileName(string chipName, OperationMode mode, IEnumerable<RegisterItemViewModel> registers)
    {
        // 1. 決定前綴
        // UserMode: 使用基礎型號 (如 M8322CA -> M8322)
        // Engineering/Backdoor Mode: 使用完整晶片 Tag (如 M8322CA)
        string prefix = (mode == OperationMode.UserMode) ? GetBaseChipName(chipName) : chipName;

        // 2. 計算標準 CRC (排除 backdoor)
        string crcHex = CalculateStandardCrc(registers);

        // 3. 產生時間戳記
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

        // 4. 組合檔名
        return $"{prefix}_{crcHex}_{timestamp}";
    }

    /// <summary>
    /// 擷取不含版本後綴的主型號 (例如 M8322CA -> M8322)
    /// </summary>
    private string GetBaseChipName(string chipName)
    {
        if (string.IsNullOrEmpty(chipName)) return string.Empty;

        // 規則：若末尾是兩個大寫字母 (AA, BA, CA, etc.) 則移除
        if (chipName.Length > 2)
        {
            string suffix = chipName.Substring(chipName.Length - 2);
            if (suffix.All(c => char.IsUpper(c) && char.IsLetter(c)))
            {
                return chipName.Substring(0, chipName.Length - 2);
            }
        }
        return chipName;
    }

    public string CalculateStandardCrc(IEnumerable<RegisterItemViewModel> registers)
    {
        // 獲取所有暫存器項目的扁平列表
        var allRegisters = FlattenRegisters(registers);

        // 篩選出周邊 Tag 不含 "backdoor" 的暫存器
        var targetViewModels = allRegisters
            .Where(r => {
                var peripheral = r.Peripheral ?? r.Parent?.Peripheral;
                return !(peripheral?.Tag?.Contains("backdoor", StringComparison.OrdinalIgnoreCase) ?? false);
            })
            .ToList();

        if (!targetViewModels.Any())
            return "0000";

        // 關鍵修正：必須根據「絕對位址」進行全域排序，才能確保 CRC 穩定
        // 建立 (絕對位址, 數值, 大小) 的組合列表
        var dataToHash = new List<byte>();
        
        var sortedRegs = targetViewModels
            .Select(v => new { 
                Addr = GetRegisterAddress(v), 
                Reg = v.Register! 
            })
            .OrderBy(x => x.Addr)
            .ToList();

        foreach (var item in sortedRegs)
        {
            // 套用 Trim 遮罩：清除出廠校準位元後再計算 CRC
            var value = item.Reg.TrimMask.HasValue
                ? item.Reg.Value & ~item.Reg.TrimMask.Value
                : item.Reg.Value;
            CrcHelper.AppendValueBytes(dataToHash, value, item.Reg.Size);
        }

        // 使用 CrcHelper 計算
        ushort crc = CrcHelper.CalculateCrc16(dataToHash.ToArray());
        return crc.ToString("X4");
    }

    public string CalculateStandardCrc(IEnumerable<RegisterValueEntry> entries)
    {
        if (entries == null || !entries.Any())
            return "0000";

        // 穩定排序：依位址排序後計算 CRC
        var dataToHash = new List<byte>();
        var sortedEntries = entries.OrderBy(e => e.Address);

        foreach (var entry in sortedEntries)
        {
            // 套用 Trim 遮罩：清除出廠校準位元後再計算 CRC
            var value = entry.TrimMask.HasValue
                ? entry.Value & ~entry.TrimMask.Value
                : entry.Value;
            CrcHelper.AppendValueBytes(dataToHash, value, entry.Size);
        }

        ushort crc = CrcHelper.CalculateCrc16(dataToHash.ToArray());
        return crc.ToString("X4");
    }

    public async Task<bool> SaveSnapshotAsync(string filePath, IEnumerable<RegisterItemViewModel> registers, string crc, string chipTag, string appVersion, string firmwareVersion, bool isEncrypted = false, IDictionary<string, object?>? extendedAttributes = null, bool includeBackdoor = false)
    {
        try
        {
            var allRegs = FlattenRegisters(registers)
                .Where(r => {
                    if (includeBackdoor) return true;
                    var peripheral = r.Peripheral ?? r.Parent?.Peripheral;
                    return !(peripheral?.Tag?.Contains("backdoor", StringComparison.OrdinalIgnoreCase) ?? false);
                })
                .Select(r => new RegisterValueEntry
                {
                    Name = r.DisplayName,
                    Address = GetRegisterAddress(r),
                    Value = r.Register!.Value,
                    Size = r.Register!.Size,
                    TrimMask = r.Register!.TrimMask
                })
                .ToList();

            var snapshot = new ChipSnapshotModel
            {
                ChipTag = chipTag,
                ChipName = chipTag,
                AppVersion = appVersion,
                FirmwareVersion = firmwareVersion,
                Timestamp = DateTime.Now,
                Registers = allRegs,
                RegisterCrc = uint.Parse(crc, System.Globalization.NumberStyles.HexNumber),
                ExtendedAttributes = extendedAttributes != null ? new Dictionary<string, object?>(extendedAttributes) : new Dictionary<string, object?>()
            };

            if (isEncrypted)
            {
                await _baseSnapshotService.SaveToEncryptedAsync(filePath, snapshot);
            }
            else
            {
                await _baseSnapshotService.SaveToPlainJsonAsync(filePath, snapshot);
            }
            
            _logger.Information($"Snapshot saved to {filePath} with CRC {crc} (Encrypted: {isEncrypted})");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to save snapshot: {ex.Message}");
            return false;
        }
    }

    private List<RegisterItemViewModel> FlattenRegisters(IEnumerable<RegisterItemViewModel> items)
    {
        var result = new List<RegisterItemViewModel>();
        foreach (var item in items)
        {
            if (item.Type == RegisterItemViewModel.ItemType.Register && item.Register != null)
            {
                result.Add(item);
            }
            
            if (item.Children.Any())
            {
                result.AddRange(FlattenRegisters(item.Children));
            }
        }
        return result;
    }

    private uint GetRegisterAddress(RegisterItemViewModel item)
    {
        if (item.Register == null) return 0;
        
        // 如果是 Register 類型，通常會有 Parent (Peripheral) 或者直接存有 Peripheral 引用
        var peripheral = item.Peripheral;
        if (peripheral == null && item.Parent != null)
        {
            peripheral = item.Parent.Peripheral;
        }
        
        uint baseAddr = peripheral?.BaseAddress ?? 0;
        return baseAddr + item.Register.AddressOffset;
    }
}