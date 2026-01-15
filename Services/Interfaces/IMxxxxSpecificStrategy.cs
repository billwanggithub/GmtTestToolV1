using System.Threading.Tasks;

namespace GmtTestTool.Services
{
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
        /// 讀取 RPM 原始數據 (例如讀取 0x88, 0x89)
        /// </summary>
        /// <returns>16-bit 原始數據</returns>
        Task<ushort?> ReadRpmRawDataAsync();

        /// <summary>
        /// 將原始數據轉換為 RPM 數值
        /// </summary>
        double CalculateRpm(ushort rawData);
    }
}
