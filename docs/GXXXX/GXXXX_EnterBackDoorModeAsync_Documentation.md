# EnterBackDoorModeAsync 方法文檔

## 文件位置
`D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxViewModel.cs`

**行數範圍**: 3818-4085

## 方法簽名
```csharp
async Task<string> EnterBackDoorModeAsync()
```

## 功能概述

此方法負責將 G8xxx 系列芯片（G8200、G8202P、G8202L）切換到後門模式 (BackDoor Mode)，允許訪問芯片的隱藏寄存器和高級功能。每種芯片使用不同的解鎖序列和驗證方法。

## 返回值

| 返回值 | 說明 |
|--------|------|
| `"BackDoor"` | 成功進入後門模式 |
| `"General"` | 設備處於一般模式（未進入後門模式） |
| `"NACK"` | I2C 通信失敗或進入後門模式失敗 |

## 支援的芯片及其後門進入流程

### 1. G8200 芯片

**I2C 地址切換**:
- 一般模式地址: `GlobalConstants.g8200DeviceAddress`
- 後門模式地址: `GlobalConstants.g8200BackdoorAddress`

**進入流程**:

```
步驟 1: 檢查設備是否已在後門模式
  ├─ 設置 I2C 地址為後門地址
  ├─ 延遲 100ms
  └─ 測試設備響應
     ├─ 成功 → 返回 "BackDoor"（藍色）
     └─ 失敗 → 繼續步驟 2

步驟 2: 發送第一個解鎖命令
  ├─ 切換到一般設備地址
  ├─ 寫入 0x40 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 繼續步驟 3

步驟 3: 發送第二個解鎖命令
  ├─ 寫入 0x80 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 繼續步驟 4

步驟 4: 驗證後門模式
  ├─ 切換到後門地址
  └─ 測試設備響應
     ├─ 成功 → 返回 "BackDoor"（藍色）
     └─ 失敗 → 繼續步驟 5

步驟 5: 回退檢查一般模式
  ├─ 切換到一般設備地址
  └─ 測試設備響應
     ├─ 成功 → 返回 "General"（綠色）
     └─ 失敗 → 返回 "NACK"（紅色）
```

**關鍵寄存器**:
- `0xF0`: 後門解鎖控制寄存器

**解鎖序列**:
1. 寫入 `0x40` 到 `0xF0`
2. 寫入 `0x80` 到 `0xF0`

---

### 2. G8202P 芯片

**I2C 地址**:
- 固定使用: `GlobalConstants.g8202pDeviceAddress`
- 無地址切換，通過寄存器序列控制模式

**進入流程**:

```
步驟 1: 設置 I2C 地址
  └─ 使用 G8202P 設備地址

步驟 2: 發送第一個解鎖命令
  ├─ 寫入 0xAB 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 繼續步驟 3

步驟 3: 發送第二個解鎖命令
  ├─ 寫入 0xBA 到寄存器 0xF0
  └─ 檢查 ACK
     ├─ NACK → 返回 "NACK"（紅色）
     └─ ACK → 返回 "BackDoor"（藍色）
```

**關鍵寄存器**:
- `0xF0`: 後門解鎖控制寄存器

**解鎖序列**:
1. 寫入 `0xAB` 到 `0xF0`
2. 寫入 `0xBA` 到 `0xF0`

---

### 3. G8202L 芯片

**I2C 地址**:
- 固定使用: `GlobalConstants.g8202lDeviceAddress`

**特殊要求**:
- 需要啟用 **HV (高壓) 模式** 才能訪問後門寄存器
- 使用 GPIO `HV_SEL_Pin` 控制電壓模式
  - `true`: HV 模式（高壓）
  - `false`: 5V 模式（正常）

**進入流程**:

```
步驟 1: 檢查 GPIO
  └─ 檢查 GpioViewModel.HV_SEL_Pin 是否為 null
     ├─ null → 記錄錯誤並退出
     └─ 非 null → 繼續步驟 2

步驟 2: 啟用 HV 模式
  └─ 設置 HV_SEL_Pin = true（高壓模式）

步驟 3: 發送解鎖序列
  ├─ 寫入 0x0A 到寄存器 0x80
  ├─ 寫入 0xCE 到寄存器 0x81
  └─ 檢查 ACK
     ├─ NACK → 跳轉到清理代碼
     └─ ACK → 繼續步驟 4

步驟 4: 驗證後門寄存器讀寫功能

  步驟 4a: 讀取原始值
    ├─ 讀取寄存器 0x83
    └─ 檢查 ACK
       ├─ NACK → 跳轉到清理代碼
       └─ ACK → 繼續步驟 4b

  步驟 4b: 寫入測試值
    ├─ 寫入 0xFF 到寄存器 0x83
    └─ 檢查 ACK
       ├─ NACK → 跳轉到清理代碼
       └─ ACK → 繼續步驟 4c

  步驟 4c: 讀回並驗證
    ├─ 讀取寄存器 0x83
    ├─ 檢查 ACK
    └─ 驗證值是否為 0xFF
       ├─ 不匹配 → 跳轉到清理代碼
       └─ 匹配 → 繼續步驟 5

步驟 5: 成功進入後門模式
  └─ 返回 "BackDoor"（藍色）

清理代碼 (END_G8202L_SET_BACKDOOR):
  └─ 恢復 HV_SEL_Pin = false（5V 模式）
```

**關鍵寄存器**:
- `0x80`: 解鎖序列寄存器 1（寫入 0x0A）
- `0x81`: 解鎖序列寄存器 2（寫入 0xCE）
- `0x83`: 後門驗證寄存器（測試讀寫功能）

**解鎖序列**:
1. 啟用 HV 模式
2. 寫入 `0x0A` 到 `0x80`
3. 寫入 `0xCE` 到 `0x81`
4. 驗證 `0x83` 寄存器的讀寫功能

**重要**: G8202L 使用 `goto` 語句 (`END_G8202L_SET_BACKDOOR`) 確保無論成功或失敗都會執行 GPIO 清理操作。

---

## UI 狀態指示器

方法會更新以下 UI 屬性來指示當前狀態：

| 屬性 | 值 | 顏色 | 說明 |
|------|-----|------|------|
| `BackDoorStatus` | `"BackDoor"` | 藍色 (Blue) | 成功進入後門模式 |
| `BackDoorStatus` | `"General"` | 綠色 (Green) | 設備在一般模式 |
| `BackDoorStatus` | `"NACK"` | 紅色 (Red) | I2C 通信失敗或操作失敗 |

**對應的顏色屬性**: `BackDoorStatusColor`

---

## 方法執行流程

```
開始
  ↓
初始化緩衝區
  ├─ sendBytes[2] = {0x00, 0x00}
  └─ getBytes[2] = {0x00, 0x00}
  ↓
禁用寄存器驗證
  └─ IsVerifyRegister = false
  ↓
根據芯片型號執行對應流程
  ├─ "g8200" → G8200 流程
  ├─ "g8202p" → G8202P 流程
  ├─ "g8202l" → G8202L 流程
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
  - 避免在後門模式切換過程中觸發額外的讀取驗證
  - 減少 I2C 總線流量
- **完成後**: 恢復寄存器驗證 (`IsVerifyRegister = true`)

### 2. I2C 通信延遲
- G8200 地址切換後延遲 100ms
- I2C Send/Get 操作延遲 50ms
- 確保芯片有足夠時間處理命令

### 3. 錯誤處理
- **G8200/G8202P**: 使用 `break` 語句退出 switch
- **G8202L**: 使用 `goto END_G8202L_SET_BACKDOOR` 確保清理代碼執行

### 4. GPIO 控制 (僅 G8202L)
- 必須在 HV 模式下才能訪問後門寄存器
- 操作完成後必須恢復到 5V 模式，避免芯片長時間處於高壓狀態

### 5. 設備測試
- 使用 `I2C.TestDevice()` 驗證設備是否響應
- 使用 `I2C.Send()` 和 `I2C.Get()` 進行寄存器讀寫

---

## 相關方法

### ExitBackDoorModeAsync()
- 功能: 退出後門模式，恢復到一般模式
- 位置: 同一文件，行號 4086+

### BackDoorLoopTestAsync(int delay)
- 功能: 後門模式進入/退出循環測試
- 用途: 測試後門模式切換的穩定性

---

## 使用範例

```csharp
// 進入後門模式
string status = await EnterBackDoorModeAsync();

if (status == "BackDoor")
{
    LogHelper.Success("成功進入後門模式");
    // 執行後門操作...
}
else if (status == "General")
{
    LogHelper.Warning("設備仍在一般模式");
}
else // status == "NACK"
{
    LogHelper.Error("進入後門模式失敗");
}
```

---

## 芯片解鎖序列對照表

| 芯片型號 | 寄存器 | 寫入序列 | I2C 地址切換 | 特殊要求 |
|---------|--------|---------|-------------|---------|
| G8200 | 0xF0 | 0x40 → 0x80 | ✅ 是（Device ↔ Backdoor） | - |
| G8202P | 0xF0 | 0xAB → 0xBA | ❌ 否 | - |
| G8202L | 0x80, 0x81 | 0x0A, 0xCE | ❌ 否 | ✅ 需要 HV 模式 |

---

## 調試與故障排除

### 常見問題

| 問題 | 可能原因 | 解決方案 |
|------|---------|---------|
| 返回 "NACK" | I2C 通信失敗 | 檢查 I2C 連接、地址設定、上拉電阻 |
| G8200 卡在 "General" | 解鎖序列未正確執行 | 檢查延遲時間、I2C Send 是否成功 |
| G8202L HV_SEL_Pin null | GPIO 未初始化 | 檢查 GpioViewModel 初始化 |
| G8202L 驗證失敗 | 寄存器 0x83 讀寫異常 | 確認 HV 模式已啟用、檢查電源 |

### 調試日誌

```csharp
// 啟用詳細日誌
StaticProperty.IsBackDoorMode = true;

// 觀察關鍵步驟
LogHelper.Information($"I2C Address: 0x{StaticProperty.I2cAddress:X2}");
LogHelper.Information($"BackDoorStatus: {BackDoorStatus}");
```

---

## 版本歷史

| 日期 | 版本 | 變更內容 |
|------|------|---------|
| 2025-12-16 | v1.0 | 添加完整的 XML 文檔註釋和內聯註釋 |

---

## 相關文檔

- `CLAUDE.md` - 專案整體架構文檔
- `GlobalConstants.cs` - I2C 地址常量定義
- `I2C.cs` - I2C 通信協議實現
- `GpioViewModel.cs` - GPIO 控制實現

---

**文件創建日期**: 2025-12-16
**對應程式碼位置**: `G8xxxViewModel.cs:3818-4085`
**註釋語言**: 繁體中文
