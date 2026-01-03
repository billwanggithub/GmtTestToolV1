# PWM 系統技術指南 (GmtTestTool)

本文件說明 `GmtTestTool` 專案中 `PWM` 模組的運作原理、軟體架構以及與硬體通訊時使用的 HID 命令。

## 1. 軟體架構 (Software Architecture)

PWM 模組採用 **MVVM (Model-View-ViewModel)** 模式實作，以確保 UI 與底層硬體通訊邏輯解耦。

### 核心介面 (`IPwm.cs`)
所有 PWM 實作都必須繼承 `IPwm` 介面，這確保了無論是控制 MCU 內建計時器還是外部晶片暫存器，ViewModel 都能以統一的方式操作。

```csharp
public interface IPwm
{
    int Channel { get; set; }
    decimal Frequency { get; set; }
    decimal Duty { get; set; }
    bool IsInverted { get; set; }
    
    // 初始化並啟動 (發送 PWM:init 指令)
    Task InitializeAsync(decimal frequency, decimal duty, bool inverted = false);
    
    // 設定參數 (發送 PWM:set 指令)
    Task SetAsync(decimal frequency, decimal duty, bool inverted = false);
    
    Task StopAsync();
}
```

### 實作類型
1.  **PwmTimer (`PwmTimer.cs`)**: 控制通用 MCU 韌體的 PWM 模組（經由 USB HID）。
2.  **PwmMxxxx (`PwmMxxxx.cs`)**: 控制特定晶片 (Mxxxx 系列) 的暫存器（經由 UART）。

---

## 2. HID 通訊命令 (MCU Commands for PWM)

當使用 `PwmTimer` 時，系統透過 USB HID 傳送 SCPI 風格的字串指令。

### A. 初始化命令 (`PWM:init`)
當呼叫 `InitializeAsync()` 或在 USB 連線自動初始化時發送。
- **格式**: `PWM:init:[index]:[ch]:[duty]:[frequency]\n`
- **組成細節**:
  - `index`: PWM 實體索引 (0 或 1)。
  - `ch`: 硬體通道 (Channel)。
  - `duty`: 初始佔空比百分比 (0~100)。
  - `frequency`: 初始頻率 (Hz)。
- **範例**: `PWM:init:0:0:0:1000\n` (初始化 Timer 0, Channel 0, 0% Duty, 1000Hz)

### B. 設定命令 (`PWM:set`)
當滑桿拖動結束或數值改變時發送。
- **格式**: `PWM:set:[index]:[duty]:[frequency]\n`
- **注意**: 此指令不包含 Channel 參數，僅針對 Timer 實體更新頻率與佔空比。
- **範例**: `PWM:set:0:50:1000\n` (設定 Timer 0 為 50% Duty, 1000Hz)

### C. 停止命令
- **行為**: 呼叫 `StopAsync()` 時，實際上是發送 `PWM:set` 指令並將 `duty` 設為 `0`。
- **範例**: `PWM:set:0:0:1000\n`

---

## 3. 自動初始化流程 (Auto-Initialization)

系統具備智慧初始化機制，僅在特定條件下自動啟動 PWM：

1.  **觸發時機**: 
    - 應用程式啟動且 USB 已連線時。
    - USB 裝置熱插拔連線時。
2.  **判斷邏輯**:
    - 檢查連線裝置名稱是否包含 "**Normal**" (排除 Bootloader 模式)。
    - 僅針對 **MCU Timer PWM** 執行初始化 (排除 Chip PWM)。
3.  **執行動作**:
    - 自動選擇 PWM 0。
    - 發送 `PWM:init` 指令 (1000Hz, 0% Duty)。

---

## 4. 佔空比轉換與硬體處理

不同的硬體對「佔空比」的解釋不同：

- **通用 MCU**: 接受 0-100 的百分比值。如果設定了 `IsInverted`，軟體會先計算 `100 - duty` 再送出。
- **Mxxxx 晶片**: 暫存器 `0x87` 接受一個 byte (0-255)。
  - **計算公式**: `byte dutyValue = (byte)(dutyPercent * 255 / 100);`
  - **通訊方式**: 經由 UART 發送 `A087[XX]`。

---

## 5. 解析度計算

系統根據 MCU 的 **96MHz** 時鐘計算目前的硬體解析度：

- **Prescaler**: 72 (預設)。
- **ARR (Auto-Reload Register)**: `(SystemClock / (Prescaler * Frequency)) - 1`。
- **Steps**: `ARR + 1`。
- **解析度**: `100 / Steps` (%)。

例如在 1kHz 時，解析度約為 0.075%。

---

## 6. PWM 類型比較與指令對照

本節總結系統中兩類 PWM 的行為差異。

| 特性 | **MCU Timer PWM** (PwmTimer) | **Mxxxx Chip PWM** (PwmMxxxx) |
| :--- | :--- | :--- |
| **用途** | 控制 MCU 內部計時器產生的 PWM 訊號 | 控制外部 Mxxxx 晶片暫存器產生的 PWM |
| **控制介面** | USB HID (SCPI 指令) | UART over HID (暫存器寫入) |
| **初始化指令** | `PWM:init:[index]:[ch]:[duty]:[frequency]` | `UART:deinit` -> `UART:init:9600:0:0` (UART Reset) |
| **設定指令** | `PWM:set:[index]:[duty]:[frequency]` | 寫入暫存器 `0x87` (UART Write) |
| **時脈來源** | MCU 系統時鐘 (96 MHz) | 晶片內部時鐘 (固定或另行配置) |
| **占空比解析度** | 高精度 (取決於 `96MHz / Freq`) | 8-bit (0-255 steps) |
| **自動初始化** | ✅ 支援 (Normal 模式連線時自動啟動) | ❌ 不支援 (需手動設定) |
| **通道 (Channel)** | 0, 1 (目前實作 Timer 0, 1) | 0 (通常僅單一通道) |
| **反相支援** | ✅ 軟體計算 `100 - duty` | ✅ 軟體計算 `100 - duty` |