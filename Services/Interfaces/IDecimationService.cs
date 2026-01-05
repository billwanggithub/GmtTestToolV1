using ScottPlot;
using System.Collections.Generic;

namespace GmtTestTool.Services.Interfaces
{
    /// <summary>
    /// 數據抽取服務介面，用於優化大量點位的渲染效能
    /// </summary>
    public interface IDecimationService
    {
        /// <summary>
        /// 對原始數據進行抽取，保留關鍵特徵點 (如 Min/Max)
        /// </summary>
        /// <param name="rawData">原始座標清單</param>
        /// <param name="targetCount">目標保留點數 (通常對應像素寬度)</param>
        /// <returns>優化後的座標清單</returns>
        List<Coordinates> Decimate(List<Coordinates> rawData, int targetCount);
    }
}
