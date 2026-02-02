# OPT-6: Configuration Architecture

## 概述

OPT-6 將 I2C、UART、PWM 三個獨立的配置檔案整合到 `appsettings.json`，並建立統一的配置服務架構。

## 架構設計

### 配置服務層次結構

```
IConfigService<T>                    ← 統一介面
    ↓
BaseConfigService<T>                 ← 抽象基礎類別（共用邏輯）
    ↓
├── I2cConfigService                 ← I2C 配置服務
├── UartConfigService                ← UART 配置服務
└── PwmConfigService                 ← PWM 配置服務
    ↓
SystemSettings (appsettings.json)         ← 統一儲存
    ├── I2c: I2cConfig
    ├── Uart: UartConfig
    └── Pwm: PwmConfig
```

### ConfigurationManager

負責統一初始化和自動遷移：

```csharp
public class ConfigurationManager
{
    // 在 App.xaml.cs 啟動時調用
    public async Task InitializeAsync()
    {
        // 1. 檢測舊配置檔案 (i2cconfig.json, uartconfig.json, pwmconfig.json)
        // 2. 自動遷移到 appsettings.json
        // 3. 備份舊檔案為 .bak
        // 4. 載入所有配置服務
    }
}
```

## 配置遷移流程

### 首次啟動（有舊配置）

1. 偵測到 `i2cconfig.json`、`uartconfig.json`、`pwmconfig.json`
2. 載入舊配置內容
3. 寫入 `appsettings.json` 對應的巢狀屬性
4. 將舊檔案重命名為 `.bak`（保留備份）
5. 完成遷移

### 後續啟動

直接從 `appsettings.json` 載入配置

## 使用配置服務

### 在 ViewModel 中注入

```csharp
public class UartTestViewModel : ObservableObject
{
    private readonly UartConfigService _uartConfigService;

    public UartTestViewModel(UartConfigService uartConfigService)
    {
        _uartConfigService = uartConfigService;
    }

    // 讀取配置
    var config = _uartConfigService.CurrentConfig;

    // 更新配置
    await _uartConfigService.UpdateBaudRateAsync(9600);
}
```

### 事件驅動同步（跨視圖）

```csharp
// 訂閱配置變更事件
_i2cConfigService.I2cConfigChanged += OnI2cConfigChanged;

// 處理配置變更
private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
{
    if (sender == this) return; // 避免循環通知

    // 更新 UI
    Clock = e.Config.Clock;
}
```

## 新增配置服務

### 步驟

1. 建立配置模型類別 (繼承自 `Models/` 目錄)
2. 建立配置服務（繼承 `BaseConfigService<T>`）
3. 在 `SystemSettings.cs` 新增巢狀屬性
4. 在 `ServiceCollectionExtensions` 註冊為 Singleton
5. 在 `ConfigurationManager` 加入遷移邏輯（若需要）

### 範例

```csharp
// 1. 配置模型
public class GpioConfig
{
    public int Pin { get; set; }
    public string Mode { get; set; }
}

// 2. 配置服務
public class GpioConfigService : BaseConfigService<GpioConfig>
{
    protected override GpioConfig GetConfigFromSettings(SystemSettings settings)
        => settings.Gpio ?? new();

    protected override void SetConfigToSettings(SystemSettings settings, GpioConfig config)
        => settings.Gpio = config;
}

// 3. SystemSettings.cs
public GpioConfig Gpio { get; set; } = new();

// 4. ServiceCollectionExtensions.cs
services.AddSingleton<GpioConfigService>();
```

## 優勢

- ✅ **單一配置檔案**：簡化部署和版本控制
- ✅ **模組化設計**：各配置服務獨立，易於維護
- ✅ **事件驅動同步**：跨視圖參數自動同步
- ✅ **自動遷移**：向後兼容舊配置檔案
- ✅ **統一架構**：所有配置服務使用相同模式

## 注意事項

- 配置服務必須註冊為 **Singleton**（確保全域唯一）
- 使用 `Debug.WriteLine` 記錄啟動階段事件（避免 OPT-4 死鎖）
- 舊配置檔案會被備份為 `.bak`，不會被刪除

## 已知問題與修復

### ⚠️ 死鎖問題（已修復）

**問題描述**：應用程式在啟動時卡住，兩個進度對話框重疊顯示。

**根本原因**：`BaseConfigService<T>` 中的 `UpdateConfigAsync()` 方法造成**重複鎖定**：

```csharp
// ❌ 錯誤：重複獲取同一個鎖
protected async Task UpdateConfigAsync(Action<T> updateAction, object? sender = null)
{
    await _lock.WaitAsync();  // ← 第一次獲取鎖
    try
    {
        updateAction(_currentConfig);
        await SaveAsync();  // ← SaveAsync() 又嘗試獲取同一個鎖！死鎖！
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**原因分析**：
- `SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
- 同一個線程不能兩次獲取同一個 `SemaphoreSlim`
- 第二次 `WaitAsync()` 會永遠等待，造成死鎖

**修復方案**：建立不帶鎖的核心方法 `SaveAsyncCore()`

```csharp
// ✅ 正確：分離帶鎖和不帶鎖的方法
public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try
    {
        await SaveAsyncCore();  // 調用不帶鎖的核心方法
    }
    finally
    {
        _lock.Release();
    }
}

private async Task SaveAsyncCore()  // 不帶鎖的核心實現
{
    var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
    SetConfigToSettings(settings, _currentConfig);
    await Task.Run(() => SystemSettings.Save(settings, _configFilePath));
}

protected async Task UpdateConfigAsync(Action<T> updateAction, object? sender = null)
{
    await _lock.WaitAsync();
    try
    {
        updateAction(_currentConfig);
        await SaveAsyncCore();  // ✅ 調用不帶鎖的核心方法，避免重複鎖定
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**經驗教訓**：
- 在非同步方法中使用 `SemaphoreSlim` 時，務必避免在鎖內部調用其他也會獲取同一個鎖的方法
- 使用 "Core" 模式分離帶鎖和不帶鎖的實現
- C# 的 `lock` 關鍵字是可重入的，但 `SemaphoreSlim` 不是

## 配置檔案架構（2026-01-28 更新）

### appsettings.json 位置變更

`appsettings.json` 已從 `configuration/` 資料夾移至專案根目錄：

```
專案結構：
GmtTestTool/
├── appsettings.json              ← 主要配置檔（OPT-6 統一配置）
├── configuration/
│   ├── usbconfig.json            ← USB 配置（嵌入式資源）
│   ├── gpioconfig.json           ← GPIO 配置
│   └── *.json.bak                ← 遷移備份

輸出目錄：
bin/Debug/net9.0-windows/
├── appsettings.json              ← 從根目錄複製
└── configuration/
    └── gpioconfig.json           ← GPIO 配置
```

**影響的檔案**：
- `Models/SystemSettings.cs`: 預設路徑更新為 `BaseDirectory/appsettings.json`
- `Services/Infrastructure/BaseConfigService.cs`: 配置檔案路徑更新
- `Services/Infrastructure/ConfigurationManager.cs`: 遷移目標路徑更新
- `GmtTestTool.csproj`: 新增根目錄 `appsettings.json` 複製規則

### usbconfig.json 嵌入式資源

`configuration/usbconfig.json` 已設為嵌入式資源，不再複製到輸出目錄：

**配置**：
```xml
<!-- GmtTestTool.csproj -->
<EmbeddedResource Include="configuration\usbconfig.json">
  <CopyToOutputDirectory>Never</CopyToOutputDirectory>
</EmbeddedResource>

<None Update="configuration\usbconfig.json">
  <CopyToOutputDirectory>Never</CopyToOutputDirectory>
</None>
```

**載入機制**：
- 優先從檔案系統載入（允許使用者覆蓋）
- 若檔案不存在，從嵌入式資源載入
- 使用 `EmbeddedResourceHelper.LoadJsonFile(filePath, "configuration")`

**影響的檔案**：
- `Helpers/EmbeddedResourceHelper.cs`: 新增 `resourceFolder` 參數支援
- `Models/SystemConfig.cs`: 使用 `EmbeddedResourceHelper` 載入配置
- `Services/Infrastructure/UsbDeviceManager.cs`: 移除 `File.Exists()` 檢查
- `ViewModels/UsbConnectionViewModel.cs`: 移除 `File.Exists()` 檢查

### RegisterViewViewModel UART 配置遷移

`RegisterViewViewModel` 已完成 OPT-6 遷移，不再直接存取 `uartconfig.json`：

**變更**：
- ❌ 移除：`SaveUartSettings()` 方法（直接檔案存取）
- ✅ 新增：注入 `UartConfigService`
- ✅ 新增：`OnUartConfigChanged()` 事件處理器
- ✅ 更新：屬性變更處理器使用 `UartConfigService.UpdateXxxAsync()`

**優點**：
- 統一使用 OPT-6 配置服務架構
- 跨視圖參數自動同步（RegisterView ↔ UART Test View）
- 配置持久化到 `appsettings.json`

## 相關文件

- [CLAUDE.md](../CLAUDE.md) - 主要開發指南
- [BaseConfigService.cs](../Services/Infrastructure/BaseConfigService.cs) - 基礎配置服務實作
- [ConfigurationManager.cs](../Services/Infrastructure/ConfigurationManager.cs) - 配置管理器

---

**最後更新**：2026-01-28
**相關 Commit**：OPT-6 配置整合架構與死鎖修復
