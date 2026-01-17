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
        /// 退出程式化模式
        /// </summary>
        Task<string> ExitProgrammingModeAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 退出程式化模式並初始化 PWM (複合指令)
        /// 格式: UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n
        /// </summary>
        Task ExitModeAndInitPwmAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 寫入單一位元組暫存器
        /// </summary>
        Task WriteByteAsync(byte address, byte data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 讀取單一位元組暫存器
        /// </summary>
        Task<byte> ReadByteAsync(byte address, CancellationToken cancellationToken = default);

        /// <summary>
        /// 批次寫入暫存器 (awrite)
        /// </summary>
        Task WriteMultipleBytesAsync(byte address, byte[] data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 批次讀取暫存器 (aread)
        /// </summary>
        Task<byte[]> ReadMultipleBytesAsync(byte address, int length, CancellationToken cancellationToken = default);

        /// <summary>
        /// 盲寫原始位元組
        /// </summary>
        Task BlindWriteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false);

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
        /// 設定看門狗定時器
        /// </summary>
        Task SetWatchdogTimerAsync(int timeout, CancellationToken cancellationToken = default);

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
    }
}
