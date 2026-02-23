using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// Online 模式讀取的 RPM 原始資料（解析自暫存器 0x88-0x89）
    /// </summary>
    /// <param name="Speed">10-bit Speed 值，來自 0x89[1:0] &lt;&lt; 8 | 0x88[7:0]</param>
    /// <param name="IsCloseLoop">0x89[6] 閉環/開環模式指示</param>
    /// <param name="Raw89">0x89 原始位元組，供日誌使用</param>
    /// <param name="FullRaw">原始 16-bit 值，供非 M83xx 晶片回退使用</param>
    public record RpmRawData(ushort Speed, bool IsCloseLoop, byte Raw89, ushort FullRaw);

    /// <summary>
    /// 定義不同 MXXXX 晶片的特定硬體行為策略
    /// </summary>
    public interface IMxxxxSpecificStrategy
    {
        /// <summary>
        /// 執行進入程式化模式的特定 Pattern
        /// </summary>
        Task ExecuteProgrammingPatternAsync();

        /// <summary>
        /// 讀取 RPM 原始數據 (解析 0x88, 0x89 暫存器)
        /// </summary>
        /// <returns>RPM 原始資料結構，包含 10-bit Speed 和模式位元</returns>
        Task<RpmRawData?> ReadRpmRawDataAsync();

        /// <summary>
        /// 將原始數據轉換為 RPM 數值
        /// </summary>
        double CalculateRpm(RpmRawData rawData);
    }
}
