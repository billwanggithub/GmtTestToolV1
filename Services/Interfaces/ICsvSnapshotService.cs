using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Interfaces;

/// <summary>
/// 舊版 CSV 格式暫存器快照解析服務介面
/// </summary>
public interface ICsvSnapshotService
{
    /// <summary>
    /// 從 CSV 檔案解析暫存器快照資料
    /// </summary>
    /// <param name="filePath">CSV 檔案路徑</param>
    /// <returns>解析後的快照模型，如果失敗則返回 null</returns>
    Task<ChipSnapshotModel?> ParseCsvFileAsync(string filePath);
}
