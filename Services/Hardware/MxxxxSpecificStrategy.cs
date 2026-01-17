using System;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;

namespace GmtTestTool.Services
{
    /// <summary>
    /// MXXXX 晶片特定行為實作，使用 JSON 中的 pgmOptions
    /// </summary>
    public class MxxxxSpecificStrategy : IMxxxxSpecificStrategy
    {
        private readonly IMxxxxProtocolService _protocol;
        private readonly ChipData _chipData;
        private readonly ILogger _logger;

        public MxxxxSpecificStrategy(IMxxxxProtocolService protocol, ChipData chipData, ILogger logger)
        {
            _protocol = protocol;
            _chipData = chipData;
            _logger = logger;
        }

        public async Task ExecuteProgrammingPatternAsync()
        {
            var options = _chipData.PgmOptions ?? new PgmOptions();
            
            _logger.Information($"Executing Programming Pattern for {_chipData.Name} (Pattern: {options.Pattern})");

            // 解析 Pattern 映射
            int modeInt = options.Pattern.ToLower() switch
            {
                "legacy" => 0,
                "modern" => 1,
                "cascade" => 2,
                _ => 1
            };

            // 使用預設參數執行進入模式
            // 這些參數後續可根據需求從 JSON 擴充或從 UI 取得
            bool success = await _protocol.EnterProgrammingModeAsync(
                mode: modeInt,
                baud: 115200,
                high: 1,
                low: 0,
                retry: 3,
                to: 1000,
                freq: 1000,
                duty: 50,
                dur: 100,
                exit: 0
            );

            if (!success)
            {
                throw new Exception($"Failed to enter programming mode for {_chipData.Name}");
            }
        }

        public async Task<ushort?> ReadRpmRawDataAsync()
        {
            // 預設讀取 0x88, 0x89 (Big-Endian)
            // 實際上大多數 MXXXX 晶片的 RPM 都在這兩個暫存器
            try
            {
                var data = await _protocol.ReadMultipleBytesAsync(0x88, 2);
                if (data == null || data.Length < 2) return null;

                // 組合 16-bit 數據 (Big-Endian)
                return (ushort)((data[0] << 8) | data[1]);
            }
            catch (Exception ex)
            {
                _logger.Warning($"Read RPM Raw Data failed: {ex.Message}");
                return null;
            }
        }

        public double CalculateRpm(ushort rawData)
        {
            // 預設轉換邏輯 (根據具體晶片規格可能不同，但暫時統一)
            return rawData;
        }
    }
}
