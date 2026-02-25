# GPIO API User Guide

GmtTestTool GPIO 子系統提供完整的 GPIO 腳位控制能力，涵蓋讀取、寫入、模式設定、狀態切換、脈衝產生以及 ISP 電源控制。本文件說明所有 GPIO 相關的 SCPI 命令、WPF 應用程式 API，以及 UI 操作方式。

---

## 目錄

1. [命令總覽](#1-命令總覽)
2. [Port / Pin 對應表](#2-port--pin-對應表)
3. [GPIO 模式定義](#3-gpio-模式定義)
4. [SCPI 命令詳細說明](#4-scpi-命令詳細說明)
5. [WPF 應用程式 API](#5-wpf-應用程式-api)
6. [UI 操作指南](#6-ui-操作指南)
7. [GPIO 設定檔](#7-gpio-設定檔)
8. [程式碼範例](#8-程式碼範例)
9. [疑難排解](#9-疑難排解)

---

## 1. 命令總覽

| # | 命令 | SCPI 格式 | 方向 | 說明 |
|---|------|-----------|------|------|
| 1 | `set` | `GPIO:set:{port}:{pin}:{state}` | 送出 | 設定單一腳位輸出值 |
| 2 | `setport` | `GPIO:setport:{port}:{hexValue}` | 送出 | 設定整個 Port 的 LSB 8-bit 值 |
| 3 | `mode` | `GPIO:mode:{port}:{pin}:{mode}:{state}` | 送出 | 設定 GPIO 模式（舊版，mode 0-4） |
| 4 | `mode1` | `GPIO:mode1:{port}:{pin}:{mode}:{state}` | 送出 | 設定 GPIO 模式（新版，mode 0-6） |
| 5 | `toggle` | `GPIO:toggle:{port}:{pin}` | 送出 | 切換腳位輸出狀態 |
| 6 | `pulse` | `GPIO:pulse:{port}:{pin}:{ms}:{invert}` | 送出 | 產生脈衝訊號（射後不理） |
| 7 | `get?` | `GPIO:get?:{port}:{pin}` | 查詢 | 讀取腳位輸入狀態 |
| 8 | `hv` | `GPIO:hv:{mode}` | 送出 | ISP HV（高電壓）控制 |
| 9 | `pwr` | `GPIO:pwr:{mode}` | 送出 | ISP PWR（電源）控制 |

---

## 2. Port / Pin 對應表

| Port Index | 名稱 | 說明 |
|------------|------|------|
| 0 | PA | Port A |
| 1 | PB | Port B |
| 2 | PC | Port C |
| 3 | PD | Port D |
| 4 | PE | Port E |
| 5 | PF | Port F |
| 6 | PG | Port G |
| 7 | PH | Port H |

- **Pin 範圍**: 0–15（依 MCU 而定）
- **顯示格式**: `[PA04]`（Port A, Pin 4）

---

## 3. GPIO 模式定義

### 新版模式 (`mode1`，推薦使用)

| Mode | 名稱 | 說明 | 方向 |
|------|------|------|------|
| 0 | Input Floating | 浮接輸入 | 輸入 |
| 1 | Input Pull-Up | 上拉輸入 | 輸入 |
| 2 | Input Pull-Down | 下拉輸入 | 輸入 |
| 3 | Output Push-Pull | 推輓輸出 | 輸出 |
| 4 | Output Open-Drain | 開漏輸出 | 輸出 |
| 5 | AF Push-Pull | 替代功能推輓 | 輸出 |
| 6 | AF Open-Drain | 替代功能開漏 | 輸出 |

> Mode 0–2 為輸入模式，3–6 為輸出模式。UI 會依據模式自動切換 `IsInput` 旗標。

### 舊版模式 (`mode`，向下相容)

| Mode | 名稱 |
|------|------|
| 0 | Input Floating |
| 1 | Input Pull-Up |
| 2 | Input Pull-Down |
| 3 | Output Push-Pull |
| 4 | Output Open-Drain |

> 舊版命令僅支援 5 種模式（0–4），建議新功能使用 `mode1`。

---

## 4. SCPI 命令詳細說明

### 4.1 `set` — 設定單一腳位

```
GPIO:set:{port}:{pin}:{state}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 (0–7) |
| `pin` | int | Pin 編號 (0–15) |
| `state` | int | `0` = LOW, `1` = HIGH |

**範例**: 將 PA4 設為 HIGH

```
GPIO:set:0:4:1\n
```

**回應**: 無

---

### 4.2 `setport` — 設定整個 Port

```
GPIO:setport:{port}:{hexValue}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 (0–7) |
| `hexValue` | hex | LSB 8-bit 值（兩位十六進位） |

**範例**: 將 PB 的低 8 位元設為 `0xA5`

```
GPIO:setport:1:A5\n
```

**回應**: 無

> 此命令一次設定 Port 的 Pin 0–7，適合批次控制場景。

---

### 4.3 `mode` — 設定 GPIO 模式（舊版）

```
GPIO:mode:{port}:{pin}:{mode}:{state}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 |
| `pin` | int | Pin 編號 |
| `mode` | int | 模式 (0–4) |
| `state` | int | 初始狀態 `0`/`1` |

**範例**: 將 PA0 設為 Output Push-Pull，初始 LOW

```
GPIO:mode:0:0:3:0\n
```

---

### 4.4 `mode1` — 設定 GPIO 模式（新版）

```
GPIO:mode1:{port}:{pin}:{mode}:{state}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 |
| `pin` | int | Pin 編號 |
| `mode` | int | 模式 (0–6) |
| `state` | int | 初始狀態 `0`/`1` |

**範例**: 將 PB3 設為 AF Open-Drain，初始 HIGH

```
GPIO:mode1:1:3:6:1\n
```

> 新版命令額外支援 AF Push-Pull (5) 和 AF Open-Drain (6)。

---

### 4.5 `toggle` — 切換腳位狀態

```
GPIO:toggle:{port}:{pin}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 |
| `pin` | int | Pin 編號 |

**範例**: 切換 PA4 的輸出狀態

```
GPIO:toggle:0:4\n
```

**回應**: 無

> MCU 端會將腳位狀態反轉（HIGH → LOW 或 LOW → HIGH）。

---

### 4.6 `pulse` — 產生脈衝

```
GPIO:pulse:{port}:{pin}:{durationMs}:{invert}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 |
| `pin` | int | Pin 編號 |
| `durationMs` | int | 脈衝寬度（毫秒） |
| `invert` | int | `0` = 正常 (HIGH→delay→LOW)，`1` = 反轉 (LOW→delay→HIGH) |

**範例**: PA7 產生 100ms 正向脈衝

```
GPIO:pulse:0:7:100:0\n
```

**範例**: PA7 產生 50ms 反向脈衝

```
GPIO:pulse:0:7:50:1\n
```

**回應**: 無（射後不理，MCU 非同步執行）

---

### 4.7 `get?` — 讀取腳位狀態

```
GPIO:get?:{port}:{pin}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `port` | int | Port 索引 |
| `pin` | int | Pin 編號 |

**範例**: 讀取 PA0

```
GPIO:get?:0:0\n
```

**回應**: `0` 或 `1`（純文字）

> 命令中的 `?` 表示查詢，MCU 會回傳目前腳位電平。

---

### 4.8 `hv` — ISP 高電壓控制

```
GPIO:hv:{mode}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `mode` | int | HV 模式值（依 ISP 規格定義） |

**範例**: 啟用 ISP HV

```
GPIO:hv:1\n
```

**回應**: 無

> 用於 ISP 燒錄流程中的高電壓控制，需搭配 `pwr` 命令使用。

---

### 4.9 `pwr` — ISP 電源控制

```
GPIO:pwr:{mode}\n
```

| 參數 | 型別 | 說明 |
|------|------|------|
| `mode` | int | PWR 模式值（依 ISP 規格定義） |

**範例**: 啟用 ISP 電源

```
GPIO:pwr:1\n
```

**回應**: 無

---

## 5. WPF 應用程式 API

### 5.1 `IMcuService` 介面

所有 GPIO 操作透過 `IMcuService` 介面進行，定義於 `Services/Interfaces/IMcuService.cs`。

| 方法 | SCPI 命令 | 說明 |
|------|-----------|------|
| `SetGpioPinAsync(port, pin, value)` | `GPIO:set` | 設定單一腳位 |
| `SetGpioPortAsync(port, value)` | `GPIO:setport` | 設定整個 Port |
| `SetGpioModeAsync(port, pin, mode, state)` | `GPIO:mode1` | 設定模式（新版） |
| `SetGpioModeLegacyAsync(port, pin, mode, state)` | `GPIO:mode` | 設定模式（舊版） |
| `ToggleGpioPinAsync(port, pin)` | `GPIO:toggle` | 切換狀態 |
| `TriggerPulseAsync(port, pin, durationMs, invert)` | `GPIO:pulse` | 產生脈衝 |
| `ReadGpioPinAsync(port, pin)` | `GPIO:get?` | 讀取狀態 |
| `SetIspHvAsync(mode)` | `GPIO:hv` | ISP HV 控制 |
| `SetIspPwrAsync(mode)` | `GPIO:pwr` | ISP PWR 控制 |

#### `SetGpioPinAsync(int port, int pin, int value)`

設定單一 GPIO 腳位的輸出電平。

```
FUNCTION SetGpioPinAsync(port, pin, value):
    command ← "GPIO:set:{port}:{pin}:{value}\n"
    LOG_DEBUG("Sending GPIO Set: " + command)
    AWAIT transport.SendCommandAsync(command)
    // 無回應，射後不理
END
```

#### `ReadGpioPinAsync(int port, int pin) → bool?`

讀取單一 GPIO 腳位的目前電平，是唯一會等待 MCU 回應的 GPIO 命令。

```
FUNCTION ReadGpioPinAsync(port, pin) → bool?:
    command ← "GPIO:get?:{port}:{pin}\n"
    AWAIT transport.SendCommandAsync(command)

    response ← AWAIT transport.ReceiveResponseAsync()
    LOG_DEBUG("GPIO Read Response: " + response)

    cleanResponse ← response.Trim()
    SWITCH cleanResponse:
        CASE "1": RETURN true
        CASE "0": RETURN false
        DEFAULT:  RETURN null      // 解析失敗
END
```

#### `SetGpioPortAsync(int port, byte value)`

一次設定整個 Port 的 LSB 8-bit（Pin 0–7），值以兩位十六進位送出。

```
FUNCTION SetGpioPortAsync(port, value):
    hexStr ← value 轉為兩位大寫十六進位 (e.g. 0xA5 → "A5")
    command ← "GPIO:setport:{port}:{hexStr}\n"
    LOG_DEBUG("Sending GPIO SetPort: " + command)
    AWAIT transport.SendCommandAsync(command)
END
```

#### `SetGpioModeAsync(int port, int pin, int mode, int initialState)`

使用新版 `mode1` 命令設定 GPIO 模式（支援 7 種模式 0–6）。

```
FUNCTION SetGpioModeAsync(port, pin, mode, initialState):
    command ← "GPIO:mode1:{port}:{pin}:{mode}:{initialState}\n"
    AWAIT transport.SendCommandAsync(command)
    // MCU 重新配置腳位暫存器，套用模式與初始電平
END
```

#### `SetGpioModeLegacyAsync(int port, int pin, int mode, int initialState)`

使用舊版 `mode` 命令設定 GPIO 模式（僅支援 5 種模式 0–4），供舊版韌體相容。

```
FUNCTION SetGpioModeLegacyAsync(port, pin, mode, initialState):
    command ← "GPIO:mode:{port}:{pin}:{mode}:{initialState}\n"
    LOG_DEBUG("Sending GPIO Mode (legacy): " + command)
    AWAIT transport.SendCommandAsync(command)
END
```

#### `ToggleGpioPinAsync(int port, int pin)`

由 MCU 端反轉腳位輸出狀態，無需應用端追蹤目前電平。

```
FUNCTION ToggleGpioPinAsync(port, pin):
    command ← "GPIO:toggle:{port}:{pin}\n"
    LOG_DEBUG("Sending GPIO Toggle: " + command)
    AWAIT transport.SendCommandAsync(command)
    // MCU 內部: pin_state ← NOT pin_state
END
```

#### `TriggerPulseAsync(int port, int pin, int durationMs, int invert = 0)`

產生一個定寬脈衝，MCU 非同步執行（射後不理）。

```
FUNCTION TriggerPulseAsync(port, pin, durationMs, invert = 0):
    command ← "GPIO:pulse:{port}:{pin}:{durationMs}:{invert}\n"
    AWAIT transport.SendCommandAsync(command)

    // MCU 非同步執行：
    // IF invert == 0:
    //     pin ← HIGH → delay(durationMs) → pin ← LOW
    // ELSE:
    //     pin ← LOW  → delay(durationMs) → pin ← HIGH
END
```

#### `SetIspHvAsync(int mode)`

控制 ISP 高電壓輸出，用於晶片燒錄流程。

```
FUNCTION SetIspHvAsync(mode):
    command ← "GPIO:hv:{mode}\n"
    LOG_DEBUG("Sending ISP HV: " + command)
    AWAIT transport.SendCommandAsync(command)
    // mode=1: 啟用 HV, mode=0: 關閉 HV
END
```

#### `SetIspPwrAsync(int mode)`

控制 ISP 電源輸出，用於晶片燒錄流程。

```
FUNCTION SetIspPwrAsync(mode):
    command ← "GPIO:pwr:{mode}\n"
    LOG_DEBUG("Sending ISP PWR: " + command)
    AWAIT transport.SendCommandAsync(command)
    // mode=1: 啟用 PWR, mode=0: 關閉 PWR
END
```

### 5.2 `GpioPinViewModel` 命令

每個 GPIO 腳位由一個 `GpioPinViewModel` 實例表示，提供以下 `RelayCommand`：

| 命令 | 觸發方式 | 說明 |
|------|----------|------|
| `ReadCommand` | UI「R」按鈕 | 讀取腳位狀態，更新 `Value` |
| `ToggleCommand` | UI「T」按鈕 | 切換輸出狀態（僅輸出模式） |
| `WriteAsync()` | `Value` 屬性變更 | 自動寫入（fire-and-forget） |
| `SetModeAsync()` | Init 流程 | 發送 `mode1` 命令 |

### 5.3 `GpioTestViewModel` 命令

GPIO 測試視窗由 `GpioTestViewModel` 管理，提供批次操作：

| 命令 | UI 按鈕 | 說明 |
|------|---------|------|
| `InitCommand` | Init（橘色） | 批次初始化所有腳位模式 |
| `ReadAllCommand` | Read（綠色） | 批次讀取所有腳位 |
| `WriteAllCommand` | Write（粉色） | 批次寫入所有輸出腳位 |
| `LoadCommand` | Load（紫色） | 從 JSON 載入設定 |
| `SaveCommand` | Save（紅色） | 儲存設定到 JSON |

### 5.4 `IGpioHardwareService` 介面

提供 GPIO 操作的高階抽象層，定義於 `Services/Interfaces/IGpioHardwareService.cs`。
每個方法內部委派 `IMcuService`，並加上結構化日誌與錯誤處理。

| 方法 | 說明 |
|------|------|
| `SetGpioPinAsync(port, pin, value)` | 設定腳位（含日誌） |
| `ReadGpioPinAsync(port, pin)` | 讀取腳位（含日誌） |
| `SetGpioModeAsync(port, pin, mode, value)` | 設定模式 |
| `ToggleGpioPinAsync(port, pin)` | 切換狀態 |
| `SetGpioPortAsync(port, value)` | 設定整個 Port |
| `InitializeAsync(gpios)` | 批次初始化 |

> 注意：此介面目前未在 DI 容器中註冊。GXXXX 系列直接使用 `GpioPinViewModel` + `IMcuService`。

#### `SetGpioPinAsync(int port, int pin, int value) → bool`

```
FUNCTION SetGpioPinAsync(port, pin, value) → bool:
    TRY:
        LOG_INFO("[GPIO Set] P{PortMap[port]}{pin} = {value}")
        AWAIT mcuService.SetGpioPinAsync(port, pin, value)
        RETURN true
    CATCH ex:
        LOG_ERROR("[GPIO Set] Failed: " + ex.Message)
        RETURN false
END
```

#### `ReadGpioPinAsync(int port, int pin) → bool?`

```
FUNCTION ReadGpioPinAsync(port, pin) → bool?:
    TRY:
        LOG_INFO("[GPIO Read] P{PortMap[port]}{pin}")
        result ← AWAIT mcuService.ReadGpioPinAsync(port, pin)
        LOG_DEBUG("[GPIO Read] Result: " + result)
        RETURN result
    CATCH ex:
        LOG_ERROR("[GPIO Read] Failed: " + ex.Message)
        RETURN null
END
```

#### `SetGpioModeAsync(int port, int pin, int mode, int value)`

```
FUNCTION SetGpioModeAsync(port, pin, mode, value):
    TRY:
        modeName ← IF mode < ModeMap.Length THEN ModeMap[mode] ELSE "Mode {mode}"
        LOG_INFO("[GPIO Mode] P{PortMap[port]}{pin} = {modeName} (Initial: {value})")
        AWAIT mcuService.SetGpioModeAsync(port, pin, mode, value)
    CATCH ex:
        LOG_ERROR("[GPIO Mode] Failed: " + ex.Message)
END
```

#### `ToggleGpioPinAsync(int port, int pin)`

```
FUNCTION ToggleGpioPinAsync(port, pin):
    TRY:
        LOG_INFO("[GPIO Toggle] P{PortMap[port]}{pin}")
        AWAIT mcuService.ToggleGpioPinAsync(port, pin)
    CATCH ex:
        LOG_ERROR("[GPIO Toggle] Failed: " + ex.Message)
END
```

#### `SetGpioPortAsync(int port, byte value)`

```
FUNCTION SetGpioPortAsync(port, value):
    TRY:
        LOG_INFO("[GPIO SetPort] P{PortMap[port]} = 0x{value:X2}")
        AWAIT mcuService.SetGpioPortAsync(port, value)
    CATCH ex:
        LOG_ERROR("[GPIO SetPort] Failed: " + ex.Message)
END
```

#### `InitializeAsync(IEnumerable<GpioModel> gpios)`

```
FUNCTION InitializeAsync(gpios):
    LOG_INFO("Initializing GPIO pins...")

    FOR EACH gpio IN gpios:
        IF gpio.Mode HAS VALUE:
            initialValue ← IF gpio.Value == true THEN 1 ELSE 0
            AWAIT SetGpioModeAsync(gpio.Port, gpio.Pin, gpio.Mode, initialValue)
        // Mode 為 null 的腳位跳過，不發送命令

    LOG_INFO("GPIO initialization completed")
END
```

---

## 6. UI 操作指南

### 6.1 GPIO Test 視窗

GPIO Test 視窗以 2 欄網格呈現所有 GPIO 腳位。

#### 工具列按鈕

| 按鈕 | 顏色 | 功能 |
|------|------|------|
| **Init** | 橘色 | 依設定初始化所有腳位模式 |
| **Read** | 綠色 | 批次讀取所有腳位狀態 |
| **Write** | 粉色 | 批次寫入所有輸出腳位值 |
| **Load** | 紫色 | 從 JSON 檔案載入配置 |
| **Save** | 紅色 | 將目前配置儲存為 JSON |
| **Mode** | 核取方塊 | 顯示/隱藏模式下拉選單 |

#### 單一腳位控制元件

每個 GPIO 腳位顯示一列，包含以下控制元件：

```
┌──────────────────────────────────────────────────────────────┐
│ [Index] [Port▼][Pin] (R) (T) [☑] [Name_______________] [Mode▼] │
└──────────────────────────────────────────────────────────────┘
```

| 元件 | 說明 |
|------|------|
| **Index** | 腳位編號（唯讀） |
| **Port** | Port 下拉選單（PA–PH） |
| **Pin** | Pin 編號輸入框 |
| **R**（綠色圓形） | 讀取按鈕，發送 `get?` 命令 |
| **T**（金色圓形） | 切換按鈕，發送 `toggle` 命令（僅輸出模式可見） |
| **☑** | Value 核取方塊，勾選 = HIGH，取消 = LOW |
| **Name** | 自訂名稱（可編輯） |
| **Mode** | 模式下拉選單（勾選 Mode 時顯示） |

#### 操作流程

1. **初始配置**：按 **Load** 載入 JSON，或手動設定 Port/Pin/Mode
2. **初始化硬體**：按 **Init** 將所有腳位設定為指定模式
3. **讀取狀態**：按單一腳位的 **R** 或工具列的 **Read**
4. **控制輸出**：直接勾選/取消 Value 核取方塊（自動寫入），或按 **T** 切換
5. **儲存配置**：按 **Save** 匯出為 JSON 供日後使用

---

## 7. GPIO 設定檔

### 7.1 檔案位置

| 檔案 | 用途 |
|------|------|
| `configuration/gpioconfig.json` | MXXXX 預設配置 (16 pins) |
| `configuration/gpioconfig_gxxxx.json` | GXXXX 預設配置 (18 pins) |

載入優先順序：GXXXX 晶片系列使用 `gpioconfig_gxxxx.json`，其餘使用 `gpioconfig.json`。

### 7.2 JSON 格式

```json
[
  {
    "Port": 0,
    "Pin": 4,
    "Mode": 3,
    "Value": false,
    "Name": "ENA",
    "Tag": "ENA"
  },
  {
    "Port": 0,
    "Pin": 7,
    "Mode": 3,
    "Value": false,
    "Name": "TRIGGER",
    "Tag": "TRIGGER"
  }
]
```

| 欄位 | 型別 | 說明 |
|------|------|------|
| `Port` | int | Port 索引 (0=PA, 1=PB, ...) |
| `Pin` | int | Pin 編號 (0–15) |
| `Mode` | int | GPIO 模式 (0–6)，`null` 表示不初始化 |
| `Value` | bool | 初始值（`false`=LOW, `true`=HIGH） |
| `Name` | string | 顯示名稱 |
| `Tag` | string | 程式識別標籤（用於 `SetPinValueByTagAsync`） |

### 7.3 Tag 的用途

`Tag` 允許其他 ViewModel 透過名稱控制特定腳位：

```csharp
// 透過 Tag 設定 TRIGGER 腳位為 HIGH
await _gpioTestViewModel.SetPinValueByTagAsync("TRIGGER", true);
```

常用 Tag：

| Tag | 典型腳位 | 用途 |
|-----|----------|------|
| `ENA` | PA4 | 晶片致能 |
| `TRIGGER` | PA7 | PWM 觸發脈衝 |
| `IO1` | PA2 | GXXXX IO1 控制 |
| `IO2` | PA3 | GXXXX IO2 控制 |

---

## 8. 程式碼範例

### 8.1 基本讀寫

```csharp
// 透過 DI 注入 IMcuService（實際上是 IHardwareControlService）
public class MyViewModel
{
    private readonly IMcuService _mcu;

    public MyViewModel(IHardwareControlService hwService)
    {
        _mcu = hwService;
    }

    public async Task BasicGpioOperations()
    {
        // 讀取 PA0
        bool? state = await _mcu.ReadGpioPinAsync(port: 0, pin: 0);

        // 設定 PA4 = HIGH
        await _mcu.SetGpioPinAsync(port: 0, pin: 4, value: 1);

        // 切換 PA4
        await _mcu.ToggleGpioPinAsync(port: 0, pin: 4);
    }
}
```

### 8.2 批次設定 Port

```csharp
// 將 PB 的 Pin 0-7 全部設為 HIGH (0xFF)
await _mcu.SetGpioPortAsync(port: 1, value: 0xFF);

// 將 PB 設為交替 pattern (0xAA = 10101010)
await _mcu.SetGpioPortAsync(port: 1, value: 0xAA);
```

### 8.3 脈衝產生

```csharp
// PA7 產生 100ms 正向脈衝 (HIGH → delay → LOW)
await _mcu.TriggerPulseAsync(port: 0, pin: 7, durationMs: 100, invert: 0);

// PA7 產生 50ms 反向脈衝 (LOW → delay → HIGH)
await _mcu.TriggerPulseAsync(port: 0, pin: 7, durationMs: 50, invert: 1);
```

### 8.4 ISP 控制流程

```csharp
// ISP 燒錄前：啟用電源和高電壓
await _mcu.SetIspPwrAsync(mode: 1);   // 開啟 ISP 電源
await _mcu.SetIspHvAsync(mode: 1);     // 開啟 ISP 高電壓

// ... 執行 ISP 燒錄 ...

// ISP 燒錄後：關閉
await _mcu.SetIspHvAsync(mode: 0);     // 關閉 ISP 高電壓
await _mcu.SetIspPwrAsync(mode: 0);    // 關閉 ISP 電源
```

### 8.5 模式設定

```csharp
// 將 PA0 設為 Output Push-Pull，初始 LOW（新版命令）
await _mcu.SetGpioModeAsync(port: 0, pin: 0, mode: 3, initialState: 0);

// 將 PA1 設為 Input Pull-Up（舊版命令，向下相容）
await _mcu.SetGpioModeLegacyAsync(port: 0, pin: 1, mode: 1, initialState: 0);
```

---

## 9. 疑難排解

| 問題 | 原因 | 解決方式 |
|------|------|----------|
| `ReadGpioPinAsync` 回傳 `null` | MCU 回應格式異常 | 檢查 Console 視窗的原始回應字串 |
| Toggle 按鈕看不到 | 腳位為輸入模式 | 切換 Mode 為 Output（3 以上） |
| 寫入無反應 | 腳位為輸入模式 | `IsInput = true` 時寫入被忽略 |
| 批次 Init 部分失敗 | Mode 為 `null` | JSON 中 `Mode` 欄位設為具體數值 |
| `setport` 僅影響低 8 位元 | 設計如此 | 高位元需個別使用 `set` 命令 |
| Pulse 完成後狀態未更新 | 射後不理設計 | Pulse 完成後手動 Read 確認狀態 |

---

## 相關文件

| 文件 | 說明 |
|------|------|
| [Communication_Commands_Reference.md](Communication_Commands_Reference.md) | 完整 SCPI 命令參考 |
| [GXXXX_DEVELOPER_GUIDE.md](spec_walkthrough/GXXXX_DEVELOPER_GUIDE.md) | GXXXX GPIO 控制實作 |
| [GXXXX_USER_GUIDE.md](spec_walkthrough/GXXXX_USER_GUIDE.md) | GXXXX 使用者指南 Part 8 |

## 原始碼位置

| 檔案 | 說明 |
|------|------|
| `Services/Interfaces/IMcuService.cs` | GPIO 命令介面定義 |
| `Services/Hardware/HardwareControlService.cs` | SCPI 命令實作 |
| `Services/Interfaces/IGpioHardwareService.cs` | GPIO 高階服務介面 |
| `Services/GpioHardwareService.cs` | GPIO 高階服務實作 |
| `ViewModels/GpioPinViewModel.cs` | 單一腳位 ViewModel |
| `ViewModels/GpioTestViewModel.cs` | GPIO 測試視窗 ViewModel |
| `Views/GpioTestUserControl.xaml` | GPIO 測試 UI |
| `Models/GpioModel.cs` | GPIO 資料模型 |
| `Helpers/GpioConfigLoader.cs` | 設定檔載入器 |
| `configuration/gpioconfig.json` | MXXXX 預設配置 |
| `configuration/gpioconfig_gxxxx.json` | GXXXX 預設配置 |
