using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// UART 協議服務介面（UART over HID）
    /// </summary>
    public interface IUartProtocolService : IHardwareInterface
    {
        /// <summary>
        /// 數據接收事件 (自動模式下觸發)
        /// </summary>
        event EventHandler<byte[]> DataReceived;

        /// <summary>
        /// 是否啟用自動讀取模式
        /// </summary>
        bool IsAutoReadEnabled { get; set; }

        /// <summary>
        /// 預設讀取延遲時間（毫秒）
        /// </summary>
        int DefaultReadDelay { get; set; }

        /// <summary>
        /// 預設寫入延遲時間（毫秒）
        /// </summary>
        int DefaultWriteDelay { get; set; }

        /// <summary>
        /// 預設讀取超時時間（毫秒）
        /// </summary>
        int DefaultReadTimeout { get; set; }

        /// <summary>
        /// 預設寫入超時時間（毫秒）
        /// </summary>
        int DefaultWriteTimeout { get; set; }

        /// <summary>
        /// 初始化 UART
        /// </summary>
        Task InitializeAsync(uint baud, int parity, int stops);

        /// <summary>
        /// 配置 UART (部分更新)
        /// </summary>
        Task ConfigureAsync(uint baud, int parity, int stops);

        /// <summary>
        /// 反初始化 UART
        /// </summary>
        Task DeinitializeAsync();

        /// <summary>
        /// 選擇作用的 UART 端口 (0: UART1, 1: UART2)
        /// </summary>
        Task SelectPortAsync(int port);

        /// <summary>
        /// 發送二進制資料 (Hex String)
        /// </summary>
        Task SendBinaryDataAsync(string hexString);

        /// <summary>
        /// 發送原始文字資料
        /// </summary>
        Task SendRawDataAsync(string data);

        /// <summary>
        /// 發送位元組陣列 (通用儀器 API)
        /// </summary>
        Task SendBytesAsync(byte[] data);

        /// <summary>
        /// 讀取目前快取的位元組 (手動讀取 API)
        /// </summary>
        Task<byte[]> ReadManualAsync();

        /// <summary>
        /// 清除內部接收緩衝區
        /// </summary>
        void ClearBuffer();

        /// <summary>
        /// 讀取字串直到遇見終止符 (儀器 API，如 SCPI 指令)
        /// </summary>
        Task<string> ReceiveStringAsync(string terminator, TimeSpan timeout);

        /// <summary>
        /// 設定 DTR (Data Terminal Ready) 狀態
        /// </summary>
        Task SetDtrAsync(bool state);

        /// <summary>
        /// 設定 IO 極性 (0: Normal, 1: Inverted)
        /// </summary>
        Task SetPolarityAsync(int mode);

        /// <summary>
        /// 控制 ISP 電源 (0: Off, 1: On)
        /// </summary>
        Task SetIspPowerAsync(bool state);

        /// <summary>
        /// 啟動/關閉 Console 模式
        /// </summary>
        Task SetConsoleModeAsync(int port, bool enable);

        /// <summary>
        /// 設定 CDC 輸出格式 (0: NONE, 1: BIN, 2: TEXT)
        /// </summary>
        Task SetOutputFormatAsync(int mode);
    }
}
