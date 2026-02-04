# MXXXX API 完整參考手冊

本文件列出所有 MXXXX 系列晶片（M8322, M8421, M8323 等）的通訊協議和命令。

## 目錄

- [協議概覽](#協議概覽)
- [M8XXX 晶片專屬命令](#m8xxx-晶片專屬命令)
- [UART 協議命令](#uart-協議命令)
- [暫存器讀寫命令（M8xxx 格式）](#暫存器讀寫命令m8xxx-格式)
- [輔助控制命令](#輔助控制命令)
- [命令使用範例](#命令使用範例)

---

## 協議概覽

### 通訊層級

```
Application (C# WPF)
    ↓
M8XXX: Commands (MCU 韌體處理)
    ↓
UART Protocol (MCU ↔ M8xxx Chip)
    ↓
USB HID Transport (PC ↔ MCU)
```

### 命令前綴分類

| 前綴 | 用途 | 處理層級 | 範例 |
|-----|------|---------|------|
| `M8XXX:` | 晶片專屬操作 | MCU 韌體 | `M8XXX:pgm:1:9600:...` |
| `UART:` | UART 協議控制 | MCU 韌體 | `UART:init:9600:0:0` |
| `A2` | 讀取單一暫存器 | M8xxx 晶片 | `A210` |
| `A3` | 讀取多個暫存器 | M8xxx 晶片 | `A30004` |
| `A0` | 寫入單一暫存器（單字節） | M8xxx 晶片 | `A0105A` |
| `A1` | 寫入多個暫存器（多字節，帶長度） | M8xxx 晶片 | `A11005AABBCC` |
| `A4` | 看門狗重置 | M8xxx 晶片 | `A4` ⭐ |
| `A5` | 程式模式結束 | M8xxx 晶片 | `A5` |
| `A6` | 重新載入記憶體 | M8xxx 晶片 | `A6` |
| `A7` | 寫入單個 eFuse 位元組 | M8xxx 晶片 | `A710` ⚠️ |
| `A8` | 寫入多個 eFuse 位元組 | M8xxx 晶片 | `A81005` ⚠️ |
| `A9` | 握手操作 | M8xxx 晶片 | `A9AA` |

---

## M8XXX 晶片專屬命令

所有命令以 `M8XXX:` 開頭，由 MCU 韌體的 `ParseMxxxxCommand()` 函數處理。

### 1. Programming Mode 控制

#### 1.1 進入 Programming Mode (pgm)

進入特定的程式燒錄模式，使用定義的時序參數。

**格式**：
```
M8XXX:pgm:<mode>:<baud>:<high_time>:<low_time>:<tryCount>:<timeout>:<pwmFreq>:<pwmDuty>:<pwmDur>:<exitOnError>
```

**參數**：
- `mode`: 模式編號
  - `0` = legacy（舊版模式）
  - `1` = modern（新版模式）
  - `2` = cascade（Burn Box 級聯模式）
- `baud`: 鮑率（例如：9600, 115200）
- `high_time`: PGM 高電平脈衝持續時間（毫秒）- **在 UART 初始化之後執行**
- `low_time`: PGM 低電平脈衝持續時間（毫秒）- **在 UART 初始化之前執行**
- `tryCount`: 重試次數
- `timeout`: 接收檢查超時（毫秒）
- `pwmFreq`: 進入序列的 PWM 頻率（Hz）
- `pwmDuty`: PWM 占空比（%）
- `pwmDur`: PWM 持續時間（毫秒）
- `exitOnError`: 錯誤時是否自動退出（`0` = 否，`1` = 是）

**進入流程**：
1. **PWM 喚醒**：在 UART TX 引腳上產生 PWM 信號（`pwmFreq` Hz，`pwmDuty` %，持續 `pwmDur` ms）
2. **低電平延遲**：等待 `low_time` ms（在 UART 初始化之前執行）
3. **UART 初始化**：以指定的 `baud` 重新初始化 UART1（8N2）
4. **高電平延遲**：等待 `high_time` ms（在 UART 初始化之後執行）
5. **進入模式**：發送模式特定的位元組序列
6. **握手確認**：在 `timeout` 時間內驗證接收到的回應位元組

**模式特定位元組序列**：

| 模式 | 發送序列 | 預期回應 | 驗證方式 |
|-----|---------|---------|---------|
| **Legacy (0)** | `0x15, 0xFE, 0xF8, 0xFF, 0xA9, 0xAA, 0xA9, 0xA5` | `0xA5` | 首字節匹配最後發送的字節 |
| **Modern (1)** | `0x15, 0xA9, 0xAA, 0xA9, 0x05` | `0x05` | 首字節匹配最後發送的字節 |
| **Cascade (2)** | `0x15, 0xA9, 0x11` | `0x15, 0xA9, 0x11` | 完整序列匹配 |

**回應**：
- **成功**：`ACK`（HID Report 0xA1）
- **失敗**：`NACK`（HID Report 0xA1）

**時序圖**（Modern 模式範例）：
```
階段:      [ PWM 喚醒 ] [ 低電平 ] [ 高電平 ] [ 進入模式 ] [ 握手 ]

(主機 TX)   _   _   _   _          ______   _   ___   _     __________
邏輯 1:    | |_| |_| |_| |____|   |      |_| |_|   |_| |___|
邏輯 0:                        |___|
                                                             _   ___   _
(晶片 TX)  _________________________________________________| |_|   |_| |____
邏輯 1:
邏輯 0:                                                      (ACK: 0x05)

步驟:          1            2       3           4               5
```

**範例**：
```
M8XXX:pgm:1:9600:20:15:3:100:25000:50:20:1
```
- Modern 模式
- 鮑率 9600
- 高電平 20ms，低電平 15ms
- 重試 3 次，超時 100ms
- PWM 25kHz，50% duty，持續 20ms
- 錯誤時自動退出

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:64-91`
- MCU 韌體：`ParseMxxxxCommand()` → `EnterProgrammingMode()`

---


#### 1.3 M8323 專用 PGM 進入 (m8323)

M8323 晶片的特殊進入序列。

**格式**：
```
M8XXX:m8323:pgm:<baud>:<low_time>:<high_time>:<tryCount>:<timeout>:<wdt>
```

⚠️ **注意**：參數順序與主 `pgm` 命令不同（此處為 `low:high`，主命令為 `high:low`）

**參數**：
- `baud`: 鮑率
- `low_time`: 低電平脈衝持續時間（ms）- 在 UART 初始化之前執行
- `high_time`: 高電平脈衝持續時間（ms）- 在 UART 初始化之後執行
- `tryCount`: 重試次數
- `timeout`: 接收檢查超時（ms）
- `wdt`: 看門狗計時器值（目前已解析但未使用）

**回應**：
- **成功**：`ACK`
- **失敗**：`NACK`

---

### 2. 配置管理

#### 2.1 取得配置 (get? config)

從 Flash 讀取當前 `MxxxxConfigStruct` 並發送給主機。

**格式**：
```
M8XXX:get?:config
```

**回應**：
- HID Report 0xA1 包含二進位結構

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:213-228`

---

#### 2.2 儲存配置 (set config)

將全域緩衝區中的資料儲存到 Flash 記憶體作為新配置。

**格式**：
```
M8XXX:set:config
```

**回應**：
- `ACK`

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:230-244`

---

### 3. 任務與系統控制

#### 3.1 任務控制 (task)

管理負責 M8XXX 操作的 FreeRTOS 任務。

**格式**：
```
M8XXX:task:<action>
```

**參數**：
- `action`:
  - `create`: 建立 `M8xxxTask`
  - `delete`: 刪除 `M8xxxTask` 和 LED 任務

**範例**：
```
M8XXX:task:create
M8XXX:task:delete
```

**回應**：
- 無

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:261-287`

---

#### 3.2 初始化 (init)

初始化系統元件。

**格式**：
```
M8XXX:init:<target>
```

**參數**：
- `target`:
  - `task`: 重新載入配置並初始化任務迴圈
  - `gpio`: 重新初始化 GPIO 引腳

**範例**：
```
M8XXX:init:task
M8XXX:init:gpio
```

**回應**：
- 無

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:289-315`

---


## UART 協議命令

控制 MCU 上的 UART 介面。

### 1. 初始化 UART (init)

初始化 UART 參數。

**格式**：
```
UART:init:<baud>:<parity>:<stops>
```

**參數**：
- `baud`: 鮑率（例如：9600, 115200）
- `parity`: 校驗位
  - `0` = None（無校驗）
  - `1` = Odd（奇校驗）
  - `2` = Even（偶校驗）
- `stops`: 停止位
  - `0` = 1 stop bit（1 個停止位）
  - `1` = 2 stop bits（2 個停止位）

**範例**：
```
UART:init:9600:0:0      # 9600 8N1
UART:init:115200:2:1    # 115200 8E2
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:130-144`

---

### 2. 配置 UART (config)

配置 UART 參數（不重新初始化）。

**格式**：
```
UART:config:<baud>:<parity>:<stops>
```

**參數**：與 `UART:init` 相同

**範例**：
```
UART:config:9600:0:0
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:110-124`

---

### 3. 反初始化 UART (deinit)

停用 UART。

**格式**：
```
UART:deinit
```

**範例**：
```
UART:deinit
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:150-159`

---

### 4. 選擇 UART 端口 (select)

選擇作用的 UART 端口（0: UART1，1: UART2）。

**格式**：
```
UART:select:<port>
```

**參數**：
- `port`: 端口編號（0 或 1）

**範例**：
```
UART:select:0    # 選擇 UART1
UART:select:1    # 選擇 UART2
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:165-181`

---

### 5. 發送二進位資料 (setb)

發送 Hex 字串作為二進位資料。

**格式**：
```
UART:setb:<byte_count>
<hex_string>
```

**參數**：
- `byte_count`: 位元組數量
- `hex_string`: 十六進位字串（下一行）

**範例**：
```
UART:setb:3
A00905
```
發送 3 個位元組：`0xA0 0x09 0x05`

**範例 2**（組合命令）：
```
UART:setb:1
A5
PWM:init:0:0:0:25000
```
發送 0xA5 並初始化 PWM

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:187-201, 626-649`

---

### 6. 發送原始文字資料 (set)

發送原始 ASCII 文字資料。

**格式**：
```
UART:set:<byte_count>
<data>
```

**參數**：
- `byte_count`: 位元組數量
- `data`: ASCII 資料（下一行）

**範例**：
```
UART:set:5
Hello
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:207-223`

---

### 7. 設定 IO 極性 (polarity)

設定 IO 極性（0: 正常，1: 反相）。

**格式**：
```
UART:polarity:<mode>
```

**參數**：
- `mode`: 極性模式（0 或 1）

**範例**：
```
UART:polarity:0    # 正常
UART:polarity:1    # 反相
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:229-236`

---


### 8. 啟動/關閉 Console 模式 (console)

控制 Console 模式。

**格式**：
```
UART:console:<port>:<enable>
```

**參數**：
- `port`: 端口編號
- `enable`: 啟用/停用（0 或 1）

**範例**：
```
UART:console:0:1    # 啟用 UART1 console
UART:console:0:0    # 停用 UART1 console
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:264-280`

---

### 9. 設定 CDC 輸出格式 (format)

設定 CDC 輸出格式（0: NONE，1: BIN，2: TEXT）。

**格式**：
```
UART:format:<mode>
```

**參數**：
- `mode`: 格式模式（0, 1, 或 2）

**範例**：
```
UART:format:2    # TEXT 模式
```

**回應**：
- 無

**實作位置**：
- C# 服務：`UartOverHidService.cs:286-301`

---

## 暫存器讀寫命令（M8xxx 格式）

這些命令透過 `UART:setb` 封裝發送給 M8xxx 晶片。

### 1. 讀取單一暫存器 (A2)

**格式**：
```
A2[Addr]
```

**參數**：
- `A2`: 讀取單一暫存器命令
- `[Addr]`: 暫存器位址（十六進位，寬度根據 AddressSize）

**範例**：
```
A210
```
- 從位址 0x10 讀取 1 個暫存器

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:2
A210
```

**完整流程**：
1. PC 發送 HID Report 0xA1：`[00 A1 Length 00 "UART:setb:2\nA210\n"]`
2. MCU 解析 `UART:setb` 並提取 `A210`
3. MCU 透過 UART 發送 `A210` 到 M8xxx 晶片
4. M8xxx 晶片讀取暫存器並透過 UART 回傳原始位元組
5. MCU 接收 UART 資料並封裝為 HID Report 0xA3：`[00 A3 Length 00 Data...]`
6. PC 的 HidReportParser 解析 HID Report 0xA3，提取 UART 資料
7. UartOverHidService 使用事件驅動機制 (`WaitForUartDataAsync`) 接收資料

**回應格式**：
M8xxx 晶片透過 UART 回傳的原始位元組（小端序），經由 HID Report 0xA3 傳輸：
```
HID Report 0xA3: [00 A3 01 00 5A]
                          ↑  ↑  ↑
                          |  |  UART 資料（1 byte = 0x5A）
                          |  資料類型
                          資料長度
```

**範例回應**（讀取值為 0x5A）：
```
M8xxx 晶片回應（透過 UART）：[5A]
HID Report 0xA3：[00 A3 01 00 5A]
解析：Register value = 0x5A
```

**實作位置**：
- C# 服務：`UartOverHidService.cs:340-408`（已更新使用 A2 命令）

---

### 2. 讀取多個暫存器 (A3)

**格式**：
```
A3[Addr][Length]
```

**參數**：
- `A3`: 讀取多個暫存器命令
- `[Addr]`: 起始位址（十六進位，寬度根據 AddressSize）
- `[Length]`: 要讀取的暫存器數量（2 位十六進位，最多 255）

**範例**：
```
A30004
```
- 從位址 0x00 讀取 4 個暫存器

```
A31008
```
- 從位址 0x10 讀取 8 個暫存器

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:3
A30004
```

**完整流程**：
與 A2 相同，M8xxx 晶片透過 UART 回傳多個暫存器的原始位元組

**回應格式**：
連續的位元組流（小端序），經由 HID Report 0xA3 傳輸：
```
HID Report 0xA3: [00 A3 04 00 34 12 78 56]
                          ↑  ↑  ↑-----------↑
                          |  |  UART 資料（4 bytes）
                          |  資料類型
                          資料長度
```

**範例回應**（讀取 2 個 16-bit 暫存器，值為 0x1234 和 0x5678）：
```
M8xxx 晶片回應（透過 UART）：[34 12 78 56]
HID Report 0xA3：[00 A3 04 00 34 12 78 56]

解析：
  Reg0 = bytes[0,1] = 0x34 | (0x12 << 8) = 0x1234
  Reg1 = bytes[2,3] = 0x78 | (0x56 << 8) = 0x5678
```

**重要**：
- 回應資料是 M8xxx 晶片透過 UART 回傳的原始暫存器值
- 接收機制使用**事件驅動**（`SemaphoreSlim`），不使用輪詢
- HidReportParser 解析 HID Report 0xA3 並觸發 `_uartDataAvailable.Release()`
- UartOverHidService 使用 `WaitForUartDataAsync()` 等待資料（零 CPU 消耗）

**實作位置**：
- C# 服務：`UartOverHidService.cs:444-534`（已更新使用 A3 命令）
- 解析：`UartOverHidService.cs:542-570`

---

### 3. 寫入單一暫存器 (A0)

**格式**：
```
A0[Addr][Data]
```

**參數**：
- `A0`: 寫入命令
- `[Addr]`: 暫存器位址（十六進位，寬度根據 AddressSize）
- `[Data]`: 要寫入的值（十六進位，寬度根據 ValueSize）

**範例**：
```
A0105A
```
- 寫入 0x5A 到位址 0x10

**實作位置**：
- C# 服務：`UartOverHidService.cs:422-425`（透過 WriteMultipleRegistersAsync）

---

### 4. 批次寫入暫存器（帶長度前綴）(A1)

**格式**：
```
A1[Addr][Length][Data1][Data2]...
```

**參數**：
- `A1`: 寫入命令識別符（帶長度前綴版本）
- `[Addr]`: 起始位址（十六進位，寬度根據 AddressSize）
- `[Length]`: 要寫入的暫存器數量（2 位十六進位，最多 255）
- `[Data1][Data2]...`: 連續的暫存器值（十六進位，寬度根據 ValueSize）

**與 A0 的差異**：
- **A0**：隱含長度（從資料位元組數推斷）
- **A1**：明確長度前綴（協議層面驗證）

**範例**：
```
A11005AABBCCDDEE
```
- 從位址 0x10 寫入 5 個暫存器：0xAA, 0xBB, 0xCC, 0xDD, 0xEE

```
A100031234567890ABCD
```
- 從位址 0x00 寫入 3 個 16-bit 暫存器：0x1234, 0x5678, 0x90AB

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:8
A11005AABBCCDDEE
```
- byte_count = 1 (A1) + AddressSize/8 + 1 (Length) + (count × ValueSize/8)
- 範例：1 + 1 + 1 + 5 = 8 bytes

**回應**：
- 通常無回應（Fire-and-Forget）

**使用場景**：
- 需要協議層面的長度驗證
- 晶片韌體需要預知資料長度以分配緩衝區
- 與 A0 相容但提供額外的錯誤檢測

**實作位置**：
- C# 服務：`UartOverHidService.cs:508-603`（新增）
- 高階包裝：`MxxxxProtocolService.cs`（可選）

---

### 5. 看門狗重置 (A4)

**格式**：
```
A4
```

**功能**：
重置晶片的內部看門狗計時器，防止晶片在 Programming Mode 期間自動重置。

**參數**：
- 無參數（單一命令位元組）

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:1
A4
```

**回應**：
- 通常無回應（Fire-and-Forget）
- 某些韌體實作可能返回 ACK

**使用場景**：
- **進入 PGM 模式後**：必須定期發送 A4 命令以保持晶片在 Programming Mode
- **燒錄操作期間**：在長時間操作（例如寫入大量暫存器）期間穿插發送
- **建議頻率**：每 500ms 發送一次，任何延遲超過 500ms 的操作都應穿插 A4

**典型使用流程**：
```csharp
// 1. 進入 PGM 模式
await EnterProgrammingModeAsync();

// 2. 配置看門狗超時（可選，MCU 特定命令）
await SendCommandAsync("UART:setb:4\nA084FFA4\n");

// 3. 啟動背景任務定期發送 A4
var watchdogTask = Task.Run(async () => {
    while (!cancellationToken.IsCancellationRequested) {
        await SendCommandAsync("UART:setb:1\nA4\n");
        await Task.Delay(500, cancellationToken);
    }
});

// 4. 執行燒錄操作...
await ProgramChipAsync();

// 5. 取消看門狗任務
cancellationTokenSource.Cancel();
```

**重要提醒**：
- ⚠️ 如果未定期發送 A4，晶片將在看門狗超時後自動退出 Programming Mode
- ⚠️ 超時時間取決於晶片配置（通常為 1-2 秒）
- ⚠️ 某些操作（如 eFuse 寫入）耗時較長，必須確保 A4 發送頻率足夠高

**實作位置**：
- 參考：`Communication_Commands_Reference.md` (A4 看門狗重置)
- 使用範例：`MxxxxViewModel.ChipOperation_Analysis.md`

---

### 6. 程式模式結束 (A5)

**格式**：
```
A5
```

**功能**：
退出 Programming Mode，使晶片返回正常工作模式（中斷程式燒錄模式）。

**參數**：
- 無參數（單一命令位元組）

**發送方式**：
透過 `UART:setb` 封裝，通常與 PWM 初始化結合：
```
UART:setb:1
A5
PWM:init:0:0:0:25000
```

**回應**：
- 通常無回應（Fire-and-Forget）
- 晶片狀態從 Programming Mode 轉換到 Normal Mode

**使用場景**：
- **燒錄完成後**：退出 Programming Mode 以恢復晶片正常功能
- **錯誤恢復**：在燒錄失敗時安全退出 PGM 模式
- **狀態轉換**：從 Programming 模式切換到 Online/Exit 模式

**典型使用流程**：
```csharp
// 1. 完成燒錄操作
await ProgramChipAsync();

// 2. 停止看門狗任務
watchdogCts.Cancel();

// 3. 發送 A5 退出 PGM 模式
await SendCommandAsync("UART:setb:1\nA5\n");

// 4. 初始化 PWM（安全措施：設置為 0% 占空比）
await SendCommandAsync("PWM:init:0:0:0:25000\n");

// 5. 切換到 Normal Mode
await SwitchToNormalModeAsync();
```

**安全最佳實踐**：
```csharp
// 組合命令：A5 + PWM 初始化（強制 0% 占空比）
string safetyExitCommand = "UART:setb:1\nA5\nPWM:init:0:0:0:25000\n";
await SendCommandAsync(safetyExitCommand);
```

**重要提醒**：
- ⚠️ A5 命令必須在所有燒錄操作完成後發送
- ⚠️ 退出 PGM 模式前應停止所有背景任務（看門狗、輪詢等）
- ⚠️ 建議與 PWM 初始化結合以確保硬體安全狀態（0% 占空比）

**實作位置**：
- 參考：`Communication_Commands_Reference.md` (A5 退出 PGM 模式)
- 使用範例：`MxxxxViewModel.ChipOperation_Analysis.md`

---

### 5. 重新載入記憶體 (A6)

**格式**：
```
A6
```

**功能**：
重新載入記憶體資料（從非揮發性儲存或內部快取重新載入到工作記憶體）

**參數**：
- 無參數

**範例**：
```
A6
```

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:1
A6
```

**回應**：
- 無回應（Fire-and-Forget）
- 操作可能需要 50-100ms 完成

**使用場景**：
- 在修改配置後重新載入
- 從電源管理模式恢復
- 初始化序列的一部分

**注意事項**：
- 發送後建議延遲 50ms 以確保完成
- 此命令可能影響所有記憶體區域
- 某些晶片可能不支援此命令

**實作位置**：
- C# 服務：`UartOverHidService.cs:605-625`（新增）
- 高階包裝：`MxxxxProtocolService.cs:318-346`（新增）

---

### 6. 寫入 eFuse（單個位元組）(A7)

⚠️ **警告：此操作不可逆！eFuse 一旦寫入無法恢復**

**格式**：
```
A7[Addr]
```

**功能**：
寫入單個 eFuse 位元組（電子保險絲 - 一次性可編程記憶體）

**參數**：
- `[Addr]`: eFuse 位址（十六進位，寬度根據 AddressSize）

**範例**：
```
A710
```
- 寫入 eFuse 位址 0x10

```
A70005
```
- 寫入 eFuse 位址 0x0005（16-bit 位址空間）

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:2
A710
```

**回應**：
- 無回應（Fire-and-Forget）
- 操作可能需要 100ms 完成

**使用場景**：
- 寫入晶片唯一 ID
- 設定安全配置（加密金鑰、存取權限）
- 啟用/停用功能（產品等級、功能解鎖）
- 校準資料永久儲存

**安全考量**：
- **必須在生產環境進行**
- **建議實作二次確認機制**
- **記錄所有 eFuse 寫入操作**
- **某些位址可能鎖定關鍵系統功能**

**注意事項**：
- 發送後建議延遲 100ms 以確保寫入完成
- 寫入前應驗證位址有效性
- 某些 eFuse 位元組具有特殊意義（參考晶片規格書）
- eFuse 寫入可能需要特定電源電壓範圍

**實作位置**：
- C# 服務：`UartOverHidService.cs:627-680`（新增）
- 高階包裝：`MxxxxProtocolService.cs:348-410`（新增，包含確認機制）

---

### 7. 寫入 eFuse（多個位元組）(A8)

⚠️ **警告：此操作不可逆！eFuse 一旦寫入無法恢復**

**格式**：
```
A8[Addr][Length]
```

**功能**：
寫入多個連續 eFuse 位元組

**參數**：
- `[Addr]`: 起始 eFuse 位址（十六進位，寬度根據 AddressSize）
- `[Length]`: 要寫入的位元組數（2 位十六進位，最多 255）

**範例**：
```
A81005
```
- 從 eFuse 位址 0x10 寫入 5 個位元組

```
A8000A10
```
- 從 eFuse 位址 0x000A 寫入 16 個位元組

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:3
A81005
```

**回應**：
- 無回應（Fire-and-Forget）
- 操作時間根據長度調整：大約 length × 20ms

**使用場景**：
- 批次寫入校準表
- 寫入加密金鑰區塊
- 寫入序列號和生產日期
- 批次配置安全設定

**安全考量**：
- **與 A7 相同的所有警告**
- **批次操作風險更高，建議逐一確認每個位址**
- **建議先在測試晶片上驗證整個序列**

**注意事項**：
- 發送後延遲 = max(100ms, length × 20ms)
- 寫入大量 eFuse 可能需要較長時間
- 某些晶片可能限制單次寫入的最大長度
- 應確認整個位址範圍都是有效的 eFuse 區域

**實作位置**：
- C# 服務：`UartOverHidService.cs:682-745`（新增）
- 高階包裝：`MxxxxProtocolService.cs:348-410`（新增，包含確認機制）

---

### 8. 握手操作 (A9)

**格式**：
```
A9[Data]
```

**功能**：
雙向通訊握手檢查（發送一個位元組，接收一個位元組回應）

**參數**：
- `[Data]`: 要發送的握手資料位元組（2 位十六進位）

**範例**：
```
A9AA
```
- 發送握手資料 0xAA

```
A955
```
- 發送握手資料 0x55

**發送方式**：
透過 `UART:setb` 封裝：
```
UART:setb:2
A9AA
```

**回應格式**：
- **單個位元組**（透過 HID Report 0xA3 返回）
- 回應資料取決於晶片實作

**常見握手序列**（參考圖片規格）：
```
TX: A9 AA (PGM, SO high)  → RX: 可能返回狀態碼
TX: A9 55 (PGM Final)     → RX: 0x55 (確認)
```

**使用場景**：
- 進入 Programming Mode 前驗證通訊
- 檢查晶片是否在線且回應正常
- 驗證 UART 配置正確（鮑率、校驗位）
- 序列號讀取或狀態查詢

**回應驗證**：
```csharp
byte response = await HandshakeAsync(0xAA);
if (response == 0xAA) {
    _logger.Information("握手成功：Echo 模式");
} else {
    _logger.Information($"握手成功：收到狀態碼 0x{response:X2}");
}
```

**超時處理**：
- 預設超時：2 秒
- 如果無回應則拋出 `TimeoutException`
- 建議重試 2-3 次

**注意事項**：
- 某些晶片可能直接 echo 發送的資料
- 某些晶片可能返回固定的確認碼
- 某些晶片可能返回當前狀態資訊
- 參考晶片規格書以了解預期回應

**實作位置**：
- C# 服務：`UartOverHidService.cs:747-795`（新增）
- 高階包裝：`MxxxxProtocolService.cs:412-475`（新增，包含驗證邏輯）

---

### 9. 位址和數值寬度對照表

根據晶片定義 JSON 中的 `addressSize` 和 `valueSize`：

| AddressSize | ValueSize | 位址寬度 | 數值寬度 | 讀取命令範例 | 寫入命令範例 |
|-------------|-----------|---------|---------|-------------|-------------|
| 8 bits      | 8 bits    | 2 hex   | 2 hex   | `A210` | `A0105A` |
| 8 bits      | 16 bits   | 2 hex   | 4 hex   | `A210` | `A0101234` |
| 16 bits     | 8 bits    | 4 hex   | 2 hex   | `A20010` | `A0001012` |
| 16 bits     | 16 bits   | 4 hex   | 4 hex   | `A20010` | `A000101234` |

---

## 輔助控制命令

### PWM 控制

#### 1. 初始化 PWM (PWM:init)

**格式**：
```
PWM:init:<duty0>:<duty1>:<duty2>:<freq>
```

**參數**：
- `duty0`, `duty1`, `duty2`: 各通道的占空比（%）
- `freq`: 頻率（Hz）

**範例**：
```
PWM:init:0:0:0:25000
```
初始化 3 個 PWM 通道為 0% duty，頻率 25kHz

---

#### 2. 設定 PWM (PWM:set)

**格式**：
```
PWM:set:<channel>:<duty>:<freq>
```

**參數**：
- `channel`: PWM 通道（0, 1, 或 2）
- `duty`: 占空比（%）
- `freq`: 頻率（Hz）

**範例**：
```
PWM:set:0:50:25000
```
設定通道 0 為 50% duty，頻率 25kHz

---

### GPIO 控制

#### 設定 GPIO (GPIO:set)

**格式**：
```
GPIO:set:<port>:<pin>:<state>
```

**參數**：
- `port`: GPIO 端口（A, B, C, D, E, F）
- `pin`: 引腳編號（0-15）
- `state`: 狀態（0 或 1）

**範例**：
```
GPIO:set:C:10:1
```
設定 GPIOC 引腳 10 為高電平

---

### I2C 控制

#### 1. 初始化 I2C (I2C:init)

**格式**：
```
I2C:init:<clock>
```

**參數**：
- `clock`: I2C 時脈頻率（Hz，例如：100000, 400000）

**範例**：
```
I2C:init:400000
```

---

#### 2. I2C 寫入 (I2C:write)

**格式**：
```
I2C:write:<addr>:<data>
```

**參數**：
- `addr`: I2C 裝置位址（7-bit，十六進位）
- `data`: 要寫入的資料（十六進位）

**範例**：
```
I2C:write:48:A50F
```

---

#### 3. I2C 讀取 (I2C:read)

**格式**：
```
I2C:read:<addr>:<count>
```

**參數**：
- `addr`: I2C 裝置位址（7-bit，十六進位）
- `count`: 要讀取的位元組數

**範例**：
```
I2C:read:48:10
```

---

## 命令使用範例

### 範例 1：完整的晶片程式燒錄流程

```csharp
// 1. 進入 Programming Mode（Modern 模式）
string cmd1 = "M8XXX:pgm:1:9600:20:15:3:100:25000:50:20:1";
await SendCommandAsync(cmd1);
// 預期回應：ACK

// 2. 寫入暫存器（透過 UART:setb）
string cmd2 = "UART:setb:3\nA00905\n";
await SendCommandAsync(cmd2);

// 3. 讀取暫存器確認
string cmd3 = "UART:setb:5\nR0901000001\n";
await SendCommandAsync(cmd3);
// 預期回應：0x05

// 4. 退出 Programming Mode 並初始化 PWM
string cmd4 = "UART:setb:1\nA5\nPWM:init:0:0:0:25000\n";
await SendCommandAsync(cmd4);
```

---

### 範例 2：批次讀取多個暫存器

```csharp
// 從位址 0x00 讀取 16 個 8-bit 暫存器
string hexCommand = "R0010000010";  // R + 00 (addr) + 10 (16 regs) + 0010 (16 bytes)
int byteCount = hexCommand.Length / 2;

string command = $"UART:setb:{byteCount}\n{hexCommand}\n";
await SendCommandAsync(command);

// 等待回應
byte[] response = await ReceiveUartDataAsync();
// response.Length == 16

// 解析
for (int i = 0; i < 16; i++)
{
    uint address = (uint)i;
    uint value = response[i];
    Console.WriteLine($"Reg[0x{address:X2}] = 0x{value:X2}");
}
```

---

### 範例 3：批次寫入多個暫存器

```csharp
// 從位址 0x10 寫入 4 個暫存器：0xAA, 0xBB, 0xCC, 0xDD
string hexCommand = "A010AABBCCDD";  // A0 + 10 (addr) + AABBCCDD (4 values)
int byteCount = hexCommand.Length / 2;

string command = $"UART:setb:{byteCount}\n{hexCommand}\n";
await SendCommandAsync(command);

// 寫入後延遲
await Task.Delay(5);
```

---

### 範例 4：組合命令（UART + GPIO 同步）

```csharp
// 同步更新暫存器和 GPIO（原子操作）
string command = "UART:setb:3\n";
command += "A00905\n";                              // 寫入 0x09 = 0x05
command += "GPIO:set:C:10:1\n";                     // 設定 TXINV 引腳
command += "GPIO:set:C:11:0\n";                     // 清除 RXINV 引腳

await SendCommandAsync(command);
```

---

### 範例 5：退出 PGM 並初始化 PWM（複合命令）

```csharp
// 方法 1：使用專用服務
await _mxxxxProtocolService.ExitModeAndInitPwmAsync(cancellationToken);

// 方法 2：手動組合命令
decimal frequency = GetPwmTimer0Frequency();  // 例如：25000
string command = $"UART:setb:1\nA5\nPWM:init:0:0:0:{frequency}\n";
await _transport.SendCommandAsync(command);
```

**命令拆解**：
```
UART:setb:1              # 設定 UART byte 模式，長度 1 byte
A5                       # 退出 PGM 命令（0xA5）
PWM:init:0:0:0:25000     # 初始化 PWM 為 0% duty，頻率 25kHz
```

**實作位置**：
- C# 服務：`MxxxxProtocolService.cs:108-129`

---

## 命令摘要表

### M8XXX 命令

| 命令 | 子命令 | 參數 | 說明 | 回應 |
|-----|-------|------|-----|------|
| `pgm` | | `mode:baud:high:low:retry:to:freq:duty:dur:exit` | 進入程式燒錄模式 | ACK/NACK |
| `m8323` | `pgm` | `baud:low:high:retry:to:wdt` | 進入 M8323 PGM 模式 | ACK/NACK |
| `get?` | `config` | | 取得配置結構 | HID Report 0xA1 |
| `set` | `config` | | 儲存配置到 Flash | ACK |
| `task` | `create` | | 建立 M8XXX 任務 | 無 |
| `task` | `delete` | | 刪除 M8XXX 任務 | 無 |
| `init` | `task` | | 初始化任務元件 | 無 |
| `init` | `gpio` | | 初始化 GPIOs | 無 |

### UART 命令

| 命令 | 參數 | 說明 | 回應 |
|-----|------|-----|------|
| `UART:init` | `baud:parity:stops` | 初始化 UART | 無 |
| `UART:config` | `baud:parity:stops` | 配置 UART（不重新初始化） | 無 |
| `UART:deinit` | | 反初始化 UART | 無 |
| `UART:select` | `port` | 選擇 UART 端口（0/1） | 無 |
| `UART:setb` | `len\ndata` | 發送二進位資料（Hex 字串） | 無 |
| `UART:set` | `len\ndata` | 發送原始文字資料 | 無 |
| `UART:polarity` | `mode` | 設定 IO 極性（0/1） | 無 |
| `UART:console` | `port:enable` | 啟動/關閉 Console 模式 | 無 |
| `UART:format` | `mode` | 設定 CDC 輸出格式（0/1/2） | 無 |

### 暫存器命令

| 命令 | 格式 | 說明 | 範例 |
|-----|------|-----|------|
| **讀取單一暫存器** | `A2[Addr]` | 讀取一個暫存器 | `A210` |
| **讀取多個暫存器** | `A3[Addr][Count]` | 讀取多個暫存器 | `A30004` |
| **寫入單一暫存器** | `A0[Addr][Data]` | 寫入一個暫存器 | `A0105A` |
| **寫入多個暫存器** | `A1[Addr][Length][Data1][Data2]...` | 寫入多個暫存器 | `A11003AABBCC` |
| **看門狗重置** | `A4` | 防止晶片自動重置 | `A4` |
| **程式模式結束** | `A5` | 退出 Programming Mode | `A5` |

---

## 常見問題

### Q1: M8XXX 命令和 UART 命令的區別？

**A1**：
- **M8XXX 命令**：由 MCU 韌體處理，用於晶片程式燒錄、配置管理等高階操作
- **UART 命令**：控制 MCU 的 UART 介面，用於與 M8xxx 晶片通訊

---

### Q2: 為什麼暫存器命令（R/A0）要透過 UART:setb 封裝？

**A2**：
- `R` 和 `A0` 命令是 M8xxx 晶片的協議，不是 MCU 韌體的命令
- 這些命令需要透過 UART 發送給晶片
- `UART:setb` 是 MCU 韌體提供的 UART 資料發送介面

---

### Q3: 如何知道命令是否執行成功？

**A3**：
- **有回應的命令**：
  - `M8XXX:pgm` → `ACK`/`NACK`
  - `M8XXX:set:config` → `ACK`
  - 暫存器讀取 → 資料位元組
- **無回應的命令**：
  - 大部分 UART 控制命令、GPIO、PWM 等
  - 建議加入延遲（5-10ms）確保執行完成

---

### Q4: 批次讀取最多可以讀取多少個暫存器？

**A4**：
- `[Count]` 欄位為 2 位十六進位 → 最多 255 個暫存器
- `[Bytes]` 欄位為 4 位十六進位 → 最多 65535 個位元組
- 實際限制取決於 UART 緩衝區大小和超時設定

---

### Q5: 如何除錯命令執行失敗？

**A5**：
1. **啟用詳細日誌**：
   - 檢查 `HidReportParser` 的 `DebugBufferReceived` 事件
   - 查看 `_logger.Debug` 輸出
2. **確認 HID 報告格式**：
   - 使用 USB 分析儀（如 Wireshark）捕捉實際 HID 報告
   - 確認 `UseReportHeader` 設定與韌體一致
3. **檢查時序**：
   - 確認延遲時間足夠（讀取 10ms，寫入 5ms）
   - 增加超時時間（預設 2000ms）

---

## 參考文件

- **UART_OVER_HID_COMMAND_FLOW.md**：UART over HID 命令流程詳解
- **MCU_MXXXX_Parser_Command.md**：MCU 韌體命令解析器說明
- **CLAUDE.md**：專案開發規範和架構說明

---

**文件版本**：1.0
**最後更新**：2026-02-04
**作者**：開發團隊
