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

            // 直接使用 enum 值作為 mode（Legacy=0, Modern=1, Cascade=2）
            int modeInt = (int)options.Pattern;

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

        public async Task<RpmRawData?> ReadRpmRawDataAsync()
        {
            try
            {
                var data = await _protocol.ReadMultipleBytesAsync(0x88, 2);
                if (data == null || data.Length < 2) return null;

                byte reg88 = data[0];
                byte reg89 = data[1];

                // 10-bit Speed 值: 0x89[1:0] << 8 | 0x88[7:0]
                ushort speed = (ushort)(((reg89 & 0x03) << 8) | reg88);

                // 0x89[6] 閉環/開環模式指示
                bool isCloseLoop = (reg89 & 0x40) != 0;

                // 保留原始 16-bit 值供非 M83xx 晶片回退使用
                ushort fullRaw = (ushort)((reg88 << 8) | reg89);

                return new RpmRawData(speed, isCloseLoop, reg89, fullRaw);
            }
            catch (Exception ex)
            {
                _logger.Warning($"Read RPM Raw Data failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 設置 RPM 比例係數（供非 M83xx 晶片使用）
        /// </summary>
        public void SetRpmRatio(double ratio)
        {
            _rpmRatio = ratio;
            _logger.Information($"[MxxxxSpecificStrategy] RPM Ratio set to: {ratio}");
        }

        public double CalculateRpm(RpmRawData rawData)
        {
            string chipName = _chipData.Name;

            // M8322/M8314 系列使用參考文件公式
            if (chipName.StartsWith("M8322", StringComparison.OrdinalIgnoreCase) ||
                chipName.StartsWith("M8314", StringComparison.OrdinalIgnoreCase))
            {
                return CalculateRpmByReferenceFormula(rawData);
            }

            // 其他晶片沿用原始公式
            return rawData.FullRaw * _rpmRatio;
        }

        /// <summary>
        /// M8322/M8314 系列的 Online RPM 公式
        /// DisplayRPM = Ratio × (Speed / 1023)
        /// 其中 Ratio 依 Speed Curve 模式和 0x89[6] 動態決定
        /// </summary>
        private double CalculateRpmByReferenceFormula(RpmRawData rawData)
        {
            var config = _configService.CurrentConfig;
            int mode = config.SpeedCurveMode;

            // 依 Speed Curve 模式決定 Ratio RPM 值
            double ratioRpm;
            switch (mode)
            {
                case 0: // COO — 由 0x89[6] 動態決定
                case 1: // CCO — 由 0x89[6] 動態決定
                    ratioRpm = rawData.IsCloseLoop
                        ? config.CloseLoopRpm
                        : config.OpenLoopRpm;
                    break;
                case 3: // COP (M8322) / CCC (M8314AA) — 固定閉環
                    ratioRpm = config.CloseLoopRpm;
                    break;
                case 2: // OOO — 固定開環
                default:
                    ratioRpm = config.OpenLoopRpm;
                    break;
            }

            if (ratioRpm <= 0) return 0;

            // Online 轉速公式: DisplayRPM = Ratio × (Speed / 1023)
            double rpm = ratioRpm * rawData.Speed / 1023.0;

            // 轉速最低卡在 Ratio 的 6%
            double minRpm = ratioRpm * 0.06;
            if (rpm > 0 && rpm < minRpm) rpm = minRpm;

            return rpm;
        }
    }
}
