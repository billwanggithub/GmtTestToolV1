# 硬體服務架構指南 (Hardware Services Guide)

本文件說明 `GmtTestTool` 專案中整合後的硬體服務架構，涵蓋 MCU 控制、PWM 管理以及底層通訊機制的設計與使用方式。

## 1. 架構總覽 (Architecture Overview)

系統採用整合型服務架構，將 MCU 控制與 PWM 資源管理合併於 `IHardwareControlService` 中，以簡化 ViewModel 的依賴注入。

```mermaid
graph TD
    VM[ViewModel] --> IHCS[IHardwareControlService]
    
    subgraph "HardwareControlService (Integrated)"
        IHCS --> IMcu[IMcuService Logic]
        IHCS --> IPwmS[IPwmService Logic]
    end
    
    IPwmS --> PwmTimer["PwmTimer (MCU)"]
    IPwmS --> PwmMxxxx["PwmMxxxx (Chip)"]
    
    PwmTimer --> IMcu
    PwmMxxxx --> HW[IHardwareInterface]
    
    IMcu --> Trans[ITransportLayer]
    HW --> Trans
    
    Trans --> HID[HidDeviceInstance]
    Trans --> CDC[SerialPort]
```

### 核心層級
1.  **應用層 (Application)**: ViewModels 透過 `IHardwareControlService` 介面操作所有硬體功能。
2.  **服務層 (Service)**: 
    *   `IHardwareControlService`: 整合介面，同時繼承 `IMcuService` 與 `IPwmService`。
    *   **實作內容**:
        *   MCU 控制: 封裝 MCU 的 SCPI 指令 (GPIO, System, Memory)。
        *   PWM 管理: 統一管理不同來源的 PWM (MCU Timer vs Chip Register)。
3.  **傳輸層 (Transport)**: `ITransportLayer` 處理通訊協定與封包傳輸。
4.  **驅動層 (Driver)**: `HidDeviceInstance` 處理底層 USB HID 報告。

---

## 2. 核心服務介紹

### 2.1 整合控制服務 (`IHardwareControlService`)
這是一個 Facade 介面，讓開發者只需注入一個服務即可存取 MCU 腳位與 PWM 通道。

**使用範例**:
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

## 3. 註冊機制 (DI Registration)

在 `ServiceCollectionExtensions` 中，我們將多個介面映射到同一個實作類別實例：

```csharp
// 註冊主服務 (Scoped)
services.AddScoped<IHardwareControlService, HardwareControlService>();

// 映射舊有介面到同一個實例，確保相容性與狀態一致
services.AddScoped<IMcuService>(sp => sp.GetRequiredService<IHardwareControlService>());
services.AddScoped<IPwmService>(sp => sp.GetRequiredService<IHardwareControlService>());
```

這種做法確保了無論注入哪一個介面，背後操作的都是同一個 `HardwareControlService` 實體，這對於需要共享 PWM 列表與連線狀態的功能至關重要。