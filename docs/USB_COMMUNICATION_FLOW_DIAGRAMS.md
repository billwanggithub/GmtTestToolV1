# USB Communication Flow - Visual Documentation

本文件提供 GmtTestTool USB 通訊架構的視覺化圖表，幫助理解整體流程和關鍵設計模式。

## 目錄

- [完整通訊流程圖](#完整通訊流程圖)
- [分層架構圖](#分層架構圖)
- [事件驅動 HID 讀取流程](#事件驅動-hid-讀取流程)
- [支援的協定組合](#支援的協定組合)
- [關鍵設計原則](#關鍵設計原則)

---

## 完整通訊流程圖

此圖展示從應用程式啟動到完成暫存器操作的完整流程。

```mermaid
graph TD
    Start[Application Start] --> LoadConfig[Load USB Config]
    LoadConfig --> ScanDevices[Scan USB Devices]

    ScanDevices --> DetectType{Device Type?}
    DetectType -->|HID| InitHID[Initialize HID Device]
    DetectType -->|CDC| InitCDC[Initialize CDC Serial Port]

    InitHID --> CreateHIDTransport[Create UsbHidTransport]
    InitCDC --> CreateCDCTransport[Create UsbCdcTransport]

    CreateHIDTransport --> SelectProtocol{Select Protocol}
    CreateCDCTransport --> SelectProtocol

    SelectProtocol -->|I2C over HID| I2CService[I2cOverHidService]
    SelectProtocol -->|UART over HID| UARTHIDService[UartOverHidService]
    SelectProtocol -->|UART over CDC| UARTCDCService[UartOverCdcService]

    I2CService --> HardwareIF[IHardwareInterface]
    UARTHIDService --> HardwareIF
    UARTCDCService --> HardwareIF

    HardwareIF --> Operation{Operation Type}
    Operation -->|Read| ReadReg[ReadRegister]
    Operation -->|Write| WriteReg[WriteRegister]

    ReadReg --> SendCmd[Send Command]
    WriteReg --> SendCmd

    SendCmd --> TransportLayer[ITransportLayer]
    TransportLayer -->|HID| HIDSend[HidDevice.Write]
    TransportLayer -->|CDC| CDCSend[SerialPort.Write]

    HIDSend --> WaitResponse[Event-Driven Wait]
    CDCSend --> WaitResponse

    WaitResponse --> HIDParser[HidReportParser.WaitForCommandAsync]
    HIDParser -->|Timeout| Error[Throw TimeoutException]
    HIDParser -->|Success| ParseData[Parse Response]

    ParseData --> UpdateUI[Update ViewModel]
    UpdateUI --> Complete[Operation Complete]

    Error --> LogError[Log Error]
    LogError --> Complete

    style Start fill:#4a9eff,stroke:#333,stroke-width:2px,color:#fff
    style Complete fill:#50fa7b,stroke:#333,stroke-width:2px,color:#000
    style Error fill:#ff5555,stroke:#333,stroke-width:2px,color:#fff
    style HIDParser fill:#ffb86c,stroke:#333,stroke-width:2px,color:#000
    style HardwareIF fill:#bd93f9,stroke:#333,stroke-width:2px,color:#fff
```

### 關鍵節點說明

| 節點 | 說明 | 相關檔案 |
|-----|------|---------|
| **LoadConfig** | 從 `usbconfig.json` 載入 USB 裝置配置 | `Models/SystemConfig.cs` |
| **ScanDevices** | 掃描系統中的 USB HID 和 CDC 裝置 | `Services/Infrastructure/UsbDeviceManager.cs` |
| **CreateHIDTransport** | 建立 HID 傳輸層實例 | `Services/Hardware/UsbHidTransport.cs` |
| **HidReportParser** | 事件驅動的 HID 報告解析器（關鍵效能點） | `Services/Hardware/HidReportParser.cs` |
| **IHardwareInterface** | 統一的硬體介面抽象層 | `Services/Hardware/IHardwareInterface.cs` |

---

## 分層架構圖

展示清晰的職責分離和依賴關係。

```mermaid
graph TB
    subgraph "Application Layer (應用層)"
        VM[ViewModel<br/>RegisterViewViewModel]
    end

    subgraph "Interface Layer (介面層)"
        HW[IHardwareInterface<br/>ReadRegister / WriteRegister]
    end

    subgraph "Protocol Layer (協定層)"
        I2C[I2cOverHidService]
        UART[UartOverHidService]
    end

    subgraph "Transport Layer (傳輸層)"
        TL[ITransportLayer<br/>Send / Receive]
        HIDTrans[UsbHidTransport]
        CDCTrans[UsbCdcTransport]
    end

    subgraph "Hardware Layer (硬體層)"
        HIDDev[HidDeviceInstance<br/>HidSharp Library]
        Serial[SerialPort<br/>System.IO.Ports]
    end

    VM --> HW
    HW --> I2C
    HW --> UART
    I2C --> TL
    UART --> TL
    TL --> HIDTrans
    TL --> CDCTrans
    HIDTrans --> HIDDev
    CDCTrans --> Serial

    style VM fill:#8be9fd,stroke:#333,stroke-width:2px
    style HW fill:#bd93f9,stroke:#333,stroke-width:2px
    style I2C fill:#ffb86c,stroke:#333,stroke-width:2px
    style UART fill:#ffb86c,stroke:#333,stroke-width:2px
    style TL fill:#50fa7b,stroke:#333,stroke-width:2px
    style HIDDev fill:#ff79c6,stroke:#333,stroke-width:2px
    style Serial fill:#ff79c6,stroke:#333,stroke-width:2px
```

### 各層職責

#### Application Layer (應用層)
- **職責**: UI 邏輯、使用者互動、資料綁定
- **關鍵類別**: `RegisterViewViewModel`, `I2cTestViewModel`
- **設計模式**: MVVM + Dependency Injection

#### Interface Layer (介面層)
- **職責**: 提供統一的硬體操作介面
- **關鍵介面**: `IHardwareInterface`
- **方法**: `ReadRegister()`, `WriteRegister()`, `Connect()`, `Disconnect()`

#### Protocol Layer (協定層)
- **職責**: 實現特定通訊協定（I2C, UART）
- **關鍵類別**: `I2cOverHidService`, `UartOverHidService`
- **功能**: 封包格式化、CRC 計算、命令解析

#### Transport Layer (傳輸層)
- **職責**: 處理實際的資料傳輸
- **關鍵介面**: `ITransportLayer`
- **實現**: `UsbHidTransport`, `UsbCdcTransport`

#### Hardware Layer (硬體層)
- **職責**: 與作業系統 USB 驅動互動
- **依賴庫**: HidSharp (HID), System.IO.Ports (Serial)

---

## 事件驅動 HID 讀取流程

展示關鍵的事件驅動設計模式（避免 CPU 浪費的輪詢）。

```mermaid
sequenceDiagram
    participant VM as ViewModel
    participant HW as IHardwareInterface
    participant Proto as Protocol Service
    participant Trans as Transport Layer
    participant Parser as HidReportParser
    participant Device as HID Device

    VM->>HW: ReadRegister(address)
    HW->>Proto: ReadRegister(address)
    Proto->>Trans: Send(command)
    Trans->>Device: Write(report)

    Note over Parser: 事件驅動等待<br/>(非輪詢！)

    Device-->>Parser: Report Received (Event)
    Parser->>Parser: Enqueue Report
    Parser->>Parser: Signal Semaphore

    Proto->>Parser: WaitForCommandAsync(timeout)
    Parser-->>Proto: Response Data
    Proto-->>HW: Register Value
    HW-->>VM: Return Value

    Note over Parser: Zero CPU Usage<br/>使用 SemaphoreSlim
```

### 為何事件驅動至關重要？

#### ❌ 錯誤做法：輪詢循環

```csharp
// 浪費 CPU 資源的輪詢方式
while (true)
{
    if (queue.TryDequeue(out var data))
    {
        // 處理資料
        return data;
    }
    Thread.Sleep(10); // 持續消耗 CPU
}
```

**問題**:
- 持續消耗 CPU 資源（即使無資料）
- 增加系統延遲（sleep 間隔）
- 降低電池壽命（筆電/嵌入式系統）

#### ✅ 正確做法：事件驅動

```csharp
// 零 CPU 消耗的事件驅動方式
public async Task<byte[]> WaitForCommandAsync(int timeout)
{
    // 等待 Semaphore 信號（阻塞，但不消耗 CPU）
    await _semaphore.WaitAsync(timeout);

    if (_queue.TryDequeue(out var report))
    {
        return report;
    }

    throw new TimeoutException();
}

// 當 HID 報告到達時（事件觸發）
private void OnReportReceived(Report report)
{
    _queue.Enqueue(report.Data);
    _semaphore.Release(); // 釋放信號
}
```

**優勢**:
- ✅ **零 CPU 消耗**: 執行緒進入等待狀態
- ✅ **即時回應**: 事件觸發立即處理
- ✅ **可靠 Timeout**: 精確的逾時控制

**實作位置**: `Services/Hardware/HidReportParser.cs`

---

## 支援的協定組合

本專案支援三種主要的硬體通訊組合（注意：HID 和 CDC 是不同的 USB 類別）：

### 1. UART over USB/HID

```
ViewModel
    ↓
IUartProtocolService
    ↓
UartOverHidService (Protocol)
    ↓
UsbHidTransport (Transport - ITransportLayer)
    ↓
HidDeviceInstance (Hardware - HidSharp)
```

**使用情境**: 透過 USB HID 裝置進行 UART 通訊
**配置**: `appsettings.json` → `Uart` 區段
**USB 類別**: HID (Human Interface Device)

### 2. I2C over USB/HID

```
ViewModel
    ↓
IHardwareInterface
    ↓
I2cOverHidService (Protocol)
    ↓
UsbHidTransport (Transport - ITransportLayer)
    ↓
HidDeviceInstance (Hardware - HidSharp)
```

**使用情境**: 透過 USB HID 裝置進行 I2C 通訊
**配置**: `appsettings.json` → `I2c` 區段
**USB 類別**: HID (Human Interface Device)

### 3. UART over USB/CDC

```
ViewModel
    ↓
IUartProtocolService
    ↓
UartOverCdcService (Protocol)
    ↓
UsbCdcTransport (Transport - ITransportLayer)
    ↓
SerialPort (Hardware - System.IO.Ports)
```

**使用情境**: 使用標準 USB CDC (Virtual COM Port)
**配置**: COM Port 選擇（如 COM3, COM4）
**USB 類別**: CDC/ACM (Communications Device Class)
**重要**: CDC 和 HID 是**不同的 USB 類別**，使用完全不同的驅動程式和傳輸機制

### USB 類別差異說明

| 特性 | USB HID | USB CDC |
|-----|---------|---------|
| **USB 類別代碼** | 0x03 (HID) | 0x02 (CDC/ACM) |
| **驅動程式** | HID 驅動 (免驅) | Serial Port 驅動 (Virtual COM) |
| **存取方式** | HidSharp Library | System.IO.Ports (SerialPort) |
| **報告機制** | HID Reports (Input/Output/Feature) | 串流資料 (Stream) |
| **裝置偵測** | VID/PID + Usage Page | COM Port 列舉 |
| **資料格式** | 固定長度報告 (Report) | 可變長度位元組流 |
| **本專案服務** | UartOverHidService, I2cOverHidService | UartOverCdcService |
| **傳輸層** | UsbHidTransport | UsbCdcTransport |
| **典型應用** | 滑鼠、鍵盤、自訂控制器 | 虛擬串口、序列埠裝置 |

**關鍵差異**：
- **HID**: 使用 `HidDevice.Write(Report)` 和事件驅動的 `Report.Received`
- **CDC**: 使用 `SerialPort.Write(bytes)` 和 `SerialPort.DataReceived` 事件
- 兩者**不能混用**，必須根據硬體裝置的 USB 類別選擇對應的服務

---

## 關鍵設計原則

### 1. 依賴注入 (Dependency Injection)

所有服務透過建構子注入，確保可測試性和鬆耦合：

```csharp
public class RegisterViewViewModel : ObservableObject
{
    private readonly IHardwareInterface _hardware;
    private readonly ILogger _logger;

    public RegisterViewViewModel(
        IHardwareInterface hardware,
        ILogger logger)
    {
        _hardware = hardware;
        _logger = logger;
    }
}
```

### 2. 介面抽象 (Interface Abstraction)

使用 `IHardwareInterface` 統一所有協定的操作：

```csharp
public interface IHardwareInterface
{
    Task<byte[]> ReadRegisterAsync(byte address, int length);
    Task WriteRegisterAsync(byte address, byte[] data);
    Task<bool> ConnectAsync();
    Task DisconnectAsync();
}
```

### 3. 事件驅動 (Event-Driven)

使用 `SemaphoreSlim` 實現事件驅動的非同步等待：

```csharp
private readonly SemaphoreSlim _semaphore = new(0, 1);

// 等待事件
await _semaphore.WaitAsync(timeout);

// 觸發事件
_semaphore.Release();
```

### 4. 錯誤處理 (Error Handling)

統一的錯誤處理模式：

```csharp
try
{
    var data = await _hardware.ReadRegisterAsync(address, length);
    return data;
}
catch (TimeoutException ex)
{
    _logger.Warning("讀取暫存器逾時: {Address}", address);
    throw;
}
catch (Exception ex)
{
    _logger.Error(ex, "讀取暫存器時發生錯誤");
    throw;
}
```

### 5. 非同步操作 (Async/Await)

所有 I/O 操作使用非同步模式，避免阻塞 UI 執行緒：

```csharp
[RelayCommand]
private async Task ReadRegisterAsync()
{
    try
    {
        var data = await _hardware.ReadRegisterAsync(address, length);
        UpdateUI(data);
    }
    catch (Exception ex)
    {
        await ShowErrorAsync(ex.Message);
    }
}
```

---

## 效能考量

### HID 讀取效能

| 方法 | CPU 使用率 | 回應時間 | 適用性 |
|-----|-----------|---------|--------|
| **輪詢循環** | 5-10% (持續) | 0-10ms (延遲) | ❌ 不推薦 |
| **事件驅動** | 0% (等待中) | <1ms (即時) | ✅ 推薦 |

### 記憶體使用

- **HID Report Queue**: 最多 100 個報告 (可配置)
- **Transport Buffer**: 64-256 bytes (依裝置而定)
- **總記憶體占用**: <1 MB

---

## 相關文件

| 文件 | 用途 |
|-----|------|
| `USB_HID自動偵測與讀寫流程.md` | USB HID 裝置偵測和讀寫詳細流程 |
| `HID_REPORT_PARSER_實作說明.md` | HidReportParser 實作細節和設計決策 |
| `CLAUDE.md` | 完整的專案開發指南 |
| `PROJECT_STATUS.md` | 專案當前狀態和已知問題 |

---

## 故障排除

### 問題：無法偵測到 USB 裝置

**可能原因**:
1. `usbconfig.json` 配置不正確（VID/PID 錯誤）
2. USB 驅動未安裝或損壞
3. 裝置已被其他程式佔用

**解決方法**:
1. 檢查 `usbconfig.json` 中的 VID/PID
2. 使用裝置管理員確認驅動狀態
3. 關閉其他可能佔用裝置的程式

### 問題：讀取操作逾時

**可能原因**:
1. 裝置未正確回應
2. Timeout 設定過短
3. HID Report Parser 未正確初始化

**解決方法**:
1. 檢查裝置韌體是否正常
2. 增加 `appsettings.json` 中的 `ReadTimeout` 值
3. 檢查日誌中的 HID 事件

### 問題：資料接收不完整

**可能原因**:
1. Report ID 不匹配
2. 封包大小超過 HID Report 大小
3. CRC 校驗失敗

**解決方法**:
1. 確認 `usbconfig.json` 中的 `ReportId` 設定
2. 檢查協定層的封包大小限制
3. 查看日誌中的 CRC 錯誤訊息

---

**文件版本**: 1.0
**最後更新**: 2026-01-30
**維護者**: 開發團隊
