# ExitBackDoorModeAsync 方法文檔

## 文件位置
`D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxViewModel.cs`

**行數範圍**: 4086-4272

## 方法簽名
```csharp
async Task<string> ExitBackDoorModeAsync()
```

## 功能概述

此方法負責將 G8xxx 系列芯片（G8200、G8202P、G8202L）從後門模式 (BackDoor Mode) 退出，恢復到一般模式 (General Mode)。每種芯片使用不同的退出序列。

## 返回值

| 返回值 | 說明 |
|--------|------|
| `"General"` | 成功退出後門模式，恢復到一般模式 |
| `"NACK"` | I2C 通信失敗或退出後門模式失敗 |

**注意**: 與 `EnterBackDoorModeAsync` 不同，此方法沒有返回 `"BackDoor"` 狀態。

## 支援的芯片及其後門退出流程

### 1. G8200 芯片

**I2C 地址切換**:
- 後門模式地址: `GlobalConstants.g8200BackdoorAddress`
- 一般模式地址: `GlobalConstants.g8200DeviceAddress`

**退出流程**:

```
步驟 1: 檢查設備是否已在一般模式
  ├─ 設置 I2C 地址為一般設備地址
  └─ 測試設備響應
     ├─ 成功 → 返回 "General"（綠色）
     └─ 失敗 → 繼續步驟 2
     ↓
  延遲 100ms

步驟 2: 驗證設備是否在後門模式
  ├─ 切換到後門地址
  └─ 測試設備響應
     ├─ 失敗 → 返回 "NACK"（紅色）
     └─ 成功 → 繼續步驟 3
     ↓
  延遲 100ms

步驟 3: 發送退出後門模式命令
  ├─ 使用後門地址
  ├─ 寫入 0x00 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 繼續步驟 4
     ↓
  延遲 100ms

步驟 4: 驗證設備切換回一般模式
  ├─ 切換到一般設備地址
  └─ 測試設備響應
     ├─ 成功 → 返回 "General"（綠色）
     └─ 失敗 → 返回 "NACK"（紅色）
```

**關鍵寄存器**:
- `0xF0`: 後門控制寄存器

**退出命令**:
- 寫入 `0x00` 到 `0xF0`（清除後門模式標誌）

**與進入流程的對應**:
- 進入: 寫入 0x40 → 0x80
- 退出: 寫入 0x00

---

### 2. G8202P 芯片

**I2C 地址**:
- 固定使用: `GlobalConstants.g8202pDeviceAddress`
- 無地址切換

**退出流程**:

```
步驟 1: 設置 I2C 地址
  └─ 使用 G8202P 設備地址

步驟 2: 發送退出命令
  ├─ 寫入 0x00 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 繼續步驟 3

步驟 3: 設置狀態為一般模式
  └─ 返回 "General"（綠色）
```

**關鍵寄存器**:
- `0xF0`: 後門控制寄存器

**退出命令**:
- 寫入 `0x00` 到 `0xF0`

**與進入流程的對應**:
- 進入: 寫入 0xAB → 0xBA
- 退出: 寫入 0x00

**特點**:
- **最簡單的退出流程**：只需單次寫入命令
- 不需要驗證步驟
- 不涉及 I2C 地址切換

---

### 3. G8202L 芯片

**I2C 地址**:
- 固定使用: `GlobalConstants.g8202lDeviceAddress`

**特殊要求**:
- 通過關閉 **HV (高壓) 模式** 來退出後門模式
- 使用 GPIO `HV_SEL_Pin` 控制電壓模式

**退出流程**:

```
步驟 1: 檢查 GPIO
  └─ 檢查 GpioViewModel.HV_SEL_Pin 是否為 null
     ├─ null → 記錄錯誤，跳到步驟 3
     └─ 非 null → 繼續步驟 2

步驟 2a: （可選）發送寄存器序列
  ├─ 寫入 0x0A 到寄存器 0x80
  ├─ 寫入 0xCE 到寄存器 0x81
  └─ 延遲 1ms

步驟 2b: 關閉 HV 模式（關鍵步驟）
  └─ 設置 HV_SEL_Pin = false（5V 模式）

步驟 3: 設置狀態為一般模式
  └─ 返回 "General"（綠色）
```

**關鍵寄存器**:
- `0x80`: 解鎖序列寄存器 1（寫入 0x0A）
- `0x81`: 解鎖序列寄存器 2（寫入 0xCE）

**GPIO 控制**:
- `HV_SEL_Pin = false`: 5V 模式（正常模式）
- `HV_SEL_Pin = true`: HV 模式（高壓模式，後門訪問）

**與進入流程的對應**:
- 進入: 啟用 HV 模式 + 解鎖序列 + 驗證 0x83
- 退出: 解鎖序列 + 關閉 HV 模式

**重要特點**:
- **關閉 HV 模式是退出的關鍵**：硬件級別的控制
- 寫入寄存器序列是可選的（主要為對稱性）
- 即使 GPIO 為 null 也會設置狀態為 "General"
- 不需要驗證步驟，關閉 HV 後自動恢復一般模式

---

## UI 狀態指示器

方法會更新以下 UI 屬性來指示當前狀態：

| 屬性 | 值 | 顏色 | 說明 |
|------|-----|------|------|
| `BackDoorStatus` | `"General"` | 綠色 (Green) | 成功退出後門模式，設備在一般模式 |
| `BackDoorStatus` | `"NACK"` | 紅色 (Red) | I2C 通信失敗或操作失敗 |

**對應的顏色屬性**: `BackDoorStatusColor`

---

## 方法執行流程

```
開始
  ↓
禁用寄存器驗證
  └─ IsVerifyRegister = false
  ↓
初始化緩衝區
  └─ sendBytes[1] = {0x00}
  ↓
根據芯片型號執行對應流程
  ├─ "g8200" → G8200 退出流程（4 步驟）
  ├─ "g8202p" → G8202P 退出流程（3 步驟）
  ├─ "g8202l" → G8202L 退出流程（3 步驟）
  └─ default → 不執行任何操作
  ↓
恢復寄存器驗證
  └─ IsVerifyRegister = true
  ↓
返回 BackDoorStatus
```

---

## 重要事項與注意點

### 1. 寄存器驗證控制
- **執行期間**: 禁用寄存器驗證 (`IsVerifyRegister = false`)
- **完成後**: 恢復寄存器驗證 (`IsVerifyRegister = true`)

### 2. I2C 通信延遲
- G8200:
  - 步驟間延遲 100ms（3次）
  - TestDevice 延遲 50-100ms
- G8202P: I2C Send 延遲 50ms
- G8202L: I2C Send 延遲 50ms + 1ms 處理延遲

### 3. 錯誤處理策略
- **G8200**:
  - 多重驗證機制（前後都檢查設備狀態）
  - 任何步驟失敗都返回 "NACK"
- **G8202P**:
  - 簡單的單步驗證
  - 只在 I2C 通信失敗時返回 "NACK"
- **G8202L**:
  - 容錯設計：即使 GPIO 為 null 也設置為 "General"
  - 無顯式的失敗路徑

### 4. 與進入流程的對稱性

| 芯片型號 | 進入命令 | 退出命令 | 地址切換 | 驗證 |
|---------|---------|---------|---------|------|
| G8200 | 0x40, 0x80 | 0x00 | ✅ 是 | ✅ 前後驗證 |
| G8202P | 0xAB, 0xBA | 0x00 | ❌ 否 | ❌ 無 |
| G8202L | HV ON + 序列 | 序列 + HV OFF | ❌ 否 | ✅ 進入時驗證 |

### 5. GPIO 控制（僅 G8202L）
- 退出時必須關閉 HV 模式，恢復到 5V
- 關閉 HV 是退出的核心機制，寄存器序列是輔助性的

---

## 相關方法

### EnterBackDoorModeAsync()
- 功能: 進入後門模式
- 位置: 同一文件，行號 3818-4085
- 文檔: `EnterBackDoorModeAsync_Documentation.md`

### BackDoorLoopTestAsync(int delay)
- 功能: 後門模式進入/退出循環測試
- 用途: 測試後門模式切換的穩定性和可靠性

---

## 使用範例

### 基本使用
```csharp
// 退出後門模式
string status = await ExitBackDoorModeAsync();

if (status == "General")
{
    LogHelper.Success("成功退出後門模式，恢復到一般模式");
}
else // status == "NACK"
{
    LogHelper.Error("退出後門模式失敗");
}
```

### 完整的進入-退出循環
```csharp
// 進入後門模式
string enterStatus = await EnterBackDoorModeAsync();
if (enterStatus == "BackDoor")
{
    LogHelper.Success("進入後門模式成功");

    // 執行後門操作...
    // ...

    // 退出後門模式
    string exitStatus = await ExitBackDoorModeAsync();
    if (exitStatus == "General")
    {
        LogHelper.Success("退出後門模式成功");
    }
    else
    {
        LogHelper.Error("退出後門模式失敗");
    }
}
else
{
    LogHelper.Error($"進入後門模式失敗: {enterStatus}");
}
```

### 循環測試範例
```csharp
// 測試後門模式切換 10 次
for (int i = 0; i < 10; i++)
{
    // 進入
    string enterStatus = await EnterBackDoorModeAsync();
    LogHelper.Information($"[{i+1}/10] 進入: {enterStatus}");

    await Task.Delay(100); // 延遲

    // 退出
    string exitStatus = await ExitBackDoorModeAsync();
    LogHelper.Information($"[{i+1}/10] 退出: {exitStatus}");

    await Task.Delay(100); // 延遲
}
```

---

## 芯片退出命令對照表

| 芯片型號 | 寄存器 | 退出命令 | I2C 地址 | GPIO 控制 | 驗證步驟 |
|---------|--------|---------|---------|---------|---------|
| G8200 | 0xF0 | 0x00 | Backdoor → Device | ❌ | ✅ 前後驗證 |
| G8202P | 0xF0 | 0x00 | Device（固定） | ❌ | ❌ |
| G8202L | 0x80, 0x81 | 0x0A, 0xCE（可選） | Device（固定） | ✅ HV OFF | ❌ |

---

## 調試與故障排除

### 常見問題

| 問題 | 可能原因 | 解決方案 |
|------|---------|---------|
| G8200 返回 "NACK" | I2C 通信失敗 | 檢查 I2C 連接、地址設定 |
| G8200 停留在後門模式 | 退出命令未成功 | 檢查延遲時間、I2C Send 是否返回 ACK |
| G8202P 退出失敗 | I2C 寫入失敗 | 檢查設備地址、寄存器訪問權限 |
| G8202L HV_SEL_Pin null | GPIO 未初始化 | 檢查 GpioViewModel 初始化 |
| G8202L 仍在後門模式 | HV 未關閉 | 驗證 GPIO 控制是否正常 |

### 調試步驟

#### 1. 檢查當前模式
```csharp
// G8200: 測試兩個地址
bool atDevice = await I2C.TestDevice(GlobalConstants.g8200DeviceAddress);
bool atBackdoor = await I2C.TestDevice(GlobalConstants.g8200BackdoorAddress);

LogHelper.Information($"Device Address: {atDevice}");
LogHelper.Information($"Backdoor Address: {atBackdoor}");
```

#### 2. 監控狀態變化
```csharp
LogHelper.Information($"退出前狀態: {BackDoorStatus}");
string result = await ExitBackDoorModeAsync();
LogHelper.Information($"退出後狀態: {result}");
```

#### 3. 驗證 GPIO 狀態（G8202L）
```csharp
if (GpioViewModel.HV_SEL_Pin != null)
{
    bool hvState = await GpioViewModel.HV_SEL_Pin.ReadAsync();
    LogHelper.Information($"HV_SEL_Pin 狀態: {hvState}");
    // false = 5V 模式（應該是 false）
}
```

### 故障排除流程圖

```
退出失敗
  ↓
檢查芯片型號
  ├─ G8200 → 檢查 I2C 地址切換
  ├─ G8202P → 檢查 I2C 通信
  └─ G8202L → 檢查 GPIO HV_SEL_Pin
  ↓
檢查延遲時間是否足夠
  ↓
檢查寄存器命令是否正確發送
  ↓
使用 I2C 分析儀確認總線活動
```

---

## 性能與時序

### 執行時間估算

| 芯片型號 | 最佳情況 | 最壞情況 | 平均時間 |
|---------|---------|---------|---------|
| G8200 | ~100ms（已在一般模式） | ~450ms（完整退出流程） | ~250ms |
| G8202P | ~50ms | ~50ms | ~50ms |
| G8202L | ~51ms | ~51ms | ~51ms |

**時序分解（G8200 最壞情況）**:
- 步驟 1: TestDevice (100ms) + Delay (100ms) = 200ms
- 步驟 2: TestDevice (50ms) + Delay (100ms) = 150ms
- 步驟 3: Send (50ms) + Delay (100ms) = 150ms
- 步驟 4: TestDevice (100ms) = 100ms
- **總計**: ~600ms（包含內部處理時間）

---

## 與 EnterBackDoorModeAsync 的比較

| 特性 | EnterBackDoorModeAsync | ExitBackDoorModeAsync |
|------|----------------------|----------------------|
| 返回值 | "BackDoor", "General", "NACK" | "General", "NACK" |
| G8200 步驟數 | 5 | 4 |
| G8202P 步驟數 | 4 | 3 |
| G8202L 步驟數 | 5 + 清理 | 3 |
| 驗證複雜度 | 高（進入需多重驗證） | 中（退出相對簡單） |
| 執行時間 | 較長 | 較短 |
| 錯誤處理 | 嚴格（進入失敗即退出） | 寬鬆（G8202L 容錯） |

---

## 版本歷史

| 日期 | 版本 | 變更內容 |
|------|------|---------|
| 2025-12-16 | v1.0 | 添加完整的 XML 文檔註釋和內聯註釋 |

---

## 相關文檔

- `EnterBackDoorModeAsync_Documentation.md` - 進入後門模式文檔
- `CLAUDE.md` - 專案整體架構文檔
- `GlobalConstants.cs` - I2C 地址常量定義
- `I2C.cs` - I2C 通信協議實現
- `GpioViewModel.cs` - GPIO 控制實現

---

## 安全注意事項

1. **後門模式風險**: 後門模式允許訪問隱藏寄存器，可能影響芯片安全性
2. **生產環境**: 建議在生產環境中禁用或限制後門模式訪問
3. **HV 模式（G8202L）**: 長時間處於 HV 模式可能損壞芯片，務必及時退出
4. **循環測試**: 頻繁的進入/退出可能導致芯片過熱，建議添加延遲

---

**文件創建日期**: 2025-12-16
**對應程式碼位置**: `G8xxxViewModel.cs:4086-4272`
**註釋語言**: 繁體中文
