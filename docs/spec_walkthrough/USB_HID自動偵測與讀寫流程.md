# USB HID 自動偵測與讀寫流程

本文件說明本專案中 USB HID 裝置的自動偵測機制、連接流程、熱插拔監控，以及如何讀寫 HID 裝置。

## 目錄

- [系統架構](#系統架構)
- [自動偵測流程](#自動偵測流程)
- [連接建立流程](#連接建立流程)
- [熱插拔監控機制](#熱插拔監控機制)
- [讀寫 HID 裝置](#讀寫-hid-裝置)
- [HID 協議格式](#hid-協議格式)
- [HidReportParser 架構](#hidreportparser-架構)
- [Boot Mode 保護機制](#boot-mode-保護機制)
- [固件更新協定](#固件更新協定)
- [執行緒安全機制](#執行緒安全機制)
- [事件處理機制](#事件處理機制)
- [錯誤處理與重連](#錯誤處理與重連)

---

## 系統架構

本專案的 USB HID 通訊系統採用**多層分離架構**設計，將協定層與傳輸層完全解耦：

```
┌─────────────────────────────────────────────────────────┐
│ UI 層：UsbConnectionViewModel                          │  ← ViewModel（UI 邏輯）
├─────────────────────────────────────────────────────────┤
│ 服務層：UsbDeviceManager (Singleton)                   │  ← 裝置管理器（單例）
├─────────────────────────────────────────────────────────┤
│ 應用層：UsbHidService (向後兼容包裝)                     │  ← IHardwareInterface 實作
│         ↓                                               │
│ 協定層：UartOverHidService / I2cOverHidService       │  ← 協定實作（UART/I2C）
│         ↓                                               │
│ 傳輸層：UsbHidTransport / UsbCdcTransport              │  ← ITransportLayer 實作
│         ↓                                               │
│ 底層操作：HidDeviceInstance / SerialPort                │  ← HID/COM 底層操作
└─────────────────────────────────────────────────────────┘
```

### 各層職責

| 層級 | 類別 | 職責 |
|------|------|------|
| **UI 層** | `UsbConnectionViewModel` | 管理 UI 狀態、裝置列表、使用者互動 |
| **服務層** | `UsbDeviceManager` | 管理全域連接、監控插拔、事件分發 |
| **應用層** | `UsbHidService` | 向後兼容包裝層，委託給協定層 |
| **協定層** | `UartOverHidService` | UART 協定實作（R:/W: 命令格式） |
| | `I2cOverHidService` | I2C 協定實作（I2C_READ/WRITE 命令） |
| **傳輸層** | `UsbHidTransport` | USB/HID 傳輸實作（封裝 HidDeviceInstance） |
| | `UsbCdcTransport` | USB/CDC 傳輸實作（封裝 SerialPort） |
| **底層操作** | `HidDeviceInstance` | HID 報告收發、認證、背景讀取（使用 HidSharp） |
| | `SerialPort` | 虛擬 COM 埠操作（.NET System.IO.Ports） |

### 架構優勢

- ✅ **關注點分離**：協定邏輯與傳輸機制完全解耦
- ✅ **彈性組合**：支援 UART over USB/HID、I2C over USB/HID、UART over USB/CDC
- ✅ **易於擴展**：新增協定或傳輸層只需實作對應介面
- ✅ **向後兼容**：UsbHidService 保持原有 API，內部使用新架構
- ✅ **測試友善**：每層可獨立測試和模擬

---

## 自動偵測流程

### 1. 應用程式啟動時

當應用程式啟動時，會自動執行以下步驟：

```mermaid
graph TD
    A[App.OnStartup] --> B[註冊 DI 服務]
    B --> C[建立 MainViewModel]
    C --> D[建立 UsbConnectionViewModel]
    D --> E[載入 usbconfig.json 配置]
    E --> F[自動呼叫 ScanDevicesAsync]
    F --> G{掃描到裝置?}
    G --> H[啟動全域監控 StartGlobalMonitoring]
    H --> I{裝置已插入?}
    I -->|是| J[立即嘗試自動連接]
    I -->|否| K[持續監控，等待插入]
    J --> L{連接成功?}
    L -->|是| M[開始裝置級別監控 StartMonitoring]
    L -->|否| K
    K --> N{檢測到插入?}
    N -->|是| J
    N -->|否| K
    M --> O{檢測到拔除?}
    O -->|是| K
    O -->|否| M
```

**關鍵改進**：

- ✅ 使用**全域監控**（500ms 輪詢）持續監測 USB 插拔
- ✅ **無論裝置是否插入**都會啟動監控
- ✅ 裝置已插入時**立即連接**，無需等待狀態改變
- ✅ 裝置拔除後重新插入時**自動重新連接**

### 2. 程式碼實作

#### UsbConnectionViewModel 初始化

```csharp
public UsbConnectionViewModel(UsbDeviceManager usbDeviceManager, ILogger logger)
{
    _usbDeviceManager = usbDeviceManager;
    _logger = logger;

    // 訂閱連接狀態變更事件
    _usbDeviceManager.ConnectionStateChanged += OnConnectionStateChanged;
    _usbDeviceManager.DeviceConnected += OnDeviceConnected;
    _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;

    // 從 usbconfig.json 載入 VID/PID 和自動連接設定
    LoadVidPidFromSystemConfig();

    // 延遲到 UI 執行緒上執行自動掃描
    Application.Current?.Dispatcher.InvokeAsync(async () => await ScanDevicesAsync());
}
```

**位置**：`ViewModels/UsbConnectionViewModel.cs:68-86`

#### 自動掃描裝置（支援過濾）

```csharp
[RelayCommand]
private async Task ScanDevicesAsync()
{
    IsScanning = true;
    ConnectionStatus = "正在掃描 USB 裝置...";

    // 呼叫 UsbDeviceManager 掃描（會自動使用 usbconfig.json 中的過濾器）
    var devices = await _usbDeviceManager.ScanDevicesAsync();

    ConnectionStatus = $"找到 {devices.Count} 個 USB HID 裝置";

    // 自動選中第一個裝置
    if (devices.Count > 0 && SelectedDevice == null)
    {
        SelectedDevice = devices[0];
    }

    // 掃描完成後嘗試自動連接
    await TryAutoConnectAsync();

    IsScanning = false;
}
```

**位置**：`ViewModels/UsbConnectionViewModel.cs:91-111`

#### 裝置過濾機制

**UsbDeviceManager.ScanDevicesAsync()** - 使用過濾器掃描

```csharp
public async Task<List<HidDeviceInfo>> ScanDevicesAsync()
{
    return await Task.Run(() =>
    {
        var devices = new List<HidDeviceInfo>();

        // 從 usbconfig.json 載入過濾器清單
        var systemConfig = SystemConfigLoader.LoadSystemConfig();
        var filterDevices = systemConfig?.ScanDevices;

        if (filterDevices == null || filterDevices.Count == 0)
        {
            _logger.Warning("usbconfig.json 中未設定 ScanDevices 過濾器，掃描所有裝置");
            // 掃描所有裝置（不建議，可能造成系統不穩定）
            var allDevices = DeviceList.Local.GetHidDevices();
            // ... 處理所有裝置
        }
        else
        {
            _logger.Information($"使用過濾器掃描 {filterDevices.Count} 個指定的 VID/PID 組合");

            // 僅掃描過濾器中指定的裝置
            foreach (var filter in filterDevices)
            {
                _logger.Debug($"掃描裝置：VID=0x{filter.VendorId:X4}, PID=0x{filter.ProductId:X4}");

                var matchedDevices = DeviceList.Local.GetHidDevices(filter.VendorId, filter.ProductId);
                foreach (var device in matchedDevices)
                {
                    devices.Add(new HidDeviceInfo
                    {
                        VendorId = device.VendorID,
                        ProductId = device.ProductID,
                        Manufacturer = device.GetManufacturer(),
                        ProductName = device.GetProductName(),
                        SerialNumber = device.GetSerialNumber(),
                        DevicePath = device.DevicePath
                    });
                }
            }
        }

        _logger.Information($"掃描完成，找到 {devices.Count} 個裝置");
        return devices;
    });
}
```

**位置**：`Services/UsbDeviceManager.cs:85-150`

#### usbconfig.json 過濾器配置

**配置範例**：

```json
{
  "vid": 4660,
  "pid": 22136,
  "enableAutoConnect": true,
  "authCommand": "AUTH:MySecretKey\n",
  "authResponse": "OK",
  "scanDevices": [
    {
      "vendorId": 4660,
      "productId": 22136,
      "useReportHeader": true
    },
    {
      "vendorId": 1234,
      "productId": 5678,
      "useReportHeader": false
    }
  ]
}
```

| 欄位 | 說明 | 範例 |
|------|------|------|
| `scanDevices` | 掃描過濾器陣列 | 列表中的 VID/PID 組合 |
| `vendorId` | Vendor ID（十進位） | `4660` (0x1234) |
| `productId` | Product ID（十進位） | `22136` (0x5678) |
| `useReportHeader` | 是否使用報告頭 | `true` 或 `false` |

**優勢**：

- ✅ **避免系統裝置**：防止掃描鍵盤、滑鼠等受保護的 HID 裝置
- ✅ **提升效能**：僅掃描指定的裝置，加快掃描速度
- ✅ **防止錯誤**：避免嘗試開啟系統關鍵裝置導致錯誤
- ✅ **靈活配置**：可在 usbconfig.json 中動態調整過濾器

#### 全域監控機制

**UsbDeviceManager.StartGlobalMonitoring()** - 全域插拔監控（支援多裝置）

```csharp
public void StartGlobalMonitoring(List<Models.UsbDeviceInfo> monitorDevices)
{
    _monitorDevices = monitorDevices;

    // 初始化每個裝置的狀態追蹤
    _deviceStates.Clear();
    foreach (var device in monitorDevices)
    {
        var key = (device.VendorId, device.ProductId);
        bool isAvailable = CheckDeviceAvailable(device.VendorId, device.ProductId);
        _deviceStates[key] = isAvailable;

        _logger.Information($"全域監控已加入裝置：VID=0x{device.VendorId:X4}, " +
                           $"PID=0x{device.ProductId:X4}, UseReportHeader={device.UseReportHeader}");
    }

    // 停止現有的全域監控定時器
    _globalMonitorTimer?.Dispose();

    // 建立新的全域監控定時器（每 500ms 檢查一次）
    _globalMonitorTimer = new Timer(GlobalMonitorCallback, null, 0, 500);

    _logger.Information($"全域 USB 監控已啟動，監控 {monitorDevices.Count} 個裝置");

    // 檢查是否有裝置已經可用
    foreach (var device in monitorDevices)
    {
        var key = (device.VendorId, device.ProductId);
        if (_deviceStates[key] && !IsConnected)
        {
            _logger.Information($"裝置已存在，觸發插入事件：VID=0x{device.VendorId:X4}, PID=0x{device.ProductId:X4}");

            // 觸發 DevicePluggedIn 事件
            DevicePluggedIn?.Invoke(this, (device.VendorId, device.ProductId, device.UseReportHeader));
            break; // 只連接第一個可用裝置
        }
    }
}
```

**位置**：`Services/UsbDeviceManager.cs:389-433`

**重要變更**：

- 🔄 **簽章變更**：從 `(int vid, int pid, ...)` 改為 `(List<UsbDeviceInfo> monitorDevices)`
- ✨ **多裝置支援**：同時監控多個 VID/PID 組合
- ✨ **UseReportHeader 標誌**：每個裝置可配置是否使用報告頭
- ✨ **DevicePluggedIn 事件**：攜帶 `(vid, pid, useReportHeader)` 元組參數
- 🗺️ **狀態追蹤**：使用 `Dictionary<(int vid, int pid), bool>` 追蹤每個裝置狀態

**GlobalMonitorCallback()** - 監控回調函數

```csharp
private void GlobalMonitorCallback(object? state)
{
    try
    {
        bool isCurrentlyAvailable = CheckDeviceAvailable(_monitorVid, _monitorPid);

        // 檢查裝置狀態是否改變
        if (isCurrentlyAvailable != _lastDeviceAvailable)
        {
            _lastDeviceAvailable = isCurrentlyAvailable;

            if (isCurrentlyAvailable)
            {
                _logger.Information($"檢測到 USB 裝置插入：VID=0x{_monitorVid:X4}, PID=0x{_monitorPid:X4}");

                // 如果啟用自動連接且目前未連接，嘗試連接
                if (_isGlobalMonitoring && !IsConnected)
                {
                    _logger.Information("嘗試自動連接到新插入的裝置...");

                    // 在非 UI 執行緒上執行連接
                    Task.Run(() =>
                    {
                        bool success = Connect(_monitorVid, _monitorPid, _monitorAuthCommand, _monitorAuthResponse);
                        if (success)
                        {
                            _logger.Notice($"自動連接成功：VID=0x{_monitorVid:X4}, PID=0x{_monitorPid:X4}");

                            // 開始裝置級別的監控（偵測拔除）
                            StartMonitoring();
                        }
                        else
                        {
                            _logger.Warning("自動連接失敗");
                        }
                    });
                }
            }
            else
            {
                _logger.Warning($"檢測到 USB 裝置拔除：VID=0x{_monitorVid:X4}, PID=0x{_monitorPid:X4}");
            }
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"全域監控時發生錯誤：{ex.Message}");
    }
}
```

**位置**：`Services/UsbDeviceManager.cs:310-358`

**關鍵特性**：

1. **雙層監控架構**：
   - 全域監控：無論是否連接，持續監測目標裝置（500ms 輪詢）
   - 裝置級監控：連接成功後，監測該裝置的拔除事件
2. **即時連接**：裝置已插入時立即連接，無需等待狀態改變
3. **狀態改變觸發**：僅在插拔狀態改變時執行操作，避免重複連接
4. **背景執行**：連接操作在背景執行緒進行，不阻塞監控定時器

#### 啟動全域監控邏輯

```csharp
private async Task TryStartGlobalMonitoringAsync()
{
    // 檢查是否啟用自動連接
    if (!IsAutoConnectEnabled)
    {
        _logger.Debug("自動連接已停用，跳過全域監控");
        return;
    }

    try
    {
        // 等待一小段時間，確保掃描完全完成
        await Task.Delay(500);

        // 使用從 usbconfig.json 載入的配置值（而不是 UI 顯示的值）
        int vid = _configuredVid;
        int pid = _configuredPid;

        if (vid == 0 || pid == 0)
        {
            _logger.Warning($"未從 usbconfig.json 載入有效的 VID/PID (VID={vid}, PID={pid})，跳過全域監控");
            return;
        }

        // 準備認證參數
        string? authCmd = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand;
        string? authResp = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse;

        // 啟動全域監控（無論裝置是否插入）
        _usbDeviceManager.StartGlobalMonitoring(vid, pid, authCmd, authResp, autoConnect: true);

        // 檢查設備是否已經可用
        bool isAvailable = _usbDeviceManager.CheckDeviceAvailable(vid, pid);
        if (isAvailable)
        {
            _logger.Information($"檢測到配置的 USB 設備 (VID=0x{vid:X4}, PID=0x{pid:X4})，全域監控將自動嘗試連接...");
            ConnectionStatus = "檢測到 USB 裝置，正在自動連接...";
        }
        else
        {
            _logger.Information($"全域 USB 監控已啟動，等待裝置插入 (VID=0x{vid:X4}, PID=0x{pid:X4})...");
            ConnectionStatus = "等待 USB 裝置插入...";
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"啟動全域監控時發生錯誤: {ex.Message}");
    }
}
```

**位置**：`ViewModels/UsbConnectionViewModel.cs:314-362`

### 3. usbconfig.json 配置檔

自動連接需要 `usbconfig.json` 檔案包含以下內容：

```json
{
  "vid": 4660,
  "pid": 22136,
  "enableAutoConnect": true,
  "authCommand": "AUTH:MySecretKey\n",
  "authResponse": "OK"
}
```

| 欄位 | 說明 | 範例 |
|------|------|------|
| `vid` | Vendor ID（十進位） | `4660` (0x1234) |
| `pid` | Product ID（十進位） | `22136` (0x5678) |
| `enableAutoConnect` | 是否啟用自動連接 | `true` 或 `false` |
| `authCommand` | 認證命令（可選） | `"AUTH:MySecretKey\n"` |
| `authResponse` | 預期認證回應（可選） | `"OK"` |

---

## 連接建立流程

### 1. 連接流程圖

```mermaid
sequenceDiagram
    participant UI as UsbConnectionViewModel
    participant Mgr as UsbDeviceManager
    participant Dev as HidDeviceInstance
    participant HW as HidSharp

    UI->>Mgr: Connect(vid, pid, authCmd, authResp)
    Mgr->>Mgr: 建立 HidDeviceConfig
    Mgr->>Dev: new HidDeviceInstance(config)
    Mgr->>Dev: 訂閱事件（ConnectionStateChanged, AuthenticationFailed, LogMessageReceived）
    Mgr->>Dev: Connect()
    Dev->>HW: DeviceList.Local.GetHidDevices(vid, pid)
    HW-->>Dev: 返回 HidDevice
    Dev->>HW: device.Open()
    HW-->>Dev: 返回 HidStream
    Dev->>Dev: 執行認證 AuthenticateDeviceAsync()
    Dev->>HW: WriteAsync(認證命令)
    Dev->>HW: ReadAsync(認證回應)
    HW-->>Dev: 返回回應資料
    Dev->>Dev: 驗證回應是否正確
    alt 認證成功
        Dev->>Mgr: 觸發 ConnectionStateChanged(Connected)
        Dev->>Mgr: 觸發 DeviceConnected 事件
        Mgr->>UI: 更新連接狀態
    else 認證失敗
        Dev->>Mgr: 觸發 ConnectionStateChanged(Detected)
        Dev->>Mgr: 觸發 AuthenticationFailed 事件
    end
```

### 2. 程式碼實作

#### UsbDeviceManager.Connect()

```csharp
public bool Connect(int vid, int pid, string? authCommand = null, string? authResponse = null)
{
    // 如果已有裝置連接，先斷開
    if (_currentDevice != null)
    {
        Disconnect();
    }

    // 建立裝置配置
    var config = new HidDeviceConfig
    {
        VendorId = vid,
        ProductId = pid,
        AuthenticationCommand = authCommand,
        ExpectedAuthResponse = authResponse,
        AuthenticationTimeout = 1000,
        ReadTimeout = 100,
        MonitorInterval = 500,
        ReportSize = 64,
        EnableBackgroundReading = false,  // 預設不啟用背景讀取
        OnDeviceConnected = async () =>
        {
            _logger.Information($"USB 裝置已連接並認證：VID=0x{vid:X4}, PID=0x{pid:X4}");
            DeviceConnected?.Invoke(this, $"VID:0x{vid:X4} PID:0x{pid:X4}");
        },
        OnDeviceRemoved = async () =>
        {
            _logger.Warning("USB 裝置已物理移除");
            DeviceDisconnected?.Invoke(this, EventArgs.Empty);
        }
    };

    // 建立裝置實例
    _currentDevice = new HidDeviceInstance(config);

    // 訂閱事件
    _currentDevice.ConnectionStateChanged += OnDeviceConnectionStateChanged;
    _currentDevice.AuthenticationFailed += OnDeviceAuthenticationFailed;
    _currentDevice.LogMessageReceived += OnDeviceLogMessageReceived;

    // 嘗試連接
    bool success = _currentDevice.Connect();

    if (!success)
    {
        _logger.Error("USB 裝置連接失敗");
        Disconnect();  // 清理資源
        return false;
    }

    _logger.Information("USB 裝置連接成功，等待認證...");
    return true;
}
```

**位置**：`Services/UsbDeviceManager.cs:106-169`

#### HidDeviceInstance.Connect()

```csharp
public bool Connect()
{
    try
    {
        var deviceList = DeviceList.Local;
        _device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();

        if (_device == null)
        {
            LogMessage("未找到裝置");
            return false;
        }

        _stream = _device.Open();
        _lastKnownConnectionState = true;
        _isAuthenticated = false; // 重置認證狀態
        _isAutoConnectEnabled = true; // 手動連接時啟用自動連接

        LogMessage("裝置已連接，開始認證...");

        // 非同步執行認證
        Task.Run(async () => await AuthenticateDeviceAsync());

        return true;
    }
    catch (Exception ex)
    {
        LogMessage($"連接失敗：{ex.Message}");
        return false;
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:206-238`

#### 認證流程

```csharp
private async Task AuthenticateDeviceAsync()
{
    // 如果未配置認證，自動認證
    if (string.IsNullOrWhiteSpace(_config.AuthenticationCommand) ||
        string.IsNullOrWhiteSpace(_config.ExpectedAuthResponse))
    {
        _isAuthenticated = true;
        LogMessage("跳過認證（無認證配置）");
        ConnectionStateChanged?.Invoke(this, HidConnectionState.Connected);

        // 如果配置中啟用，自動開始背景讀取
        if (_config.EnableBackgroundReading)
        {
            StartBackgroundReading();
        }

        // 觸發使用者定義的成功連接非同步回調
        if (_config.OnDeviceConnected != null)
        {
            await _config.OnDeviceConnected();
        }
        return;
    }

    // 執行認證
    bool isAuthentic = await PerformAuthenticationAsync();
    _isAuthenticated = isAuthentic;

    if (!isAuthentic)
    {
        // 連接了錯誤的裝置 - 保持串流開啟但標記為已檢測（未認證）
        AuthenticationFailed?.Invoke(this, "裝置認證失敗：回應不正確");
        LogMessage("認證失敗 - 裝置已檢測但未認證");

        // 保持串流開啟，通知為 Detected 狀態
        ConnectionStateChanged?.Invoke(this, HidConnectionState.Detected);
    }
    else
    {
        LogMessage("認證成功");
        // 認證成功 - 觸發連接狀態為 Connected
        ConnectionStateChanged?.Invoke(this, HidConnectionState.Connected);

        // 如果配置中啟用，自動開始背景讀取
        if (_config.EnableBackgroundReading)
        {
            StartBackgroundReading();
        }

        // 觸發使用者定義的成功連接非同步回調
        if (_config.OnDeviceConnected != null)
        {
            await _config.OnDeviceConnected();
        }
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:434-501`

### 3. 連接狀態

系統使用 `HidConnectionState` 列舉表示連接狀態：

```csharp
public enum HidConnectionState
{
    Disconnected,  // 未找到裝置或開啟失敗
    Detected,      // 裝置成功開啟但認證失敗
    Connected      // 裝置成功開啟並認證
}
```

| 狀態 | 說明 | 可執行操作 |
|------|------|----------|
| `Disconnected` | 裝置未連接或已斷開 | 無 |
| `Detected` | 裝置已開啟但認證失敗 | 無法讀寫（需認證） |
| `Connected` | 裝置已連接並認證成功 | 可讀寫暫存器 |

---

## 熱插拔監控機制

### 雙層監控架構

本系統採用**雙層監控架構**，確保無論裝置是否連接都能即時偵測插拔事件：

| 監控層級 | 觸發時機 | 職責 | 實現位置 |
|---------|---------|------|---------|
| **全域監控** | 應用程式啟動時 | 監測目標裝置（VID/PID）是否插入系統 | `UsbDeviceManager.StartGlobalMonitoring()` |
| **裝置級監控** | 連接成功後 | 監測已連接裝置是否拔除 | `HidDeviceInstance.StartMonitoring()` |

**工作流程**：

1. 應用程式啟動 → 啟動**全域監控**（500ms 輪詢）
2. 檢測到裝置插入 → 自動連接 → 啟動**裝置級監控**（500ms 輪詢）
3. 檢測到裝置拔除 → 停止裝置級監控 → 繼續全域監控
4. 重新插入 → 自動重新連接 → 再次啟動裝置級監控

### 1. 全域監控流程（新增）

全域監控在應用程式啟動時啟動，無論裝置是否插入，持續監測目標裝置的插拔狀態：

```mermaid
graph TD
    A[啟動全域監控] --> B{裝置已插入?}
    B -->|是| C[立即嘗試連接]
    B -->|否| D[持續監控 500ms 輪詢]
    C --> E{連接成功?}
    E -->|是| F[啟動裝置級監控]
    E -->|否| D
    D --> G{檢測到插入?}
    G -->|是| C
    G -->|否| D
    F --> H{檢測到拔除?}
    H -->|是| I[停止裝置級監控]
    H -->|否| F
    I --> D
```

### 2. 裝置級監控流程

連接成功後，系統會啟動裝置級定時器（預設每 500ms）檢查裝置是否仍然存在：

```mermaid
graph TD
    A[StartMonitoring] --> B[建立 Timer]
    B --> C{每 500ms 檢查}
    C --> D[DeviceList.GetHidDevices]
    D --> E{裝置存在?}
    E -->|是| F{之前斷開?}
    E -->|否| G{之前連接?}
    F -->|是| H[自動重連 Connect]
    F -->|否| C
    G -->|是| I[關閉 Stream]
    G -->|否| C
    I --> J[清理狀態]
    J --> K[觸發 DeviceDisconnected 事件]
    K --> C
    H --> L{連接成功?}
    L -->|是| M[執行認證]
    L -->|否| C
    M --> N{認證成功?}
    N -->|是| O[觸發 DeviceConnected 事件]
    N -->|否| C
    O --> C
```

### 2. 程式碼實作

#### 開始監控

```csharp
public void StartMonitoring()
{
    // 停止現有的計時器
    _monitorTimer?.Dispose();

    // 檢查初始狀態
    var deviceList = DeviceList.Local;
    var device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();
    _lastKnownConnectionState = device != null;

    // 建立新計時器以檢查連接狀態（每 500ms）
    _monitorTimer = new Timer(CheckConnectionStatus, null, 0, _config.MonitorInterval);

    LogMessage($"開始監控 VID=0x{_config.VendorId:X4}, PID=0x{_config.ProductId:X4}");
}
```

**位置**：`Services/HidDeviceInstance.cs:174-191`

#### 檢查連接狀態

```csharp
private async Task CheckConnectionStatusAsync()
{
    var deviceList = DeviceList.Local;
    var device = deviceList.GetHidDevices(_config.VendorId, _config.ProductId).FirstOrDefault();
    bool isCurrentlyConnected = device != null;

    // 檢查狀態是否改變
    if (isCurrentlyConnected != _lastKnownConnectionState)
    {
        _lastKnownConnectionState = isCurrentlyConnected;

        // 如果裝置斷開，清理內部狀態
        if (!isCurrentlyConnected)
        {
            // 關閉串流前停止背景讀取
            if (_backgroundReadTask != null)
            {
                await StopBackgroundReadingAsync();
            }

            _stream?.Close();
            _stream = null;
            _device = null;
            _isAuthenticated = false; // 重置認證旗標

            LogMessage("裝置物理斷開");
            // 通知監聽器斷開連接
            ConnectionStateChanged?.Invoke(this, HidConnectionState.Disconnected);

            // 觸發使用者定義的裝置移除非同步回調
            if (_config.OnDeviceRemoved != null)
            {
                await _config.OnDeviceRemoved();
            }
        }
        else
        {
            LogMessage("裝置物理連接");
            // 裝置連接 - 如果啟用自動連接，則自動開啟並認證
            if (_isAutoConnectEnabled)
            {
                try
                {
                    if (Connect())
                    {
                        // Connect() 會自動觸發認證
                        // 認證結果將由 AuthenticateDeviceAsync() 處理
                    }
                }
                catch (Exception ex)
                {
                    LogMessage($"自動連接錯誤：{ex.Message}");
                }
            }
            else
            {
                LogMessage("自動連接已停用，裝置已檢測但不連接");
            }
        }
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:583-650`

### 3. 停止監控

```csharp
public void StopMonitoring()
{
    _monitorTimer?.Dispose();
    _monitorTimer = null;
    LogMessage("停止監控");
}
```

**位置**：`Services/HidDeviceInstance.cs:196-201`

---

## 讀寫 HID 裝置

### 1. 暫存器讀取流程（新架構）

```mermaid
sequenceDiagram
    participant App as Application
    participant Svc as UsbHidService
    participant Proto as UartOverHidService
    participant Trans as UsbHidTransport
    participant Dev as HidDeviceInstance
    participant HW as HID Device

    App->>Svc: ReadRegister(address)
    Svc->>Proto: ReadRegister(address)
    Proto->>Proto: 檢查 IsConnected
    Proto->>Proto: 建立命令 "R:ADDR\n"
    Proto->>Trans: SendCommandAsync(command)
    Trans->>Dev: SendCommandAsync(command)
    Dev->>Dev: 取得 semaphore 鎖
    Dev->>Dev: 格式化為 HID 報告
    Dev->>HW: WriteAsync(reportData)
    HW-->>Dev: 寫入成功
    Dev->>Dev: 釋放 semaphore 鎖
    Proto->>Trans: ReceiveResponseAsync()
    Trans->>Dev: ReadReportAsync()
    Dev->>Dev: 取得 semaphore 鎖
    Dev->>HW: ReadAsync(timeout=5s)
    HW-->>Dev: 返回報告資料
    Dev->>Dev: 釋放 semaphore 鎖
    Dev-->>Trans: 返回原始報告
    Trans->>Trans: 解析報告（提取 ADDR:VALUE）
    Trans-->>Proto: 返回回應字串
    Proto->>Proto: 解析回應（ParseReadResponse）
    Proto-->>Svc: 返回暫存器值
    Svc-->>App: 返回暫存器值
```

### 2. 讀取程式碼實作

#### UsbHidService.ReadRegister()（向後兼容包裝）

```csharp
public uint ReadRegister(uint address)
{
    // 委託給 UART 協定層
    return _uartProtocol.ReadRegister(address);
}
```

**位置**：`Services/UsbHidService.cs:66-69`

**說明**：UsbHidService 現在是一個薄包裝層，所有實際操作都委託給 `UartOverHidService`。

#### UartOverHidService.ReadRegister()（協定層實作）

```csharp
public uint ReadRegister(uint address)
{
    if (!IsConnected)
    {
        _logger.Warning("傳輸層未連接，無法讀取暫存器");
        throw new InvalidOperationException("傳輸層未連接");
    }

    _operationLock.Wait();
    try
    {
        // 計算顯示位數（十六進位字元數）
        int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
        int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

        // 建立讀取命令（格式：R:ADDR\n）
        string addressHex = address.ToString($"X{addressHexDigits}");
        string command = $"R:{addressHex}\n";

        _logger.Debug($"發送 UART 讀取命令：{command.TrimEnd()}");

        // 發送命令並讀取回應（透過傳輸層）
        var responseTask = SendCommandAndReadResponseAsync(command);
        responseTask.Wait();
        string response = responseTask.Result;

        // 解析回應
        uint value = ParseReadResponse(response, addressHex);

        string valueHex = value.ToString($"X{valueHexDigits}");
        _logger.Debug($"UART 讀取成功：位址=0x{addressHex}, 值=0x{valueHex}");
        return value;
    }
    catch (Exception ex)
    {
        _logger.Error($"UART 讀取暫存器時發生錯誤：{ex.Message}");
        throw;
    }
    finally
    {
        _operationLock.Release();
    }
}
```

**位置**：`Services/UartOverHidService.cs:44-86`

**說明**：協定層負責：

1. 建立 UART 協定格式的命令（R:ADDR\n）
2. 透過傳輸層發送命令並接收回應
3. 解析回應格式（支援 ADDR:VALUE 或 V:VALUE）
4. 處理錯誤回應（ERROR:message）

#### UsbHidTransport.ReceiveResponseAsync()（傳輸層實作）

```csharp
public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
{
    ThrowIfNotConnected();

    var device = _deviceManager.CurrentDevice;
    if (device == null)
        throw new InvalidOperationException("USB 裝置實例為 null");

    // 讀取原始 HID 報告
    var reportData = await device.ReadReportAsync(cancellationToken);

    // 解析回應（格式：[Header][Length][Reserved][Data...]）
    if (reportData.Length < 4)
        throw new InvalidOperationException("USB 回應太短");

    byte header = reportData[0];
    byte length = reportData[1];

    if (length == 0 || length > 61)
        throw new InvalidOperationException($"USB 回應長度無效：{length}");

    // 提取資料部分（跳過 Header、Length、Reserved）
    byte[] dataBytes = new byte[length];
    Array.Copy(reportData, 3, dataBytes, 0, length);

    // 轉換為字串
    string response = Encoding.ASCII.GetString(dataBytes).TrimEnd('\0', '\r', '\n');

    _logger.Debug($"USB HID 已接收回應：{response}");
    return response;
}
```

**位置**：`Services/UsbHidTransport.cs:103-133`

**說明**：傳輸層負責：

1. 從底層 HidDeviceInstance 讀取原始 HID 報告
2. 解析 HID 報告格式（提取 Data 部分）
3. 將位元組轉換為 ASCII 字串
4. 返回給協定層處理

### 3. 寫入程式碼實作

#### UsbHidService.WriteRegister()（向後兼容包裝）

```csharp
public void WriteRegister(uint address, uint value)
{
    // 委託給 UART 協定層
    _uartProtocol.WriteRegister(address, value);
}
```

**位置**：`Services/UsbHidService.cs:74-77`

#### UartOverHidService.WriteRegister()（協定層實作）

```csharp
public void WriteRegister(uint address, uint value)
{
    if (!IsConnected)
    {
        _logger.Warning("傳輸層未連接，無法寫入暫存器");
        throw new InvalidOperationException("傳輸層未連接");
    }

    _operationLock.Wait();
    try
    {
        // 計算顯示位數（十六進位字元數）
        int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
        int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

        // 建立寫入命令（格式：W:ADDR:VALUE\n）
        string addressHex = address.ToString($"X{addressHexDigits}");
        string valueHex = value.ToString($"X{valueHexDigits}");
        string command = $"W:{addressHex}:{valueHex}\n";

        _logger.Debug($"發送 UART 寫入命令：{command.TrimEnd()}");

        // 發送命令（不等待回應，透過傳輸層）
        var sendTask = _transport.SendCommandAsync(command);
        sendTask.Wait();

        _logger.Debug($"UART 寫入成功：位址=0x{addressHex}, 值=0x{valueHex}");
    }
    catch (Exception ex)
    {
        _logger.Error($"UART 寫入暫存器時發生錯誤：{ex.Message}");
        throw;
    }
    finally
    {
        _operationLock.Release();
    }
}
```

**位置**：`Services/UartOverHidService.cs:93-130`

### 4. 底層 HID 報告發送

#### HidDeviceInstance.SendCommandAsync()

```csharp
public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
{
    if (_stream == null)
        throw new InvalidOperationException("裝置未連接");

    if (!_isAuthenticated)
        throw new InvalidOperationException("裝置未認證");

    // 準備命令為位元組（使用 ISO-8859-1 保留所有位元組值）
    var cmdBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(command);
    const int maxDataPerPacket = 61; // 64 位元組 - Header(1) - Length(1) - Reserved(1) = 61 位元組用於資料

    await _hidLock.WaitAsync(cancellationToken);
    try
    {
        int offset = 0;
        int remaining = cmdBytes.Length;

        while (remaining > 0)
        {
            int chunkSize = Math.Min(remaining, maxDataPerPacket);
            var dataOut = new byte[_config.ReportSize + 1]; // +1 用於 Report ID

            dataOut[0] = 0x00; // Report ID（由 HID 驅動程式單獨發送）
            dataOut[1] = 0xA1; // Header
            dataOut[2] = (byte)chunkSize;
            dataOut[3] = 0x00; // Reserved

            Array.Copy(cmdBytes, offset, dataOut, 4, chunkSize);

            await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

            offset += chunkSize;
            remaining -= chunkSize;
        }
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:347-390`

#### HidDeviceInstance.ReadReportAsync()

```csharp
public async Task<byte[]> ReadReportAsync(CancellationToken cancellationToken = default)
{
    if (_stream == null)
        throw new InvalidOperationException("裝置未連接");

    if (!_isAuthenticated)
        throw new InvalidOperationException("裝置未認證");

    await _hidLock.WaitAsync(cancellationToken);
    try
    {
        // 使用超時讀取原始報告
        var dataIn = new byte[_config.ReportSize];
        using var timeoutCts = new CancellationTokenSource(_config.ReadTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            await _stream.ReadAsync(dataIn, 0, dataIn.Length, linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            if (timeoutCts.IsCancellationRequested)
                throw new TimeoutException("HID 讀取超時");
            throw;
        }

        return dataIn;
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:397-432`

---

## HID 協議格式

### 1. 報告結構

本系統使用 64 位元組的 HID 報告格式：

```
┌─────────────┬─────────┬─────────┬──────────┬────────────────────────┐
│  Report ID  │ Header  │ Length  │ Reserved │  Data (max 61 bytes)   │
├─────────────┼─────────┼─────────┼──────────┼────────────────────────┤
│   1 byte    │ 1 byte  │ 1 byte  │  1 byte  │      61 bytes          │
│   (0x00)    │ (0xA1)  │ (0-61)  │  (0x00)  │   (命令或回應資料)      │
└─────────────┴─────────┴─────────┴──────────┴────────────────────────┘
```

| 欄位 | 大小 | 說明 | 範例 |
|------|------|------|------|
| **Report ID** | 1 byte | HID 報告 ID（由 HID 驅動程式處理） | `0x00` |
| **Header** | 1 byte | 協議標頭（固定值） | `0xA1` |
| **Length** | 1 byte | 資料長度（0-61） | `0x08` |
| **Reserved** | 1 byte | 保留位元組（固定為 0） | `0x00` |
| **Data** | 0-61 bytes | 實際命令或回應資料 | `"R:0001\n"` |

### 2. 命令格式

#### 讀取暫存器

```
命令：R:ADDR\n
範例：R:0001\n
```

| 部分 | 說明 |
|------|------|
| `R:` | 讀取命令標識符 |
| `ADDR` | 暫存器位址（十六進位，大寫） |
| `\n` | 命令結束符 |

#### 寫入暫存器

```
命令：W:ADDR:VALUE\n
範例：W:0001:FF\n
```

| 部分 | 說明 |
|------|------|
| `W:` | 寫入命令標識符 |
| `ADDR` | 暫存器位址（十六進位，大寫） |
| `VALUE` | 要寫入的值（十六進位，大寫） |
| `\n` | 命令結束符 |

### 3. 回應格式

#### 成功讀取

```
回應：ADDR:VALUE
範例：0001:FF
```

#### 錯誤回應

```
回應：ERROR:錯誤訊息
範例：ERROR:Invalid address
```

### 4. 字元編碼

系統使用 **ISO-8859-1** 編碼來保留所有位元組值（0x00-0xFF）：

```csharp
var cmdBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(command);
```

這確保任何二進位值都能正確傳輸。

---

## HidReportParser 架構

### 1. 概述

`HidReportParser` 是事件驅動的 HID 報告解析器，負責將接收到的 HID 報告分類並路由到不同的佇列。這樣可以避免輪詢，實現零 CPU 消耗的等待機制。

### 2. 架構設計

```mermaid
graph TD
    A[背景讀取執行緒] --> B[HidDeviceInstance.BackgroundReadLoopAsync]
    B --> C[讀取 HID 報告]
    C --> D[HidReportParser.ParseHidReport]
    D --> E{解析 Header 與 Type}
    E -- "Header=0xA1, Type=0x00" --> F[Command Queue]
    E -- "Header=0xA1, Type=0x02" --> G[I2C Data Queue]
    E -- "Header=0xA1, Type=0x03" --> H[UART Data Queue]
    E -- "Header=0xA2" --> I[Flash Data Queue]
    F --> J[SemaphoreSlim 被喚醒]
    G --> J
    H --> J
    I --> J
```

### 3. 報告格式與路由

| Header | Type | 資料類型 | 目標佇列 | 用途 |
|--------|------|---------|---------|------|
| `0xA1` | `0x00` 或無 | 命令回應 | Command Queue | 一般命令回應（R:/W: 等） |
| `0xA1` | `0x02` | I2C 資料 | I2C Data Queue | I2C 讀取資料 |
| `0xA1` | `0x03` | UART 資料 | UART Data Queue | UART 接收資料 |
| `0xA2` | 任意 | Flash 資料 | Flash Data Queue | 固件更新回應 |

### 4. 佇列管理

**HidReportParser 內部佇列**：

```csharp
private readonly ConcurrentQueue<byte[]> _commandQueue = new();
private readonly ConcurrentQueue<byte[]> _i2cDataQueue = new();
private readonly ConcurrentQueue<byte[]> _uartDataQueue = new();
private readonly ConcurrentQueue<byte[]> _flashDataQueue = new();

private readonly SemaphoreSlim _commandSemaphore = new(0);
private readonly SemaphoreSlim _i2cDataSemaphore = new(0);
private readonly SemaphoreSlim _uartDataSemaphore = new(0);
private readonly SemaphoreSlim _flashDataSemaphore = new(0);
```

**位置**：`Services/HidReportParser.cs:17-28`

### 5. 事件驅動等待

**等待命令回應範例**：

```csharp
public async Task<byte[]> WaitForCommandAsync(int timeoutMs = 5000, CancellationToken cancellationToken = default)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(timeoutMs);

    try
    {
        // 使用 SemaphoreSlim 等待資料到達（零 CPU 消耗）
        await _commandSemaphore.WaitAsync(cts.Token);

        // 從佇列取出資料
        if (_commandQueue.TryDequeue(out var data))
        {
            return data;
        }

        throw new InvalidOperationException("佇列中無資料");
    }
    catch (OperationCanceledException)
    {
        throw new TimeoutException($"等待命令回應超時（{timeoutMs}ms）");
    }
}
```

**位置**：`Services/HidReportParser.cs:95-115`

### 6. 傳輸層整合

**UsbHidTransport 使用 HidReportParser**：

```csharp
public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
{
    ThrowIfNotConnected();

    var device = _deviceManager.CurrentDevice;
    if (device == null)
        throw new InvalidOperationException("USB 裝置實例為 null");

    // 使用事件驅動等待（而非直接讀取）
    var reportData = await device.ReportParser.WaitForCommandAsync(5000, cancellationToken);

    // 解析報告格式
    if (reportData.Length < 4)
        throw new InvalidOperationException("USB 回應太短");

    byte header = reportData[0];
    byte length = reportData[1];
    byte type = reportData[2];  // Type 欄位

    // 提取資料部分（跳過 Header、Length、Type）
    byte[] dataBytes = new byte[length];
    Array.Copy(reportData, 3, dataBytes, 0, length);

    string response = Encoding.ASCII.GetString(dataBytes).TrimEnd('\0', '\r', '\n');
    return response;
}
```

**位置**：`Services/UsbHidTransport.cs:103-133`

### 7. 優勢

- ✅ **零 CPU 消耗**：使用 `SemaphoreSlim` 等待，無需輪詢
- ✅ **多佇列支援**：同時處理命令、I2C、UART、Flash 資料
- ✅ **執行緒安全**：使用 `ConcurrentQueue` 和 `SemaphoreSlim`
- ✅ **超時控制**：支援可配置的超時時間
- ✅ **類型安全**：根據 Header 和 Type 自動路由

---

## Boot Mode 保護機制

### 1. 概述

當裝置處於 Boot Mode（bootloader 模式）時，系統會限制可執行的命令，防止誤操作導致裝置變磚或資料損壞。

### 2. Boot 裝置偵測

**UsbHidTransport.IsBootDevice()**：

```csharp
private bool IsBootDevice()
{
    var device = _deviceManager.CurrentDevice;
    if (device == null) return false;

    // 檢查裝置名稱是否為 "Boot"
    return device.DeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) ?? false;
}
```

**位置**：`Services/UsbHidTransport.cs:199-207`

### 3. Boot Mode 白名單

**允許在 Boot Mode 下執行的命令**：

| 命令前綴 | 用途 | 範例 |
|---------|------|------|
| `RTC:set` | 設定 RTC 時間 | `RTC:set:2026-01-30` |
| `*RST` | 重置裝置 | `*RST` |
| `MEMORY:` | 記憶體操作 | `MEMORY:READ:0x1000` |
| `CHECKSUM:` | 校驗和驗證 | `CHECKSUM:APP` |
| `APP:` | 應用程式控制 | `APP:START` |

**實作**：

```csharp
private bool IsAllowedInBootMode(string command)
{
    // Boot Mode 下允許的命令白名單
    var allowedPrefixes = new[]
    {
        "RTC:set",   // RTC 設定
        "*RST",      // 重置
        "MEMORY:",   // 記憶體操作
        "CHECKSUM:", // 校驗和
        "APP:"       // 應用程式控制
    };

    return allowedPrefixes.Any(prefix =>
        command.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
```

**位置**：`Services/UsbHidTransport.cs:214-229`

### 4. 攔截機制

**在 SendCommandAsync 中攔截**：

```csharp
public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
{
    ThrowIfNotConnected();

    // Boot Mode 保護：攔截不允許的命令
    if (IsBootDevice() && !IsAllowedInBootMode(command))
    {
        _logger.Warning($"Boot Mode 下不允許執行命令：{command.TrimEnd()}");
        _logger.Warning("請先離開 Boot Mode 或使用 APP:START 啟動應用程式");
        throw new InvalidOperationException($"Boot Mode 下不允許執行命令：{command.TrimEnd()}");
    }

    // 正常發送命令...
    var device = _deviceManager.CurrentDevice;
    if (device == null)
        throw new InvalidOperationException("USB 裝置實例為 null");

    await device.SendCommandAsync(command, cancellationToken);
}
```

**位置**：`Services/UsbHidTransport.cs:55-78`

### 5. 使用場景

**場景 1：韌體更新後裝置處於 Boot Mode**

- 使用者嘗試讀取暫存器 → 被攔截
- 日誌顯示：「Boot Mode 下不允許執行命令：R:0001」
- 提示：「請使用 APP:START 啟動應用程式」

**場景 2：Boot Mode 下設定 RTC**

- 命令：`RTC:set:2026-01-30`
- 檢查：在白名單中 → 允許執行
- 正常發送命令

### 6. 優勢

- ✅ **防止誤操作**：Boot Mode 下限制危險命令
- ✅ **明確提示**：日誌清楚說明原因和解決方法
- ✅ **白名單機制**：靈活控制允許的命令
- ✅ **安全性提升**：防止裝置變磚

---

## 固件更新協定

### 1. 概述

系統支援三種資料傳輸格式，用於不同的使用場景：

| Header | Type | 用途 | 方法 |
|--------|------|------|------|
| `0xA1` | `0x00` | 一般命令 | `SendCommandAsync()` |
| `0xA2` | - | Flash 資料（固件） | `SendFlashDataAsync()` |
| `0xA1` | `0x01` | Mixed 資料（記憶體） | `SendMixedDataAsync()` |

### 2. Flash 資料格式（固件更新）

**報告結構**：

```
┌─────────────┬─────────┬─────────┬──────────┬────────────────────────┐
│  Report ID  │ Header  │ Length  │ Reserved │  Data (max 61 bytes)   │
├─────────────┼─────────┼─────────┼──────────┼────────────────────────┤
│   0x00      │  0xA2   │  0-61   │   0x00   │   固件二進位資料        │
└─────────────┴─────────┴─────────┴──────────┴────────────────────────┘
```

**SendFlashDataAsync() 實作**：

```csharp
public async Task SendFlashDataAsync(byte[] flashData, CancellationToken cancellationToken = default)
{
    if (_stream == null)
        throw new InvalidOperationException("裝置未連接");

    if (!_isAuthenticated)
        throw new InvalidOperationException("裝置未認證");

    const int maxDataPerPacket = 61;
    await _hidLock.WaitAsync(cancellationToken);

    try
    {
        int offset = 0;
        int remaining = flashData.Length;

        while (remaining > 0)
        {
            int chunkSize = Math.Min(remaining, maxDataPerPacket);
            var dataOut = new byte[_config.ReportSize + 1];

            dataOut[0] = 0x00; // Report ID
            dataOut[1] = 0xA2; // Header（Flash 資料）
            dataOut[2] = (byte)chunkSize;
            dataOut[3] = 0x00; // Reserved

            Array.Copy(flashData, offset, dataOut, 4, chunkSize);
            await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

            offset += chunkSize;
            remaining -= chunkSize;
        }
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:508-558`

### 3. Mixed 資料格式（記憶體操作）

**報告結構**：

```
┌─────────────┬─────────┬─────────┬──────┬────────────────────────────┐
│  Report ID  │ Header  │ Length  │ Type │  Data (max 60 bytes)       │
├─────────────┼─────────┼─────────┼──────┼────────────────────────────┤
│   0x00      │  0xA1   │  0-60   │ 0x01 │   記憶體資料/位址          │
└─────────────┴─────────┴─────────┴──────┴────────────────────────────┘
```

**注意**：Mixed 資料因為包含 Type 欄位，最大資料長度為 60 bytes（而非 61）。

**SendMixedDataAsync() 實作**：

```csharp
public async Task SendMixedDataAsync(byte[] mixedData, CancellationToken cancellationToken = default)
{
    if (_stream == null)
        throw new InvalidOperationException("裝置未連接");

    if (!_isAuthenticated)
        throw new InvalidOperationException("裝置未認證");

    const int maxDataPerPacket = 60; // Type 欄位佔用 1 byte
    await _hidLock.WaitAsync(cancellationToken);

    try
    {
        int offset = 0;
        int remaining = mixedData.Length;

        while (remaining > 0)
        {
            int chunkSize = Math.Min(remaining, maxDataPerPacket);
            var dataOut = new byte[_config.ReportSize + 1];

            dataOut[0] = 0x00; // Report ID
            dataOut[1] = 0xA1; // Header
            dataOut[2] = (byte)chunkSize;
            dataOut[3] = 0x01; // Type（Mixed 資料）

            Array.Copy(mixedData, offset, dataOut, 4, chunkSize);
            await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

            offset += chunkSize;
            remaining -= chunkSize;
        }
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:565-619`

### 4. Hex 值解析功能

**支援在命令中嵌入十六進位值**：

```csharp
// 輸入：GMTboot:0x05
// 輸出：GMTboot: + [0x05]（二進位位元組）

private byte[] ParseCommandWithHexValues(string command)
{
    var result = new List<byte>();
    int i = 0;

    while (i < command.Length)
    {
        // 檢查是否為 hex 值（0xNN）
        if (i + 3 < command.Length &&
            command[i] == '0' &&
            (command[i + 1] == 'x' || command[i + 1] == 'X'))
        {
            string hexValue = command.Substring(i + 2, 2);
            byte byteValue = Convert.ToByte(hexValue, 16);
            result.Add(byteValue);
            i += 4; // 跳過 "0xNN"
        }
        else
        {
            // 一般 ASCII 字元
            result.Add((byte)command[i]);
            i++;
        }
    }

    return result.ToArray();
}
```

**位置**：`Services/HidDeviceInstance.cs:1098-1146`

**使用範例**：

```csharp
// 發送韌體啟動命令，包含版本號 0x05
await device.SendCommandAsync("GMTboot:0x05\n");

// 實際發送的位元組：
// [0x47, 0x4D, 0x54, 0x62, 0x6F, 0x6F, 0x74, 0x3A, 0x05, 0x0A]
//  G     M     T     b     o     o     t     :    0x05  \n
```

### 5. 固件更新流程範例

```mermaid
graph TD
    S1[1. 進入 Bootloader<br/>發送 GMTboot:0x05] --> S2[2. 等待 Boot Mode<br/>Task.Delay 1000]
    S2 --> S3[3. 傳送固件資料<br/>SendFlashDataAsync]
    S3 --> S4[4. 驗證校驗和<br/>CHECKSUM:APP]
    S4 --> S5[5. 啟動應用程式<br/>APP:START]
```

```csharp
// 1. 進入 Bootloader
await transport.SendCommandAsync("GMTboot:0x05\n");

// 2. 等待 Boot Mode
await Task.Delay(1000);

// 3. 傳送固件資料
byte[] firmwareData = File.ReadAllBytes("firmware.bin");
await device.SendFlashDataAsync(firmwareData);

// 4. 驗證校驗和
await transport.SendCommandAsync("CHECKSUM:APP\n");
string checksum = await transport.ReceiveResponseAsync();

// 5. 啟動應用程式
await transport.SendCommandAsync("APP:START\n");
```

### 6. 優勢

- ✅ **多格式支援**：命令、Flash、Mixed 三種格式
- ✅ **大檔案傳輸**：自動分包，支援任意大小韌體
- ✅ **Hex 值嵌入**：簡化特殊命令編寫
- ✅ **執行緒安全**：使用 Semaphore 鎖保護

---

## 執行緒安全機制

### 1. Snapshot Pattern（快照模式）

**問題**：多執行緒環境下，欄位在檢查與使用之間可能被其他執行緒修改（TOCTOU 錯誤）。

**錯誤示範**：

```csharp
// ❌ 錯誤：TOCTOU（Time-Of-Check to Time-Of-Use）錯誤
public async Task DisconnectAsync()
{
    if (_currentDevice != null)  // ← 檢查
    {
        // 另一個執行緒可能在此處將 _currentDevice 設為 null
        await _currentDevice.StopAsync();  // ← NullReferenceException！
        _currentDevice.Dispose();
    }
}
```

**正確做法（Snapshot Pattern）**：

```csharp
// ✅ 正確：使用局部變數快照
public async Task DisconnectAsync()
{
    var device = _currentDevice;  // ← 快照（複製引用）
    if (device != null)
    {
        await device.StopAsync();  // ← 安全：使用快照
        device.Dispose();
        _currentDevice = null;  // ← 最後才清空
    }
}
```

**位置**：`Services/UsbDeviceManager.cs:244-269`

**原理**：

- 在 C# 中，賦值運算子會複製**引用**（reference），而非物件本身
- 局部變數 `device` 保存原始引用，即使另一個執行緒將 `_currentDevice` 設為 `null`，`device` 仍然有效
- 這種模式稱為 **Snapshot Pattern**，是避免 TOCTOU 錯誤的標準做法

**UsbDeviceManager 中的使用**：

```csharp
public void DisconnectSync()
{
    // 使用快照模式避免競爭條件
    var device = _currentDevice;
    if (device == null) return;

    // 停止監控
    StopMonitoring();

    // 嘗試停止背景讀取（帶超時）
    var stopTask = device.StopBackgroundReadingAsync();
    if (!stopTask.Wait(TimeSpan.FromSeconds(5)))
    {
        _logger.Warning("停止背景讀取超時（5秒），強制斷開連接");
    }

    // 取消事件訂閱（再次使用快照）
    var currentDevice = _currentDevice;
    if (currentDevice != null)
    {
        currentDevice.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
        currentDevice.AuthenticationFailed -= OnDeviceAuthenticationFailed;
        currentDevice.LogMessageReceived -= OnDeviceLogMessageReceived;
    }

    // 斷開裝置
    device.Disconnect();

    // 清空引用
    _currentDevice = null;
    _logger.Information("USB 裝置連接已斷開");
}
```

**位置**：`Services/UsbDeviceManager.cs:274-320`

### 2. SemaphoreSlim 鎖定

**用於非同步操作的鎖定**：

```csharp
private readonly SemaphoreSlim _hidLock = new SemaphoreSlim(1, 1);

public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
{
    await _hidLock.WaitAsync(cancellationToken);
    try
    {
        // 執行 HID 寫入操作（同一時間只有一個執行緒可以執行）
        await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**位置**：`Services/HidDeviceInstance.cs:347-390`

**重要警告**：

- `SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
- 同一個執行緒不能兩次獲取同一個 `SemaphoreSlim`
- 避免在持有鎖的方法中調用其他也會獲取同一鎖的方法

### 3. ConcurrentQueue + SemaphoreSlim

**HidReportParser 的執行緒安全佇列**：

```csharp
// ConcurrentQueue 提供執行緒安全的佇列操作
private readonly ConcurrentQueue<byte[]> _commandQueue = new();

// SemaphoreSlim 用於等待資料到達（零 CPU 消耗）
private readonly SemaphoreSlim _commandSemaphore = new(0);

public void ParseHidReport(byte[] data)
{
    // 解析並加入佇列（執行緒安全）
    _commandQueue.Enqueue(data);

    // 釋放 semaphore，喚醒等待的執行緒
    _commandSemaphore.Release();
}

public async Task<byte[]> WaitForCommandAsync(int timeoutMs = 5000)
{
    // 等待資料到達（執行緒安全）
    await _commandSemaphore.WaitAsync(timeoutMs);

    // 取出資料
    if (_commandQueue.TryDequeue(out var data))
    {
        return data;
    }
}
```

**位置**：`Services/HidReportParser.cs:17-115`

### 4. 執行緒安全最佳實踐

| 模式 | 適用場景 | 範例 |
|------|---------|------|
| **Snapshot Pattern** | 檢查並使用共享欄位 | `DisconnectAsync()`, 事件取消訂閱 |
| **SemaphoreSlim** | 非同步鎖定 | HID 讀寫操作 |
| **ConcurrentQueue** | 多生產者多消費者 | HID 報告佇列 |
| **Interlocked** | 簡單原子操作 | 計數器遞增 |

### 5. 常見錯誤與修復

**錯誤 1：重複鎖定**

```csharp
// ❌ 錯誤
public async Task Method1()
{
    await _lock.WaitAsync();
    try
    {
        await Method2(); // Method2 也會獲取 _lock → 死鎖！
    }
    finally
    {
        _lock.Release();
    }
}
```

**修復**：使用 "Core" 模式分離帶鎖和不帶鎖的實現。

**錯誤 2：忘記釋放鎖**

```csharp
// ❌ 錯誤
public async Task Method()
{
    await _lock.WaitAsync();
    if (error) return; // 忘記釋放鎖！
    _lock.Release();
}
```

**修復**：使用 `try-finally` 確保釋放。

---

## 事件處理機制

### 1. 事件層級架構

```
HidDeviceInstance 事件
    ↓
UsbDeviceManager 事件
    ↓
UsbConnectionViewModel 事件
    ↓
UI 更新
```

### 2. 主要事件

#### HidDeviceInstance 事件

| 事件 | 參數 | 說明 |
|------|------|------|
| `ConnectionStateChanged` | `HidConnectionState` | 連接狀態變更 |
| `AuthenticationFailed` | `string` | 認證失敗訊息 |
| `LogMessageReceived` | `string` | 日誌訊息 |
| `HidInputReceived` | `HidInputReceivedEventArgs` | 接收到 HID 輸入報告 |

#### UsbDeviceManager 事件

| 事件 | 參數 | 說明 |
|------|------|------|
| `ConnectionStateChanged` | `HidConnectionState` | 連接狀態變更（轉發自 HidDeviceInstance） |
| `DeviceConnected` | `string` | 裝置已連接（攜帶裝置名稱） |
| `DeviceDisconnected` | `EventArgs` | 裝置已斷開 |
| `LogMessageReceived` | `string` | 日誌訊息（轉發自 HidDeviceInstance） |

### 3. 事件訂閱範例

#### 在 UsbConnectionViewModel 中訂閱事件

```csharp
public UsbConnectionViewModel(UsbDeviceManager usbDeviceManager, ILogger logger)
{
    _usbDeviceManager = usbDeviceManager;
    _logger = logger;

    // 訂閱連接狀態變更事件
    _usbDeviceManager.ConnectionStateChanged += OnConnectionStateChanged;
    _usbDeviceManager.DeviceConnected += OnDeviceConnected;
    _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;
    _usbDeviceManager.LogMessageReceived += OnLogMessageReceived;
}

private void OnConnectionStateChanged(object? sender, HidConnectionState state)
{
    // 在 UI 執行緒上更新狀態
    Application.Current?.Dispatcher.Invoke(() =>
    {
        ConnectionStatus = $"連接狀態: {state}";
        OnPropertyChanged(nameof(IsConnected));
    });
}

private void OnDeviceConnected(object? sender, string deviceName)
{
    Application.Current?.Dispatcher.Invoke(() =>
    {
        ConnectionStatus = $"裝置已連接: {deviceName}";
    });
}

private void OnDeviceDisconnected(object? sender, EventArgs e)
{
    Application.Current?.Dispatcher.Invoke(() =>
    {
        ConnectionStatus = "裝置已斷開";
        OnPropertyChanged(nameof(IsConnected));
    });
}
```

**位置**：`ViewModels/UsbConnectionViewModel.cs:68-86, 235-265`

---

## 錯誤處理與重連

### 1. 錯誤處理策略

| 錯誤類型 | 處理方式 |
|---------|---------|
| **裝置未找到** | 返回 false，記錄日誌 |
| **開啟失敗** | 關閉資源，返回 false |
| **認證失敗** | 保持串流開啟，狀態設為 Detected |
| **讀寫超時** | 拋出 TimeoutException |
| **裝置移除** | 自動清理資源，觸發 DeviceDisconnected 事件 |

```mermaid
graph TD
    A["發生錯誤"] --> B{"錯誤類型"}
    B -- "裝置未找到" --> C["返回 false, 記錄日誌"]
    B -- "開啟失敗" --> D["關閉資源, 返回 false"]
    B -- "認證失敗" --> E["保持串流, 狀態 Detected"]
    B -- "讀寫超時" --> F["拋出 TimeoutException"]
    B -- "裝置移除" --> G["清理資源, 觸發 DeviceDisconnected"]
```

### 2. 自動重連機制

當裝置物理移除後重新插入時，系統會自動重連：

```csharp
private async Task CheckConnectionStatusAsync()
{
    // ...（檢查裝置是否存在）

    if (isCurrentlyConnected != _lastKnownConnectionState)
    {
        _lastKnownConnectionState = isCurrentlyConnected;

        if (!isCurrentlyConnected)
        {
            // 裝置已移除 - 清理資源
            _stream?.Close();
            _stream = null;
            _device = null;
            _isAuthenticated = false;

            ConnectionStateChanged?.Invoke(this, HidConnectionState.Disconnected);

            if (_config.OnDeviceRemoved != null)
            {
                await _config.OnDeviceRemoved();
            }
        }
        else
        {
            // 裝置已插入 - 自動重連
            if (_isAutoConnectEnabled)
            {
                if (Connect())
                {
                    // Connect() 會自動觸發認證
                }
            }
        }
    }
}
```

### 3. Semaphore 鎖機制

為確保執行緒安全，所有 HID 讀寫操作都使用 `SemaphoreSlim` 鎖：

```csharp
private readonly SemaphoreSlim _hidLock = new SemaphoreSlim(1, 1);

public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
{
    await _hidLock.WaitAsync(cancellationToken);
    try
    {
        // 執行 HID 寫入操作
        await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
    }
    finally
    {
        _hidLock.Release();
    }
}
```

這確保同一時間只有一個操作在執行，避免並發問題。

### 4. 超時處理

讀取操作使用 `CancellationTokenSource` 實現超時：

```csharp
// 使用超時讀取原始報告
var dataIn = new byte[_config.ReportSize];
using var timeoutCts = new CancellationTokenSource(_config.ReadTimeout);
using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

try
{
    await _stream.ReadAsync(dataIn, 0, dataIn.Length, linkedCts.Token);
}
catch (OperationCanceledException)
{
    if (timeoutCts.IsCancellationRequested)
        throw new TimeoutException("HID 讀取超時");
    throw;
}
```

---

## 總結

本文件完整說明了 USB HID 裝置的自動偵測、連接、監控與讀寫流程。主要特點包括：

### 核心架構

✅ **多層分離架構**：應用層 → 協定層 → 傳輸層 → 底層操作，清晰的責任劃分
✅ **雙層監控架構**：全域監控（多裝置）+ 裝置級監控，確保無縫插拔處理
✅ **事件驅動設計**：HidReportParser + SemaphoreSlim 實現零 CPU 消耗等待
✅ **協定與傳輸分離**：支援 UART/I2C 協定透過 USB/HID 或 USB/CDC 傳輸

### 連接與監控

✅ **全域自動連接**：無論裝置何時插入都能自動連接（包括應用程式啟動時已插入的情況）
✅ **即時響應**：裝置已插入時立即連接，無需等待狀態改變
✅ **熱插拔支援**：定時檢查裝置狀態，自動處理插拔事件和重新連接
✅ **多裝置監控**：同時監控多個 VID/PID 組合
✅ **裝置過濾**：使用 usbconfig.json 過濾器避免掃描系統保護裝置

### 安全性與穩定性

✅ **Boot Mode 保護**：白名單機制限制 Bootloader 模式下可執行的命令
✅ **執行緒安全**：Snapshot Pattern + SemaphoreSlim + ConcurrentQueue 多重保護
✅ **TOCTOU 防護**：使用局部變數快照避免競爭條件
✅ **超時機制**：所有非同步操作均有超時保護
✅ **認證機制**：支援可選的裝置認證，確保連接正確裝置

### 高級功能

✅ **多佇列報告路由**：Command、I2C、UART、Flash 資料獨立佇列
✅ **固件更新協定**：支援 Flash Data (0xA2) 和 Mixed Data (0xA1, Type=0x01)
✅ **Hex 值解析**：命令中可嵌入十六進位值（如 `GMTboot:0x05`）
✅ **大檔案傳輸**：自動分包，支援任意大小韌體更新
✅ **錯誤處理**：完善的錯誤處理和異常恢復機制

### 開發體驗

✅ **向後兼容**：UsbHidService 保持原有 API，內部使用新架構
✅ **完整事件系統**：ConnectionStateChanged、DeviceConnected、DeviceDisconnected 等
✅ **詳細日誌**：關鍵操作均有日誌記錄
✅ **易於擴展**：新增協定或傳輸層只需實作對應介面

### 版本更新說明

**v3.1 (2026-01-30) - 事件驅動架構與安全性增強**

- ✨ 新增 `HidReportParser`：事件驅動的報告解析器（零 CPU 消耗等待）
- ✨ 新增多佇列支援：Command、I2C Data、UART Data、Flash Data 獨立佇列
- ✨ 新增 Boot Mode 保護機制：白名單控制 Bootloader 模式下可執行的命令
- ✨ 新增固件更新協定：`SendFlashDataAsync()` 和 `SendMixedDataAsync()`
- ✨ 新增 Hex 值解析：支援命令中嵌入十六進位值（如 `GMTboot:0x05`）
- ✨ 多裝置監控：`StartGlobalMonitoring()` 支援同時監控多個 VID/PID
- ✨ 裝置過濾器：`ScanDevicesAsync()` 使用 usbconfig.json 過濾器避免掃描系統裝置
- 🔒 **執行緒安全增強**：實施 Snapshot Pattern 避免 TOCTOU 錯誤
- 🔒 **DisconnectAsync() 修復**：使用局部變數快照防止 NullReferenceException
- 🔒 **DisconnectSync() 超時機制**：5 秒超時防止背景讀取阻塞
- ♻️ **重構傳輸層**：ReceiveResponseAsync() 使用 HidReportParser 事件驅動讀取
- 📝 **文件大幅更新**：新增 4 個章節，更新 2 個章節，新增 15+ 程式碼範例
- 🐛 修復多執行緒競爭條件（2026-01-27）
- 🐛 修復背景讀取停止死鎖問題

**v3.0 (2025-12-27) - 分層架構重構**

- 🏗️ 重構為分層架構：應用層 → 協定層 → 傳輸層 → 底層操作
- ✨ 新增 `ITransportLayer` 介面：統一傳輸層抽象
- ✨ 新增 `UartOverHidService`：UART 協定實作（R:/W: 命令）
- ✨ 新增 `I2cOverHidService`：I2C 協定實作（I2C_READ/WRITE 命令）
- ✨ 新增 `UsbHidTransport`：USB/HID 傳輸層實作
- ✨ 新增 `UsbCdcTransport`：USB/CDC（虛擬串列埠）傳輸層實作
- ♻️ 重構 `UsbHidService`：改為向後兼容包裝層，委託給協定層
- 📝 更新文件，詳細說明新架構和各層職責

**v2.0 (2025-12-27) - 全域監控功能**

- ✨ 新增 `UsbDeviceManager.StartGlobalMonitoring()` 全域監控方法
- ✨ 支援應用程式啟動時裝置已插入的情況（立即自動連接）
- ✨ 雙層監控架構：全域監控（500ms）+ 裝置級監控（500ms）
- 🐛 修復裝置已插入但不自動連接的問題
- 📝 更新文件，添加全域監控流程說明

### 相關原始碼檔案

**應用層**

- `Services/UsbHidService.cs` - 向後兼容包裝層（委託給協定層）
- `ViewModels/UsbConnectionViewModel.cs` - UI 層邏輯

**協定層**

- `Services/UartOverHidService.cs` - UART 協定實作（R:/W: 命令）
- `Services/I2cOverHidService.cs` - I2C 協定實作（I2C_READ/WRITE 命令）

**傳輸層**

- `Services/ITransportLayer.cs` - 傳輸層介面
- `Services/UsbHidTransport.cs` - USB/HID 傳輸實作（Boot Mode 保護、事件驅動讀取）
- `Services/UsbCdcTransport.cs` - USB/CDC 傳輸實作（虛擬串列埠）

**底層操作與管理**

- `Services/HidDeviceInstance.cs` - 底層 HID 操作（使用 HidSharp、固件更新、Hex 解析）
- `Services/UsbDeviceManager.cs` - 裝置管理器（單例、多裝置監控、執行緒安全）
- `Services/HidReportParser.cs` - HID 報告解析器（事件驅動、多佇列路由）

**配置與模型**

- `Models/SystemConfig.cs` - 系統配置模型
- `Helpers/SystemConfigLoader.cs` - 配置載入器
- `configuration/usbconfig.json` - USB 配置檔案（嵌入式資源）

**相關文件**

- `docs/HID_REPORT_PARSER_實作說明.md` - HidReportParser 詳細說明
- `CLAUDE.md` - 專案開發指南（包含執行緒安全規範）

![banana](./assets/banana.png)
