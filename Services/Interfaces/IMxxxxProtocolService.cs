using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// Mxxxx 專屬協議服務介面
    /// 支援 pgm, write, read, bwrite, get? config 等指令
    /// </summary>
    public interface IMxxxxProtocolService : IHardwareInterface
    {
        /// <summary>
        /// 是否隱藏暫存器詳細資訊（位址、數值）於日誌中
        /// </summary>
        bool HideRegisterDetails { get; set; }

        /// <summary>
        /// 進入程式化模式
        /// </summary>
        /// <param name="mode">模式</param>
        /// <param name="baud">波特率</param>
        /// <param name="high">High</param>
        /// <param name="low">Low</param>
        /// <param name="retry">重試次數</param>
        /// <param name="to">超時</param>
        /// <param name="freq">頻率</param>
        /// <param name="duty">佔空比</param>
        /// <param name="dur">持續時間</param>
        /// <param name="exit">退出碼</param>
        /// <returns>是否成功 (ACK/NACK)</returns>
        Task<bool> EnterProgrammingModeAsync(
            int mode, uint baud, int high, int low, int retry, 
            int to, uint freq, int duty, int dur, int exit,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 退出程式化模式並初始化 PWM (複合指令)
        /// 格式: UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n
        /// </summary>
        Task ExitModeAndInitPwmAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 批次讀取暫存器 (aread)
        /// </summary>
        Task<byte[]?> ReadMultipleBytesAsync(byte address, int length, CancellationToken cancellationToken = default);

        /// <summary>
        /// 獲取配置結構
        /// </summary>
        /// <returns>配置資料 (HID Report 0xA1)</returns>
        Task<byte[]> GetConfigAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 將配置儲存至 Flash
        /// </summary>
        Task<bool> SaveConfigAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 建立 M8XXX 任務
        /// </summary>
        Task CreateTaskAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 刪除 M8XXX 任務
        /// </summary>
        Task DeleteTaskAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化任務組件
        /// </summary>
        Task InitializeTaskAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 GPIOs
        /// </summary>
        Task InitializeGpioAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送原始 UART 命令位元組（透過 UART:setb 格式）
        /// 用於直接發送 A0-A9 命令
        /// </summary>
        /// <param name="data">要發送的位元組（例如：0xA4, 0xA5）</param>
        /// <param name="cancellationToken">取消標記</param>
        /// <param name="silent">是否靜默模式（不記錄日誌）</param>
        Task SendRawUartByteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false);

        /// <summary>
        /// 原子化 WDT 重置 + 暫存器讀取。
        /// 單一鎖定範圍內執行 A4 + 清除緩衝區 + A3，防止 AutoWrite 交錯。
        /// </summary>
        Task<byte[]?> ResetWdtAndReadRegistersAsync(byte address, int length, CancellationToken cancellationToken = default);

        /// <summary>
        /// 原子化 WDT 重置（不含暫存器讀取）。
        /// 單一鎖定範圍內執行 A4 + 等待 + 清除回應，確保 A4 回應被消費後才釋放鎖。
        /// </summary>
        Task ResetWdtAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 設置 Watchdog Timer 值 (寫入 0x84 暫存器)
        /// </summary>
        /// <param name="timerValue">定時器值 (單位: 125ms)</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task SetWatchdogTimerAsync(byte timerValue, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設置 Auto Reload Off 位元 (寫入 0x86 暫存器)
        /// </summary>
        /// <param name="value">0x01 = 關閉自動重載, 0x00 = 恢復自動重載</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task SetAutoReloadOffAsync(byte value, CancellationToken cancellationToken = default);

        /// <summary>
        /// 清除 UART 接收緩衝區
        /// </summary>
        void ClearUartRxBuffer();

        /// <summary>
        /// 使用 UART A1 命令批次寫入暫存器（PGM 模式專用）
        /// 格式: UART:setb:{3+N}\nA1{addr}{len}{data...}\n
        /// </summary>
        Task WriteRegistersViaA1Async(byte address, byte[] data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 讀取晶片 ID（從暫存器 0x80 讀取 2 bytes）並解碼為晶片名稱（如 "M8322CA"）
        /// </summary>
        Task<string?> ReadChipIdentificationAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 讀取 eFuse 燒錄狀態（從暫存器 0x8E 讀取 1 byte）
        /// 包含 Bank0/Bank1 燒錄狀態和 VCC 電壓資訊
        /// </summary>
        Task<EfuseBurnStatus?> ReadEfuseBurnStatusAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 寫入 eFuse（A7/A8 命令高階包裝）
        /// ⚠️ 警告：eFuse 寫入不可逆！
        /// </summary>
        /// <param name="address">eFuse 起始位址</param>
        /// <param name="length">要寫入的位元組數（1 = 使用 A7，> 1 = 使用 A8）</param>
        /// <param name="confirmed">是否已確認此危險操作（必須為 true 才能執行）</param>
        /// <param name="cancellationToken">取消標記</param>
        Task ProgramEfuseAsync(uint address, byte length = 1, bool confirmed = false, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設置 eFuse Write Enable 位元 (寫入 0x85 暫存器)
        /// </summary>
        /// <param name="value">0x01 = 啟用寫入, 0x00 = 禁用寫入</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task SetWriteEnableAsync(byte value, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// eFuse 燒錄狀態（暫存器 0x8E）
    /// </summary>
    /// <param name="RawValue">暫存器 0x8E 原始值</param>
    /// <param name="Bank0Burned">Bank 0 是否已燒錄 (bit4)</param>
    /// <param name="Bank1Burned">Bank 1 是否已燒錄 (bit5)</param>
    /// <param name="VccVoltage">VCC 電壓值 (bits [7:6])</param>
    public record EfuseBurnStatus(byte RawValue, bool Bank0Burned, bool Bank1Burned, byte VccVoltage)
    {
        /// <summary>
        /// VCC 電壓是否正常可進行 eFuse 燒錄（bits [7:6] 必須為 0x00，非零表示電壓異常）
        /// </summary>
        public bool IsVccOk => VccVoltage == 0;
    }
}
