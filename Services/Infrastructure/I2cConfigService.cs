using System;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// I2C 配置服務
    /// 負責管理 I2C 通訊參數的載入、儲存和變更通知
    /// 實現 Register View 和 I2C Test View 之間的雙向同步
    /// </summary>
    public class I2cConfigService : BaseConfigService<I2cConfig>
    {
        private readonly ILogger? _logger;

        /// <summary>
        /// 當 I2C 配置變更時觸發的事件（向後兼容）
        /// </summary>
        public event EventHandler<I2cConfigChangedEventArgs>? I2cConfigChanged;

        /// <summary>
        /// 建構函式
        /// </summary>
        public I2cConfigService(ILogger logger)
        {
            _logger = logger;

            // 訂閱基礎配置變更事件，轉發為舊的 I2cConfigChanged 事件
            ConfigChanged += (sender, e) =>
            {
                _logger?.Information($"[I2cConfigService] ConfigChanged event raised, forwarding to I2cConfigChanged. DeviceAddress=0x{e.NewConfig.DeviceAddress:X2}");
                _logger?.Information($"[I2cConfigService] I2cConfigChanged has {I2cConfigChanged?.GetInvocationList().Length ?? 0} subscribers");
                I2cConfigChanged?.Invoke(sender, new I2cConfigChangedEventArgs(e.NewConfig, "Config"));
            };
        }

        /// <summary>
        /// 無參數建構函式（用於測試或特殊場景）
        /// </summary>
        public I2cConfigService() : this(null!)
        {
        }

        /// <summary>
        /// 從 SystemSettings 取得 I2C 配置
        /// </summary>
        protected override I2cConfig GetConfigFromSettings(SystemSettings settings)
        {
            return settings.I2c ?? new I2cConfig();
        }

        /// <summary>
        /// 將 I2C 配置寫入 SystemSettings
        /// </summary>
        protected override void SetConfigToSettings(SystemSettings settings, I2cConfig config)
        {
            settings.I2c = config;
        }

        /// <summary>
        /// 取得當前配置的副本（向後兼容）
        /// </summary>
        [Obsolete("請優先使用 GetConfigAsync 以避免潛在的 UI 阻塞")]
        public I2cConfig GetConfig()
        {
            return CloneConfig(CurrentConfig);
        }

        /// <summary>
        /// 非同步取得當前配置的副本（向後兼容）
        /// </summary>
        public async Task<I2cConfig> GetConfigAsync()
        {
            await Task.CompletedTask; // 保持非同步簽名
            return CloneConfig(CurrentConfig);
        }

        /// <summary>
        /// 複製配置
        /// </summary>
        private I2cConfig CloneConfig(I2cConfig config)
        {
            return new I2cConfig
            {
                Clock = config.Clock,
                DeviceAddress = config.DeviceAddress,
                AddressSize = config.AddressSize,
                ValueSize = config.ValueSize,
                WriteDelay = config.WriteDelay,
                ReadTimeout = config.ReadTimeout,
                ReadDelay = config.ReadDelay,
                WriteTimeout = config.WriteTimeout,
                BytesPerPage = config.BytesPerPage,
                RegisterAddress = config.RegisterAddress,
                DataLength = config.DataLength,
                Is8BitAddress = config.Is8BitAddress
            };
        }

        /// <summary>
        /// 更新 Clock（時鐘頻率）
        /// </summary>
        public async Task UpdateClockAsync(uint clock, object? sender = null)
        {
            await UpdateConfigAsync(config => config.Clock = clock, sender);
            _logger?.Debug($"I2C 配置已更新: Clock = {clock}");
        }

        /// <summary>
        /// 更新 Is8BitAddress（是否為 8 位元位址）
        /// </summary>
        public async Task UpdateIs8BitAddressAsync(bool is8BitAddress, object? sender = null)
        {
            await UpdateConfigAsync(config => config.Is8BitAddress = is8BitAddress, sender);
            _logger?.Debug($"I2C 配置已更新: Is8BitAddress = {is8BitAddress}");
        }

        /// <summary>
        /// 更新 DeviceAddress（設備地址）
        /// </summary>
        public async Task UpdateDeviceAddressAsync(byte deviceAddress, object? sender = null)
        {
            await UpdateConfigAsync(config => config.DeviceAddress = deviceAddress, sender);
            _logger?.Debug($"I2C 配置已更新: DeviceAddress = 0x{deviceAddress:X2}");
        }

        /// <summary>
        /// 更新 AddressSize（位址寬度）
        /// </summary>
        public async Task UpdateAddressSizeAsync(uint addressSize, object? sender = null)
        {
            await UpdateConfigAsync(config => config.AddressSize = addressSize, sender);
            _logger?.Debug($"I2C 配置已更新: AddressSize = {addressSize}");
        }

        /// <summary>
        /// 更新 ValueSize（數值寬度）
        /// </summary>
        public async Task UpdateValueSizeAsync(uint valueSize, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ValueSize = valueSize, sender);
            _logger?.Debug($"I2C 配置已更新: ValueSize = {valueSize}");
        }

        /// <summary>
        /// 更新 WriteDelay（寫入延遲）
        /// </summary>
        public async Task UpdateWriteDelayAsync(int writeDelay, object? sender = null)
        {
            await UpdateConfigAsync(config => config.WriteDelay = writeDelay, sender);
            _logger?.Debug($"I2C 配置已更新: WriteDelay = {writeDelay}");
        }

        /// <summary>
        /// 更新 ReadDelay（讀取延遲）
        /// </summary>
        public async Task UpdateReadDelayAsync(int readDelay, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ReadDelay = readDelay, sender);
            _logger?.Debug($"I2C 配置已更新: ReadDelay = {readDelay}");
        }

        /// <summary>
        /// 更新 ReadTimeout（讀取超時）
        /// </summary>
        public async Task UpdateReadTimeoutAsync(int readTimeout, object? sender = null)
        {
            await UpdateConfigAsync(config => config.ReadTimeout = readTimeout, sender);
            _logger?.Debug($"I2C 配置已更新: ReadTimeout = {readTimeout}");
        }

        /// <summary>
        /// 更新 WriteTimeout（寫入超時）
        /// </summary>
        public async Task UpdateWriteTimeoutAsync(int writeTimeout, object? sender = null)
        {
            await UpdateConfigAsync(config => config.WriteTimeout = writeTimeout, sender);
            _logger?.Debug($"I2C 配置已更新: WriteTimeout = {writeTimeout}");
        }

        /// <summary>
        /// 更新 BytesPerPage（EEPROM 頁大小）
        /// </summary>
        public async Task UpdateBytesPerPageAsync(int bytesPerPage, object? sender = null)
        {
            await UpdateConfigAsync(config => config.BytesPerPage = bytesPerPage, sender);
            _logger?.Debug($"I2C 配置已更新: BytesPerPage = {bytesPerPage}");
        }

        /// <summary>
        /// 批次更新多個參數（用於從 chip JSON 載入）
        /// </summary>
        public async Task UpdateMultipleAsync(
            byte? deviceAddress = null,
            uint? addressSize = null,
            uint? valueSize = null,
            bool? is8BitAddress = null,
            object? sender = null)
        {
            await UpdateConfigAsync(config =>
            {
                if (deviceAddress.HasValue) config.DeviceAddress = deviceAddress.Value;
                if (addressSize.HasValue) config.AddressSize = addressSize.Value;
                if (valueSize.HasValue) config.ValueSize = valueSize.Value;
                if (is8BitAddress.HasValue) config.Is8BitAddress = is8BitAddress.Value;
            }, sender);

            _logger?.Debug("I2C 配置批次更新完成");
        }
    }

    /// <summary>
    /// I2C 配置變更事件參數（向後兼容）
    /// </summary>
    public class I2cConfigChangedEventArgs : EventArgs
    {
        /// <summary>
        /// 變更後的完整配置
        /// </summary>
        public I2cConfig Config { get; }

        /// <summary>
        /// 變更的屬性名稱
        /// </summary>
        public string ChangedProperty { get; }

        public I2cConfigChangedEventArgs(I2cConfig config, string changedProperty)
        {
            Config = config;
            ChangedProperty = changedProperty;
        }
    }
}
