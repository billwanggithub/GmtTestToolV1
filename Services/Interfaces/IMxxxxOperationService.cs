using System;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// MXXXX 系列晶片操作狀態機服務介面
    /// </summary>
    public interface IMxxxxOperationService
    {
        /// <summary>
        /// 當前操作模式
        /// </summary>
        MxxxxOperationMode CurrentMode { get; }

        /// <summary>
        /// 是否正在切換模式
        /// </summary>
        bool IsSwitching { get; }

        /// <summary>
        /// 當模式變更時觸發
        /// </summary>
        event EventHandler<MxxxxOperationMode> ModeChanged;

        /// <summary>
        /// 設定當前晶片的特定策略 (如 M8322, M8421)
        /// </summary>
        void SetStrategy(IMxxxxSpecificStrategy strategy);

        /// <summary>
        /// 切換至指定模式
        /// </summary>
        Task<bool> SetModeAsync(MxxxxOperationMode targetMode);

        /// <summary>
        /// 設定 RPM 讀取間隔 (ms)
        /// </summary>
        int ReadInterval { get; set; }

        /// <summary>
        /// 啟用或停用暫存器輪詢
        /// </summary>
        bool RegisterPollingEnabled { get; set; }

        /// <summary>
        /// Register CRC 更新事件（供 UI 訂閱）
        /// </summary>
        event EventHandler<ushort>? RegisterCrcUpdated;
    }
}
