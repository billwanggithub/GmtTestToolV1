using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace GmtTestTool.Models
{
    /// <summary>
    /// 系統全域設定 - 對應 system.json
    /// </summary>
    public class SystemSettings
    {
        public string FirmwareVersion { get; set; } = "1.0.0";
        public string ChipFamily { get; set; } = string.Empty;
        public string ChipName { get; set; } = string.Empty;

        [JsonProperty("gpioConfigFile")]
        public string GpioConfigFile { get; set; } = string.Empty;
        public bool PreventSleepMode { get; set; } = true;
        public MxxxxSettings Mxxxx { get; set; } = new();
        public int CheckAppUpdate { get; set; } = 0;

        /// <summary>
        /// 多晶片視圖設定 (null 表示單一晶片模式)
        /// </summary>
        public MultiChipViewSettings? MultiChipView { get; set; } = null;

        /// <summary>
        /// 控制台設定
        /// </summary>
        public ConsoleSettings Console { get; set; } = new();

        /// <summary>
        /// USB 連接設定 (OPT-5)
        /// </summary>
        public UsbConnectionSettings UsbConnection { get; set; } = new();

        /// <summary>
        /// 視窗佈局設定 (OPT-5)
        /// </summary>
        public WindowLayoutSettings WindowLayout { get; set; } = new();

        /// <summary>
        /// I2C 配置 (OPT-6: 配置整合)
        /// </summary>
        [JsonProperty("i2c")]
        public I2cConfig I2c { get; set; } = new();

        /// <summary>
        /// UART 配置 (OPT-6: 配置整合)
        /// </summary>
        [JsonProperty("uart")]
        public UartConfig Uart { get; set; } = new();

        /// <summary>
        /// PWM 配置 (OPT-6: 配置整合)
        /// </summary>
        [JsonProperty("pwm")]
        public PwmConfig Pwm { get; set; } = new();

        public static SystemSettings Load(string? filePath = null)
        {
            filePath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "system.json");
            if (!File.Exists(filePath))
            {
                var settings = new SystemSettings();
                Save(settings, filePath);
                return settings;
            }

            try
            {
                var json = File.ReadAllText(filePath);
                return JsonConvert.DeserializeObject<SystemSettings>(json) ?? new SystemSettings();
            }
            catch
            {
                return new SystemSettings();
            }
        }

        public static void Save(SystemSettings settings, string? filePath = null)
        {
            filePath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "system.json");
            try
            {
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                File.WriteAllText(filePath, json);
            }
            catch
            {
                // 忽略錯誤
            }
        }
    }

    public class MxxxxSettings
    {
        public int Cascade { get; set; } = 0;
        public int Factory { get; set; } = 0;
    }

    /// <summary>
    /// 多晶片視圖設定
    /// </summary>
    public class MultiChipViewSettings
    {
        /// <summary>
        /// 是否啟用多晶片視圖
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// 要顯示的晶片列表 (例如 ["G8202L", "G8202P"])
        /// </summary>
        public List<string> ChipNames { get; set; } = new();
    }

    /// <summary>
    /// 控制台設定
    /// </summary>
    public class ConsoleSettings
    {
        /// <summary>
        /// 控制台最大行數限制 (預設: 5000)
        /// </summary>
        public int MaxLineCount { get; set; } = 5000;
    }

    /// <summary>
    /// USB 連接設定 (OPT-5: 配置持久化)
    /// </summary>
    public class UsbConnectionSettings
    {
        /// <summary>
        /// USB Vendor ID (預設: 0x0483 - STMicroelectronics)
        /// </summary>
        public string VendorId { get; set; } = "0x0483";

        /// <summary>
        /// USB Product ID (預設: 0x5750)
        /// </summary>
        public string ProductId { get; set; } = "0x5750";

        /// <summary>
        /// 是否啟用自動連接
        /// </summary>
        public bool AutoConnectEnabled { get; set; } = true;

        /// <summary>
        /// 是否啟用通訊日誌記錄
        /// </summary>
        public bool LoggingEnabled { get; set; } = false;

        /// <summary>
        /// 選擇的通訊協定 ("UART" 或 "I2C")
        /// </summary>
        public string SelectedProtocol { get; set; } = "UART";

        /// <summary>
        /// 選擇的傳輸層 ("USB-HID" 或 "USB-CDC")
        /// </summary>
        public string SelectedTransport { get; set; } = "USB-HID";
    }

    /// <summary>
    /// 視窗佈局設定 (OPT-5: 配置持久化)
    /// </summary>
    public class WindowLayoutSettings
    {
        /// <summary>
        /// 主視窗位置與大小
        /// </summary>
        public WindowPosition MainWindow { get; set; } = new();

        /// <summary>
        /// 控制台視窗位置與大小
        /// </summary>
        public WindowPosition ConsoleWindow { get; set; } = new();

        /// <summary>
        /// 控制台視窗是否可見
        /// </summary>
        public bool ConsoleWindowVisible { get; set; } = true;
    }

    /// <summary>
    /// 視窗位置資訊 (OPT-5: 配置持久化)
    /// </summary>
    public class WindowPosition
    {
        /// <summary>
        /// 視窗左側位置 (NaN 表示使用預設值)
        /// </summary>
        public double Left { get; set; } = double.NaN;

        /// <summary>
        /// 視窗頂部位置 (NaN 表示使用預設值)
        /// </summary>
        public double Top { get; set; } = double.NaN;

        /// <summary>
        /// 視窗寬度
        /// </summary>
        public double Width { get; set; } = 1200;

        /// <summary>
        /// 視窗高度
        /// </summary>
        public double Height { get; set; } = 800;

        /// <summary>
        /// 視窗狀態 (0=Normal, 1=Minimized, 2=Maximized)
        /// </summary>
        public int WindowState { get; set; } = 0;
    }
}
