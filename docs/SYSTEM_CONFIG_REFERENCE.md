# system.json 配置選項參考文件

本文件詳細說明 `configuration/system.json` 中所有可用的配置選項及其用途。

## 📋 目錄

- [概述](#概述)
- [配置檔案位置](#配置檔案位置)
- [配置選項](#配置選項)
  - [基本系統設定](#基本系統設定)
  - [多晶片視圖設定](#多晶片視圖設定)
  - [MXXXX 系列設定](#mxxxx-系列設定)
  - [控制台設定](#控制台設定)
  - [I2C 通訊設定](#i2c-通訊設定)
  - [UART 通訊設定](#uart-通訊設定)
  - [PWM 設定](#pwm-設定)
- [配置管理](#配置管理)
- [配置遷移](#配置遷移)
- [範例配置](#範例配置)

---

## 概述

`system.json` 是 GmtTestTool 的主要配置檔案,包含:
- 系統基本設定 (韌體版本、晶片選擇)
- 多晶片視圖設定
- 硬體通訊參數 (I2C、UART、PWM)
- UI 相關設定 (控制台行數限制)

## 配置檔案位置

```
{應用程式根目錄}/configuration/system.json
```

**載入優先級**:
1. 檔案存在 → 載入 JSON 內容
2. 檔案不存在 → 使用預設值並建立檔案
3. 載入失敗 → 回退到硬編碼預設值

---

## 配置選項

### 基本系統設定

#### `firmwareVersion`
- **類型**: `string`
- **預設值**: `"26010200"`
- **說明**: 目標韌體版本號
- **用途**: 
  - 連線後與硬體版本比對
  - Pattern Generator 功能版本檢查
- **格式**: 8 位十六進制字串 (例如 `"26010200"` = v2.6.1.200)

```json
{
  "firmwareVersion": "26010200"
}
```

#### `chipFamily`
- **類型**: `string`
- **預設值**: `"MXXXX"`
- **說明**: 晶片家族名稱
- **可用值**: `"MXXXX"`, `"GXXXX"`, `"NXXXX"` 等
- **用途**: 
  - 自動路由到對應的 Family ViewModel
  - 載入對應的晶片定義檔
  - 決定可用功能集

```json
{
  "chipFamily": "MXXXX"
}
```

#### `chipName`
- **類型**: `string`
- **預設值**: `"M8322CA"`
- **說明**: 預設晶片型號
- **用途**: 
  - 啟動時自動載入指定晶片的暫存器定義
  - 從 `chips/{chipName}.json` 載入配置

```json
{
  "chipName": "M8322CA"
}
```

#### `checkAppUpdate`
- **類型**: `int`
- **預設值**: `0`
- **說明**: 應用程式更新檢查開關
- **可用值**: 
  - `0` = 停用自動更新檢查
  - `1` = 啟用自動更新檢查
- **狀態**: 目前功能未實作

```json
{
  "checkAppUpdate": 0
}
```

#### `gpioConfigFile`
- **類型**: `string`
- **預設值**: `""`
- **說明**: GPIO 配置檔案路徑
- **用途**: 指定自訂 GPIO 功能定義檔案

```json
{
  "gpioConfigFile": ""
}
```

---

### 多晶片視圖設定

#### `multiChipView`
- **類型**: `object` (可為 `null`)
- **說明**: 多晶片同時顯示模式設定 (GXXXX 系列專用)
- **null 值**: 表示使用單晶片模式

##### `multiChipView.enabled`
- **類型**: `bool`
- **預設值**: `true`
- **說明**: 是否啟用多晶片視圖

##### `multiChipView.chipNames`
- **類型**: `string[]`
- **預設值**: `["G8202P", "G8202L"]`
- **說明**: 要同時顯示的晶片列表
- **行為**: 
  - 同時載入多個晶片定義
  - RegisterViewWindow 會顯示所有晶片的暫存器
  - 切換晶片時保留各自的暫存器數值

```json
{
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8202P",
      "G8202L"
    ]
  }
}
```

**單晶片模式範例**:
```json
{
  "multiChipView": null
}
```

---

### MXXXX 系列設定

#### `mxxxx`
- **類型**: `object`
- **說明**: MXXXX 系列專用參數
- **狀態**: ⚠️ **目前未使用** (可能為預留參數或歷史遺留)

##### `mxxxx.cascade`
- **類型**: `int`
- **預設值**: `0`
- **說明**: 級聯模式設定
- **狀態**: ⚠️ **未實作** - 程式碼中沒有實際使用此參數
- **建議**: 可安全保留預設值 `0`

##### `mxxxx.factory`
- **類型**: `int`
- **預設值**: `0`
- **說明**: 工廠模式設定
- **狀態**: ⚠️ **未實作** - 程式碼中沒有實際使用此參數
- **建議**: 可安全保留預設值 `0`

```json
{
  "mxxxx": {
    "cascade": 0,
    "factory": 0
  }
}
```

> **注意**: 這些參數目前僅在 `SystemSettings` 模型中定義,但在應用程式邏輯中沒有任何實際引用。修改這些值不會影響系統行為。

---

### 控制台設定

#### `console.maxLineCount`
- **類型**: `int`
- **預設值**: `5000`
- **說明**: 控制台視窗最大行數限制
- **用途**: 
  - 防止訊息過多導致記憶體問題
  - 超過限制時自動刪除最舊的訊息
- **建議值**: 1000 ~ 10000

```json
{
  "console": {
    "maxLineCount": 5000
  }
}
```

**效能考量**:
- `< 1000`: 可能遺失重要日誌
- `1000 ~ 5000`: 平衡效能與可用性 (推薦)
- `5000 ~ 10000`: 適合長時間除錯
- `> 10000`: 可能影響 UI 效能

---

### I2C 通訊設定

#### `i2c`
- **類型**: `object`
- **說明**: I2C 協定通訊參數
- **用途**: 
  - I2C 測試視窗
  - I2C over HID/CDC 通訊
  - 與 `I2cConfigService` 同步

##### `i2c.clock`
- **類型**: `int`
- **預設值**: `400000`
- **單位**: Hz
- **說明**: I2C 時鐘頻率
- **常用值**: 
  - `100000` (100 kHz - 標準模式)
  - `400000` (400 kHz - 快速模式)
  - `1000000` (1 MHz - 快速模式+)

##### `i2c.deviceAddress`
- **類型**: `int`
- **預設值**: `0`
- **說明**: I2C 從裝置位址
- **格式**: 可為 7-bit 或 8-bit 位址 (依 `is8BitAddress` 設定)

##### `i2c.is8BitAddress`
- **類型**: `bool`
- **預設值**: `false`
- **說明**: 位址顯示格式
- **true**: 顯示 8-bit 位址 (含 R/W 位元)
- **false**: 顯示 7-bit 位址

##### `i2c.addressSize`
- **類型**: `int`
- **預設值**: `8`
- **說明**: 暫存器位址寬度 (位元)
- **可用值**: `8`, `16`

##### `i2c.valueSize`
- **類型**: `int`
- **預設值**: `8`
- **說明**: 資料值寬度 (位元)
- **可用值**: `8`, `16`, `32`

##### `i2c.writeDelay`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: 兩次寫入操作之間的延遲時間

##### `i2c.readTimeout`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: I2C 讀取命令的超時參數 (發送給 MCU)

##### `i2c.readDelay`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: 兩次讀取操作之間的延遲時間

##### `i2c.writeTimeout`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: I2C 寫入操作等待 ACK 的超時時間

##### `i2c.bytesPerPage`
- **類型**: `int`
- **預設值**: `8`
- **說明**: EEPROM 頁大小 (bytes)
- **用途**: 批次寫入時的分頁控制
- **常用值**: 
  - `8` (24C02)
  - `16` (24C04, 24C08)
  - `32` (24C16, 24C32)

##### `i2c.registerAddress`
- **類型**: `int`
- **預設值**: `0`
- **說明**: I2C 測試視窗的起始暫存器位址

##### `i2c.dataLength`
- **類型**: `int`
- **預設值**: `1`
- **說明**: I2C 測試視窗的資料長度 (bytes)

```json
{
  "i2c": {
    "clock": 400000,
    "deviceAddress": 0,
    "is8BitAddress": false,
    "addressSize": 8,
    "valueSize": 8,
    "writeDelay": 10,
    "readTimeout": 10,
    "readDelay": 10,
    "writeTimeout": 10,
    "bytesPerPage": 8,
    "registerAddress": 0,
    "dataLength": 1
  }
}
```

---

### UART 通訊設定

#### `uart`
- **類型**: `object`
- **說明**: UART 協定通訊參數
- **用途**: 
  - UART 測試視窗
  - UART over HID/CDC 通訊
  - 與 `UartConfigService` 同步

##### `uart.baudRate`
- **類型**: `int`
- **預設值**: `9600`
- **說明**: UART 波特率 (bps)
- **常用值**: `9600`, `19200`, `38400`, `57600`, `115200`, `230400`

##### `uart.stopBits`
- **類型**: `int`
- **預設值**: `1`
- **說明**: 停止位數
- **可用值**: 
  - `0` = None
  - `1` = One (常用)
  - `2` = Two
  - `3` = OnePointFive

##### `uart.parity`
- **類型**: `string`
- **預設值**: `"none"`
- **說明**: 同位檢查模式
- **可用值**: `"none"`, `"odd"`, `"even"`, `"mark"`, `"space"`

##### `uart.readDelay`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: 兩次讀取操作之間的延遲時間

##### `uart.writeDelay`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: 兩次寫入操作之間的延遲時間

##### `uart.readTimeout`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: UART 讀取超時時間

##### `uart.writeTimeout`
- **類型**: `int`
- **預設值**: `10`
- **單位**: 毫秒 (ms)
- **說明**: UART 寫入超時時間

##### `uart.bytesPerPage`
- **類型**: `int`
- **預設值**: `8`
- **說明**: 每頁位元組數 (用於批次操作)

##### `uart.addressSize`
- **類型**: `int`
- **預設值**: `8`
- **說明**: 位址寬度 (位元)
- **可用值**: `8`, `16`

##### `uart.valueSize`
- **類型**: `int`
- **預設值**: `8`
- **說明**: 數值寬度 (位元)
- **可用值**: `8`, `16`, `32`

```json
{
  "uart": {
    "baudRate": 9600,
    "stopBits": 1,
    "parity": "none",
    "readDelay": 10,
    "writeDelay": 10,
    "readTimeout": 10,
    "writeTimeout": 10,
    "bytesPerPage": 8,
    "addressSize": 8,
    "valueSize": 8
  }
}
```

---

### PWM 設定

#### `pwm`
- **類型**: `object`
- **說明**: PWM 測試工具參數
- **用途**: PWM 測試視窗的預設值和預設選項

##### `pwm.frequency`
- **類型**: `number`
- **預設值**: `1000.0`
- **單位**: Hz
- **說明**: PWM 頻率

##### `pwm.duty`
- **類型**: `number`
- **預設值**: `0.0`
- **單位**: %
- **說明**: PWM 佔空比
- **範圍**: `0.0` ~ `100.0`

##### `pwm.isInverted`
- **類型**: `bool`
- **預設值**: `false`
- **說明**: 是否反相輸出
- **true**: 輸出反相 (高電位 → 低電位)
- **false**: 正常輸出

##### `pwm.presetDuties`
- **類型**: `number[]`
- **預設值**: `[10.0, 20.0, 30.0, 40.0, 50.0, 60.0, 70.0, 80.0, 90.0]`
- **說明**: 預設佔空比列表
- **用途**: PWM 測試視窗的快速選擇按鈕

##### `pwm.frequencyStep`
- **類型**: `number`
- **預設值**: `1000.0`
- **單位**: Hz
- **說明**: 頻率滑桿的步進大小

##### `pwm.presetFrequencies`
- **類型**: `number[]`
- **預設值**: `[100.0, 1000.0, 5000.0, 10000.0, 100000.0, 250000.0]`
- **單位**: Hz
- **說明**: 預設頻率列表
- **用途**: PWM 測試視窗的快速選擇按鈕

```json
{
  "pwm": {
    "frequency": 1000.0,
    "duty": 0.0,
    "isInverted": false,
    "presetDuties": [
      10.0, 20.0, 30.0, 40.0, 50.0,
      60.0, 70.0, 80.0, 90.0
    ],
    "frequencyStep": 1000.0,
    "presetFrequencies": [
      100.0, 1000.0, 5000.0,
      10000.0, 100000.0, 250000.0
    ]
  }
}
```

---

## 配置管理

### 相關服務類別

| 服務類別 | 用途 | 註冊方式 |
|---------|------|---------|
| `ConfigurationManager` | 統一配置管理器,負責初始化和遷移 | Singleton |
| `UserPreferencesService` | 管理系統設定的持久化與變更通知 | Singleton |
| `I2cConfigService` | I2C 配置管理 | Singleton |
| `UartConfigService` | UART 配置管理 | Singleton |
| `PwmConfigService` | PWM 配置管理 | Singleton |

### 載入流程

```
應用程式啟動
    ↓
App.xaml.cs: SystemSettings.Load()
    ↓
ConfigurationManager.InitializeAsync()
    ├─ MigrateConfigsIfNeededAsync() (如有舊配置檔案)
    ├─ I2cConfigService.LoadAsync()
    ├─ UartConfigService.LoadAsync()
    └─ PwmConfigService.LoadAsync()
    ↓
各 ViewModel 使用配置服務存取設定
```

### 程式碼範例

#### 讀取配置

```csharp
// 同步載入
var settings = SystemSettings.Load();
string chipName = settings.ChipName;
int maxLines = settings.Console.MaxLineCount;

// 非同步載入 (透過服務)
var prefs = serviceProvider.GetRequiredService<UserPreferencesService>();
var settings = await prefs.GetSettingsAsync();
```

#### 修改配置

```csharp
// 直接修改並儲存
var settings = SystemSettings.Load();
settings.ChipName = "G8202P";
SystemSettings.Save(settings);

// 透過服務修改 (含事件通知)
await userPreferences.UpdateAutoConnectAsync(true, sender: this);
```

---

## 配置遷移

### OPT-6 配置整合

**背景**: 舊版本使用三個獨立配置檔案:
- `i2cconfig.json`
- `uartconfig.json`
- `pwmconfig.json`

**新版本**: 整合到 `system.json` 的子屬性中

**自動遷移**:
1. 啟動時偵測舊配置檔案
2. 載入舊配置並合併到 `system.json`
3. 將舊檔案重命名為 `.bak` (備份)

```
configuration/
  ├─ i2cconfig.json       → 遷移後重命名為 i2cconfig.json.bak
  ├─ uartconfig.json      → 遷移後重命名為 uartconfig.json.bak
  ├─ pwmconfig.json       → 遷移後重命名為 pwmconfig.json.bak
  └─ system.json          ← 包含所有配置
```

**相容性**:
- 遷移失敗不阻塞啟動 (使用預設值)
- 備份檔案保留以便手動復原

---

## 範例配置

### 範例 1: M8322CA 單晶片模式

```json
{
  "firmwareVersion": "26010200",
  "chipFamily": "MXXXX",
  "chipName": "M8322CA",
  "multiChipView": null,
  "mxxxx": {
    "cascade": 0,
    "factory": 0
  },
  "checkAppUpdate": 0,
  "gpioConfigFile": "",
  "console": {
    "maxLineCount": 5000
  },
  "i2c": {
    "clock": 400000,
    "deviceAddress": 0xA0,
    "is8BitAddress": false,
    "addressSize": 8,
    "valueSize": 8,
    "writeDelay": 10,
    "readTimeout": 10,
    "readDelay": 10,
    "writeTimeout": 10,
    "bytesPerPage": 16,
    "registerAddress": 0,
    "dataLength": 1
  },
  "uart": {
    "baudRate": 115200,
    "stopBits": 1,
    "parity": "none",
    "readDelay": 10,
    "writeDelay": 10,
    "readTimeout": 10,
    "writeTimeout": 10,
    "bytesPerPage": 8,
    "addressSize": 8,
    "valueSize": 8
  },
  "pwm": {
    "frequency": 1000.0,
    "duty": 50.0,
    "isInverted": false,
    "presetDuties": [10, 25, 50, 75, 90],
    "frequencyStep": 1000.0,
    "presetFrequencies": [1000, 5000, 10000, 50000, 100000]
  }
}
```

### 範例 2: GXXXX 多晶片模式

```json
{
  "firmwareVersion": "26010200",
  "chipFamily": "GXXXX",
  "chipName": "G8202P",
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8202P",
      "G8202L"
    ]
  },
  "mxxxx": {
    "cascade": 0,
    "factory": 0
  },
  "checkAppUpdate": 0,
  "gpioConfigFile": "",
  "console": {
    "maxLineCount": 10000
  },
  "i2c": {
    "clock": 100000,
    "deviceAddress": 0x50,
    "is8BitAddress": true,
    "addressSize": 16,
    "valueSize": 8,
    "writeDelay": 5,
    "readTimeout": 20,
    "readDelay": 5,
    "writeTimeout": 50,
    "bytesPerPage": 32,
    "registerAddress": 0,
    "dataLength": 256
  },
  "uart": {
    "baudRate": 9600,
    "stopBits": 1,
    "parity": "even",
    "readDelay": 10,
    "writeDelay": 10,
    "readTimeout": 100,
    "writeTimeout": 100,
    "bytesPerPage": 8,
    "addressSize": 8,
    "valueSize": 8
  },
  "pwm": {
    "frequency": 5000.0,
    "duty": 0.0,
    "isInverted": false,
    "presetDuties": [10, 20, 30, 40, 50, 60, 70, 80, 90],
    "frequencyStep": 100.0,
    "presetFrequencies": [100, 1000, 5000, 10000, 100000, 250000]
  }
}
```

### 範例 3: 高速通訊配置

```json
{
  "firmwareVersion": "26010200",
  "chipFamily": "MXXXX",
  "chipName": "M8322CA",
  "console": {
    "maxLineCount": 3000
  },
  "i2c": {
    "clock": 1000000,
    "deviceAddress": 0xA0,
    "is8BitAddress": false,
    "addressSize": 8,
    "valueSize": 8,
    "writeDelay": 1,
    "readTimeout": 5,
    "readDelay": 1,
    "writeTimeout": 5,
    "bytesPerPage": 64,
    "registerAddress": 0,
    "dataLength": 1
  },
  "uart": {
    "baudRate": 921600,
    "stopBits": 1,
    "parity": "none",
    "readDelay": 1,
    "writeDelay": 1,
    "readTimeout": 5,
    "writeTimeout": 5,
    "bytesPerPage": 32,
    "addressSize": 16,
    "valueSize": 32
  },
  "pwm": {
    "frequency": 100000.0,
    "duty": 50.0,
    "isInverted": false,
    "presetDuties": [25, 50, 75],
    "frequencyStep": 10000.0,
    "presetFrequencies": [10000, 50000, 100000, 250000, 500000]
  }
}
```

---

## 附錄

### 相關文件

- `README.md` - 專案概述
- `AGENTS.md` - 開發指南
- `docs/PROJECT_STATUS.md` - 專案狀態
- `docs/spec_walkthrough/WPF_DI_DataContext綁定機制.md` - DI 架構

### 版本歷史

| 版本 | 日期 | 變更內容 |
|------|------|---------|
| v1.0 | 2026-01-26 | 初始版本 - 完整配置選項文件 |

---

**最後更新**: 2026-01-26  
**維護者**: Development Team
