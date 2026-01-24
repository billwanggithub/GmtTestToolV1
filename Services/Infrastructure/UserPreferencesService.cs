using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services;

/// <summary>
/// 使用者偏好設定服務 (OPT-5: 配置管理與持久化)
/// 負責管理系統設定的持久化，並在設定變更時通知訂閱者
/// </summary>
public class UserPreferencesService
{
    private readonly ILogger _logger;
    private SystemSettings _settings;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly string _configPath;

    /// <summary>
    /// 當使用者偏好設定變更時觸發的事件
    /// </summary>
    public event EventHandler<PreferenceChangedEventArgs>? PreferenceChanged;

    /// <summary>
    /// 建構函式：初始化服務並載入配置
    /// </summary>
    public UserPreferencesService(ILogger logger)
    {
        _logger = logger;
        _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "system.json");

        try
        {
            _settings = SystemSettings.Load(_configPath);
            _logger.Information("UserPreferencesService 已初始化，已載入配置");
        }
        catch (Exception ex)
        {
            _logger.Warning($"載入 system.json 失敗，使用預設值: {ex.Message}");
            _settings = new SystemSettings();
        }
    }

    /// <summary>
    /// 非同步取得當前配置的副本
    /// </summary>
    public async Task<SystemSettings> GetSettingsAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            return CloneSettings();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private SystemSettings CloneSettings()
    {
        // 注意：這裡進行淺複製，對於複雜物件可能需要深複製
        // 由於 SystemSettings 的屬性大多是值類型或字串，淺複製已足夠
        return new SystemSettings
        {
            FirmwareVersion = _settings.FirmwareVersion,
            ChipFamily = _settings.ChipFamily,
            ChipName = _settings.ChipName,
            GpioConfigFile = _settings.GpioConfigFile,
            PreventSleepMode = _settings.PreventSleepMode,
            CheckAppUpdate = _settings.CheckAppUpdate,
            Mxxxx = new MxxxxSettings
            {
                Cascade = _settings.Mxxxx.Cascade,
                Factory = _settings.Mxxxx.Factory
            },
            Console = new ConsoleSettings
            {
                MaxLineCount = _settings.Console.MaxLineCount
            },
            UsbConnection = new UsbConnectionSettings
            {
                VendorId = _settings.UsbConnection.VendorId,
                ProductId = _settings.UsbConnection.ProductId,
                AutoConnectEnabled = _settings.UsbConnection.AutoConnectEnabled,
                LoggingEnabled = _settings.UsbConnection.LoggingEnabled,
                SelectedProtocol = _settings.UsbConnection.SelectedProtocol,
                SelectedTransport = _settings.UsbConnection.SelectedTransport
            },
            WindowLayout = new WindowLayoutSettings
            {
                ConsoleWindowVisible = _settings.WindowLayout.ConsoleWindowVisible,
                MainWindow = CloneWindowPosition(_settings.WindowLayout.MainWindow),
                ConsoleWindow = CloneWindowPosition(_settings.WindowLayout.ConsoleWindow)
            }
        };
    }

    private WindowPosition CloneWindowPosition(WindowPosition pos)
    {
        return new WindowPosition
        {
            Left = pos.Left,
            Top = pos.Top,
            Width = pos.Width,
            Height = pos.Height,
            WindowState = pos.WindowState
        };
    }

    #region USB 連接設定更新方法

    /// <summary>
    /// 更新 USB Vendor ID
    /// </summary>
    public async Task UpdateUsbVendorIdAsync(string vendorId, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.VendorId != vendorId)
            {
                _settings.UsbConnection.VendorId = vendorId;
                await SaveAndNotifyAsync("UsbConnection.VendorId", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新 USB Product ID
    /// </summary>
    public async Task UpdateUsbProductIdAsync(string productId, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.ProductId != productId)
            {
                _settings.UsbConnection.ProductId = productId;
                await SaveAndNotifyAsync("UsbConnection.ProductId", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新自動連接設定
    /// </summary>
    public async Task UpdateAutoConnectAsync(bool enabled, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.AutoConnectEnabled != enabled)
            {
                _settings.UsbConnection.AutoConnectEnabled = enabled;
                await SaveAndNotifyAsync("UsbConnection.AutoConnectEnabled", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新日誌記錄設定
    /// </summary>
    public async Task UpdateLoggingEnabledAsync(bool enabled, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.LoggingEnabled != enabled)
            {
                _settings.UsbConnection.LoggingEnabled = enabled;
                await SaveAndNotifyAsync("UsbConnection.LoggingEnabled", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新選擇的通訊協定
    /// </summary>
    public async Task UpdateSelectedProtocolAsync(string protocol, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.SelectedProtocol != protocol)
            {
                _settings.UsbConnection.SelectedProtocol = protocol;
                await SaveAndNotifyAsync("UsbConnection.SelectedProtocol", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新選擇的傳輸層
    /// </summary>
    public async Task UpdateSelectedTransportAsync(string transport, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.UsbConnection.SelectedTransport != transport)
            {
                _settings.UsbConnection.SelectedTransport = transport;
                await SaveAndNotifyAsync("UsbConnection.SelectedTransport", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    #endregion

    #region 視窗佈局設定更新方法

    /// <summary>
    /// 儲存視窗位置
    /// </summary>
    /// <param name="windowName">視窗名稱 ("MainWindow" 或 "ConsoleWindow")</param>
    /// <param name="position">視窗位置資訊</param>
    public async Task SaveWindowPositionAsync(string windowName, WindowPosition position, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            WindowPosition? target = windowName switch
            {
                "MainWindow" => _settings.WindowLayout.MainWindow,
                "ConsoleWindow" => _settings.WindowLayout.ConsoleWindow,
                _ => null
            };

            if (target != null)
            {
                bool changed = false;
                if (target.Left != position.Left) { target.Left = position.Left; changed = true; }
                if (target.Top != position.Top) { target.Top = position.Top; changed = true; }
                if (target.Width != position.Width) { target.Width = position.Width; changed = true; }
                if (target.Height != position.Height) { target.Height = position.Height; changed = true; }
                if (target.WindowState != position.WindowState) { target.WindowState = position.WindowState; changed = true; }

                if (changed)
                {
                    await SaveAndNotifyAsync($"WindowLayout.{windowName}", sender);
                }
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 更新控制台視窗可見性
    /// </summary>
    public async Task UpdateConsoleWindowVisibleAsync(bool visible, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.WindowLayout.ConsoleWindowVisible != visible)
            {
                _settings.WindowLayout.ConsoleWindowVisible = visible;
                await SaveAndNotifyAsync("WindowLayout.ConsoleWindowVisible", sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    #endregion

    #region 其他系統設定更新方法

    /// <summary>
    /// 更新防止休眠模式
    /// </summary>
    public async Task UpdatePreventSleepModeAsync(bool enabled, object? sender = null)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_settings.PreventSleepMode != enabled)
            {
                _settings.PreventSleepMode = enabled;
                await SaveAndNotifyAsync(nameof(SystemSettings.PreventSleepMode), sender);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    #endregion

    /// <summary>
    /// 儲存配置並通知訂閱者
    /// </summary>
    private async Task SaveAndNotifyAsync(string changedProperty, object? sender)
    {
        try
        {
            await Task.Run(() => SystemSettings.Save(_settings, _configPath));
            _logger.Debug($"使用者偏好設定已儲存: {changedProperty} changed");

            // 觸發事件通知訂閱者
            var settingsClone = CloneSettings();
            PreferenceChanged?.Invoke(sender ?? this, new PreferenceChangedEventArgs(settingsClone, changedProperty));
        }
        catch (Exception ex)
        {
            _logger.Error($"儲存使用者偏好設定失敗: {ex.Message}");
        }
    }
}

/// <summary>
/// 使用者偏好設定變更事件參數
/// </summary>
public class PreferenceChangedEventArgs : EventArgs
{
    /// <summary>
    /// 變更後的完整設定
    /// </summary>
    public SystemSettings Settings { get; }

    /// <summary>
    /// 變更的屬性名稱
    /// </summary>
    public string ChangedProperty { get; }

    public PreferenceChangedEventArgs(SystemSettings settings, string changedProperty)
    {
        Settings = settings;
        ChangedProperty = changedProperty;
    }
}
