# 硬體服務架構指南 (Hardware Services Guide)

本文件說明 `GmtTestTool` 專案中整合後的硬體服務架構，涵蓋 MCU 控制、PWM 管理、暫存器存取協議生成以及底層通訊機制的設計與使用方式。

## 1. 架構總覽 (Architecture Overview)

系統採用**單一進入點**的服務架構，`IHardwareControlService` 不僅負責系統控制，還充當協議工廠 (Protocol Factory)，為上層 ViewModels 提供所有硬體相關資源。

```mermaid
graph TD
    VM[RegisterViewViewModel] --> IHCS[IHardwareControlService]
    MainVM[MainViewModel] --> IHCS
    
    subgraph "HardwareControlService (The Hub)"
        IHCS -- "CreateProtocolService()" --> IProtocol["IHardwareInterface (UART/I2C/HID)"]
        IHCS -- "IMcuService Methods" --> IMcu[MCU Logic]
        IHCS -- "Pwms Property" --> IPwmS[PWM Management]
    end
    
    IProtocol --> Trans[UsbHidTransport]
    IMcu --> Trans
    
    Trans --> HID[HidDeviceInstance]
    Trans --> CDC[SerialPort]
```

### 核心層級
1.  **應用層 (Application)**: ViewModels 統一依賴 `IHardwareControlService`。
2.  **服務層 (Service)**: 
    *   `IHardwareControlService`: 全能硬體服務介面。
    *   **職責**:
        *   **MCU 控制**: GPIO, System, Memory (SCPI 指令)。
        *   **PWM 管理**: 維護並提供系統中所有 PWM 資源清單。
        *   **協議工廠**: 根據晶片設定 (JSON) 動態創建 `IHardwareInterface` (如 UART/I2C Protocol Service)。
3.  **傳輸層 (Transport)**: `ITransportLayer` 處理通訊協定與封包傳輸。

---

## 2. 核心服務介紹

### 2.1 整合控制服務 (`IHardwareControlService`)
這是一個 Facade 介面，也是系統中硬體操作的中心樞紐。

**主要 API**:
*   `CreateProtocolService(ProtocolType type, ...)`: 替代原本的 `HardwareServiceFactory`，用於建立暫存器讀寫介面。
*   `Pwms`: 取得所有可用 PWM。
*   `SetGpioPinAsync`, `WriteMcuBufferAsync` 等: 直接控制 MCU。

**基礎使用範例 (ViewModel)**:
```csharp
public class MyViewModel
{
    private readonly IHardwareControlService _hardware;

    public MyViewModel(IHardwareControlService hardware)
    {
        _hardware = hardware;
    }

    public async Task DemoAsync()
    {
        // 1. 直接控制 GPIO
        await _hardware.SetGpioPinAsync(0, 9, 1);
        
        // 2. 存取 PWM 清單
        var firstPwm = _hardware.Pwms.FirstOrDefault();
        if (firstPwm != null)
        {
            await firstPwm.SetAsync(25000, 50);
        }
    }
}
```

---

## 3. 詳細使用指南 (Detailed Usage Guide)

### 3.1 使用 PWM 服務
`IHardwareControlService` 自動管理系統中所有可用的 PWM 資源。

```csharp
public async Task ControlPwmAsync(IHardwareControlService hardware)
{
    var allPwms = hardware.Pwms;
    foreach (var pwm in allPwms)
    {
        // 設定 25kHz, 50% 佔空比
        await pwm.SetAsync(frequency: 25000, duty: 50, inverted: false);
    }
}
```

### 3.2 使用 MCU 服務
直接控制微控制器的周邊功能 (GPIO, Relay, System, Memory)。

```csharp
public async Task ControlMcuAsync(IHardwareControlService hardware)
{
    // GPIO 設定
    await hardware.SetGpioPinAsync(0, 5, 1);
    
    // 記憶體操作 (混合數據封包)
    byte[] data = new byte[] { 0x01, 0x02, 0x03, 0x04 };
    await hardware.WriteMcuBufferAsync(data, 0x20000000);
}
```

### 3.3 使用 I2C over HID (含批次讀寫)
用於存取使用 I2C 介面的晶片暫存器。系統會自動處理 HID 封包限制與 EEPROM 頁對齊。

```csharp
public async Task UseI2cBatchAsync(IHardwareControlService hardware)
{
    var i2c = hardware.CreateProtocolService(ProtocolType.I2C, useMock: false, deviceAddress: "0xA0");
    i2c.AddressSize = 8;
    i2c.ValueSize = 8;

    // --- 單個讀寫 ---
    uint val = await i2c.ReadRegisterAsync(0x10);
    await i2c.WriteRegisterAsync(0x10, 0xFF);

    // --- 批次讀取 (Multi-byte Read) ---
    // 從 0x00 開始讀取 16 個暫存器
    // 系統會自動處理 HID 64-byte 限制（分批請求）
    uint[] results = await i2c.ReadMultipleRegistersAsync(startAddress: 0x00, count: 16);

    // --- 批次寫入 (Multi-byte Write / Page Write) ---
    // 系統會自動遵守 BytesPerPage (預設 16) 進行分頁寫入，避免跨頁錯誤
    uint[] valuesToWrite = new uint[] { 0x01, 0x02, 0x03, 0x04 };
    await i2c.WriteMultipleRegistersAsync(startAddress: 0x20, values: valuesToWrite);
}
```

### 3.4 使用 UART over HID (含批次讀寫)
用於存取使用 UART 介面的晶片暫存器。系統使用專有的批次指令（R/A0 格式）以提高傳輸效率。

```csharp
public async Task UseUartBatchAsync(IHardwareControlService hardware)
{
    var uart = hardware.CreateProtocolService(ProtocolType.UART, useMock: false);
    uart.AddressSize = 8;
    uart.ValueSize = 8;

    // --- 批次讀取 ---
    // 底層發送指令如：R00040004 (從 0x00 讀取 4 個暫存器，總位元組數 4)
    uint[] results = await uart.ReadMultipleRegistersAsync(0x00, 4);

    // --- 批次寫入 ---
    // 底層發送指令如：A000123456 (從 0x00 開始連續寫入 0x12, 0x34, 0x56)
    uint[] data = new uint[] { 0x12, 0x34, 0x56 };
    await uart.WriteMultipleRegistersAsync(0x00, data);
}
```

---

## 4. API 參考 (API Reference)

### 4.1 IHardwareControlService
整合介面，繼承自 `IMcuService` 與 `IPwmService`。

| 方法/屬性 | 說明 |
| :--- | :--- |
| `CreateProtocolService(...)` | 建立特定協議 (UART/I2C/HID) 的硬體服務實作 |
| `Pwms` (Property) | 取得目前系統中所有可用的 `IPwm` 實例清單 |
| `InitPwmAsync(...)` | 初始化 PWM (發送 `PWM:init` 指令) |
| `SetGpioPinAsync(...)` | 設定 MCU GPIO 輸出 |
| `WriteMcuBufferAsync(...)` | 寫入位元組資料到 MCU 緩衝區（混合封包） |
| `ReadFlashAsync(...)` | 從 MCU Flash 讀取資料 |

### 4.2 IHardwareInterface (暫存器讀寫介面)
由 `CreateProtocolService` 回傳，提供高效的暫存器操作方法。

| 方法/屬性 | 說明 |
| :--- | :--- |
| `ReadRegisterAsync(uint addr)` | 讀取單個暫存器 |
| `WriteRegisterAsync(uint addr, uint val)` | 寫入單個暫存器 |
| `ReadMultipleRegistersAsync(uint addr, int count)` | **批次讀取**：單次 HID 傳輸請求多個連續位址（自動分批） |
| `WriteMultipleRegistersAsync(uint addr, uint[] vals)` | **批次寫入**：單次 HID 傳輸寫入多個連續位址（自動處理頁邊界與分批） |
| `AddressSize / ValueSize` | 設定協議使用的位址與數值寬度（影響指令生成） |

---

## 5. 註冊機制 (DI Registration)

系統移除了 `HardwareServiceFactory`，所有功能集中註冊：

```csharp
// 註冊主服務 (Scoped)
services.AddScoped<IHardwareControlService, HardwareControlService>();

// 映射別名介面 (Backward Compatibility)
services.AddScoped<IMcuService>(sp => sp.GetRequiredService<IHardwareControlService>());
services.AddScoped<IPwmService>(sp => sp.GetRequiredService<IHardwareControlService>());
```
