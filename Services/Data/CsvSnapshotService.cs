using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;

namespace GmtTestTool.Services.Data;

/// <summary>
/// 舊版 CSV 格式暫存器快照解析服務
/// </summary>
public class CsvSnapshotService : ICsvSnapshotService
{
    private readonly ILogger _logger;

    public CsvSnapshotService(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 從 CSV 檔案解析暫存器快照資料
    /// </summary>
    /// <param name="filePath">CSV 檔案路徑</param>
    /// <returns>解析後的快照模型，如果失敗則返回 null</returns>
    public async Task<ChipSnapshotModel?> ParseCsvFileAsync(string filePath)
    {
        try
        {
            _logger.Information($"開始解析 CSV 檔案: {filePath}");

            var lines = await File.ReadAllLinesAsync(filePath);
            if (lines.Length < 2)
            {
                _logger.Warning("CSV 檔案格式不正確：行數不足");
                return null;
            }

            var snapshot = new ChipSnapshotModel
            {
                Timestamp = DateTime.Now,
                AppVersion = "未知 (從 CSV 載入)",
                FirmwareVersion = "未知",
                Registers = new List<RegisterValueEntry>()
            };

            // 解析資料行（跳過標頭）
            bool foundMetadata = false;
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                // 檢查是否為元資料行（Chip 或 Crc16）
                if (line.StartsWith("Chip,", StringComparison.OrdinalIgnoreCase))
                {
                    foundMetadata = true;
                    ParseChipMetadata(line, snapshot);
                    continue;
                }

                if (line.StartsWith("Crc16,", StringComparison.OrdinalIgnoreCase))
                {
                    ParseCrcMetadata(line, snapshot);
                    continue;
                }

                // 如果已經找到元資料，跳過後續行
                if (foundMetadata)
                    continue;

                // 解析暫存器資料行
                var entry = ParseRegisterLine(line);
                if (entry != null)
                {
                    snapshot.Registers.Add(entry);
                }
            }

            // 驗證必要欄位
            if (string.IsNullOrEmpty(snapshot.ChipTag))
            {
                _logger.Warning("CSV 檔案缺少晶片標記資訊");
                // 嘗試從檔名提取晶片名稱
                snapshot.ChipTag = ExtractChipNameFromFileName(filePath);
                snapshot.ChipName = snapshot.ChipTag;
            }

            _logger.Information($"成功解析 CSV 檔案: 晶片={snapshot.ChipTag}, 暫存器數量={snapshot.Registers.Count}, CRC=0x{snapshot.RegisterCrc:X4}");
            return snapshot;
        }
        catch (Exception ex)
        {
            _logger.Error($"解析 CSV 檔案時發生錯誤: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 解析單行暫存器資料
    /// 格式: Address, Value, Address(0x), Value(0x), Name
    /// 範例: 0,0, 0x00, 0x00, 0xONTCtl
    /// </summary>
    private RegisterValueEntry? ParseRegisterLine(string line)
    {
        try
        {
            var parts = line.Split(',').Select(p => p.Trim()).ToArray();
            if (parts.Length < 5)
                return null;

            // 使用十進位欄位（索引 0 和 1）
            if (!uint.TryParse(parts[0], out uint address))
                return null;

            if (!uint.TryParse(parts[1], out uint value))
                return null;

            // 名稱欄位（索引 4），移除可能的 "0x" 前綴
            string name = parts[4];
            if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(2);
            }

            return new RegisterValueEntry
            {
                Address = address,
                Value = value,
                Name = name,
                Size = 8 // 預設 8 位元
            };
        }
        catch (Exception ex)
        {
            _logger.Warning($"無法解析暫存器行 '{line}': {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 解析晶片元資料行
    /// 格式: Chip, G8202L,,,
    /// </summary>
    private void ParseChipMetadata(string line, ChipSnapshotModel snapshot)
    {
        try
        {
            var parts = line.Split(',').Select(p => p.Trim()).ToArray();
            if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                snapshot.ChipTag = parts[1];
                snapshot.ChipName = parts[1];
                _logger.Information($"從 CSV 提取晶片名稱: {snapshot.ChipTag}");
            }
        }
        catch (Exception ex)
        {
            _logger.Warning($"無法解析晶片元資料: {ex.Message}");
        }
    }

    /// <summary>
    /// 解析 CRC 元資料行
    /// 格式: Crc16,55002, 0xD6DA,,
    /// </summary>
    private void ParseCrcMetadata(string line, ChipSnapshotModel snapshot)
    {
        try
        {
            var parts = line.Split(',').Select(p => p.Trim()).ToArray();

            // 優先使用十六進位格式（索引 2）
            if (parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2]))
            {
                string hexValue = parts[2].Trim();
                if (hexValue.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    hexValue = hexValue.Substring(2);
                }

                if (uint.TryParse(hexValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint crcValue))
                {
                    snapshot.RegisterCrc = crcValue;
                    _logger.Information($"從 CSV 提取 CRC 值: 0x{crcValue:X4}");
                    return;
                }
            }

            // 回退使用十進位格式（索引 1）
            if (parts.Length >= 2 && uint.TryParse(parts[1], out uint decimalCrc))
            {
                snapshot.RegisterCrc = decimalCrc;
                _logger.Information($"從 CSV 提取 CRC 值 (十進位): {decimalCrc} (0x{decimalCrc:X4})");
            }
        }
        catch (Exception ex)
        {
            _logger.Warning($"無法解析 CRC 元資料: {ex.Message}");
        }
    }

    /// <summary>
    /// 從檔名提取晶片名稱
    /// 檔名格式: G8202L_D6DA_260123_211326.csv
    /// </summary>
    private string ExtractChipNameFromFileName(string filePath)
    {
        try
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            var parts = fileName.Split('_');
            if (parts.Length > 0)
            {
                return parts[0];
            }
        }
        catch (Exception ex)
        {
            _logger.Warning($"無法從檔名提取晶片名稱: {ex.Message}");
        }

        return "Unknown";
    }
}
