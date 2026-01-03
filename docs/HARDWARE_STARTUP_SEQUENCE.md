# 硬體啟動序列說明

## 目錄

- [概述](#概述)
- [啟動流程圖](#啟動流程圖)
- [詳細步驟](#詳細步驟)
- [配置檔案](#配置檔案)
- [服務架構](#服務架構)
- [初始化參數](#初始化參數)
- [日誌輸出範例](#日誌輸出範例)
- [錯誤處理](#錯誤處理)
- [自訂初始化](#自訂初始化)

---

## 概述

本應用程式在 USB 設備連接後會自動執行一系列硬體初始化序列，確保所有周邊設備（GPIO、I2C、PWM、UART）都正確設定並就緒。

### 核心原則

1. **自動化初始化**：USB 設備連接後自動執行，無需手動干預
2. **配置檔驅動**：所有參數從 JSON 配置檔讀取，可動態調整
3. **順序執行**：按照固定順序初始化，確保依賴關係正確
4. **錯誤容忍**：單一步驟失敗不會中斷整個序列
5. **詳細日誌**：記錄每個步驟的執行狀態

---

## 啟動流程圖

```
應用程式啟動
    │
    ├─→ 步驟 1: 載入 usbconfig.json
    │       └─ VID/PID, EnableAutoConnect
    │
    ├─→ 步驟 2: 掃描 USB 設備
    │       └─ 啟動全域監控（輪詢間隔：500ms）
    │
    ├─→ 步驟 3: 檢測設備插入
    │       ├─ 設備已存在？立即觸發連接
    │       └─ 設備未存在？等待插入事件
    │
    └─→ 步驟 4: USB 設備連接（Normal 模式）
            │
            ├─→ 步驟 4.1: 查詢韌體版本
            │       └─ 發送 "*IDN?\n" 命令
            │
            └─→ 步驟 4.2: 執行硬體初始化序列
                    │
                    ├─→ 步驟 4.2.1: 初始化 GPIO
                    │       ├─ 設定 16 個 GPIO 模式
                    │       ├─ 每個 GPIO: GPIO:mode1:[port]:[pin]:[mode]:[state]
                    │       └─ 模式：3 = Output Push-Pull
                    │
                    ├─→ 步驟 4.2.2: 初始化 I2C
                    │       ├─ 載入 i2cconfig.json
                    │       ├─ 設定時鐘頻率、設備地址
                    │       ├─ 設定地址寬度、值寬度
                    │       └─ 設定超時和延遲參數
                    │
                    └─→ 步驟 4.2.3: 初始化 PWM TIMER 0
                            ├─ 載入 pwmconfig.json
                            ├─ 讀取頻率和佔空比
                            └─ 發送 PWM:init:0:0:[duty]:[frequency]

                    ↓
            硬體就緒，可以使用
```

---

## 詳細步驟

### 1. USB 設備連接檢測

**位置：** `UsbConnectionViewModel.cs`

**執行內容：**
```csharp
// 載入配置
var config = SystemConfigLoader.Load();

// 啟動全域監控
_usbDeviceManager.StartGlobalMonitoring(
    devices: config.ScanDevices,
    autoConnect: config.EnableAutoConnect
);

// 自動連接
await _usbDeviceManager.ConnectAsync(vid, pid, authCmd, authResp);
```

**觸發條件：**
- 應用程式啟動時自動掃描
- 設備插入時觸發自動連接
- 僅對 "Normal" 模式設備執行初始化

---

### 2. 韌體版本查詢

**位置：** `UsbConnectionViewModel.OnDeviceConnected()`

**執行內容：**
```csharp
// 發送查詢命令
await _transport.SendCommandAsync("*IDN?\n");

// 接收回應
string response = await _transport.ReceiveResponseAsync();

// 解析版本號
// 格式: GmtTestTool,MCU,Ver:x.x.x
```

**日誌範例：**
```
[Info] 韌體版本查詢完成：GmtTestTool,MCU,Ver:1.0.5
```

---

### 3. GPIO 初始化

**位置：** `HardwareInitializationService.InitializeGpioAsync()`

**預設配置：** 16 個 GPIO，模式 3（Output Push-Pull）

| GPIO 名稱 | Port | Pin | 模式 | 初始狀態 | 說明 |
|-----------|------|-----|------|----------|------|
| NSS       | 1    | 12  | 3    | 0        | PB12 - SPI NSS |
| SCK       | 1    | 13  | 3    | 0        | PB13 - SPI SCK |
| MISO      | 1    | 14  | 3    | 0        | PB14 - SPI MISO |
| MOSI      | 1    | 15  | 3    | 0        | PB15 - SPI MOSI |
| PA6       | 0    | 6   | 3    | 0        | PA6 |
| PC15      | 2    | 15  | 3    | 0        | PC15 |
| BUZZER    | 1    | 9   | 3    | 0        | PB9 - 蜂鳴器 |
| TRIGGER   | 0    | 7   | 3    | 0        | PA7 - 觸發信號 |
| ENA       | 0    | 4   | 3    | 0        | PA4 - 使能 |
| EN_PWR    | 1    | 2   | 3    | 0        | PB2 - 電源使能 |
| EN_HV     | 1    | 0   | 3    | 0        | PB0 - 高壓使能 |
| RELAY     | 0    | 4   | 3    | 0        | PA4 - 繼電器 |
| TXINV     | 1    | 5   | 3    | 0        | PB5 - TX 反相 |
| RXINV     | 1    | 4   | 3    | 0        | PB4 - RX 反相 |
| LEDG      | 2    | 14  | 3    | 0        | PC14 - 綠色 LED |
| LEDR      | 1    | 10  | 3    | 0        | PB10 - 紅色 LED |

**命令格式：**
```
GPIO:mode1:[port]:[pin]:[mode]:[state]\n
```

**模式對照表：**
- `0` = Input Floating（浮空輸入）
- `1` = Input Pull-Up（上拉輸入）
- `2` = Input Pull-Down（下拉輸入）
- `3` = Output Push-Pull（推挽輸出）⭐ 預設
- `4` = Output Open-Drain（開漏輸出）
- `5` = AF Push-Pull（複用推挽）
- `6` = AF Open-Drain（複用開漏）

**日誌範例：**
```
[Info] 步驟 1/3: 初始化 GPIO...
[Debug] GPIO 初始化：NSS (Port=1, Pin=12, Mode=3)
[Debug] GPIO 初始化：SCK (Port=1, Pin=13, Mode=3)
...
[Info] GPIO 初始化完成
```

---

### 4. I2C 初始化

**位置：** `HardwareInitializationService.InitializeI2cAsync()`

**配置檔案：** `configuration/i2cconfig.json`

**預設參數：**
```json
{
  "clock": 100,           // I2C 時鐘頻率 (kHz)
  "deviceAddress": 80,    // I2C 設備地址 (0x50)
  "addressSize": 1,       // 暫存器地址寬度（位元組）
  "valueSize": 1,         // 值寬度（位元組）
  "bytesPerPage": 8,      // 每頁位元組數
  "writeDelay": 10,       // 寫入延遲 (ms)
  "writeTimeout": 1000,   // 寫入超時 (ms)
  "readDelay": 5,         // 讀取延遲 (ms)
  "readTimeout": 1000     // 讀取超時 (ms)
}
```

**I2C 配置服務：**
- **服務名稱：** `I2cConfigService`（Singleton）
- **功能：** 跨視圖同步 I2C 參數
- **事件：** `ConfigChanged` - 參數變更通知
- **自動保存：** 參數變更時自動保存到 `i2cconfig.json`

**同步機制：**
```
Register View ↔ I2cConfigService ↔ I2C Test View
     ↑                  ↓                ↑
     └──────── 雙向同步 ──────────────────┘
```

**日誌範例：**
```
[Info] 步驟 2/3: 初始化 I2C...
[Info] I2C 初始化完成（參數由 I2cConfigService 管理）
```

---

### 5. PWM TIMER 0 初始化

**位置：** `HardwareInitializationService.InitializePwmTimer0Async()`

**配置檔案：** `configuration/pwmconfig.json`

**預設參數：**
```json
{
  "frequency": 1000.0,    // 頻率 (Hz)
  "duty": 0.0,            // 佔空比 (%)
  "isInverted": false,    // 是否反相
  "presetDuties": [       // 預設值列表
    10.0, 20.0, 30.0, 40.0, 50.0,
    60.0, 70.0, 80.0, 90.0
  ]
}
```

**命令格式：**
```
PWM:init:[index]:[channel]:[duty]:[frequency]\n
```

**參數說明：**
- `index`: PWM Timer 索引（0 = TIMER 0）
- `channel`: PWM 通道（0）
- `duty`: 佔空比（0-100）
- `frequency`: 頻率（Hz）

**範例命令：**
```
PWM:init:0:0:0.0:1000.0\n
```
→ 初始化 PWM TIMER 0，通道 0，佔空比 0%，頻率 1000Hz

**日誌範例：**
```
[Info] 步驟 3/3: 初始化 PWM TIMER 0...
[Debug] 初始化 PWM TIMER 0（從 pwmconfig.json）：頻率=1000Hz, 佔空比=0%
[Info] PWM TIMER 0 初始化完成：1000Hz, 0%
```

---

### 6. UART 初始化

**位置：** `RegisterViewViewModel` 載入 UART 設定

**配置檔案：** `configuration/uartconfig.json`

**預設參數：**
```json
{
  "readDelay": 50,     // 讀取延遲 (ms)
  "writeDelay": 10     // 寫入延遲 (ms)
}
```

**UART 協議格式：**

**讀取暫存器：**
```
命令：R:[address]\n
回應：[address]:[value]    (USB/HID)
回應：V:[value]            (USB/CDC)
```

**寫入暫存器：**
```
命令：W:[address]:[value]\n
回應：無
```

**範例：**
```
// 讀取地址 0x0000
R:0000\n  →  0000:1234

// 寫入地址 0x0000 值 0x5678
W:0000:5678\n
```

---

## 配置檔案

### 配置檔案位置

所有配置檔案位於 `configuration/` 目錄：

```
GmtTestToolV1/
├── configuration/
│   ├── usbconfig.json      # USB 設備配置
│   ├── i2cconfig.json      # I2C 參數配置
│   ├── pwmconfig.json      # PWM 參數配置
│   └── uartconfig.json     # UART 參數配置
```

### 配置檔案載入順序

```
1. usbconfig.json    → 應用程式啟動時
2. i2cconfig.json    → I2C 服務初始化時
3. pwmconfig.json    → PWM 測試窗口開啟時 & 硬體初始化時
4. uartconfig.json   → Register View 初始化時
```

### 配置檔案優先級

**Chip JSON 配置 > 配置檔案 > 程式碼預設值**

範例：載入 I2C 晶片時
```
1. 讀取 chips/AT24C02.json 中的 I2C 參數
2. 覆蓋 i2cconfig.json 的設定
3. 應用到 I2cConfigService
4. 同步到所有視圖
```

---

## 服務架構

### 依賴注入 (DI) 架構

```
ServiceProvider
    ├─ UsbDeviceManager (Singleton)
    │   └─ 全域 USB 設備管理
    │
    ├─ ITransportLayer (Transient)
    │   └─ UsbHidTransport → HidDeviceInstance
    │
    ├─ IHardwareControlService (Scoped)
    │   ├─ IMcuService (Scoped)
    │   └─ IPwmService (Scoped)
    │
    ├─ IHardwareInitializationService (Singleton)
    │   ├─ 依賴 IMcuService
    │   └─ 依賴 UsbDeviceManager
    │
    ├─ I2cConfigService (Singleton)
    │   └─ 跨視圖 I2C 參數同步
    │
    └─ ViewModels
        ├─ UsbConnectionViewModel (Singleton)
        ├─ RegisterViewViewModel (Singleton)
        ├─ PwmTestViewModel (Transient)
        └─ GpioTestViewModel (Transient)
```

### 初始化服務呼叫鏈

```
UsbConnectionViewModel
    ↓
OnDeviceConnected()
    ↓
IHardwareInitializationService.InitializeHardwareAsync()
    ↓
    ├─ InitializeGpioAsync()
    │   └─ IMcuService.SetGpioModeAsync() × 16
    │
    ├─ InitializeI2cAsync()
    │   └─ I2cConfigService (已載入配置)
    │
    └─ InitializePwmTimer0Async()
        └─ IMcuService.InitPwmAsync()
```

---

## 初始化參數

### GPIO 參數

| 參數 | 值 | 說明 |
|------|-----|------|
| 數量 | 16 | 預設初始化 16 個 GPIO |
| 模式 | 3 | Output Push-Pull |
| 初始狀態 | 0 | Low (0V) |

### I2C 參數

| 參數 | 預設值 | 說明 |
|------|--------|------|
| Clock | 100 kHz | I2C 時鐘頻率 |
| DeviceAddress | 0x50 | I2C 設備地址 |
| AddressSize | 1 byte | 暫存器地址寬度 |
| ValueSize | 1 byte | 值寬度 |
| BytesPerPage | 8 bytes | 每頁位元組數 |
| WriteDelay | 10 ms | 寫入延遲 |
| WriteTimeout | 1000 ms | 寫入超時 |
| ReadDelay | 5 ms | 讀取延遲 |
| ReadTimeout | 1000 ms | 讀取超時 |

### PWM 參數

| 參數 | 預設值 | 說明 |
|------|--------|------|
| Frequency | 1000 Hz | PWM 頻率 |
| Duty | 0 % | 佔空比 |
| IsInverted | false | 是否反相 |
| Timer Index | 0 | TIMER 0 |
| Channel | 0 | 通道 0 |

### UART 參數

| 參數 | 預設值 | 說明 |
|------|--------|------|
| ReadDelay | 50 ms | 讀取延遲 |
| WriteDelay | 10 ms | 寫入延遲 |

---

## 日誌輸出範例

### 完整初始化序列日誌

```
[2026-01-03 20:30:15] [Info] 應用程式啟動
[2026-01-03 20:30:15] [Info] 已載入掃描過濾列表，包含 2 個裝置：
[2026-01-03 20:30:15] [Debug]   - VID=0x0483, PID=0x5740 (Normal - STM32F411 Test Board)
[2026-01-03 20:30:15] [Debug]   - VID=0x0483, PID=0x5741 (Bootloader - STM32F411 DFU)
[2026-01-03 20:30:15] [Info] USB 裝置掃描完成，找到 1 個裝置
[2026-01-03 20:30:15] [Debug] 全域 USB 監控已啟動，監控 2 個裝置，AutoConnect=True
[2026-01-03 20:30:15] [Info] 檢測到 USB 裝置插入：VID=0x0483, PID=0x5740 (Normal - STM32F411 Test Board)
[2026-01-03 20:30:15] [Info] 觸發裝置插入事件，準備啟動自動偵測流程...
[2026-01-03 20:30:16] [Debug] USB 裝置已連接並認證：VID=0x0483, PID=0x5740
[2026-01-03 20:30:16] [Debug] 背景 HID 報告讀取已啟動
[2026-01-03 20:30:16] [Info] 裝置已連接: Normal
[2026-01-03 20:30:16] [Info] 韌體版本查詢完成：GmtTestTool,MCU,Ver:1.0.5,Build:2026-01-01
[2026-01-03 20:30:16] [Info] 開始執行硬體自動初始化序列...
[2026-01-03 20:30:16] [Info] 步驟 1/3: 初始化 GPIO...
[2026-01-03 20:30:16] [Debug] 開始初始化 16 個 GPIO...
[2026-01-03 20:30:16] [Debug] GPIO 初始化：NSS (Port=1, Pin=12, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：SCK (Port=1, Pin=13, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：MISO (Port=1, Pin=14, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：MOSI (Port=1, Pin=15, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：PA6 (Port=0, Pin=6, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：PC15 (Port=2, Pin=15, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：BUZZER (Port=1, Pin=9, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：TRIGGER (Port=0, Pin=7, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：ENA (Port=0, Pin=4, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：EN_PWR (Port=1, Pin=2, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：EN_HV (Port=1, Pin=0, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：RELAY (Port=0, Pin=4, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：TXINV (Port=1, Pin=5, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：RXINV (Port=1, Pin=4, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：LEDG (Port=2, Pin=14, Mode=3)
[2026-01-03 20:30:16] [Debug] GPIO 初始化：LEDR (Port=1, Pin=10, Mode=3)
[2026-01-03 20:30:17] [Info] GPIO 初始化完成
[2026-01-03 20:30:17] [Info] 步驟 2/3: 初始化 I2C...
[2026-01-03 20:30:17] [Info] I2C 初始化完成（參數由 I2cConfigService 管理）
[2026-01-03 20:30:17] [Info] 步驟 3/3: 初始化 PWM TIMER 0...
[2026-01-03 20:30:17] [Debug] 初始化 PWM TIMER 0（從 pwmconfig.json）：頻率=1000Hz, 佔空比=0%
[2026-01-03 20:30:17] [Info] PWM TIMER 0 初始化完成：1000Hz, 0%
[2026-01-03 20:30:17] [Info] 硬體初始化序列完成：全部成功 ✓
[2026-01-03 20:30:17] [Info] 硬體自動初始化序列完成
```

---

## 錯誤處理

### 錯誤處理策略

1. **單一步驟失敗不中斷序列**
   - GPIO 初始化失敗 → 繼續執行 I2C 和 PWM 初始化
   - 記錄警告日誌，但不拋出異常

2. **超時保護**
   - 每個命令都有超時機制（預設 5 秒）
   - 超時後記錄錯誤並繼續

3. **配置檔載入失敗**
   - 使用程式碼內建預設值
   - 記錄警告日誌

### 錯誤日誌範例

```
[Warning] GPIO 初始化失敗，繼續執行後續步驟
[Warning] I2C 初始化失敗，繼續執行後續步驟
[Warning] PWM TIMER 0 初始化失敗
[Warning] 硬體初始化序列完成：部分失敗 (GPIO:False, I2C:False, PWM:True)
```

### 常見錯誤排查

**問題：GPIO 初始化逾時**
```
原因：USB 連接不穩定或韌體未回應
解決：
1. 檢查 USB 連接
2. 檢查韌體是否支援 GPIO:mode1 命令
3. 檢查日誌中的詳細錯誤訊息
```

**問題：PWM 初始化失敗**
```
原因：pwmconfig.json 格式錯誤或不存在
解決：
1. 檢查 configuration/pwmconfig.json 是否存在
2. 檢查 JSON 格式是否正確
3. 刪除配置檔使用預設值
```

**問題：I2C 參數未同步**
```
原因：I2cConfigService 事件未正確訂閱
解決：
1. 確認 RegisterViewViewModel 已訂閱 ConfigChanged 事件
2. 檢查 I2cTestViewModel 是否正確更新
3. 重新啟動應用程式
```

---

## 自訂初始化

### 修改 GPIO 初始化列表

**位置：** `Services/Infrastructure/HardwareInitializationService.cs`

```csharp
private readonly (int Port, int Pin, int Mode, int InitialState, string Name)[] _defaultGpios = new[]
{
    // 新增自訂 GPIO
    (0, 8, 3, 0, "CUSTOM_PIN"),  // PA8, Output Push-Pull, Low

    // 修改現有 GPIO 模式
    (1, 12, 0, 0, "NSS"),  // 改為 Input Floating
};
```

### 修改 PWM 預設參數

**位置：** `configuration/pwmconfig.json`

```json
{
  "frequency": 5000.0,   // 修改預設頻率為 5kHz
  "duty": 25.0,          // 修改預設佔空比為 25%
  "isInverted": true     // 啟用反相輸出
}
```

### 修改 I2C 預設參數

**位置：** `configuration/i2cconfig.json`

```json
{
  "clock": 400,          // 修改為 400kHz (Fast Mode)
  "deviceAddress": 160,  // 修改設備地址為 0xA0
  "addressSize": 2,      // 修改為 2 位元組地址寬度
  "valueSize": 2         // 修改為 2 位元組值寬度
}
```

### 停用自動初始化

如果不需要自動初始化，可以修改：

**位置：** `ViewModels/UsbConnectionViewModel.cs`

```csharp
private void OnDeviceConnected(object? sender, string deviceName)
{
    // 註解掉硬體初始化部分
    /*
    if (deviceName == "Normal")
    {
        _ = Task.Run(async () =>
        {
            await QueryFirmwareVersionAsync();
            await _hardwareInitService.InitializeHardwareAsync();
        });
    }
    */
}
```

### 自訂初始化順序

**位置：** `Services/Infrastructure/HardwareInitializationService.cs`

```csharp
public async Task<bool> InitializeHardwareAsync(CancellationToken cancellationToken = default)
{
    // 修改初始化順序

    // 步驟 1: 先初始化 PWM
    await InitializePwmTimer0Async(cancellationToken);

    // 步驟 2: 再初始化 I2C
    await InitializeI2cAsync(cancellationToken);

    // 步驟 3: 最後初始化 GPIO
    await InitializeGpioAsync(cancellationToken);

    return true;
}
```

---

## 相關文件

- [README.md](../README.md) - 使用者指南
- [WPF_DI_DataContext綁定機制.md](WPF_DI_DataContext綁定機制.md) - DI 架構說明
- [USB_HID自動偵測與讀寫流程.md](USB_HID自動偵測與讀寫流程.md) - USB 連接流程
- [HID_REPORT_PARSER_實作說明.md](HID_REPORT_PARSER_實作說明.md) - HID 通訊機制

---

## 版本歷史

- **v1.0** (2026-01-03)
  - 初始版本
  - 包含 GPIO、I2C、PWM、UART 初始化流程
  - 配置檔驅動機制
  - 自動初始化功能

---

**最後更新：** 2026-01-03
**維護者：** GmtTestTool 開發團隊
