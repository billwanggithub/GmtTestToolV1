using Newtonsoft.Json;

namespace GmtTestTool.Models
{
    /// <summary>
    /// UART 配置資料模型
    /// 用於儲存和載入 UART 通訊設定
    /// </summary>
    public class UartConfig
    {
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
