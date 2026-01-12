using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// I2C 協議服務介面
    /// 擴充 IHardwareInterface 以支援符合 I2C_Parser_Command.md 的二進位操作與掃描功能
    /// </summary>
    public interface II2cProtocolService : IHardwareInterface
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
        /// 對應指令：I2C:init:clock
        /// </summary>
        /// <param name="clockHz">時鐘頻率（Hz）</param>
        Task<bool> SetClockAsync(uint clockHz);

        /// <summary>
        /// 檢查 I2C 裝置是否準備好
        /// 對應指令：I2C:get?:dd:addr:count:timeout
        /// </summary>
        /// <param name="isRead">true 為讀取檢查，false 為寫入檢查</param>
        /// <returns>回傳狀態字串（ACK/NACK）</returns>
        Task<string?> IsDeviceReadyAsync(bool isRead = true);

        /// <summary>
        /// 二進位寫入操作 (Write Register - Binary)
        /// 對應指令：I2C:setb:dd:addr:count:timeout\n[Binary Data]
        /// </summary>
        /// <param name="addr">暫存器位址</param>
        /// <param name="data">原始二進位資料</param>
        /// <param name="timeoutMs">超時時間（ms）</param>
        /// <returns>操作是否成功 (ACK)</returns>
        Task<bool> WriteBinaryAsync(uint addr, byte[] data, int timeoutMs = 10);

        /// <summary>
        /// 二進位讀取操作 (Read Register)
        /// 對應指令：I2C:get?:dd:addr:count:timeout
        /// 資料由 HID Report 0xB0 回傳
        /// </summary>
        /// <param name="addr">暫存器位址</param>
        /// <param name="count">讀取位元組數</param>
        /// <param name="timeoutMs">超時時間（ms）</param>
        /// <returns>讀取到的原始二進位資料</returns>
        Task<byte[]> ReadBinaryAsync(uint addr, int count, int timeoutMs = 10);

        /// <summary>
        /// 十六進位字串寫入操作 (Write Register - Hex String)
        /// 對應指令：I2C:sets:dd:addr:count:timeout\nHEXSTRING
        /// </summary>
        /// <param name="addr">暫存器位址</param>
        /// <param name="hexData">十六進位字串（例如 "AABB"）</param>
        /// <param name="timeoutMs">超時時間（ms）</param>
        /// <returns>操作是否成功 (ACK)</returns>
        Task<bool> WriteHexStringAsync(uint addr, string hexData, int timeoutMs = 10);

        /// <summary>
        /// 掃描 I2C 匯流排上的所有 7-bit 設備位址 (0x00-0x7F)
        /// 透過 PC 端循環發送 I2C:get? 指令達成
        /// </summary>
        /// <param name="progress">進度回報介面 (0-100)</param>
        /// <param name="ct">取消令牌</param>
        /// <returns>在線設備的位址清單</returns>
        Task<List<byte>> ScanBusAsync(IProgress<int>? progress = null, CancellationToken ct = default);

        /// <summary>
        /// 使用 Zero-byte Write 偵測特定 I2C 設備是否在線
        /// </summary>
        /// <param name="address8Bit">8-bit 設備位址</param>
        /// <returns>true 代表設備響應 ACK，false 代表 NACK 或超時</returns>
        Task<bool> PingDeviceAsync(byte address8Bit);
    }
}