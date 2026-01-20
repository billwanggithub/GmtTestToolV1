using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// I2C 協議服務介面
    /// 強化為全域唯一的 I2C 操作入口，提供高階非同步方法
    /// </summary>
    public interface II2cService : IHardwareInterface
    {
        /// <summary>
        /// I2C 設備 7-bit 位址（十六進位，例如 0x50）
        /// </summary>
        byte DeviceAddress { get; set; }

        /// <summary>預設讀取延遲時間（毫秒）</summary>
        int DefaultReadDelay { get; set; }

        /// <summary>預設寫入延遲時間（毫秒）</summary>
        int DefaultWriteDelay { get; set; }

        /// <summary>預設讀取超時時間（毫秒）</summary>
        int DefaultReadTimeout { get; set; }

        /// <summary>預設寫入超時時間（毫秒）</summary>
        int DefaultWriteTimeout { get; set; }

        /// <summary>EEPROM 頁大小（bytes）</summary>
        int BytesPerPage { get; set; }

        /// <summary>
        /// 設定 I2C 匯流排時鐘頻率
        /// </summary>
        /// <param name="clockHz">時鐘頻率（Hz）</param>
        Task<bool> SetClockAsync(uint clockHz);

        /// <summary>
        /// 檢查 I2C 裝置是否準備好
        /// </summary>
        /// <param name="isRead">true 為讀取檢查，false 為寫入檢查</param>
        /// <returns>回傳狀態字串（ACK/NACK）</returns>
        Task<string?> IsDeviceReadyAsync(bool isRead = true);

        /// <summary>
        /// 高階非同步讀取位元組方法
        /// </summary>
        /// <param name="addr">設備 8-bit 位址</param>
        /// <param name="reg">暫存器位址</param>
        /// <param name="length">讀取長度</param>
        /// <returns>讀取到的位元組陣列</returns>
        Task<byte[]> ReadBytesAsync(byte addr, uint reg, int length);

        /// <summary>
        /// 高階非同步寫入位元組方法
        /// </summary>
        /// <param name="addr">設備 8-bit 位址</param>
        /// <param name="reg">暫存器位址</param>
        /// <param name="data">要寫入的資料</param>
        /// <returns>是否成功</returns>
        Task<bool> WriteBytesAsync(byte addr, uint reg, byte[] data);

        /// <summary>
        /// 二進位寫入操作 (Legacy)
        /// </summary>
        Task<bool> WriteBinaryAsync(uint addr, byte[] data, int timeoutMs = 10);

        /// <summary>
        /// 二進位讀取操作 (Legacy)
        /// </summary>
        Task<byte[]> ReadBinaryAsync(uint addr, int count, int timeoutMs = 10);

        /// <summary>
        /// 十六進位字串寫入操作
        /// </summary>
        Task<bool> WriteHexStringAsync(uint addr, string hexData, int timeoutMs = 10);

        /// <summary>
        /// 掃描 I2C 匯流排
        /// </summary>
        /// <param name="delayMs">每次掃描之間的延遲時間 (ms)</param>
        Task<List<byte>> ScanBusAsync(IProgress<int>? progress = null, int delayMs = 0, CancellationToken ct = default);

        /// <summary>
        /// 偵測特定 I2C 設備是否在線 (Ping)
        /// </summary>
        Task<bool> PingDeviceAsync(byte address8Bit);
    }
}
