# ParsePwmCommand 的 PWM API 與 USB HID/CDC 握手機制

本文件詳細說明 `ParsePwmCommand` 函數中使用的 PWM API，以及韌體的 USB HID 和 CDC 完整握手通訊機制。

**文件版本**: 2025-01-12
**韌體版本**: 0x25101500
**MCU**: STM32F411CEU6

---

## 目錄

1. [ParsePwmCommand 中使用的 PWM API](#1-parsepwmcommand-中使用的-pwm-api)
   - 1.1 [函數位置](#11-函數位置)
   - 1.2 [使用的 PWM API](#12-使用的-pwm-api)
   - 1.3 [支援的命令列表](#13-支援的命令列表)
   - 1.4 [命令比較表](#14-命令比較表)
   - 1.5 [命令解析流程](#15-命令解析流程)
   - 1.6 [API 使用總結](#16-api-使用總結)
   - 1.7 [為什麼使用 CDC 而非 HID 回應？](#17-為什麼使用-cdc-而非-hid-回應)
2. [HID 握手機制詳解](#2-hid-握手機制詳解)
3. [CDC 握手機制詳解](#3-cdc-握手機制詳解)
4. [完整命令處理流程](#4-完整命令處理流程)
5. [記憶體與任務配置](#5-記憶體與任務配置)
6. [關鍵約束與最佳化](#6-關鍵約束與最佳化)

---

## 1. ParsePwmCommand 中使用的 PWM API

### 1.1 函數位置
- **檔案**: `MotorTestTool/Functions/PwmFunction.c`
- **行號**: 287-327
- **功能**: 解析來自 USB 的 PWM 控制命令

### 1.2 使用的 PWM API

`ParsePwmCommand` 函數中總共使用了 **2 個** PWM API：

#### API #1: `PWM_Set()`

```c
void PWM_Set(TIM_HandleTypeDef *htim,
             uint32_t channel,
             double frequency,
             double duty)
```

**使用位置**: `PwmFunction.c:302`

**呼叫上下文**:
```c
if (strcmp((char*)args[1], "set") == 0)
{
    // 命令格式：PWM:set:index:duty:frequency
    uint8_t index = atoi((char*)args[2]);
    pwm[index].duty = atof((char*)args[3]);
    pwm[index].frequency = atof((char*)args[4]);

    PWM_Set(pwm[index].htim, pwm[index].channel,
            pwm[index].frequency, pwm[index].duty);  // ← 使用位置

    UsbCdcPrintf(100, "PWM%d, frequency = %.2f Hz, duty = %.2f%%\n",
                 index, pwm[index].frequency, pwm[index].duty);
}
```

**功能說明**:
- 同時設定 PWM 的頻率和占空比（原子操作）
- 禁用 Timer 更新事件期間執行設定，避免產生錯誤波形
- 自動呼叫 `Pwm_Update()` 套用變更

**宣告位置**: `PwmFunction.h:48-51`

**命令範例**:
```
PWM:set:0:50:1000
```
設定 PWM0 為 50% 占空比、1000 Hz 頻率

---

#### API #2: `PWM_Init()`

```c
HAL_StatusTypeDef PWM_Init(TIM_HandleTypeDef* htim,
                           TIM_TypeDef *TIMx,
                           GPIO_TypeDef* GPIO_Port,
                           uint16_t GPIO_Pin,
                           uint32_t channel,
                           double frequency,
                           double duty)
```

**使用位置**: `PwmFunction.c:322-323`

**呼叫上下文**:
```c
else if (strcmp((char*)args[1], "init") == 0)
{
    // 命令格式：PWM:init:index:ch:duty:frequency
    uint8_t pwmIndex = atoi((char*)args[2]);

    if (index > 5)  // 有可選參數
    {
        uint8_t ch = atoi((char*)args[3]);
        pwm[pwmIndex].channel = PWM_TIM_CHANNEL[ch];
        pwm[pwmIndex].duty = atof((char*)args[4]);
        pwm[pwmIndex].frequency = atof((char*)args[5]);
    }

    PWM_Init(pwm[pwmIndex].htim, pwm[pwmIndex].TIMx,           // ← 使用位置
             pwm[pwmIndex].GPIO_Port, pwm[pwmIndex].GPIO_Pin,
             pwm[pwmIndex].channel, pwm[pwmIndex].frequency,
             pwm[pwmIndex].duty);

    UsbCdcPrintf(100, "Init PWM%d, ch%d, frequency = %.2f Hz, duty = %.2f%%\n",
                 pwmIndex, pwm[pwmIndex].channel,
                 pwm[pwmIndex].frequency, pwm[pwmIndex].duty);
}
```

**功能說明**:
- 完整初始化 PWM 硬體，包括：
  - Timer 基本配置（Prescaler, ARR, Counter Mode）
  - PWM 通道配置（PWM Mode 1）
  - GPIO 替代功能配置（自動偵測 AF1_TIM1, AF2_TIM3, AF2_TIM4）
  - Break 和 Dead-Time 配置
  - 自動啟動 PWM 輸出

**宣告位置**: `PwmFunction.h:39-45`

**命令範例**:
```
PWM:init:0                    # 使用預設值初始化 PWM0
PWM:init:0:1:75:5000         # 初始化 PWM0，通道 1，75% 占空比，5000 Hz
```

---

### 1.3 支援的命令列表

`ParsePwmCommand` 函數目前支援 **2 個**命令：

#### 命令 #1: `PWM:set`

**位置**: `PwmFunction.c:289`

**命令格式**:
```
PWM:set:index:duty:frequency
```

**參數說明**:

| 參數 | 類型 | 範圍 | 說明 |
|------|------|------|------|
| `index` | uint8_t | 0~3 | PWM 通道索引 |
| `duty` | double | 0.0~100.0 | 占空比 (%) |
| `frequency` | double | > 0 | 頻率 (Hz) |

**功能**:
- 更新 `pwm[index].duty` 和 `pwm[index].frequency` 變數
- 呼叫 `PWM_Set()` API 套用新設定
- 透過 **USB CDC** 回應執行結果

**回應訊息** (透過 **CDC**):
```
PWM%d, frequency = %.2f Hz, duty = %.2f%%\n
```

**回應方式**:
- 使用 `UsbCdcPrintf(100, ...)` 發送 (PwmFunction.c:303)
- 透過虛擬 COM 口 (CDC) 傳送至主機
- 超時時間：100 ticks (~100 ms)

**使用範例**:
```bash
# 設定 PWM0 為 50% 占空比，1000 Hz 頻率
PWM:set:0:50:1000

# 設定 PWM1 為 75.5% 占空比，2500 Hz 頻率
PWM:set:1:75.5:2500

# 設定 PWM2 為 10% 占空比，500 Hz 頻率
PWM:set:2:10:500
```

**預期回應**:
```
PWM0, frequency = 1000.00 Hz, duty = 50.00%
PWM1, frequency = 2500.00 Hz, duty = 75.50%
PWM2, frequency = 500.00 Hz, duty = 10.00%
```

---

#### 命令 #2: `PWM:init`

**位置**: `PwmFunction.c:305`

**命令格式**:
```
PWM:init:index[:ch:duty:frequency]
```

**參數說明**:

| 參數 | 類型 | 範圍 | 必須 | 說明 |
|------|------|------|------|------|
| `index` | uint8_t | 0~3 | ✅ 是 | PWM 通道索引 |
| `ch` | uint8_t | 0~3 | ❌ 否 | Timer 通道號 (對應 TIM_CHANNEL_1~4) |
| `duty` | double | 0.0~100.0 | ❌ 否 | 初始占空比 (%) |
| `frequency` | double | > 0 | ❌ 否 | 初始頻率 (Hz) |

**功能**:
- 如果提供可選參數（`index > 5`），則更新通道、占空比、頻率
- 完整初始化 PWM 硬體（Timer、GPIO、中斷等）
- 呼叫 `PWM_Init()` API 執行初始化
- 自動啟動 PWM 輸出
- 透過 **USB CDC** 回應執行結果

**預設值** (定義於 `pwm[]` 陣列):
- **預設頻率**: 10000 Hz
- **預設占空比**: 0 %

**回應訊息** (透過 **CDC**):
```
Init PWM%d, ch%d, frequency = %.2f Hz, duty = %.2f%%\n
```

**回應方式**:
- 使用 `UsbCdcPrintf(100, ...)` 發送 (PwmFunction.c:325)
- 透過虛擬 COM 口 (CDC) 傳送至主機
- 超時時間：100 ticks (~100 ms)

**使用範例**:

```bash
# 範例 1: 使用預設值初始化 PWM0 (10000 Hz, 0%)
PWM:init:0

# 範例 2: 初始化 PWM0，使用通道 1，設定 75% 占空比，5000 Hz 頻率
PWM:init:0:1:75:5000

# 範例 3: 初始化 PWM1，使用通道 2，設定 50% 占空比，1000 Hz 頻率
PWM:init:1:2:50:1000

# 範例 4: 初始化 PWM2，使用通道 3，設定 100% 占空比，20000 Hz 頻率
PWM:init:2:3:100:20000
```

**預期回應**:
```
Init PWM0, ch0, frequency = 10000.00 Hz, duty = 0.00%
Init PWM0, ch1, frequency = 5000.00 Hz, duty = 75.00%
Init PWM1, ch2, frequency = 1000.00 Hz, duty = 50.00%
Init PWM2, ch3, frequency = 20000.00 Hz, duty = 100.00%
```

**注意事項**:
- `PWM:init` 會執行完整的硬體初始化，包括 GPIO 配置
- 初始化後 PWM 會自動啟動輸出
- 如果不提供可選參數，將使用 `pwm[]` 陣列中的預設值

---

### 1.4 命令比較表

| 特性 | PWM:set | PWM:init |
|------|---------|----------|
| **參數數量** | 3 個必須參數 | 1 個必須 + 3 個可選參數 |
| **硬體初始化** | ❌ 否 | ✅ 是 (完整初始化) |
| **GPIO 配置** | ❌ 否 | ✅ 是 |
| **Timer 配置** | ✅ 是 (僅修改參數) | ✅ 是 (完整配置) |
| **自動啟動 PWM** | ❌ 否 (需已啟動) | ✅ 是 |
| **使用時機** | 調整已初始化的 PWM | 首次使用或重新配置硬體 |
| **呼叫 API** | `PWM_Set()` | `PWM_Init()` |
| **執行速度** | 快速 (~10-50 µs) | 較慢 (~100-500 µs) |
| **回應方式** | **CDC** (虛擬 COM 口) | **CDC** (虛擬 COM 口) |
| **回應函數** | `UsbCdcPrintf()` | `UsbCdcPrintf()` |
| **超時時間** | 100 ticks (~100 ms) | 100 ticks (~100 ms) |

---

### 1.5 命令解析流程

```
┌──────────────────────────────────────────────────────────────┐
│ USB 命令輸入 (例如: "PWM:set:0:50:1000")                       │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ ConsoleTask 從 cmdRxStreamBufferHandle 接收                    │
│ TaskFunction.c:393-401                                        │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ Console() 逐字元讀取直到 '\n' 或 '#'                           │
│ Console.c:228-262                                             │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ ParseCommand() 使用 strtok() 分割參數                          │
│ Console.c:243                                                 │
│                                                                │
│ 輸入: "PWM:set:0:50:1000"                                     │
│ 輸出:                                                          │
│   args[0] = "PWM"                                             │
│   args[1] = "set"                                             │
│   args[2] = "0"                                               │
│   args[3] = "50"                                              │
│   args[4] = "1000"                                            │
│   parameterIndex = 5                                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ bsearch() 在 CommandTable[] 中查找 "PWM"                       │
│ Console.c:138-142                                             │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ HandlePwm(args, parameterIndex) 路由                          │
│ Console.c:351-354                                             │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ ParsePwmCommand(args, parameterIndex)                         │
│ PwmFunction.c:287-327                                         │
│                                                                │
│ if (strcmp(args[1], "set") == 0) {                            │
│     // 執行 PWM:set 命令                                       │
│     uint8_t index = atoi(args[2]);        // "0" → 0          │
│     pwm[index].duty = atof(args[3]);      // "50" → 50.0      │
│     pwm[index].frequency = atof(args[4]); // "1000" → 1000.0  │
│     PWM_Set(pwm[index].htim, ...);                            │
│ }                                                              │
│ else if (strcmp(args[1], "init") == 0) {                      │
│     // 執行 PWM:init 命令                                      │
│     PWM_Init(pwm[pwmIndex].htim, ...);                        │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 硬體操作 (修改 Timer 暫存器)                                   │
│ • PWM_Set():  修改 Prescaler, ARR, CCR                        │
│ • PWM_Init(): 完整配置 Timer, GPIO, 啟動輸出                  │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 發送回應訊息 (透過 CDC)                                        │
│ UsbCdcPrintf(100, "PWM%d, frequency = ...\n", ...)            │
│ PwmFunction.c:303, 325                                        │
│                                                                │
│ • 使用 USB CDC (虛擬 COM 口)                                   │
│ • 寫入 cdcTxStreamBufferHandle                                │
│ • CdcTxTask 發送回應到主機                                     │
│ • 超時時間：100 ticks (~100 ms)                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 主機透過虛擬 COM 口收到回應訊息 (CDC)                          │
│ "PWM0, frequency = 1000.00 Hz, duty = 50.00%"                │
└──────────────────────────────────────────────────────────────┘
```

---

### 1.6 API 使用總結

| API | 使用次數 | 用途 | 命令 | 回應方式 |
|-----|---------|------|------|---------|
| `PWM_Set()` | 1 | 動態調整已初始化的 PWM | `PWM:set:index:duty:freq` | **CDC** |
| `PWM_Init()` | 1 | 完整初始化 PWM 硬體 | `PWM:init:index[:ch:duty:freq]` | **CDC** |

**說明**:
- 每個命令都對應一個特定的 PWM API
- `PWM:set` 用於快速調整參數（適合頻繁變更）
- `PWM:init` 用於硬體初始化（適合首次設定或重新配置）
- **所有 PWM 命令的回應都透過 CDC（虛擬 COM 口）發送**
- 使用 `UsbCdcPrintf()` 函數，超時時間 100 ticks (~100 ms)
- 命令解析流程詳見 [1.5 命令解析流程](#15-命令解析流程)

---

### 1.7 為什麼使用 CDC 而非 HID 回應？

ParsePwmCommand 的所有回應訊息都透過 **CDC（虛擬 COM 口）**發送，原因如下：

#### CDC 的優勢

| 特性 | CDC | HID |
|------|-----|-----|
| **訊息格式** | 人類可讀的文字 | 64-byte 結構化資料 |
| **終端機支援** | ✅ 直接顯示於串列埠終端機 | ❌ 需要特殊應用程式解析 |
| **訊息長度** | 變長（最多 512 bytes） | 固定 64 bytes（需分割） |
| **除錯便利性** | ✅ 非常方便（PuTTY, Tera Term） | ❌ 需要自訂工具 |
| **延遲** | <1 µs (事件驅動) | ~1 ms (輪詢間隔) |
| **適用場景** | 除錯訊息、狀態回報 | 二進位資料、高速命令 |

#### HID vs CDC 使用情境

**HID 適用於**:
- 結構化二進位命令（例如：大量資料傳輸）
- 需要固定封包格式的協定
- 不需要終端機顯示的場景
- 範例：WPF HidTestApp 自動化測試

**CDC 適用於**:
- 人類可讀的狀態訊息（例如：PWM 設定確認）
- 除錯輸出和日誌
- 與終端機程式互動
- 範例：`UsbCdcPrintf("PWM0, frequency = 1000.00 Hz, duty = 50.00%\n")`

#### 韌體設計策略

```
┌─────────────────────────────────────────────────────────────┐
│                    USB Composite Device                     │
│                                                              │
│  ┌──────────────────────┐    ┌───────────────────────────┐ │
│  │   HID Interface      │    │   CDC Interface           │ │
│  │  (命令輸入)           │    │  (命令輸入 + 狀態輸出)    │ │
│  └──────────────────────┘    └───────────────────────────┘ │
│           ↓                              ↓                  │
│  ┌──────────────────────────────────────────────────────┐  │
│  │          cmdRxStreamBufferHandle (2048 bytes)         │  │
│  │                  (HID 和 CDC 共用)                     │  │
│  └──────────────────────────────────────────────────────┘  │
│                            ↓                                │
│  ┌──────────────────────────────────────────────────────┐  │
│  │              ConsoleTask 處理命令                     │  │
│  └──────────────────────────────────────────────────────┘  │
│                            ↓                                │
│  ┌──────────────────────────────────────────────────────┐  │
│  │         ParsePwmCommand 執行 PWM 操作                 │  │
│  └──────────────────────────────────────────────────────┘  │
│                            ↓                                │
│  ┌──────────────────────────────────────────────────────┐  │
│  │    UsbCdcPrintf() 發送人類可讀的回應訊息              │  │
│  │    (僅透過 CDC，不透過 HID)                           │  │
│  └──────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────┘
```

**設計理念**:
- **命令輸入**：HID 和 CDC 都支援（靈活性）
- **狀態回應**：僅透過 CDC（除錯友善）
- **優點**：終端機使用者可直接看到回應，無需額外工具

---

## 2. HID 握手機制詳解

### 2.1 HID 報告格式

USB HID 使用自訂報告描述符，每個報告固定為 **64 bytes**。

**報告結構**:

| Byte | 欄位 | 說明 |
|------|------|------|
| [0] | Header | 0xA1 = 標準命令, 0xA2 = 特殊命令 |
| [1] | Length | Payload 實際長度 (0-61) |
| [2] | Type | 保留欄位（通常為 0x00） |
| [3-63] | Data | 實際資料（61 bytes 有效載荷） |

**HID 描述符定義位置**: `USB/Target/usbd_hid_custom_if.c:119-140`

---

### 2.2 HID 接收流程（主機 → STM32）

```
┌──────────────────────────────────────────────────────────────┐
│ 主機發送 HID 報告 (64 bytes)                                   │
│ 例如：[0xA1][0x0F][0x00][P][W][M][:][s][e][t][:][0][:][5][0] │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB 中斷觸發 (OTG_FS_IRQn, 優先級 10)                          │
│ 位置：usb_otg.c:90, MotorTestTool.ioc:185                     │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CUSTOM_HID_OutEvent(uint8_t event_idx, uint8_t state)         │
│ 位置：usbd_hid_custom_if.c:216                                 │
│ • 接收到的資料存於 USBD_CUSTOM_HID_GetRxDataBuffer()          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ HidReceivedCallback(uint8_t state)                            │
│ 位置：CallbackFunction.c:17-42                                │
│ • 取得 HID 報告指標                                            │
│ • 檢查 Header (hidreport[0] == 0xA1)                          │
│ • 提取 Length (hidreport[1])                                  │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ xStreamBufferSendFromISR(cmdRxStreamBufferHandle,             │
│                          hidreport+3, payloadLength, ...)     │
│ 位置：CallbackFunction.c:32                                    │
│ • 將資料寫入 Stream Buffer (2048 bytes)                       │
│ • 跳過前 3 bytes header，只傳送 payload                        │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ portYIELD_FROM_ISR(xHigherPriorityTaskWoken)                  │
│ 位置：CallbackFunction.c:38                                    │
│ • 若有任務被喚醒，立即觸發任務切換                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ ConsoleTask 被喚醒 (Priority 3)                                │
│ 位置：TaskFunction.c:393-401                                   │
│ • 從 cmdRxStreamBufferHandle 讀取資料                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ Console() 函數解析命令                                          │
│ 位置：Console.c:228-262                                        │
│ • 逐字元讀取直到 '\n' 或 '#'                                   │
│ • 呼叫 ParseCommand() 執行                                     │
└──────────────────────────────────────────────────────────────┘
```

**關鍵程式碼片段** (`CallbackFunction.c:17-42`):
```c
void HidReceivedCallback(uint8_t state)
{
    uint8_t *hidreport;
    hidreport = USBD_CUSTOM_HID_GetRxDataBuffer(&hUsbDevice);

    if (hidreport[0] == 0xA1)  // 標準命令
    {
        uint8_t payloadLength = hidreport[1];

        if (xStreamBufferSpacesAvailable(cmdRxStreamBufferHandle) >= payloadLength)
        {
            BaseType_t xHigherPriorityTaskWoken = pdFALSE;

            xStreamBufferSendFromISR(cmdRxStreamBufferHandle,
                                     hidreport + 3,  // 跳過 header
                                     payloadLength,
                                     &xHigherPriorityTaskWoken);

            portYIELD_FROM_ISR(xHigherPriorityTaskWoken);
        }
    }

    USBD_CUSTOM_HID_ReceivePacket(&hUsbDevice);  // 準備下一次接收
}
```

---

### 2.3 HID 發送流程（STM32 → 主機）

```
┌──────────────────────────────────────────────────────────────┐
│ 應用層呼叫 UsbHidPrintf(ticksToWait, format, ...)             │
│ 位置：UsbFunction.c:258                                        │
│ • 格式化資料到 hidTxBuffer[128]                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ UsbHidPrintsH(ticksToWait, header, type, data, length)        │
│ 位置：UsbFunction.c:138-181                                    │
│ • 取得 xCmdTxSemaphore 互斥鎖                                  │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 計算需要的封包數量                                              │
│ packetsToSend = (dataLength + 60) / 61                        │
│ 位置：UsbFunction.c:151                                        │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 封包分割迴圈 (每個封包 64 bytes)                               │
│ 位置：UsbFunction.c:153-177                                    │
│                                                                │
│ for (uint16_t i = 0; i < packetsToSend; i++)                  │
│ {                                                              │
│     // 建立報告結構                                             │
│     report[0] = header;        // 0xA1                        │
│     report[1] = chunkLength;   // 實際長度                     │
│     report[2] = type;          // 0x00                        │
│     memcpy(&report[3], &pData[dataIndex], chunkLength);       │
│                                                                │
│     // 條件式 memset (只對部分封包清零，節省 CPU)               │
│     if (chunkLength < 61) {                                   │
│         memset(&report[3 + chunkLength], 0, 61 - chunkLength);│
│     }                                                          │
│                                                                │
│     // 發送封包                                                │
│     status = UsbHidSendReport(report);                        │
│                                                                │
│     // 超時處理                                                │
│     if (status == USBD_BUSY) {                                │
│         // 等待或超時                                          │
│     }                                                          │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ UsbHidSendReport(uint8_t* report)                             │
│ 位置：UsbFunction.c:54-58                                      │
│                                                                │
│ while (IsHidReadyForTransmission() != 0) { /* 等待 */ }       │
│                                                                │
│ return USBD_CUSTOM_HID_SendReport(&hUsbDevice, report, 64);   │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USBD_CUSTOM_HID_SendReport()                                  │
│ 位置：usbd_hid_custom.c (USB Composite Library)                │
│ • 將資料複製到 USB 端點緩衝區                                  │
│ • 觸發 USB 傳輸                                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB 硬體發送資料到主機                                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 釋放 xCmdTxSemaphore                                           │
│ 位置：UsbFunction.c:122                                        │
└──────────────────────────────────────────────────────────────┘
```

---

### 2.4 HID 關鍵機制

#### 2.4.1 互斥鎖保護

**xCmdTxSemaphore** (`UsbFunction.c:75, 145`):
- 防止多個任務同時發送 HID 報告
- 保護靜態緩衝區 `hidTxBuffer[128]`

#### 2.4.2 超時控制

**ticksToWait 參數** (`UsbFunction.c:96-109`):
```c
TickType_t startTick = xTaskGetTickCount();
while (status == USBD_BUSY)
{
    if ((xTaskGetTickCount() - startTick) > ticksToWait) {
        break;  // 超時退出
    }
    vTaskDelay(1);
}
```

避免無限阻塞，特別是在 USB 未連接或主機無回應時。

#### 2.4.3 條件式 memset 最佳化

**減少 CPU 使用** (`UsbFunction.c:89-91`):
```c
if (chunkLength < 61) {
    memset(&report[3 + chunkLength], 0, 61 - chunkLength);
}
```

僅對部分封包清零，而非每次都清零整個 64 bytes，節省 10-15% CPU。

#### 2.4.4 連接檢查

**IsHidReadyForTransmission()** (`UsbFunction.c:32-47`):
```c
uint8_t IsHidReadyForTransmission(void)
{
    USBD_CUSTOM_HID_HandleTypeDef *hhid =
        (USBD_CUSTOM_HID_HandleTypeDef*)hUsbDevice.pClassData;

    if (hUsbDevice.dev_state == USBD_STATE_CONFIGURED)
    {
        if (hhid->state == CUSTOM_HID_IDLE)
            return 0;  // 就緒
    }
    return 1;  // 忙碌或未連接
}
```

---

### 2.5 HID 使用範例

**從應用層發送回應**:
```c
// 發送簡單訊息（1 秒超時）
UsbHidPrintf(1000, "PWM0 set to 50%%\n");

// 發送原始資料
uint8_t data[] = {0x01, 0x02, 0x03};
UsbHidSendData(1000, data, sizeof(data));
```

**效能特性**:
- 單一封包延遲: ~1ms (取決於 USB 輪詢間隔)
- 最大吞吐量: ~61 KB/s (61 bytes × 1000 Hz)
- CPU 負擔: 低（已優化）

---

## 3. CDC 握手機制詳解

### 3.1 CDC 接收流程（主機 → STM32）

```
┌──────────────────────────────────────────────────────────────┐
│ 主機透過虛擬 COM 口發送資料                                     │
│ 例如：透過終端機輸入 "PWM:set:0:50:1000\n"                     │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB 中斷觸發 (OTG_FS_IRQn, 優先級 10)                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CDC_Receive(uint8_t cdc_ch, uint8_t* Buf, uint32_t *Len)      │
│ 位置：usbd_cdc_acm_if.c:433                                    │
│ • 從 USB 端點接收資料                                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CdcReceivedCallback(uint8_t cdc_ch, uint8_t* Buf,             │
│                     uint32_t *Len)                            │
│ 位置：usbd_cdc_acm_if.c:438                                    │
│ • 呼叫使用者定義的回調函數                                      │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CdcReceivedCallback 實作                                       │
│ 位置：CallbackFunction.c:44-61                                 │
│                                                                │
│ • 檢查 Stream Buffer 可用空間                                  │
│ • xStreamBufferSendFromISR(cmdRxStreamBufferHandle, ...)      │
│ • portYIELD_FROM_ISR() 觸發任務切換                            │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USBD_CDC_SetRxBuffer() 準備下一次接收                          │
│ USBD_CDC_ReceivePacket() 重新啟動接收                         │
│ 位置：usbd_cdc_acm_if.c:440-441                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ ConsoleTask 被喚醒處理命令                                      │
│ 位置：TaskFunction.c:393-401                                   │
│ • HID 和 CDC 共用同一個 cmdRxStreamBufferHandle                │
└──────────────────────────────────────────────────────────────┘
```

**關鍵程式碼片段** (`CallbackFunction.c:44-61`):
```c
void CdcReceivedCallback(uint8_t cdc_ch, uint8_t* Buf, uint32_t *Len)
{
    if (xStreamBufferSpacesAvailable(cmdRxStreamBufferHandle) >= *Len)
    {
        BaseType_t xHigherPriorityTaskWoken = pdFALSE;

        xStreamBufferSendFromISR(cmdRxStreamBufferHandle,
                                 Buf,
                                 *Len,
                                 &xHigherPriorityTaskWoken);

        portYIELD_FROM_ISR(xHigherPriorityTaskWoken);
    }
}
```

---

### 3.2 CDC 發送流程（STM32 → 主機）- 事件驅動架構

這是韌體最關鍵的最佳化之一（2025-10-15 實施）。

```
┌──────────────────────────────────────────────────────────────┐
│ 應用層呼叫 UsbCdcPrintf(ticksToWait, format, ...)             │
│ 位置：UsbFunction.c:432                                        │
│ • 取得 xCdcTxSemaphore 互斥鎖                                  │
│ • 格式化資料到 cdcTxBuffer[512]                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ UsbCdcSendDataToStream(buffer, length, ticksToWait)           │
│ 位置：UsbFunction.c:337-358                                    │
│                                                                │
│ // 連接檢查（防止緩衝區溢位）                                   │
│ if (!isCdcConnected) {                                        │
│     return 0;  // 早期退出                                     │
│ }                                                              │
│                                                                │
│ // 寫入 Stream Buffer                                          │
│ xStreamBufferSend(cdcTxStreamBufferHandle,                    │
│                   buffer, len, ticksToWait);                  │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 釋放 xCdcTxSemaphore                                           │
│ 位置：UsbFunction.c:450                                        │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CdcTxTask 被 Stream Buffer 喚醒 (Priority 3)                   │
│ 位置：TaskFunction.c:349-391                                   │
│                                                                │
│ for (;;)                                                      │
│ {                                                              │
│     // 阻塞等待 Stream Buffer 有資料                           │
│     xReceivedBytes = xStreamBufferReceive(                    │
│         cdcTxStreamBufferHandle,                              │
│         txBuffer,                                             │
│         LENGTH_USB_TX_BUFFER,                                 │
│         portMAX_DELAY);  // 無限等待                           │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 連接檢查（雙重保護）                                            │
│ 位置：TaskFunction.c:368-371                                   │
│                                                                │
│ if (!isCdcConnected) {                                        │
│     continue;  // 跳過發送，繼續等待                            │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CDC_Transmit(0, txBuffer, xReceivedBytes)                     │
│ 位置：TaskFunction.c:374                                       │
│      usbd_cdc_acm_if.c:473-495                                │
│                                                                │
│ // 檢查 TxState                                                │
│ if (hcdc->TxState == 0) {                                     │
│     USBD_CDC_SetTxBuffer(&hUsbDevice, Buf, Len);              │
│     result = USBD_CDC_TransmitPacket(&hUsbDevice, cdc_ch);    │
│ } else {                                                       │
│     return USBD_BUSY;  // 前一個傳輸尚未完成                   │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB 硬體發送資料                                                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB 傳輸完成中斷                                                │
│ CDC_TransmitCplt(USBD_HandleTypeDef *pdev,                    │
│                  USBD_CDC_HandleTypeDef *hcdc, uint8_t epnum) │
│ 位置：usbd_cdc_acm_if.c:458                                    │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CdcTxClpCallback()                                            │
│ 位置：CallbackFunction.c:66-78                                 │
│                                                                │
│ void CdcTxClpCallback(void)                                   │
│ {                                                              │
│     BaseType_t xHigherPriorityTaskWoken = pdFALSE;            │
│                                                                │
│     // 發送任務通知 (計數型號誌)                                │
│     vTaskNotifyGiveFromISR(cdcTxTaskHandle,                   │
│                            &xHigherPriorityTaskWoken);        │
│                                                                │
│     portYIELD_FROM_ISR(xHigherPriorityTaskWoken);             │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CdcTxTask 立即恢復執行 (延遲 <1µs)                             │
│ 位置：TaskFunction.c:380                                       │
│                                                                │
│ // 阻塞等待傳輸完成通知                                         │
│ ulTaskNotifyTake(pdTRUE, 100);  // 100 ticks 超時              │
│                                                                │
│ // 繼續處理下一批資料                                           │
│ }  // for 迴圈結束                                             │
└──────────────────────────────────────────────────────────────┘
```

---

### 3.3 CDC 連接狀態管理

CDC 使用 DTR (Data Terminal Ready) 訊號偵測連接狀態。

```
┌──────────────────────────────────────────────────────────────┐
│ 主機開啟 COM 口 (終端機程式設定 DTR=1)                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ USB Control Request: SET_CONTROL_LINE_STATE                   │
│ wValue 包含 DTR 和 RTS 狀態                                    │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ CDC_Control(uint8_t cdc_ch, uint8_t cmd, ...)                │
│ 位置：usbd_cdc_acm_if.c:393-416                                │
│                                                                │
│ case CDC_SET_CONTROL_LINE_STATE:                              │
│     if (wValue & 0x01) {  // DTR bit                          │
│         isCdcConnected = 1;  // 連接                           │
│     } else {                                                  │
│         isCdcConnected = 0;  // 斷開                           │
│     }                                                          │
│     break;                                                    │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ isCdcConnected 旗標用於兩處檢查點：                             │
│ 1. UsbCdcSendDataToStream() - 寫入前檢查                       │
│ 2. CdcTxTask() - 發送前檢查                                    │
│                                                                │
│ 目的：防止主機未連接時 Stream Buffer 溢位                       │
└──────────────────────────────────────────────────────────────┘
```

**關鍵程式碼** (`usbd_cdc_acm_if.c:393-403`):
```c
case CDC_SET_CONTROL_LINE_STATE:
    if (wValue & 0x01) {  // Check DTR bit
        isCdcConnected = 1;
    } else {
        isCdcConnected = 0;
    }
    break;
```

**連接檢查位置**:
1. `UsbFunction.c:340-344` - 早期退出，避免寫入 Stream Buffer
2. `TaskFunction.c:368-371` - 發送前最終檢查

---

### 3.4 CDC 關鍵最佳化（2025-10-15）

#### 3.4.1 從輪詢改為事件驅動

**優化前** (輪詢模式):
```c
for (;;)
{
    xReceivedBytes = xStreamBufferReceive(..., 10);  // 10 ticks 超時
    if (xReceivedBytes > 0) {
        CDC_Transmit(...);
        vTaskDelay(1);  // 等待傳輸完成
    }
}
```

**問題**:
- 輪詢造成 1-10ms 延遲
- CPU 持續忙碌等待
- 無法精確控制時序

**優化後** (任務通知):
```c
for (;;)
{
    xReceivedBytes = xStreamBufferReceive(..., portMAX_DELAY);  // 無限等待
    if (xReceivedBytes > 0) {
        CDC_Transmit(...);
        ulTaskNotifyTake(pdTRUE, 100);  // 等待 ISR 通知
    }
}
```

**優點**:
- 傳輸完成立即喚醒（<1µs 延遲）
- CPU 空閒時任務完全阻塞
- 降低 5-10% CPU 使用率

#### 3.4.2 緩衝區擴容

| 緩衝區 | 優化前 | 優化後 | 用途 |
|--------|--------|--------|------|
| `cdcTxStreamBufferHandle` | 512 bytes | 1024 bytes | Stream Buffer |
| `cdcTxBuffer` | 256 bytes | 512 bytes | 格式化緩衝區 |

**原因**:
- 支援更大的 `printf()` 輸出
- 減少分批傳輸次數
- 改善批次處理效率

#### 3.4.3 連接檢查（防緩衝區溢位）

**問題場景**:
- 主機未連接 COM 口
- 韌體持續呼叫 `UsbCdcPrintf()`
- Stream Buffer 逐漸填滿，最終阻塞發送任務

**解決方案**:
```c
// 檢查點 1：寫入前
if (!isCdcConnected) {
    return 0;  // 直接丟棄資料
}

// 檢查點 2：發送前
if (!isCdcConnected) {
    continue;  // 讀取但不發送，清空 buffer
}
```

#### 3.4.4 USB 中斷優先級提升

- **優化前**: Priority 14
- **優化後**: Priority 10
- **原因**: 更快回應 USB 傳輸完成中斷

**約束條件**:
- 必須 > 0（FreeRTOS 限制）
- 必須 > `configLIBRARY_MAX_SYSCALL_INTERRUPT_PRIORITY` (5)
- 才能安全呼叫 `vTaskNotifyGiveFromISR()`

---

### 3.5 CDC 效能數據

#### 優化效果對比

| 指標 | 優化前 | 優化後 | 改善 |
|------|--------|--------|------|
| TX 延遲 | 1-10 ms | <1 µs | **99%+ ↓** |
| CPU 使用率 | 基準 | -5~10% | 降低 |
| 任務喚醒精度 | ±10 ms | <1 µs | 極高 |

#### 吞吐量特性

- **最大速率**: ~1 MB/s (Full Speed USB 理論值)
- **實際速率**: ~500-800 KB/s (取決於資料大小和 CPU 負載)
- **單次最大傳輸**: 512 bytes (受限於格式化緩衝區)

---

### 3.6 CDC 使用範例

**從應用層發送訊息**:
```c
// 發送格式化訊息（100 ticks = 100ms 超時）
UsbCdcPrintf(100, "PWM%d, frequency = %.2f Hz, duty = %.2f%%\n",
             index, pwm[index].frequency, pwm[index].duty);

// 發送原始字串
UsbCdcPrints(100, "Command executed successfully\n");
```

**效能建議**:
- 批次發送多筆資料（減少函數呼叫開銷）
- 避免在 ISR 中呼叫 `UsbCdcPrintf()`（應使用 Stream Buffer）
- 監控 `isCdcConnected` 狀態以避免資料遺失

---

## 4. 完整命令處理流程

### 4.1 從 USB 接收到 PWM 執行的端到端流程

```
┌──────────────────────────────────────────────────────────────┐
│ 步驟 1: USB 接收 (HID 或 CDC)                                  │
│ • HID: 64-byte 報告                                            │
│ • CDC: 變長資料流                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 2: USB 中斷 (OTG_FS_IRQn, Priority 10)                    │
│ • HID: CUSTOM_HID_OutEvent()                                  │
│ • CDC: CDC_Receive()                                          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 3: 接收回調 (ISR 上下文)                                  │
│ • HidReceivedCallback()    [CallbackFunction.c:17]           │
│ • CdcReceivedCallback()    [CallbackFunction.c:44]           │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 4: 寫入 Stream Buffer                                     │
│ • xStreamBufferSendFromISR(cmdRxStreamBufferHandle, ...)      │
│ • 容量: 2048 bytes                                             │
│ • HID 和 CDC 共用同一個 buffer                                 │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 5: 觸發任務切換                                            │
│ • portYIELD_FROM_ISR(xHigherPriorityTaskWoken)                │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 6: ConsoleTask 喚醒 (Priority 3, Stack 640 words)        │
│ • TaskFunction.c:393-401                                      │
│ • xStreamBufferReceive(cmdRxStreamBufferHandle, ...)          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 7: Console() 解析                                         │
│ • Console.c:228-262                                           │
│ • 逐字元讀取直到 '\n' 或 '#'                                   │
│ • 建立命令字串                                                 │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 8: ParseCommand() 分割                                    │
│ • Console.c:243                                               │
│ • 使用 strtok() 分割參數                                       │
│ • 建立 args[] 陣列                                             │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 9: bsearch() 查找命令表                                   │
│ • Console.c:138-142                                           │
│ • 搜尋 CommandTable[] (已排序的命令結構陣列)                   │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 10: 路由到 HandlePwm()                                    │
│ • Console.c:351-354                                           │
│ • 呼叫 ParsePwmCommand(args, parameterIndex)                  │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 11: ParsePwmCommand() 執行                                │
│ • PwmFunction.c:287-327                                       │
│                                                                │
│ if (args[1] == "set") {                                       │
│     PWM_Set(pwm[index].htim, ...);  // 設定 PWM               │
│ }                                                              │
│ else if (args[1] == "init") {                                 │
│     PWM_Init(pwm[index].htim, ...);  // 初始化 PWM            │
│ }                                                              │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 12: 硬體操作                                               │
│ • PWM_Set():  修改 Prescaler, ARR, CCR 暫存器                 │
│ • PWM_Init(): 完整配置 Timer, GPIO                            │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 13: 發送回應 (CDC)                                        │
│ • UsbCdcPrintf(100, "PWM%d, frequency = %.2f Hz...\n", ...)   │
│ • PwmFunction.c:303, 325                                      │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 14: 寫入 CDC TX Stream Buffer                             │
│ • UsbCdcSendDataToStream(...)                                 │
│ • xStreamBufferSend(cdcTxStreamBufferHandle, ...)             │
│ • 容量: 1024 bytes                                             │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 15: CdcTxTask 喚醒 (Priority 3, Stack 768 words)         │
│ • TaskFunction.c:349-391                                      │
│ • xStreamBufferReceive(cdcTxStreamBufferHandle, ...)          │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 16: CDC_Transmit()                                       │
│ • usbd_cdc_acm_if.c:473-495                                   │
│ • 設定 TX buffer 並觸發傳輸                                    │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 17: USB 硬體發送                                           │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 18: 傳輸完成中斷                                           │
│ • CDC_TransmitCplt() → CdcTxClpCallback()                     │
│ • vTaskNotifyGiveFromISR(cdcTxTaskHandle)                     │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 步驟 19: CdcTxTask 恢復 (延遲 <1µs)                            │
│ • ulTaskNotifyTake(pdTRUE, 100)                               │
│ • 準備處理下一批資料                                            │
└──────────────────────────────────────────────────────────────┘
                          ↓
┌──────────────────────────────────────────────────────────────┐
│ 完成！主機收到回應訊息                                          │
│ 例如："PWM0, frequency = 1000.00 Hz, duty = 50.00%"           │
└──────────────────────────────────────────────────────────────┘
```

---

### 4.2 關鍵程式碼位置總覽

| 元件 | 檔案路徑 | 關鍵行號 | 說明 |
|------|---------|---------|------|
| **HID 接收** |
| HID 報告描述符 | usbd_hid_custom_if.c | 119-140 | 定義 64-byte 報告格式 |
| HID Out Event | usbd_hid_custom_if.c | 216 | USB 接收中斷入口 |
| HID 接收回調 | CallbackFunction.c | 17-42 | 寫入 cmdRxStreamBufferHandle |
| **HID 發送** |
| HID Printf | UsbFunction.c | 258 | 應用層 API |
| HID 分割封包 | UsbFunction.c | 138-181 | 封包分割與發送 |
| HID 發送報告 | UsbFunction.c | 54-58 | 底層發送函數 |
| **CDC 接收** |
| CDC Receive | usbd_cdc_acm_if.c | 433 | USB 接收入口 |
| CDC 接收回調 | CallbackFunction.c | 44-61 | 寫入 cmdRxStreamBufferHandle |
| **CDC 發送** |
| CDC Printf | UsbFunction.c | 432 | 應用層 API |
| CDC Stream 寫入 | UsbFunction.c | 337-358 | 寫入 cdcTxStreamBufferHandle |
| CDC TX 任務 | TaskFunction.c | 349-391 | 事件驅動發送任務 |
| CDC Transmit | usbd_cdc_acm_if.c | 473-495 | 底層發送函數 |
| CDC TX 完成回調 | CallbackFunction.c | 66-78 | 發送任務通知 |
| **CDC 連接管理** |
| CDC Control | usbd_cdc_acm_if.c | 393-403 | DTR 狀態管理 |
| **命令處理** |
| Console 任務 | TaskFunction.c | 393-401 | 命令接收任務 |
| Console 解析 | Console.c | 228-262 | 逐字元讀取 |
| 命令分割 | Console.c | 243 | ParseCommand() |
| 命令查找 | Console.c | 138-142 | bsearch() |
| PWM 路由 | Console.c | 351-354 | HandlePwm() |
| **PWM 執行** |
| PWM 命令解析 | PwmFunction.c | 287-327 | ParsePwmCommand() |
| PWM Set | PwmFunction.c | 269-285 | 設定頻率/占空比 |
| PWM Init | PwmFunction.c | 140-233 | 初始化硬體 |

---

### 4.3 時序分析

**典型命令處理時間** (從接收到回應完成):

| 階段 | 時間 | 說明 |
|------|------|------|
| USB 接收中斷 | ~1 µs | ISR 執行時間 |
| Stream Buffer 寫入 | <1 µs | ISR 中執行 |
| 任務切換延遲 | ~10 µs | FreeRTOS 調度 |
| 命令解析 | ~50-100 µs | 字串處理 |
| PWM 硬體設定 | ~10-50 µs | 暫存器寫入 |
| CDC 回應格式化 | ~20-50 µs | sprintf() |
| CDC 發送 | ~1-10 ms | USB 傳輸 |
| **總計** | **~2-12 ms** | 端到端延遲 |

**瓶頸分析**:
- USB 傳輸是主要延遲來源（~90% 時間）
- 命令解析和硬體操作非常快速（<200 µs）
- 優化後的任務通知機制減少了 ~5-10ms 輪詢延遲

---

## 5. 記憶體與任務配置

### 5.1 Stream Buffer 配置

| Stream Buffer | 大小 | 方向 | 用途 | 定義位置 |
|---------------|------|------|------|---------|
| `cmdRxStreamBufferHandle` | 2048 bytes | USB → MCU | HID/CDC 命令接收 | TaskFunction.c |
| `cdcTxStreamBufferHandle` | 1024 bytes | MCU → USB | CDC 資料發送 | TaskFunction.c |
| `uartRxStreamBufferHandle` | 128 bytes | UART → MCU | UART 接收 | TaskFunction.c |
| `i2cRxStreamBufferHandle` | 128 bytes | I2C → MCU | I2C 接收 | TaskFunction.c |
| `captureStreamHandler` | 128 bytes | Capture → MCU | 輸入捕獲 | TaskFunction.c |

**總計**: 3456 bytes (~3.4 KB)

---

### 5.2 任務配置

| 任務 | 優先級 | 堆疊大小 | 用途 | 定義位置 |
|------|--------|---------|------|---------|
| **ConsoleTask** | 3 | 640 words | 命令解析 (使用 sprintf) | TaskFunction.c:393 |
| **CdcTxTask** | 3 | 768 words | CDC 發送 (使用 sprintf) | TaskFunction.c:349 |
| **UartTask** | 2 | 384 words | UART 通訊處理 | TaskFunction.c |
| **I2cTask** | 2 | 384 words | I2C 通訊處理 | TaskFunction.c |
| **CaptureTask** | 3 | 384 words | 輸入捕獲處理 | TaskFunction.c |
| **StatusLedTask** | 0 | 192 words | 狀態 LED 控制 | TaskFunction.c |
| **LedTask** | 0 | 128 words | LED 控制 | TaskFunction.c |
| **BuzzerTask** | 0 | 128 words | 蜂鳴器控制 | TaskFunction.c |

**堆疊大小說明**:
- 使用 `sprintf()` 的任務需要 ~600-800 words
- 簡單任務只需 ~128-192 words
- 1 word = 4 bytes (ARM Cortex-M4)

**總任務堆疊**: ~12.5 KB

---

### 5.3 FreeRTOS 記憶體配置

| 項目 | 大小 | 說明 |
|------|------|------|
| FreeRTOS Heap | 48 KB | heap_4.c, 動態記憶體分配 |
| 任務堆疊 | ~12.5 KB | 所有任務的堆疊總和 |
| Stream Buffers | ~3.4 KB | 通訊緩衝區 |
| USB RX Buffer | 2 KB | USB 接收緩衝區 |
| **總計** | **~66 KB** | 總 RAM 使用量 |

**STM32F411CEU6 RAM**:
- 總 RAM: 128 KB
- 已使用: ~66 KB
- 剩餘: **~62 KB** (充足)

---

### 5.4 Semaphore (互斥鎖)

| Semaphore | 類型 | 用途 | 保護對象 |
|-----------|------|------|---------|
| `xHidTxSemaphore` | Binary | HID 發送保護 | HID TX 操作 |
| `xCdcTxSemaphore` | Binary | CDC 發送保護 | `cdcTxBuffer[512]` |
| `xCmdTxSemaphore` | Binary | 命令發送保護 | HID 封包發送 |

---

### 5.5 任務通知 (Task Notifications)

| 任務控制代碼 | 通知來源 | 用途 | 位置 |
|-------------|---------|------|------|
| `cdcTxTaskHandle` | CDC TX 完成 ISR | 喚醒 CdcTxTask | CallbackFunction.c:75 |

**任務通知優勢**:
- 比 Semaphore 快 45%
- RAM 開銷為 0 (使用 TCB 內建欄位)
- 非常適合簡單的同步場景

---

## 6. 關鍵約束與最佳化

### 6.1 USB 中斷優先級要求

**當前設定**: Priority 10

**必須滿足的約束**:

1. **必須 > 0**
   - 原因: Priority 0 在 FreeRTOS 中會導致 Queue/Stream Buffer/Semaphore 崩潰
   - 後果: 系統當機

2. **必須 > configLIBRARY_MAX_SYSCALL_INTERRUPT_PRIORITY (5)**
   - 原因: 才能在 ISR 中安全呼叫 FreeRTOS API
   - 涉及 API:
     - `xStreamBufferSendFromISR()`
     - `vTaskNotifyGiveFromISR()`
     - `portYIELD_FROM_ISR()`
   - 後果: 違反會導致不可預測的行為

**設定位置**:
- `usb_otg.c:90` - 程式碼設定
- `MotorTestTool.ioc:185` - CubeMX 配置

---

### 6.2 任務堆疊大小管理

**sprintf() 的影響**:
- 每次呼叫 `sprintf()` 增加 ~200-400 words 堆疊需求
- 使用 sprintf 的任務: ConsoleTask (640), CdcTxTask (768)
- 不使用 sprintf 的任務: LedTask (128), BuzzerTask (128)

**堆疊溢位處理**:
```c
void vApplicationStackOverflowHook(TaskHandle_t xTask, char *pcTaskName)
{
    // LED 閃爍指示錯誤
    // 識別溢位的任務
    // 增加該任務的堆疊大小
}
```

**調整建議**:
1. 增加堆疊大小 (128 words 為單位)
2. 避免在任務中使用 sprintf (改用固定格式字串)
3. 使用 `uxTaskGetStackHighWaterMark()` 監控堆疊使用

---

### 6.3 CDC 連接檢查的重要性

**問題場景**:
```
主機未連接 COM 口
    ↓
韌體持續呼叫 UsbCdcPrintf()
    ↓
cdcTxStreamBufferHandle 逐漸填滿 (1024 bytes)
    ↓
CdcTxTask 無法清空 buffer
    ↓
發送任務阻塞
    ↓
系統響應變慢或當機
```

**解決方案**:
```c
// 檢查點 1: UsbCdcSendDataToStream() [UsbFunction.c:340]
if (!isCdcConnected) {
    return 0;  // 直接丟棄資料，不寫入 buffer
}

// 檢查點 2: CdcTxTask() [TaskFunction.c:368]
if (!isCdcConnected) {
    continue;  // 讀取 buffer 但不發送，清空資料
}
```

**效果**:
- 防止 buffer 溢位
- 主機斷開後韌體仍正常運作
- 重新連接後立即恢復通訊

---

### 6.4 2025-10-15 最佳化總結

#### 記憶體最佳化 (~19.5 KB RAM 節省)

| 項目 | 優化前 | 優化後 | 差異 |
|------|--------|--------|------|
| FreeRTOS Heap | 64 KB | 48 KB | **-16 KB** |
| USB RX Buffer | 4 KB | 2 KB | **-2 KB** |
| 任務堆疊 (總和) | ~14 KB | ~12.5 KB | **-1.5 KB** |
| CDC TX Buffer | 512 B | 1024 B | +512 B |
| CDC 格式化緩衝區 | 256 B | 512 B | +256 B |
| **淨節省** | - | - | **-18.7 KB** |

#### 效能最佳化

| 指標 | 優化前 | 優化後 | 改善 |
|------|--------|--------|------|
| CDC TX 延遲 | 1-10 ms | <1 µs | **99%+ ↓** |
| CPU 使用率 | 基準 | -5~10% | 降低 |
| 任務喚醒精度 | ±10 ms | <1 µs | 極高 |
| HID 條件式 memset | 無 | 有 | -10~15% CPU |

#### USB 中斷優先級

| 項目 | 優化前 | 優化後 | 原因 |
|------|--------|--------|------|
| USB 中斷優先級 | 14 | 10 | 更快回應 |
| ConsoleTask 優先級 | 2 | 3 | 更快命令處理 |

#### 關鍵技術變更

1. **CDC TX 事件驅動** (最重要)
   - 從輪詢改為任務通知
   - 延遲從 1-10ms → <1µs

2. **條件式 memset**
   - 只對部分封包清零
   - 節省 10-15% CPU

3. **記憶體重新分配**
   - 減少整體 heap
   - 增加關鍵 buffer (CDC TX)

---

### 6.5 監控與除錯

#### 監控命令

```
DEBUG:heap?     # 查詢 FreeRTOS heap 使用情況
DEBUG:task?     # 查詢任務狀態和堆疊使用
```

#### 關鍵指標

- **Heap 使用率**: 建議 < 80%
- **任務堆疊水位**: 建議保留 > 20% 緩衝
- **Stream Buffer 使用率**: 監控是否頻繁接近滿載

#### 除錯工具

- **vApplicationStackOverflowHook()**: 堆疊溢位偵測
- **vApplicationMallocFailedHook()**: 記憶體不足偵測
- **uxTaskGetStackHighWaterMark()**: 查詢堆疊最低水位

---

## 附錄

### A. 相關文件

- **MXXXX Parser Command.md**: 完整命令參考
- **history.md**: 最佳化歷史與回滾指示
- **CLAUDE.md**: 專案架構與開發指南
- **PWM_API_Reference.md**: PWM API 完整參考

### B. 程式碼庫位置

- **韌體**: `D:\github\Motor_Test_FW\MotorTestTool_F411\`
- **WPF 測試工具**: `WPF/HidTestApp/`
- **USB Composite 函式庫**: `USB/` (基於 AL94 I-CUBE-USBD-Composite)

### C. 開發工具

- **IDE**: Visual Studio 2022 + VisualGDB
- **建置系統**: MSBuild + VisualGDB CMake
- **除錯**: J-Link / ST-Link
- **USB 監控**: Wireshark + USBPcap

### D. 聯絡資訊

- **專案維護者**: Bill Wang
- **韌體版本**: 0x25101500 (2025-10-01-00)
- **文件版本**: 2025-01-12

---

**文件結束**
