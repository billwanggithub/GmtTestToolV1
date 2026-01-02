using System;
using System.IO;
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
    private readonly object _lock = new();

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

        try
        {
            _config = I2cConfig.LoadFromFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json"));
            _logger.Information("I2cConfigService 已初始化，已載入配置");
        }
        catch (Exception ex)
        {
            _logger.Warning($"載入 i2cconfig.json 失敗，使用預設值: {ex.Message}");
            _config = new I2cConfig();
        }
    }

    /// <summary>
    /// 取得當前配置的副本（避免外部直接修改）
    /// </summary>
    public I2cConfig GetConfig()
    {
        lock (_lock)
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
                DataLength = _config.DataLength
            };
        }
    }

    /// <summary>
    /// 更新 Clock（時鐘頻率）
    /// </summary>
    public void UpdateClock(uint clock, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.Clock != clock)
            {
                _config.Clock = clock;
                SaveAndNotify(nameof(I2cConfig.Clock), sender);
            }
        }
    }

    /// <summary>
    /// 更新 DeviceAddress（設備地址）
    /// </summary>
    public void UpdateDeviceAddress(byte deviceAddress, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.DeviceAddress != deviceAddress)
            {
                _config.DeviceAddress = deviceAddress;
                SaveAndNotify(nameof(I2cConfig.DeviceAddress), sender);
            }
        }
    }

    /// <summary>
    /// 更新 AddressSize（位址寬度）
    /// </summary>
    public void UpdateAddressSize(uint addressSize, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.AddressSize != addressSize)
            {
                _config.AddressSize = addressSize;
                SaveAndNotify(nameof(I2cConfig.AddressSize), sender);
            }
        }
    }

    /// <summary>
    /// 更新 ValueSize（數值寬度）
    /// </summary>
    public void UpdateValueSize(uint valueSize, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.ValueSize != valueSize)
            {
                _config.ValueSize = valueSize;
                SaveAndNotify(nameof(I2cConfig.ValueSize), sender);
            }
        }
    }

    /// <summary>
    /// 更新 WriteDelay（寫入延遲）
    /// </summary>
    public void UpdateWriteDelay(int writeDelay, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.WriteDelay != writeDelay)
            {
                _config.WriteDelay = writeDelay;
                SaveAndNotify(nameof(I2cConfig.WriteDelay), sender);
            }
        }
    }

    /// <summary>
    /// 更新 ReadDelay（讀取延遲）
    /// </summary>
    public void UpdateReadDelay(int readDelay, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.ReadDelay != readDelay)
            {
                _config.ReadDelay = readDelay;
                SaveAndNotify(nameof(I2cConfig.ReadDelay), sender);
            }
        }
    }

    /// <summary>
    /// 更新 ReadTimeout（讀取超時）
    /// </summary>
    public void UpdateReadTimeout(int readTimeout, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.ReadTimeout != readTimeout)
            {
                _config.ReadTimeout = readTimeout;
                SaveAndNotify(nameof(I2cConfig.ReadTimeout), sender);
            }
        }
    }

    /// <summary>
    /// 更新 WriteTimeout（寫入超時）
    /// </summary>
    public void UpdateWriteTimeout(int writeTimeout, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.WriteTimeout != writeTimeout)
            {
                _config.WriteTimeout = writeTimeout;
                SaveAndNotify(nameof(I2cConfig.WriteTimeout), sender);
            }
        }
    }

    /// <summary>
    /// 更新 BytesPerPage（EEPROM 頁大小）
    /// </summary>
    public void UpdateBytesPerPage(int bytesPerPage, object? sender = null)
    {
        lock (_lock)
        {
            if (_config.BytesPerPage != bytesPerPage)
            {
                _config.BytesPerPage = bytesPerPage;
                SaveAndNotify(nameof(I2cConfig.BytesPerPage), sender);
            }
        }
    }

    /// <summary>
    /// 批次更新多個參數（用於從 chip JSON 載入）
    /// </summary>
    public void UpdateMultiple(
        byte? deviceAddress = null,
        uint? addressSize = null,
        uint? valueSize = null,
        object? sender = null)
    {
        lock (_lock)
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

            if (changed)
            {
                SaveAndNotify("Multiple", sender);
            }
        }
    }

    /// <summary>
    /// 儲存配置並通知訂閱者
    /// </summary>
    private void SaveAndNotify(string changedProperty, object? sender)
    {
        try
        {
            _config.SaveToFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json"));
            _logger.Debug($"I2C 配置已儲存: {changedProperty} changed");

            // 觸發事件通知訂閱者
            ConfigChanged?.Invoke(sender ?? this, new I2cConfigChangedEventArgs(_config, changedProperty));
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
