using Newtonsoft.Json;
using System.IO;

namespace GmtTestTool.Models
{
    /// <summary>
    /// UART 配置資料模型
    /// 用於儲存和載入 UART 通訊設定
    /// </summary>
    public class UartConfig
    {
        /// <summary>
        /// 波特率
        /// 預設：9600
        /// </summary>
        [JsonProperty("baudRate")]
        public int BaudRate { get; set; } = 9600;

        /// <summary>
        /// 停止位
        /// 1: One, 2: Two, 0: None, 3: OnePointFive
        /// 預設：1
        /// </summary>
        [JsonProperty("stopBits")]
        public int StopBits { get; set; } = 1;

        /// <summary>
        /// 同位檢查
        /// "none", "odd", "even", "mark", "space"
        /// 預設："none"
        /// </summary>
        [JsonProperty("parity")]
        public string Parity { get; set; } = "none";

        /// <summary>
        /// 讀取延遲時間（毫秒）
        /// 預設：10ms
        /// </summary>
        [JsonProperty("readDelay")]
        public int ReadDelay { get; set; } = 10;

        /// <summary>
        /// 寫入延遲時間（毫秒）
        /// 預設：10ms
        /// </summary>
        [JsonProperty("writeDelay")]
        public int WriteDelay { get; set; } = 10;

        /// <summary>
        /// 讀取超時時間（毫秒）
        /// 預設：10ms
        /// </summary>
        [JsonProperty("readTimeout")]
        public int ReadTimeout { get; set; } = 10;

        /// <summary>
        /// 寫入超時時間（毫秒）
        /// 預設：10ms
        /// </summary>
        [JsonProperty("writeTimeout")]
        public int WriteTimeout { get; set; } = 10;

        /// <summary>
        /// 每頁位元組數
        /// 預設：8
        /// </summary>
        [JsonProperty("bytesPerPage")]
        public int BytesPerPage { get; set; } = 8;

        /// <summary>
        /// 位址寬度（位元數）
        /// 預設：8
        /// </summary>
        [JsonProperty("addressSize")]
        public int AddressSize { get; set; } = 8;

        /// <summary>
        /// 數值寬度（位元數）
        /// 預設：8
        /// </summary>
        [JsonProperty("valueSize")]
        public int ValueSize { get; set; } = 8;

        /// <summary>
        /// 從 JSON 檔案載入配置
        /// </summary>
        public static UartConfig LoadFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    // 檔案不存在，返回預設配置
                    return new UartConfig();
                }

                string json = File.ReadAllText(filePath);
                var config = JsonConvert.DeserializeObject<UartConfig>(json);
                return config ?? new UartConfig();
            }
            catch
            {
                // 載入失敗，返回預設配置
                return new UartConfig();
            }
        }

        /// <summary>
        /// 儲存配置到 JSON 檔案
        /// </summary>
        public void SaveToFile(string filePath)
        {
            try
            {
                string json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(filePath, json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"儲存 UART 配置失敗：{ex.Message}", ex);
            }
        }
    }
}
