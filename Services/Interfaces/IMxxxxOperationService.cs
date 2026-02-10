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
        /// 是否隱藏暫存器詳細資訊（位址、數值）於日誌中
        /// </summary>
        bool HideRegisterDetails { get; set; }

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
        /// RPM 資料更新事件（每個輪詢週期觸發，供 UI 顯示即時 RPM）
        /// </summary>
        event EventHandler<double>? RpmUpdated;

        /// <summary>
        /// Register CRC 更新事件（供 UI 訂閱）
        /// </summary>
        event EventHandler<ushort>? RegisterCrcUpdated;

        /// <summary>
        /// Register 資料更新事件（供 UI 更新暫存器值）
        /// 參數: (byte[] Data, int BaseAddress)
        /// </summary>
        event EventHandler<(byte[] Data, int BaseAddress)>? RegisterDataUpdated;

        /// <summary>
        /// 設定取得 GUI 暫存器值的回調（供 PGM 進入時寫入晶片）
        /// 回調返回 (baseAddress, values) 或 null
        /// </summary>
        Func<(int BaseAddress, byte[] Values)?>? GetGuiRegisterValuesCallback { get; set; }

        /// <summary>
        /// 暫停 WDT+Register 輪詢循環（供 eFuse 燒錄等需要獨佔 UART 的操作使用）
        /// 呼叫後輪詢會在當前週期結束後阻塞，直到 ResumePolling() 被呼叫
        /// </summary>
        Task PausePollingAsync();

        /// <summary>
        /// 恢復 WDT+Register 輪詢循環
        /// </summary>
        void ResumePolling();
    }
}
