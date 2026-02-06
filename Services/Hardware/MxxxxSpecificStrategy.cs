using System;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;

namespace GmtTestTool.Services
{
    /// <summary>
    /// MXXXX 晶片特定行為實作，使用配置服務中的參數
    /// </summary>
    public class MxxxxSpecificStrategy : IMxxxxSpecificStrategy
    {
        private readonly IMxxxxProtocolService _protocol;
        private readonly ChipData _chipData;
        private readonly ILogger _logger;
        private readonly IMxxxxConfigService _configService;
        private double _rpmRatio = 1.0;

        // ✅ 公開 ChipData 供 MxxxxOperationService 查詢周邊資訊
        public ChipData ChipData => _chipData;

        public MxxxxSpecificStrategy(IMxxxxProtocolService protocol, ChipData chipData, ILogger logger, IMxxxxConfigService configService)
        {
            _protocol = protocol;
            _chipData = chipData;
            _logger = logger;
            _configService = configService;
        }

        public async Task ExecuteProgrammingPatternAsync()
        {
            var options = _chipData.PgmOptions ?? new PgmOptions();
            var config = _configService.CurrentConfig;

            _logger.Information($"Executing Programming Pattern for {_chipData.Name} (Pattern: {options.Pattern})");
            _logger.Debug($"[PGM] Using config: Baud={config.BaudRate}, High={config.HighTimeMs}ms, Low={config.LowTimeMs}ms");

            // 解析 Pattern 映射
            int modeInt = options.Pattern.ToLower() switch
            {
                "legacy" => 0,
                "modern" => 1,
                "cascade" => 2,
                _ => 1
            };

            // 使用配置服務中的參數執行進入模式
            bool success = await _protocol.EnterProgrammingModeAsync(
                mode: modeInt,
                baud: (uint)config.BaudRate,
                high: config.HighTimeMs,
                low: config.LowTimeMs,
                retry: config.RetryCount,
                to: config.RxTimeout,
                freq: (uint)config.PwmFreqHz,
                duty: config.PwmDutyPercent,
                dur: config.PwmDurationMs,
                exit: config.ExitOnError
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

        /// <summary>
        /// 設置 RPM 比例係數
        /// </summary>
        public void SetRpmRatio(double ratio)
        {
            _rpmRatio = ratio;
            _logger.Information($"[MxxxxSpecificStrategy] RPM Ratio set to: {ratio}");
        }

        public double CalculateRpm(ushort rawData)
        {
            // 應用 RPM 比例係數
            double scaledRpm = rawData * _rpmRatio;
            return scaledRpm;
        }
    }
}
