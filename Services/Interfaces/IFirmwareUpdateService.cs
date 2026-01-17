using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    public interface IFirmwareUpdateService
    {
        /// <summary>
        /// 更新進度事件 (0-100)
        /// </summary>
        event EventHandler<int> ProgressChanged;

        /// <summary>
        /// 狀態訊息事件
        /// </summary>
        event EventHandler<string> StatusChanged;

        /// <summary>
        /// 開始韌體更新
        /// </summary>
        /// <param name="firmwarePath">韌體檔案路徑</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <param name="skipBootloaderEntry">是否跳過進入 Bootloader 的步驟（如果已經在 Boot 模式）</param>
        Task StartUpdateAsync(string firmwarePath, bool skipBootloaderEntry = false, CancellationToken cancellationToken = default);

        /// <summary>
        /// 進入 Bootloader 模式
        /// </summary>
        Task EnterBootloaderAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 重啟 MCU (跳出 Bootloader)
        /// </summary>
        Task ResetMcuAsync(CancellationToken cancellationToken = default);
    }
}
