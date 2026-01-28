using System;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// UART 配置服務
    /// 負責管理 UART 通訊參數的載入、儲存和變更通知
    /// </summary>
    public class UartConfigService : BaseConfigService<UartConfig>
    {
        /// <summary>
        /// 當 UART 配置變更時觸發的事件
        /// </summary>
        public event EventHandler<UartConfigChangedEventArgs>? UartConfigChanged;

        /// <summary>
        /// 建構函式
        /// </summary>
        public UartConfigService()
        {
            // 訂閱基礎配置變更事件，轉發為 UartConfigChanged 事件
            ConfigChanged += (sender, e) =>
            {
                UartConfigChanged?.Invoke(sender, new UartConfigChangedEventArgs(e.NewConfig));
            };
        }

        /// <summary>
        /// 從 SystemSettings 取得 UART 配置
        /// </summary>
        protected override UartConfig GetConfigFromSettings(SystemSettings settings)
        {
            return settings.Uart ?? new UartConfig();
        }

        /// <summary>
        /// 將 UART 配置寫入 SystemSettings
        /// </summary>
        protected override void SetConfigToSettings(SystemSettings settings, UartConfig config)
        {
            settings.Uart = config;
        }

        /// <summary>
        /// 更新波特率
        /// </summary>
        /// <param name="baudRate">新的波特率</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateBaudRateAsync(int baudRate, object? sender = null)
        {
            await UpdateConfigAsync(config => config.BaudRate = baudRate, sender);
        }

        /// <summary>
        /// 更新停止位
        /// </summary>
        /// <param name="stopBits">新的停止位</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateStopBitsAsync(int stopBits, object? sender = null)
        {
            await UpdateConfigAsync(config => config.StopBits = stopBits, sender);
        }

        /// <summary>
        /// 更新同位檢查
        /// </summary>
        /// <param name="parity">新的同位檢查設定</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateParityAsync(string parity, object? sender = null)
        {
            await UpdateConfigAsync(config => config.Parity = parity, sender);
        }

        /// <summary>
        /// 更新讀取延遲時間
        /// </summary>
        /// <param name="readDelay">新的讀取延遲時間（毫秒）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateReadDelayAsync(int readDelay, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ReadDelay = readDelay, sender);
        }

        /// <summary>
        /// 更新寫入延遲時間
        /// </summary>
        /// <param name="writeDelay">新的寫入延遲時間（毫秒）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateWriteDelayAsync(int writeDelay, object? sender = null)
        {
            await UpdateConfigAsync(config => config.WriteDelay = writeDelay, sender);
        }

        /// <summary>
        /// 更新讀取超時時間
        /// </summary>
        /// <param name="readTimeout">新的讀取超時時間（毫秒）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateReadTimeoutAsync(int readTimeout, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ReadTimeout = readTimeout, sender);
        }

        /// <summary>
        /// 更新寫入超時時間
        /// </summary>
        /// <param name="writeTimeout">新的寫入超時時間（毫秒）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateWriteTimeoutAsync(int writeTimeout, object? sender = null)
        {
            await UpdateConfigAsync(config => config.WriteTimeout = writeTimeout, sender);
        }

        /// <summary>
        /// 更新每頁位元組數
        /// </summary>
        /// <param name="bytesPerPage">新的每頁位元組數</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateBytesPerPageAsync(int bytesPerPage, object? sender = null)
        {
            await UpdateConfigAsync(config => config.BytesPerPage = bytesPerPage, sender);
        }

        /// <summary>
        /// 更新位址寬度
        /// </summary>
        /// <param name="addressSize">新的位址寬度（位元數）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateAddressSizeAsync(int addressSize, object? sender = null)
        {
            await UpdateConfigAsync(config => config.AddressSize = addressSize, sender);
        }

        /// <summary>
        /// 更新數值寬度
        /// </summary>
        /// <param name="valueSize">新的數值寬度（位元數）</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        public async Task UpdateValueSizeAsync(int valueSize, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ValueSize = valueSize, sender);
        }
    }

    /// <summary>
    /// UART 配置變更事件參數
    /// </summary>
    public class UartConfigChangedEventArgs : EventArgs
    {
        /// <summary>
        /// 新的 UART 配置
        /// </summary>
        public UartConfig Config { get; }

        /// <summary>
        /// 建構函式
        /// </summary>
        /// <param name="config">新的配置</param>
        public UartConfigChangedEventArgs(UartConfig config)
        {
            Config = config;
        }
    }
}
