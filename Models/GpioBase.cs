using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;

namespace GmtTestTool.Models
{
    /// <summary>
    /// GPIO 基礎類別
    /// </summary>
    /// <remarks>
    /// GPIO 模式說明:
    /// - port: 0~7 (0=PA, 1=PB, 2=PC, 3=PD, 4=PE, 5=PF, 6=PG, 7=PH)
    /// - pin: 0~15
    /// - mode: 
    ///   0 => GPIO_MODE_INPUT (floating)
    ///   1 => GPIO_MODE_INPUT (pull-up)
    ///   2 => GPIO_MODE_INPUT (pull-down)
    ///   3 => GPIO_MODE_OUTPUT_PP
    ///   4 => GPIO_MODE_OUTPUT_OD
    ///   5 => GPIO_MODE_AF_PP
    ///   6 => GPIO_MODE_AF_OD
    /// - value:
    ///   Output: false=LOW, true=HIGH
    ///   Input: null=not set, false=floating, true=pulled
    /// </remarks>
    public partial class GpioBase : ObservableObject
    {
        [JsonIgnore]
        [ObservableProperty]
        private int _port = 0;

        [JsonIgnore]
        [ObservableProperty]
        private int _pin = 0;

        [JsonIgnore]
        [ObservableProperty]
        private int? _mode = null;

        async partial void OnModeChanged(int? value)
        {
            if (value == null)
                return;

            if (value < 3)
            {
                // Input mode
                IsInput = true;
                Value = null;
            }
            else
            {
                // Output mode
                IsInput = false;
                Value = false;
            }

            // 呼叫委派處理模式變更
            if (BaseSetModeAsync != null)
                await BaseSetModeAsync(this);
        }

        [JsonIgnore]
        [ObservableProperty]
        private bool? _value = false;

        [JsonIgnore]
        [ObservableProperty]
        private string _name = "";

        [JsonIgnore]
        [ObservableProperty]
        private bool _isInput = true;

        /// <summary>
        /// 委派處理 SetModeAsync 方法
        /// </summary>
        public delegate Task SetModeAsyncDelegate(GpioBase gpioBase);
        public static SetModeAsyncDelegate? BaseSetModeAsync;

        /// <summary>
        /// GPIO 腳位名稱 (例如: [PA04])
        /// </summary>
        [JsonIgnore]
        public string PinName => $"[{GpioModel.PortMap[Port]}{Pin:D2}]";
    }
}
