using System.Collections.Generic;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Services.Interfaces;

/// <summary>
/// 暫存器快照服務介面
/// </summary>
public interface IChipSnapshotService
{
    /// <summary>
    /// 根據目前狀態產生建議的檔名
    /// </summary>
    /// <param name="chipName">晶片名稱</param>
    /// <param name="mode">目前操作模式</param>
    /// <param name="registers">暫存器列表 (用於計算 CRC)</param>
    /// <returns>格式化後的檔名 (不含副檔名)</returns>
    string GenerateSuggestedFileName(string chipName, OperationMode mode, IEnumerable<RegisterItemViewModel> registers);

    /// <summary>
    /// 計算非 Backdoor 暫存器的 CRC 值
    /// </summary>
    /// <param name="registers">暫存器列表</param>
    /// <returns>4 位 Hex 字串</returns>
    string CalculateStandardCrc(IEnumerable<RegisterItemViewModel> registers);

    /// <summary>
    /// 計算非 Backdoor 暫存器的 CRC 值 (從快照條目)
    /// </summary>
    /// <param name="entries">快照條目列表</param>
    /// <returns>4 位 Hex 字串</returns>
    string CalculateStandardCrc(IEnumerable<RegisterValueEntry> entries);

    /// <summary>
    /// 儲存快照至檔案
    /// </summary>
    /// <param name="filePath">檔案路徑</param>
    /// <param name="registers">要儲存的暫存器列表</param>
    /// <param name="crc">存檔時記錄的 CRC 值</param>
    /// <param name="chipTag">晶片標記 (e.g. M8322CA)</param>
    /// <param name="appVersion">APP 版本</param>
    /// <param name="firmwareVersion">韌體版本</param>
    /// <param name="isEncrypted">是否加密</param>
    /// <param name="extendedAttributes">擴展屬性 (可選)</param>
    /// <returns>是否儲存成功</returns>
    Task<bool> SaveSnapshotAsync(string filePath, IEnumerable<RegisterItemViewModel> registers, string crc, string chipTag, string appVersion, string firmwareVersion, bool isEncrypted = false, IDictionary<string, object?>? extendedAttributes = null, bool includeBackdoor = false);
}
