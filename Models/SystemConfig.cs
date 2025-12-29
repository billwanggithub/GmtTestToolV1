using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GmtTestTool.Models
{
    /// <summary>
    /// USB 裝置資訊 - 用於掃描過濾
    /// </summary>
    public class UsbDeviceInfo
    {
        /// <summary>USB Vendor ID (十進制)</summary>
        public int Vid { get; set; }

        /// <summary>USB Product ID (十進制)</summary>
        public int Pid { get; set; }

        /// <summary>裝置名稱 (可選，例如 "Normal", "Boot")</summary>
        public string? Name { get; set; }

        /// <summary>裝置描述 (可選)</summary>
        public string? Description { get; set; }

        /// <summary>認證命令 (可選)</summary>
        public string? AuthCommand { get; set; }

        /// <summary>預期認證回應 (可選)</summary>
        public string? AuthResponse { get; set; }

        /// <summary>
        /// 是否使用 HID 報告標頭 (預設: true)
        /// true: 發送時添加 3 字節標頭 (Header=0xA1, Length, Reserved)，接收時從 buffer[1] 開始解析
        /// false: 直接發送/接收原始數據，不使用報告標頭
        /// </summary>
        public bool UseReportHeader { get; set; } = true;
    }

    /// <summary>
    /// 系統配置 - 存儲 USB 設備的 VID/PID 和硬體通訊參數
    /// 配置檔案位置: usbconfig.json
    /// </summary>
    public class SystemConfig
    {
        /// <summary>USB Vendor ID (十進制)</summary>
        public int Vid { get; set; }

        /// <summary>USB Product ID (十進制)</summary>
        public int Pid { get; set; }

        /// <summary>是否啟用自動連接 (預設: true)</summary>
        public bool EnableAutoConnect { get; set; } = true;

        /// <summary>認證命令 (可選)</summary>
        public string? AuthCommand { get; set; }

        /// <summary>預期認證回應 (可選)</summary>
        public string? AuthResponse { get; set; }

        /// <summary>
        /// 允許掃描的 USB 裝置列表 (可選)
        /// 如果設定此列表，掃描時只會嘗試存取列表中的裝置，避免存取系統保護的裝置
        /// </summary>
        public List<UsbDeviceInfo>? ScanDevices { get; set; }

        // ===== 硬體通訊參數 =====

        /// <summary>I2C EEPROM 頁大小（bytes，預設 16）</summary>
        public int I2cBytesPerPage { get; set; } = 16;

        /// <summary>I2C 讀取指令間隔延遲（毫秒，預設 100）</summary>
        public int I2cReadDelay { get; set; } = 100;

        /// <summary>I2C 寫入指令間隔延遲（毫秒，預設 100）</summary>
        public int I2cWriteDelay { get; set; } = 100;

        /// <summary>UART 讀取指令間隔延遲（毫秒，預設 10）</summary>
        public int UartReadDelay { get; set; } = 10;

        /// <summary>UART 寫入指令間隔延遲（毫秒，預設 5）</summary>
        public int UartWriteDelay { get; set; } = 5;
    }

    /// <summary>
    /// 系統配置載入器 - 從 usbconfig.json 讀取配置
    /// </summary>
    public static class SystemConfigLoader
    {
        private const string DefaultConfigFile = "usbconfig.json";

        /// <summary>
        /// 從 JSON 檔案載入系統配置
        /// </summary>
        /// <param name="filePath">配置檔案路徑 (預設: usbconfig.json)</param>
        /// <returns>系統配置物件</returns>
        /// <exception cref="FileNotFoundException">配置檔案不存在時拋出</exception>
        public static SystemConfig Load(string filePath = DefaultConfigFile)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"系統配置檔案不存在: {filePath}");

            var json = File.ReadAllText(filePath);
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // 讀取掃描裝置列表（可選）
            List<UsbDeviceInfo>? scanDevices = null;
            if (root.TryGetProperty("ScanDevices", out var scanDevicesArray) && scanDevicesArray.ValueKind == JsonValueKind.Array)
            {
                scanDevices = new List<UsbDeviceInfo>();
                foreach (var device in scanDevicesArray.EnumerateArray())
                {
                    var deviceInfo = new UsbDeviceInfo
                    {
                        Vid = device.TryGetProperty("Vid", out var devVid) ? devVid.GetInt32() : 0,
                        Pid = device.TryGetProperty("Pid", out var devPid) ? devPid.GetInt32() : 0,
                        Name = device.TryGetProperty("Name", out var devName) ? devName.GetString() : null,
                        Description = device.TryGetProperty("Description", out var desc) ? desc.GetString() : null,
                        AuthCommand = device.TryGetProperty("AuthCommand", out var devAuthCmd) ? devAuthCmd.GetString() : null,
                        AuthResponse = device.TryGetProperty("AuthResponse", out var devAuthResp) ? devAuthResp.GetString() : null,
                        UseReportHeader = device.TryGetProperty("UseReportHeader", out var useHeader) ? useHeader.GetBoolean() : true
                    };

                    // 只加入有效的裝置（VID 和 PID 都不為 0）
                    if (deviceInfo.Vid != 0 && deviceInfo.Pid != 0)
                    {
                        scanDevices.Add(deviceInfo);
                    }
                }

                // 如果列表為空，設為 null
                if (scanDevices.Count == 0)
                {
                    scanDevices = null;
                }
            }

            return new SystemConfig
            {
                Vid = root.TryGetProperty("Vid", out var vid) ? vid.GetInt32() : 0,
                Pid = root.TryGetProperty("Pid", out var pid) ? pid.GetInt32() : 0,
                EnableAutoConnect = root.TryGetProperty("EnableAutoConnect", out var autoConnect) ? autoConnect.GetBoolean() : true,
                AuthCommand = root.TryGetProperty("AuthCommand", out var authCmd) ? authCmd.GetString() : null,
                AuthResponse = root.TryGetProperty("AuthResponse", out var authResp) ? authResp.GetString() : null,
                ScanDevices = scanDevices,
                // 硬體通訊參數
                I2cBytesPerPage = root.TryGetProperty("I2cBytesPerPage", out var i2cBytesPerPage) ? i2cBytesPerPage.GetInt32() : 16,
                I2cReadDelay = root.TryGetProperty("I2cReadDelay", out var i2cReadDelay) ? i2cReadDelay.GetInt32() : 100,
                I2cWriteDelay = root.TryGetProperty("I2cWriteDelay", out var i2cWriteDelay) ? i2cWriteDelay.GetInt32() : 100,
                UartReadDelay = root.TryGetProperty("UartReadDelay", out var uartReadDelay) ? uartReadDelay.GetInt32() : 10,
                UartWriteDelay = root.TryGetProperty("UartWriteDelay", out var uartWriteDelay) ? uartWriteDelay.GetInt32() : 5
            };
        }

        /// <summary>
        /// 儲存系統配置到 JSON 檔案
        /// </summary>
        /// <param name="config">系統配置物件</param>
        /// <param name="filePath">配置檔案路徑 (預設: usbconfig.json)</param>
        public static void Save(SystemConfig config, string filePath = DefaultConfigFile)
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(config, options);
            File.WriteAllText(filePath, json);
        }
    }
}
