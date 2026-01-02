# USB HID 自動偵測與讀寫流程

本文件說明本專案中 USB HID 裝置的自動偵測機制、連接流程、熱插拔監控，以及如何讀寫 HID 裝置。

## 目錄

- [系統架構](#系統架構)
- [自動偵測流程](#自動偵測流程)
- [連接建立流程](#連接建立流程)
- [熱插拔監控機制](#熱插拔監控機制)
- [讀寫 HID 裝置](#讀寫-hid-裝置)
- [HID 協議格式](#hid-協議格式)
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
│ 協定層：UartProtocolService / I2cProtocolService       │  ← 協定實作（UART/I2C）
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
| **協定層** | `UartProtocolService` | UART 協定實作（R:/W: 命令格式） |
| | `I2cProtocolService` | I2C 協定實作（I2C_READ/WRITE 命令） |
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

#### 自動掃描裝置

```csharp
[RelayCommand]
private async Task ScanDevicesAsync()
{
    IsScanning = true;
    ConnectionStatus = "正在掃描 USB 裝置...";

    // 呼叫 UsbDeviceManager 掃描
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

#### 全域監控機制

**UsbDeviceManager.StartGlobalMonitoring()** - 全域插拔監控

```csharp
public void StartGlobalMonitoring(int vid, int pid, string? authCommand = null,
                                 string? authResponse = null, bool autoConnect = true)
{
    _monitorVid = vid;
    _monitorPid = pid;
    _monitorAuthCommand = authCommand;
    _monitorAuthResponse = authResponse;
    _isGlobalMonitoring = autoConnect;

    // 檢查初始狀態
    bool isDeviceAvailable = CheckDeviceAvailable(vid, pid);
    _lastDeviceAvailable = isDeviceAvailable;

    // 停止現有的全域監控定時器
    _globalMonitorTimer?.Dispose();

    // 建立新的全域監控定時器（每 500ms 檢查一次）
    _globalMonitorTimer = new Timer(GlobalMonitorCallback, null, 0, 500);

    _logger.Information($"全域 USB 監控已啟動：VID=0x{vid:X4}, PID=0x{pid:X4}, AutoConnect={autoConnect}");

    // 如果裝置已經可用且啟用自動連接，立即嘗試連接（不等待狀態改變）
    if (isDeviceAvailable && autoConnect && !IsConnected)
    {
        _logger.Information($"裝置已存在，立即嘗試自動連接：VID=0x{vid:X4}, PID=0x{pid:X4}");

        // 在背景執行緒上執行連接
        Task.Run(() =>
        {
            bool success = Connect(vid, pid, authCommand, authResponse);
            if (success)
            {
                _logger.Notice($"初始自動連接成功：VID=0x{vid:X4}, PID=0x{vid:X4}");

                // 開始裝置級別的監控（偵測拔除）
                StartMonitoring();
            }
            else
            {
                _logger.Warning("初始自動連接失敗");
            }
        });
    }
}
```

**位置**：`Services/UsbDeviceManager.cs:274-318`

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
    participant Proto as UartProtocolService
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

**說明**：UsbHidService 現在是一個薄包裝層，所有實際操作都委託給 `UartProtocolService`。

#### UartProtocolService.ReadRegister()（協定層實作）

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

**位置**：`Services/UartProtocolService.cs:44-86`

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

#### UartProtocolService.WriteRegister()（協定層實作）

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

**位置**：`Services/UartProtocolService.cs:93-130`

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

✅ **多層分離架構**：應用層 → 協定層 → 傳輸層 → 底層操作，清晰的責任劃分
✅ **雙層監控架構**：全域監控 + 裝置級監控，確保無縫插拔處理
✅ **全域自動連接**：無論裝置何時插入都能自動連接（包括應用程式啟動時已插入的情況）
✅ **即時響應**：裝置已插入時立即連接，無需等待狀態改變
✅ **熱插拔支援**：定時檢查裝置狀態，自動處理插拔事件和重新連接
✅ **協定與傳輸分離**：支援 UART/I2C 協定透過 USB/HID 或 USB/CDC 傳輸
✅ **認證機制**：支援可選的裝置認證，確保連接正確裝置
✅ **執行緒安全**：使用 Semaphore 鎖保護並發操作
✅ **事件驅動**：完整的事件系統用於狀態通知
✅ **錯誤處理**：完善的錯誤處理和超時機制
✅ **向後兼容**：UsbHidService 保持原有 API，內部使用新架構

### 版本更新說明

**v3.0 (2025-12-27) - 分層架構重構**
- 🏗️ 重構為分層架構：應用層 → 協定層 → 傳輸層 → 底層操作
- ✨ 新增 `ITransportLayer` 介面：統一傳輸層抽象
- ✨ 新增 `UartProtocolService`：UART 協定實作（R:/W: 命令）
- ✨ 新增 `I2cProtocolService`：I2C 協定實作（I2C_READ/WRITE 命令）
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
- `Services/UartProtocolService.cs` - UART 協定實作
- `Services/I2cProtocolService.cs` - I2C 協定實作

**傳輸層**
- `Services/ITransportLayer.cs` - 傳輸層介面
- `Services/UsbHidTransport.cs` - USB/HID 傳輸實作
- `Services/UsbCdcTransport.cs` - USB/CDC 傳輸實作

**底層操作與管理**
- `Services/HidDeviceInstance.cs` - 底層 HID 操作（使用 HidSharp）
- `Services/UsbDeviceManager.cs` - 裝置管理器（單例、全域監控）
