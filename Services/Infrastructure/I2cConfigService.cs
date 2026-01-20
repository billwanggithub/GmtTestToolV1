using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services;

/// <summary>
/// I2C 配置共享服務
/// 負責管理 I2C 配置，並在配置變更時通知訂閱者
/// 實現 Register View 和 I2C Test View 之間的雙向同步
/// </summary>
public class I2cConfigService
{
    private readonly ILogger _logger;
    private I2cConfig _config;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly string _configPath;

    /// <summary>
    /// 當 I2C 配置變更時觸發的事件
    /// </summary>
    public event EventHandler<I2cConfigChangedEventArgs>? ConfigChanged;

    /// <summary>
    /// 建構函式：初始化服務並載入配置
    /// </summary>
    public I2cConfigService(ILogger logger)
    {
        _logger = logger;
        _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json");

        try
        {
            _config = I2cConfig.LoadFromFile(_configPath);
            _logger.Information("I2cConfigService 已初始化，已載入配置");
        }
        catch (Exception ex)
        {
            _logger.Warning($"載入 i2cconfig.json 失敗，使用預設值: {ex.Message}");
            _config = new I2cConfig();
        }
    }

    /// <summary>
    /// 取得當前配置的副本（注意：這是同步方法，可能會導致微小阻塞，建議優先使用 GetConfigAsync）
    /// </summary>
    [Obsolete("請優先使用 GetConfigAsync 以避免潛在的 UI 阻塞")]
    public I2cConfig GetConfig()
    {
        // 這裡改用 lock 進行極速的記憶體複製，避免與非同步的 semaphore 競爭導致的死鎖風險
        // 由於 CloneConfig 只是簡單的屬性賦值，lock 的效能損失幾乎為零
        lock (_config)
        {
            return CloneConfig();
        }
    }
    
    /// <summary>
    /// 非同步取得當前配置的副本
    /// </summary>
    public async Task<I2cConfig> GetConfigAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            return CloneConfig();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private I2cConfig CloneConfig()
    {
        return new I2cConfig
        {
            Clock = _config.Clock,
            DeviceAddress = _config.DeviceAddress,
            AddressSize = _config.AddressSize,
            ValueSize = _config.ValueSize,
            WriteDelay = _config.WriteDelay,
            ReadTimeout = _config.ReadTimeout,
            ReadDelay = _config.ReadDelay,
            WriteTimeout = _config.WriteTimeout,
            BytesPerPage = _config.BytesPerPage,
            RegisterAddress = _config.RegisterAddress,
            DataLength = _config.DataLength,
            Is8BitAddress = _config.Is8BitAddress
        };
    }

    /// <summary>
    /// 更新 Clock（時鐘頻率）
    /// </summary>
    public async Task UpdateClockAsync(uint clock, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.Clock != clock)
            {
                _config.Clock = clock;
                await SaveAndNotifyAsync(nameof(I2cConfig.Clock), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 Is8BitAddress（是否為 8 位元位址）
    /// </summary>
    public async Task UpdateIs8BitAddressAsync(bool is8BitAddress, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.Is8BitAddress != is8BitAddress)
            {
                _config.Is8BitAddress = is8BitAddress;
                await SaveAndNotifyAsync(nameof(I2cConfig.Is8BitAddress), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 DeviceAddress（設備地址）
    /// </summary>
    public async Task UpdateDeviceAddressAsync(byte deviceAddress, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.DeviceAddress != deviceAddress)
            {
                _config.DeviceAddress = deviceAddress;
                await SaveAndNotifyAsync(nameof(I2cConfig.DeviceAddress), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 AddressSize（位址寬度）
    /// </summary>
    public async Task UpdateAddressSizeAsync(uint addressSize, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.AddressSize != addressSize)
            {
                _config.AddressSize = addressSize;
                await SaveAndNotifyAsync(nameof(I2cConfig.AddressSize), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 ValueSize（數值寬度）
    /// </summary>
    public async Task UpdateValueSizeAsync(uint valueSize, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.ValueSize != valueSize)
            {
                _config.ValueSize = valueSize;
                await SaveAndNotifyAsync(nameof(I2cConfig.ValueSize), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 WriteDelay（寫入延遲）
    /// </summary>
    public async Task UpdateWriteDelayAsync(int writeDelay, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.WriteDelay != writeDelay)
            {
                _config.WriteDelay = writeDelay;
                await SaveAndNotifyAsync(nameof(I2cConfig.WriteDelay), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 ReadDelay（讀取延遲）
    /// </summary>
    public async Task UpdateReadDelayAsync(int readDelay, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.ReadDelay != readDelay)
            {
                _config.ReadDelay = readDelay;
                await SaveAndNotifyAsync(nameof(I2cConfig.ReadDelay), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 ReadTimeout（讀取超時）
    /// </summary>
    public async Task UpdateReadTimeoutAsync(int readTimeout, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.ReadTimeout != readTimeout)
            {
                _config.ReadTimeout = readTimeout;
                await SaveAndNotifyAsync(nameof(I2cConfig.ReadTimeout), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 WriteTimeout（寫入超時）
    /// </summary>
    public async Task UpdateWriteTimeoutAsync(int writeTimeout, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.WriteTimeout != writeTimeout)
            {
                _config.WriteTimeout = writeTimeout;
                await SaveAndNotifyAsync(nameof(I2cConfig.WriteTimeout), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 BytesPerPage（EEPROM 頁大小）
    /// </summary>
    public async Task UpdateBytesPerPageAsync(int bytesPerPage, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_config.BytesPerPage != bytesPerPage)
            {
                _config.BytesPerPage = bytesPerPage;
                await SaveAndNotifyAsync(nameof(I2cConfig.BytesPerPage), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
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
        await _semaphore.WaitAsync();
        try
        {
            bool changed = false;

            if (deviceAddress.HasValue && _config.DeviceAddress != deviceAddress.Value)
            {
                _config.DeviceAddress = deviceAddress.Value;
                changed = true;
            }

            if (addressSize.HasValue && _config.AddressSize != addressSize.Value)
            {
                _config.AddressSize = addressSize.Value;
                changed = true;
            }

            if (valueSize.HasValue && _config.ValueSize != valueSize.Value)
            {
                _config.ValueSize = valueSize.Value;
                changed = true;
            }

            if (is8BitAddress.HasValue && _config.Is8BitAddress != is8BitAddress.Value)
            {
                _config.Is8BitAddress = is8BitAddress.Value;
                changed = true;
            }

            if (changed)
            {
                await SaveAndNotifyAsync("Multiple", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 儲存配置並通知訂閱者
    /// </summary>
    private async Task SaveAndNotifyAsync(string changedProperty, object? sender)
    {
        try
        {
            await _config.SaveToFileAsync(_configPath);
            _logger.Debug($"I2C 配置已儲存: {changedProperty} changed");

            // 觸發事件通知訂閱者 (必須切換到 UI 線程或確保訂閱者處理跨線程)
            // 事件本身是同步的，但在非同步上下文中調用是安全的
            // 這裡傳遞的是當前 _config 的引用，注意線程安全
            // 為了安全，我們複製一份 config 傳遞出去
            var configClone = CloneConfig();
            ConfigChanged?.Invoke(sender ?? this, new I2cConfigChangedEventArgs(configClone, changedProperty));
        }
        catch (Exception ex)
        {
            _logger.Error($"儲存 I2C 配置失敗: {ex.Message}");
        }
    }
}

/// <summary>
/// I2C 配置變更事件參數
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