using Newtonsoft.Json;
using System.IO;

namespace GmtTestTool.Models
{
    /// <summary>
    /// I2C 配置資料模型
    /// 用於儲存和載入 I2C 通訊設定
    /// </summary>
    public class I2cConfig
    {
        /// <summary>
        /// I2C 時鐘頻率（Hz）
        /// 預設：400000 (400 kHz)
        /// </summary>
        [JsonProperty("clock")]
        public uint Clock { get; set; } = 400000;

        /// <summary>
        /// I2C 裝置位址（8位元，包含讀寫位元）
        /// 例如：7位元地址 0x50 → 8位元寫入地址 0xA0 (0x50 << 1)
        /// 預設：0xA0
        /// </summary>
        [JsonProperty("deviceAddress")]
        public byte DeviceAddress { get; set; } = 0xA0;

        /// <summary>
        /// 是否顯示為 8 位元位址 (預設為 true, 若為 false 則顯示為 7 位元)
        /// </summary>
        [JsonProperty("is8BitAddress")]
        public bool Is8BitAddress { get; set; } = false;

        /// <summary>
        /// 暫存器位址寬度（8 或 16 位元）
        /// 預設：8
        /// </summary>
        [JsonProperty("addressSize")]
        public uint AddressSize { get; set; } = 8;

        /// <summary>
        /// 數值寬度（位元數）
        /// 預設：8
        /// </summary>
        [JsonProperty("valueSize")]
        public uint ValueSize { get; set; } = 8;

        /// <summary>
        /// 寫入延遲時間（毫秒）
        /// 預設：100ms
        /// </summary>
        [JsonProperty("writeDelay")]
        public int WriteDelay { get; set; } = 100;

        /// <summary>
        /// 讀取超時時間（毫秒）
        /// I2C 讀取命令中的超時參數（發送給 MCU）
        /// 預設：100ms
        /// </summary>
        [JsonProperty("readTimeout")]
        public int ReadTimeout { get; set; } = 100;

        /// <summary>
        /// 讀取延遲時間（毫秒）
        /// 兩次讀取操作之間的間隔延遲
        /// 預設：100ms
        /// </summary>
        [JsonProperty("readDelay")]
        public int ReadDelay { get; set; } = 100;

        /// <summary>
        /// 寫入超時時間（毫秒）
        /// I2C 寫入操作等待 ACK 的超時時間
        /// 預設：1000ms
        /// </summary>
        [JsonProperty("writeTimeout")]
        public int WriteTimeout { get; set; } = 1000;

        /// <summary>
        /// EEPROM 頁大小（bytes）
        /// 預設：16 bytes（適用於大多數 24Cxx EEPROM）
        /// </summary>
        [JsonProperty("bytesPerPage")]
        public int BytesPerPage { get; set; } = 16;

        /// <summary>
        /// 暫存器起始位址
        /// 預設：0x00
        /// </summary>
        [JsonProperty("registerAddress")]
        public uint RegisterAddress { get; set; } = 0x00;

        /// <summary>
        /// 資料長度（bytes）
        /// 預設：1
        /// </summary>
        [JsonProperty("dataLength")]
        public uint DataLength { get; set; } = 1;

        /// <summary>
        /// 從 JSON 檔案載入配置
        /// </summary>
        public static I2cConfig LoadFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    // 檔案不存在，返回預設配置
                    return new I2cConfig();
                }

                string json = File.ReadAllText(filePath);
                var config = JsonConvert.DeserializeObject<I2cConfig>(json);
                return config ?? new I2cConfig();
            }
            catch
            {
                // 載入失敗，返回預設配置
                return new I2cConfig();
            }
        }

        /// <summary>
        /// 非同步從 JSON 檔案載入配置
        /// </summary>
        public static async Task<I2cConfig> LoadFromFileAsync(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return new I2cConfig();
                }

                string json = await File.ReadAllTextAsync(filePath);
                var config = JsonConvert.DeserializeObject<I2cConfig>(json);
                return config ?? new I2cConfig();
            }
            catch
            {
                return new I2cConfig();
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
                throw new InvalidOperationException($"儲存 I2C 配置失敗：{ex.Message}", ex);
            }
        }

        /// <summary>
        /// 非同步儲存配置到 JSON 檔案
        /// </summary>
        public async Task SaveToFileAsync(string filePath)
        {
            try
            {
                string json = JsonConvert.SerializeObject(this, Formatting.Indented);
                await File.WriteAllTextAsync(filePath, json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"儲存 I2C 配置失敗：{ex.Message}", ex);
            }
        }
    }
}
