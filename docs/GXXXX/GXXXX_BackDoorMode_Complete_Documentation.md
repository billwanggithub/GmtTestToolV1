# G8xxx 系列後門模式完整文檔

## 📑 目錄

- [文件位置與範圍](#文件位置與範圍)
- [功能概述](#功能概述)
- [快速參考](#快速參考)
  - [方法簽名](#方法簽名)
  - [返回值對照表](#返回值對照表)
  - [芯片命令速查表](#芯片命令速查表)
- [支援的芯片詳細說明](#支援的芯片詳細說明)
  - [G8200 芯片](#g8200-芯片)
    - [進入後門模式流程](#g8200-進入後門模式流程)
    - [進入流程圖](#g8200-進入流程圖)
    - [退出後門模式流程](#g8200-退出後門模式流程)
    - [退出流程圖](#g8200-退出流程圖)
    - [進入 vs 退出對比](#g8200-進入-vs-退出對比)
  - [G8202P 芯片](#g8202p-芯片)
    - [進入後門模式流程](#g8202p-進入後門模式流程)
    - [進入流程圖](#g8202p-進入流程圖)
    - [退出後門模式流程](#g8202p-退出後門模式流程)
    - [退出流程圖](#g8202p-退出流程圖)
    - [進入 vs 退出對比](#g8202p-進入-vs-退出對比)
  - [G8202L 芯片](#g8202l-芯片)
    - [進入後門模式流程](#g8202l-進入後門模式流程)
    - [進入流程圖](#g8202l-進入流程圖)
    - [退出後門模式流程](#g8202l-退出後門模式流程)
    - [退出流程圖](#g8202l-退出流程圖)
    - [進入 vs 退出對比](#g8202l-進入-vs-退出對比)
- [UI 狀態指示器](#ui-狀態指示器)
- [使用範例](#使用範例)
  - [基本使用](#基本使用)
  - [完整的進入-退出循環](#完整的進入-退出循環)
  - [循環測試範例](#循環測試範例)
- [重要事項與注意點](#重要事項與注意點)
- [調試與故障排除](#調試與故障排除)
- [性能與時序分析](#性能與時序分析)
- [安全注意事項](#安全注意事項)
- [版本歷史](#版本歷史)
- [相關文檔](#相關文檔)

---

## 文件位置與範圍

**原始檔案位置**：`D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxViewModel.cs`

**方法範圍**：
- `EnterBackDoorModeAsync()`: 行 3817-4098（包含 XML 註解和方法定義）
- `ExitBackDoorModeAsync()`: 行 4099-4285（包含 XML 註解和方法定義）

---

## 功能概述

本文檔涵蓋 G8xxx 系列芯片（G8200、G8202P、G8202L）的後門模式（BackDoor Mode）操作，包括：

### EnterBackDoorModeAsync()
將芯片從一般模式切換到後門模式，允許訪問隱藏寄存器和高級功能。每種芯片使用不同的解鎖序列和驗證方法。

### ExitBackDoorModeAsync()
將芯片從後門模式退出，恢復到一般模式（General Mode）。每種芯片使用不同的退出序列。

**核心差異**：
- G8200：需要 I2C 地址切換，具有多重驗證機制
- G8202P：最簡單的流程，固定 I2C 地址，無驗證步驟
- G8202L：依賴 GPIO HV（高壓）模式控制，具有讀寫驗證機制

---

## 快速參考

### 方法簽名

```csharp
// 進入後門模式
async Task<string> EnterBackDoorModeAsync()

// 退出後門模式
async Task<string> ExitBackDoorModeAsync()
```

### 返回值對照表

| 返回值 | EnterBackDoorModeAsync | ExitBackDoorModeAsync | UI 顏色 | 說明 |
|--------|----------------------|---------------------|---------|------|
| `"BackDoor"` | ✅ | ❌ | 藍色 (Blue) | 成功進入後門模式 |
| `"General"` | ✅ | ✅ | 綠色 (Green) | 設備在一般模式 |
| `"NACK"` | ✅ | ✅ | 紅色 (Red) | I2C 通信失敗或操作失敗 |

**對應的 UI 屬性**：`BackDoorStatus` 和 `BackDoorStatusColor`

### 芯片命令速查表

| 芯片型號 | 進入命令 | 退出命令 | 關鍵寄存器 | I2C 地址切換 | GPIO 控制 | 驗證機制 |
|---------|---------|---------|-----------|------------|----------|---------|
| **G8200** | 0xF0: 0x40 → 0x80 | 0xF0: 0x00 | 0xF0 | ✅ Device ↔ Backdoor | ❌ | ✅ 前後驗證 TestDevice |
| **G8202P** | 0xF0: 0xAB → 0xBA | 0xF0: 0x00 | 0xF0 | ❌ 固定 Device | ❌ | ❌ 無 |
| **G8202L** | 0x80: 0x0A<br/>0x81: 0xCE | 0x80: 0x00<br/>0x81: 0x00 (可選) | 0x80, 0x81, 0x83 | ❌ 固定 Device | ✅ HV_SEL_Pin | ✅ 0x83 讀寫驗證 (僅進入) |

**I2C 地址常量**：
- G8200 一般模式：`GlobalConstants.g8200DeviceAddress` = **0x48**
- G8200 後門模式：`GlobalConstants.g8200BackdoorAddress` = **0x72**
- G8202P：`GlobalConstants.g8202pDeviceAddress` = **0x48**
- G8202L：`GlobalConstants.g8202lDeviceAddress` = **0x72**

**I2C 地址對照表**：

| 芯片型號 | 模式 | 常量名稱 | 地址 (7-bit) | 地址 (8-bit 寫) | 地址 (8-bit 讀) |
|---------|------|---------|-------------|----------------|----------------|
| **G8200** | 一般模式 | `g8200DeviceAddress` | **0x48** | 0x90 | 0x91 |
| **G8200** | 後門模式 | `g8200BackdoorAddress` | **0x72** | 0xE4 | 0xE5 |
| **G8202P** | 固定地址 | `g8202pDeviceAddress` | **0x48** | 0x90 | 0x91 |
| **G8202L** | 固定地址 | `g8202lDeviceAddress` | **0x72** | 0xE4 | 0xE5 |

**地址格式說明**：
- **7-bit 地址**：I2C 標準 7 位地址格式（0x00-0x7F）
- **8-bit 寫地址**：7-bit 地址左移 1 位 + 0（寫操作）= `(address << 1) | 0`
- **8-bit 讀地址**：7-bit 地址左移 1 位 + 1（讀操作）= `(address << 1) | 1`

**注意事項**：
- G8200 和 G8202P 使用相同的一般模式地址（0x48）
- G8200 後門模式和 G8202L 使用相同的地址（0x72）
- 在同一 I2C 總線上，需要避免地址衝突
- 代碼中使用 `(byte)(StaticProperty.I2cAddress << 1)` 進行地址轉換

---

## 支援的芯片詳細說明

### G8200 芯片

#### G8200 進入後門模式流程

**I2C 地址切換**：
- 一般模式地址：`GlobalConstants.g8200DeviceAddress` = **0x48** (寫: 0x90, 讀: 0x91)
- 後門模式地址：`GlobalConstants.g8200BackdoorAddress` = **0x72** (寫: 0xE4, 讀: 0xE5)

**流程說明**：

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

**關鍵寄存器**：
- `0xF0`：後門解鎖控制寄存器

**解鎖序列**：
1. 寫入 `0x40` 到 `0xF0`
2. 寫入 `0x80` 到 `0xF0`

**偽代碼**：

```
FUNCTION EnterBackDoorMode_G8200():
    // 步驟 1: 檢查是否已在後門模式
    SET I2C_Address = BackdoorAddress
    DELAY 100ms
    IF TestDevice(BackdoorAddress) == SUCCESS:
        RETURN "BackDoor" (藍色)

    // 步驟 2: 發送第一個解鎖命令
    SET I2C_Address = DeviceAddress
    WRITE 0x40 TO Register 0xF0
    IF Response != ACK:
        RETURN "NACK" (紅色)

    // 步驟 3: 發送第二個解鎖命令
    WRITE 0x80 TO Register 0xF0
    IF Response != ACK:
        RETURN "NACK" (紅色)

    // 步驟 4: 驗證後門模式
    SET I2C_Address = BackdoorAddress
    IF TestDevice(BackdoorAddress) == SUCCESS:
        RETURN "BackDoor" (藍色)

    // 步驟 5: 回退檢查一般模式
    SET I2C_Address = DeviceAddress
    IF TestDevice(DeviceAddress) == SUCCESS:
        RETURN "General" (綠色)
    ELSE:
        RETURN "NACK" (紅色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:3900-3964`）：

```csharp
case "g8200":
    // 步驟 1: 檢查設備是否已在後門模式
    StaticProperty.I2cAddress = GlobalConstants.g8200BackdoorAddress;
    await Task.Delay(100); // 等待 I2C 地址切換穩定

    if (await I2C.TestDevice(StaticProperty.I2cAddress, delay: 100))
    {
        BackDoorStatus = "BackDoor";
        BackDoorStatusColor = Brushes.Blue;
        break;
    }

    // 步驟 2: 發送第一個解鎖命令
    StaticProperty.I2cAddress = GlobalConstants.g8200DeviceAddress;
    sendBytes[0] = 0X40; // 寫入 0x40 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8200 BackDoor Mode Failed at Step 2");
        break;
    }

    // 步驟 3: 發送第二個解鎖命令
    sendBytes[0] = 0X80; // 寫入 0x80 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8200 BackDoor Mode Failed at Step 3");
        break;
    }

    // 步驟 4: 驗證設備是否成功切換到後門模式
    StaticProperty.I2cAddress = GlobalConstants.g8200BackdoorAddress;
    if (await I2C.TestDevice(StaticProperty.I2cAddress, delay: 100))
    {
        BackDoorStatus = "BackDoor";
        BackDoorStatusColor = Brushes.Blue;
        LogHelper.Success("Enter G8200 BackDoor Mode Success");
        break;
    }

    // 步驟 5: 回退檢查一般模式
    StaticProperty.I2cAddress = GlobalConstants.g8200DeviceAddress;
    if (await I2C.TestDevice(StaticProperty.I2cAddress, delay: 100))
    {
        BackDoorStatus = "General";
        BackDoorStatusColor = Brushes.Green;
        LogHelper.Error("Enter G8200 BackDoor Mode Failed - Device in General Mode");
        break;
    }
    else
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8200 BackDoor Mode Failed - Device Not Responding");
        break;
    }
```

#### G8200 進入流程圖

```mermaid
flowchart TD
    Start([開始 EnterBackDoorModeAsync]) --> Init[初始化緩衝區<br/>sendBytes, getBytes]
    Init --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> Step1[步驟1: 設置 I2C 地址為<br/>後門地址]

    Step1 --> Delay1[延遲 100ms]
    Delay1 --> TestBackdoor1{測試後門地址<br/>設備響應?}

    TestBackdoor1 -->|成功| ReturnBackdoor1[返回 BackDoor<br/>狀態: 藍色]
    TestBackdoor1 -->|失敗| Step2[步驟2: 切換到<br/>一般設備地址]

    Step2 --> WriteF0_40[寫入 0x40 到<br/>寄存器 0xF0]
    WriteF0_40 --> CheckACK1{檢查 ACK?}
    CheckACK1 -->|NACK| ReturnNACK1[返回 NACK<br/>狀態: 紅色]
    CheckACK1 -->|ACK| Step3[步驟3: 發送第二個<br/>解鎖命令]

    Step3 --> WriteF0_80[寫入 0x80 到<br/>寄存器 0xF0]
    WriteF0_80 --> CheckACK2{檢查 ACK?}
    CheckACK2 -->|NACK| ReturnNACK2[返回 NACK<br/>狀態: 紅色]
    CheckACK2 -->|ACK| Step4[步驟4: 切換到<br/>後門地址]

    Step4 --> TestBackdoor2{測試後門地址<br/>設備響應?}
    TestBackdoor2 -->|成功| ReturnBackdoor2[返回 BackDoor<br/>狀態: 藍色]
    TestBackdoor2 -->|失敗| Step5[步驟5: 回退檢查<br/>一般設備地址]

    Step5 --> TestDevice{測試一般地址<br/>設備響應?}
    TestDevice -->|成功| ReturnGeneral[返回 General<br/>狀態: 綠色]
    TestDevice -->|失敗| ReturnNACK3[返回 NACK<br/>狀態: 紅色]

    ReturnBackdoor1 --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]
    ReturnBackdoor2 --> EnableVerify
    ReturnGeneral --> EnableVerify
    ReturnNACK1 --> EnableVerify
    ReturnNACK2 --> EnableVerify
    ReturnNACK3 --> EnableVerify

    EnableVerify --> End([結束])

    style ReturnBackdoor1 fill:#4A90E2,color:#fff
    style ReturnBackdoor2 fill:#4A90E2,color:#fff
    style ReturnGeneral fill:#50C878,color:#fff
    style ReturnNACK1 fill:#E24A4A,color:#fff
    style ReturnNACK2 fill:#E24A4A,color:#fff
    style ReturnNACK3 fill:#E24A4A,color:#fff
    style Step1 fill:#FFE4B5
    style Step2 fill:#FFE4B5
    style Step3 fill:#FFE4B5
    style Step4 fill:#FFE4B5
    style Step5 fill:#FFE4B5
```

#### G8200 退出後門模式流程

**流程說明**：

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

**退出命令**：
- 寫入 `0x00` 到 `0xF0`（清除後門模式標誌）

**與進入流程的對應**：
- 進入：寫入 0x40 → 0x80
- 退出：寫入 0x00

**偽代碼**：

```
FUNCTION ExitBackDoorMode_G8200():
    // 步驟 1: 檢查是否已在一般模式
    SET I2C_Address = DeviceAddress
    IF TestDevice(DeviceAddress) == SUCCESS:
        RETURN "General" (綠色)
    DELAY 100ms

    // 步驟 2: 驗證設備是否在後門模式
    SET I2C_Address = BackdoorAddress
    IF TestDevice(BackdoorAddress) == FAIL:
        RETURN "NACK" (紅色)
    DELAY 100ms

    // 步驟 3: 發送退出命令
    WRITE 0x00 TO Register 0xF0 (使用後門地址)
    IF Response != ACK:
        RETURN "NACK" (紅色)
    DELAY 100ms

    // 步驟 4: 驗證切換回一般模式
    SET I2C_Address = DeviceAddress
    IF TestDevice(DeviceAddress) == SUCCESS:
        RETURN "General" (綠色)
    ELSE:
        RETURN "NACK" (紅色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:4173-4222`）：

```csharp
case "g8200":
    // 步驟 1: 檢查設備是否已在一般模式
    StaticProperty.I2cAddress = GlobalConstants.g8200DeviceAddress;
    if (await I2C.TestDevice(StaticProperty.I2cAddress, delay: 100))
    {
        BackDoorStatus = "General";
        BackDoorStatusColor = Brushes.Green;
        break;
    }
    await Task.Delay(100); // 等待 I2C 總線穩定

    // 步驟 2: 驗證設備是否在後門模式
    StaticProperty.I2cAddress = GlobalConstants.g8200BackdoorAddress;
    if (!await I2C.TestDevice(StaticProperty.I2cAddress, delay: 50))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        break;
    }
    await Task.Delay(100); // 等待設備準備接收命令

    // 步驟 3: 發送退出後門模式命令
    sendBytes[0] = 0X00; // 寫入 0x00 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        break;
    }
    await Task.Delay(100); // 等待芯片處理退出命令

    // 步驟 4: 驗證設備是否成功切換回一般模式
    StaticProperty.I2cAddress = GlobalConstants.g8200DeviceAddress;
    if (await I2C.TestDevice(StaticProperty.I2cAddress, delay: 100))
    {
        BackDoorStatus = "General";
        BackDoorStatusColor = Brushes.Green;
        break;
    }
    else
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        break;
    }
```

#### G8200 退出流程圖

```mermaid
flowchart TD
    Start([開始 ExitBackDoorModeAsync]) --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> InitBuffer[初始化緩衝區<br/>sendBytes初始化為 0x00]
    InitBuffer --> Step1[步驟1: 設置 I2C 地址為<br/>一般設備地址]

    Step1 --> TestDevice1{測試一般地址<br/>設備響應?}
    TestDevice1 -->|成功| ReturnGeneral1[返回 General<br/>狀態: 綠色]
    TestDevice1 -->|失敗| Delay1[延遲 100ms]

    Delay1 --> Step2[步驟2: 切換到<br/>後門地址]
    Step2 --> TestBackdoor{測試後門地址<br/>設備響應?}
    TestBackdoor -->|失敗| ReturnNACK1[返回 NACK<br/>狀態: 紅色]
    TestBackdoor -->|成功| Delay2[延遲 100ms]

    Delay2 --> Step3[步驟3: 使用後門地址<br/>發送退出命令]
    Step3 --> WriteF0_00[寫入 0x00 到<br/>寄存器 0xF0]
    WriteF0_00 --> CheckACK{檢查 ACK?}
    CheckACK -->|NACK| ReturnNACK2[返回 NACK<br/>狀態: 紅色]
    CheckACK -->|ACK| Delay3[延遲 100ms]

    Delay3 --> Step4[步驟4: 切換到<br/>一般設備地址]
    Step4 --> TestDevice2{測試一般地址<br/>設備響應?}
    TestDevice2 -->|成功| ReturnGeneral2[返回 General<br/>狀態: 綠色]
    TestDevice2 -->|失敗| ReturnNACK3[返回 NACK<br/>狀態: 紅色]

    ReturnGeneral1 --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]
    ReturnGeneral2 --> EnableVerify
    ReturnNACK1 --> EnableVerify
    ReturnNACK2 --> EnableVerify
    ReturnNACK3 --> EnableVerify

    EnableVerify --> End([結束])

    style ReturnGeneral1 fill:#50C878,color:#fff
    style ReturnGeneral2 fill:#50C878,color:#fff
    style ReturnNACK1 fill:#E24A4A,color:#fff
    style ReturnNACK2 fill:#E24A4A,color:#fff
    style ReturnNACK3 fill:#E24A4A,color:#fff
    style Step1 fill:#E6F3FF
    style Step2 fill:#E6F3FF
    style Step3 fill:#E6F3FF
    style Step4 fill:#E6F3FF
```

#### G8200 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **步驟數** | 5 步驟 | 4 步驟 |
| **解鎖/退出命令** | 0x40 → 0x80 | 0x00 |
| **I2C 地址切換** | Device → Backdoor → Device → Backdoor | Device → Backdoor → Device |
| **延遲總計** | 100ms (1次) | 300ms (3次) |
| **驗證次數** | 3 次 (TestDevice) | 3 次 (TestDevice) |
| **可能返回值** | "BackDoor", "General", "NACK" | "General", "NACK" |
| **預檢查** | 檢查是否已在後門模式 | 檢查是否已在一般模式 |
| **成功狀態** | 藍色 (BackDoor) | 綠色 (General) |
| **執行時間** | ~150-300ms | ~100-450ms |
| **複雜度** | 高（多重驗證機制） | 高（前後驗證） |

---

### G8202P 芯片

#### G8202P 進入後門模式流程

**I2C 地址**：
- 固定使用：`GlobalConstants.g8202pDeviceAddress` = **0x48** (寫: 0x90, 讀: 0x91)
- 無地址切換，通過寄存器序列控制模式

**流程說明**：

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

**關鍵寄存器**：
- `0xF0`：後門解鎖控制寄存器

**解鎖序列**：
1. 寫入 `0xAB` 到 `0xF0`
2. 寫入 `0xBA` 到 `0xF0`

**偽代碼**：

```
FUNCTION EnterBackDoorMode_G8202P():
    // 步驟 1: 設置 I2C 地址
    SET I2C_Address = G8202P_DeviceAddress

    // 步驟 2: 發送第一個解鎖命令
    WRITE 0xAB TO Register 0xF0
    IF Response != ACK:
        RETURN "NACK" (紅色)

    // 步驟 3: 發送第二個解鎖命令
    WRITE 0xBA TO Register 0xF0
    IF Response != ACK:
        RETURN "NACK" (紅色)

    // 成功進入後門模式
    RETURN "BackDoor" (藍色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:3967-3996`）：

```csharp
case "g8202p":
    // 步驟 1: 設置 I2C 地址為 G8202P 設備地址
    StaticProperty.I2cAddress = GlobalConstants.g8202pDeviceAddress;

    // 步驟 2: 發送第一個解鎖命令
    sendBytes[0] = 0XAB; // 寫入 0xAB 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202P BackDoor Mode Failed at Step 1");
        break;
    }

    // 步驟 3: 發送第二個解鎖命令
    sendBytes[0] = 0XBA; // 寫入 0xBA 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202P BackDoor Mode Failed at Step 2");
        break;
    }

    // 步驟 4: 成功進入後門模式
    BackDoorStatus = "BackDoor";
    BackDoorStatusColor = Brushes.Blue;
    LogHelper.Success("Enter G8202P BackDoor Mode Success");
    break;
```

#### G8202P 進入流程圖

```mermaid
flowchart TD
    Start([開始 EnterBackDoorModeAsync]) --> Init[初始化緩衝區<br/>sendBytes, getBytes]
    Init --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> Step1[步驟1: 設置 I2C 地址<br/>G8202P Device Address]

    Step1 --> Step2[步驟2: 發送第一個<br/>解鎖命令]
    Step2 --> WriteF0_AB[寫入 0xAB 到<br/>寄存器 0xF0]
    WriteF0_AB --> CheckACK1{檢查 ACK?}

    CheckACK1 -->|NACK| ReturnNACK1[返回 NACK<br/>狀態: 紅色]
    CheckACK1 -->|ACK| Step3[步驟3: 發送第二個<br/>解鎖命令]

    Step3 --> WriteF0_BA[寫入 0xBA 到<br/>寄存器 0xF0]
    WriteF0_BA --> CheckACK2{檢查 ACK?}

    CheckACK2 -->|NACK| ReturnNACK2[返回 NACK<br/>狀態: 紅色]
    CheckACK2 -->|ACK| ReturnBackdoor[返回 BackDoor<br/>狀態: 藍色]

    ReturnBackdoor --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]
    ReturnNACK1 --> EnableVerify
    ReturnNACK2 --> EnableVerify

    EnableVerify --> End([結束])

    style ReturnBackdoor fill:#4A90E2,color:#fff
    style ReturnNACK1 fill:#E24A4A,color:#fff
    style ReturnNACK2 fill:#E24A4A,color:#fff
    style Step1 fill:#FFE4B5
    style Step2 fill:#FFE4B5
    style Step3 fill:#FFE4B5
```

#### G8202P 退出後門模式流程

**流程說明**：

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

**退出命令**：
- 寫入 `0x00` 到 `0xF0`

**與進入流程的對應**：
- 進入：寫入 0xAB → 0xBA
- 退出：寫入 0x00

**特點**：
- **最簡單的退出流程**：只需單次寫入命令
- 不需要驗證步驟
- 不涉及 I2C 地址切換

**偽代碼**：

```
FUNCTION ExitBackDoorMode_G8202P():
    // 步驟 1: 設置 I2C 地址
    SET I2C_Address = G8202P_DeviceAddress

    // 步驟 2: 發送退出命令
    WRITE 0x00 TO Register 0xF0
    IF Response != ACK:
        RETURN "NACK" (紅色)

    // 步驟 3: 成功退出後門模式
    RETURN "General" (綠色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:4225-4243`）：

```csharp
case "g8202p":
    // 步驟 1: 設置 I2C 地址為 G8202P 設備地址
    StaticProperty.I2cAddress = GlobalConstants.g8202pDeviceAddress;

    // 步驟 2: 發送退出後門模式命令
    sendBytes[0] = 0X00; // 寫入 0x00 到寄存器 0xF0
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0XF0, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        break;
    }

    // 步驟 3: 退出命令成功，設備已回到一般模式
    BackDoorStatus = "General";
    BackDoorStatusColor = Brushes.Green;
    break;
```

#### G8202P 退出流程圖

```mermaid
flowchart TD
    Start([開始 ExitBackDoorModeAsync]) --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> InitBuffer[初始化緩衝區<br/>sendBytes初始化為 0x00]
    InitBuffer --> Step1[步驟1: 設置 I2C 地址<br/>G8202P Device Address]

    Step1 --> Step2[步驟2: 發送退出命令]
    Step2 --> WriteF0_00[寫入 0x00 到<br/>寄存器 0xF0]
    WriteF0_00 --> CheckACK{檢查 ACK?}

    CheckACK -->|NACK| ReturnNACK[返回 NACK<br/>狀態: 紅色]
    CheckACK -->|ACK| Step3[步驟3: 設置狀態]

    Step3 --> ReturnGeneral[返回 General<br/>狀態: 綠色]

    ReturnGeneral --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]
    ReturnNACK --> EnableVerify

    EnableVerify --> End([結束])

    style ReturnGeneral fill:#50C878,color:#fff
    style ReturnNACK fill:#E24A4A,color:#fff
    style Step1 fill:#E6F3FF
    style Step2 fill:#E6F3FF
    style Step3 fill:#E6F3FF
```

#### G8202P 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **步驟數** | 3 步驟 | 3 步驟 |
| **解鎖/退出命令** | 0xAB → 0xBA | 0x00 |
| **I2C 地址** | 固定 (Device) | 固定 (Device) |
| **延遲總計** | 100ms (I2C Send) | 50ms (I2C Send) |
| **驗證次數** | 0 次 | 0 次 |
| **可能返回值** | "BackDoor", "NACK" | "General", "NACK" |
| **預檢查** | 無 | 無 |
| **成功狀態** | 藍色 (BackDoor) | 綠色 (General) |
| **執行時間** | ~100ms | ~50ms |
| **複雜度** | **最簡單的進入流程** | **最簡單的退出流程** |
| **特點** | 直接發送解鎖序列 | 單次寫入即可退出 |

---

### G8202L 芯片

#### G8202L 進入後門模式流程

**I2C 地址**：
- 固定使用：`GlobalConstants.g8202lDeviceAddress` = **0x72** (寫: 0xE4, 讀: 0xE5)

**特殊要求**：
- 需要啟用 **HV (高壓) 模式** 才能訪問後門寄存器
- 使用 GPIO `HV_SEL_Pin` 控制電壓模式
  - `true`：HV 模式（高壓）
  - `false`：5V 模式（正常）

**流程說明**：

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

**關鍵寄存器**：
- `0x80`：解鎖序列寄存器 1（寫入 0x0A）
- `0x81`：解鎖序列寄存器 2（寫入 0xCE）
- `0x83`：後門驗證寄存器（測試讀寫功能）

**解鎖序列**：
1. 啟用 HV 模式
2. 寫入 `0x0A` 到 `0x80`
3. 寫入 `0xCE` 到 `0x81`
4. 驗證 `0x83` 寄存器的讀寫功能

**重要**：G8202L 使用 `goto` 語句 (`END_G8202L_SET_BACKDOOR`) 確保無論成功或失敗都會執行 GPIO 清理操作。

**偽代碼**：

```
FUNCTION EnterBackDoorMode_G8202L():
    // 步驟 1: 檢查 GPIO
    IF HV_SEL_Pin == null:
        LOG Error "GPIO SET HV is null"
        RETURN

    // 步驟 2: 啟用 HV 模式
    SET HV_SEL_Pin = true (高壓模式)

    // 步驟 3: 發送解鎖序列
    SET I2C_Address = G8202L_DeviceAddress
    WRITE [0x0A, 0xCE] TO Register 0x80 (2 bytes)
    IF Response != ACK:
        GOTO CLEANUP

    // 步驟 4a: 讀取寄存器 0x83 原始值
    READ Register 0x83
    IF Response != ACK:
        GOTO CLEANUP

    // 步驟 4b: 寫入測試值
    WRITE 0xFF TO Register 0x83
    IF Response != ACK:
        GOTO CLEANUP

    // 步驟 4c: 讀回並驗證
    READ Register 0x83
    IF Response != ACK OR Value != 0xFF:
        GOTO CLEANUP

    // 步驟 5: 成功進入後門模式
    RETURN "BackDoor" (藍色)

CLEANUP:
    SET HV_SEL_Pin = false (5V 模式)
    RETURN "NACK" (紅色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:4000-4085`）：

```csharp
case "g8202l":
    // 步驟 1: 檢查 GPIO HV_SEL_Pin 是否可用
    if (GpioViewModel.HV_SEL_Pin == null)
    {
        LogHelper.Error("GPIO SET HV is null");
        break;
    }

    // 步驟 2: 啟用 HV (高壓) 模式
    await GpioViewModel.HV_SEL_Pin.WriteAsync(true);

    // 步驟 3: 設置 I2C 地址並發送解鎖序列
    StaticProperty.I2cAddress = GlobalConstants.g8202lDeviceAddress;
    sendBytes[0] = 0X0A; // 寫入 0x0A 到寄存器 0x80
    sendBytes[1] = 0XCE; // 寫入 0xCE 到寄存器 0x81
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0X80, 2, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202L BackDoor Mode Failed at Step 1");
        goto END_G8202L_SET_BACKDOOR;
    }

    // 步驟 4a: 讀取寄存器 0x83 的原始值
    (getBytes, result) = await I2C.Get((byte)(StaticProperty.I2cAddress << 1), 0x83, 1, delay:10);
    if (getBytes == null)
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202L BackDoor Mode Failed at Step 2");
        goto END_G8202L_SET_BACKDOOR;
    }

    // 步驟 4b: 寫入測試值 0xFF 到寄存器 0x83
    sendBytes[0] = 0XFF;
    result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0X83, 1, sendBytes, addr16b: false, delay: 50);
    if ((result == null) || (result != "ACK"))
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202L BackDoor Mode Failed at Step 3");
        goto END_G8202L_SET_BACKDOOR;
    }

    // 步驟 4c: 讀回寄存器 0x83 並驗證值是否為 0xFF
    (getBytes, result) = await I2C.Get((byte)(StaticProperty.I2cAddress << 1), 0x83, 1, delay: 10);
    if (getBytes == null)
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202L BackDoor Mode Failed at Step 4");
        goto END_G8202L_SET_BACKDOOR;
    }

    // 步驟 4d: 檢查讀回的值是否匹配
    if (getBytes[0] != 0xFF)
    {
        BackDoorStatus = "NACK";
        BackDoorStatusColor = Brushes.Red;
        LogHelper.Error("Enter G8202L BackDoor Mode Failed when verifying register 0x83 value");
        goto END_G8202L_SET_BACKDOOR;
    }

    // 步驟 5: 所有驗證通過，成功進入後門模式
    BackDoorStatus = "BackDoor";
    BackDoorStatusColor = Brushes.Blue;
    LogHelper.Success("Enter G8202L BackDoor Mode Success");
    break;

// G8202L 清理代碼
END_G8202L_SET_BACKDOOR:
    if (GpioViewModel.HV_SEL_Pin != null)
    {
        await GpioViewModel.HV_SEL_Pin.WriteAsync(false); // 恢復到 5V 模式
    }
    break;
```

#### G8202L 進入流程圖

```mermaid
flowchart TD
    Start([開始 EnterBackDoorModeAsync]) --> Init[初始化緩衝區<br/>sendBytes, getBytes]
    Init --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> Step1[步驟1: 檢查 GPIO]

    Step1 --> CheckGPIO{HV_SEL_Pin<br/>是否為 null?}
    CheckGPIO -->|是| LogError[記錄錯誤並退出]
    CheckGPIO -->|否| Step2[步驟2: 啟用 HV 模式]

    Step2 --> SetHV[設置 HV_SEL_Pin = true<br/>高壓模式]
    SetHV --> Step3[步驟3: 發送解鎖序列]

    Step3 --> Write80[寫入 0x0A 到<br/>寄存器 0x80]
    Write80 --> Write81[寫入 0xCE 到<br/>寄存器 0x81]
    Write81 --> CheckACK1{檢查 ACK?}

    CheckACK1 -->|NACK| Cleanup1[跳轉到清理代碼]
    CheckACK1 -->|ACK| Step4[步驟4: 驗證後門<br/>寄存器讀寫功能]

    Step4 --> Step4a[步驟4a: 讀取原始值]
    Step4a --> Read83_1[讀取寄存器 0x83]
    Read83_1 --> CheckACK2{檢查 ACK?}

    CheckACK2 -->|NACK| Cleanup2[跳轉到清理代碼]
    CheckACK2 -->|ACK| Step4b[步驟4b: 寫入測試值]

    Step4b --> Write83[寫入 0xFF 到<br/>寄存器 0x83]
    Write83 --> CheckACK3{檢查 ACK?}

    CheckACK3 -->|NACK| Cleanup3[跳轉到清理代碼]
    CheckACK3 -->|ACK| Step4c[步驟4c: 讀回並驗證]

    Step4c --> Read83_2[讀取寄存器 0x83]
    Read83_2 --> CheckACK4{檢查 ACK?}
    CheckACK4 -->|NACK| Cleanup4[跳轉到清理代碼]
    CheckACK4 -->|ACK| VerifyValue{驗證值<br/>是否為 0xFF?}

    VerifyValue -->|不匹配| Cleanup5[跳轉到清理代碼]
    VerifyValue -->|匹配| Step5[步驟5: 成功進入<br/>後門模式]

    Step5 --> ReturnBackdoor[返回 BackDoor<br/>狀態: 藍色]

    Cleanup1 --> CleanupLabel[END_G8202L_SET_BACKDOOR]
    Cleanup2 --> CleanupLabel
    Cleanup3 --> CleanupLabel
    Cleanup4 --> CleanupLabel
    Cleanup5 --> CleanupLabel

    CleanupLabel --> RestoreHV[恢復 HV_SEL_Pin = false<br/>5V 模式]
    RestoreHV --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]

    ReturnBackdoor --> EnableVerify
    LogError --> EnableVerify

    EnableVerify --> End([結束])

    style ReturnBackdoor fill:#4A90E2,color:#fff
    style CleanupLabel fill:#FFA500,color:#fff
    style RestoreHV fill:#FF6347,color:#fff
    style Step1 fill:#FFE4B5
    style Step2 fill:#FFE4B5
    style Step3 fill:#FFE4B5
    style Step4 fill:#FFE4B5
    style Step4a fill:#FFDAB9
    style Step4b fill:#FFDAB9
    style Step4c fill:#FFDAB9
    style Step5 fill:#FFE4B5
```

#### G8202L 退出後門模式流程

**特殊要求**：
- 通過關閉 **HV (高壓) 模式** 來退出後門模式
- 使用 GPIO `HV_SEL_Pin` 控制電壓模式

**流程說明**：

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

**退出命令**：
- 寫入 `0x00` 到 `0x80`（可選，清除解鎖序列）
- 寫入 `0x00` 到 `0x81`（可選，清除解鎖序列）
- **關鍵**：設置 HV_SEL_Pin = false（關閉 HV 模式）

**GPIO 控制**：
- `HV_SEL_Pin = false`：5V 模式（正常模式）
- `HV_SEL_Pin = true`：HV 模式（高壓模式，後門訪問）

**與進入流程的對應**：
- 進入：啟用 HV 模式 + 解鎖序列 + 驗證 0x83
- 退出：解鎖序列 + 關閉 HV 模式

**重要特點**：
- **關閉 HV 模式是退出的關鍵**：硬件級別的控制
- 寫入寄存器序列是可選的（主要為對稱性）
- 即使 GPIO 為 null 也會設置狀態為 "General"
- 不需要驗證步驟，關閉 HV 後自動恢復一般模式

**偽代碼**：

```
FUNCTION ExitBackDoorMode_G8202L():
    // 步驟 1: 檢查 GPIO
    IF HV_SEL_Pin == null:
        LOG Error "GPIO SET HV is null"
        // 即使 GPIO 為 null，也繼續到步驟 3
    ELSE:
        // 步驟 2a: (可選) 發送清除序列
        SET I2C_Address = G8202L_DeviceAddress
        WRITE [0x00, 0x00] TO Register 0x80 (2 bytes, 清除解鎖序列)
        DELAY 1ms

        // 步驟 2b: 關閉 HV 模式（關鍵步驟）
        SET HV_SEL_Pin = false (5V 模式)

    // 步驟 3: 設置狀態為一般模式
    RETURN "General" (綠色)
END FUNCTION
```

**實際代碼片段**（`G8xxxViewModel.cs:4246-4272`）：

```csharp
case "g8202l":
    // 步驟 1: 檢查 GPIO HV_SEL_Pin 是否可用
    if (GpioViewModel.HV_SEL_Pin == null)
    {
        LogHelper.Error("GPIO SET HV is null");
        // 即使 GPIO 為 null，也將狀態設為 General（見步驟 3）
    }
    else
    {
        // 步驟 2a: （可選）發送清除序列到寄存器
        // 注意：這一步並非必需，主要是為了保持與進入流程的對稱性
        StaticProperty.I2cAddress = GlobalConstants.g8202lDeviceAddress;
        sendBytes[0] = 0X00; // 寫入 0x00 到寄存器 0x80（清除）
        sendBytes[1] = 0X00; // 寫入 0x00 到寄存器 0x81（清除）
        result = await I2C.Send((byte)(StaticProperty.I2cAddress << 1), 0X80, 2, sendBytes, addr16b: false, delay: 50);
        await Task.Delay(1); // 短暫延遲等待命令處理

        // 步驟 2b: 關閉 HV (高壓) 模式，自動退出後門模式
        // 這是 G8202L 退出後門模式的關鍵步驟
        await GpioViewModel.HV_SEL_Pin.WriteAsync(false); // false = 5V 模式（正常模式）
    }

    // 步驟 3: 設置狀態為一般模式
    // G8202L 關閉 HV 模式後自動回到一般模式，不需要額外驗證
    BackDoorStatus = "General";
    BackDoorStatusColor = Brushes.Green; // 綠色表示一般模式
    break;
```

#### G8202L 退出流程圖

```mermaid
flowchart TD
    Start([開始 ExitBackDoorModeAsync]) --> DisableVerify[禁用寄存器驗證<br/>IsVerifyRegister = false]
    DisableVerify --> InitBuffer[初始化緩衝區<br/>sendBytes初始化為 0x00]
    InitBuffer --> Step1[步驟1: 檢查 GPIO]

    Step1 --> CheckGPIO{HV_SEL_Pin<br/>是否為 null?}
    CheckGPIO -->|是| LogError[記錄錯誤]
    CheckGPIO -->|否| Step2a[步驟2a: 可選<br/>發送寄存器序列]

    Step2a --> Write80[寫入 0x0A 到<br/>寄存器 0x80]
    Write80 --> Write81[寫入 0xCE 到<br/>寄存器 0x81]
    Write81 --> Delay[延遲 1ms]

    Delay --> Step2b[步驟2b: 關閉 HV 模式<br/>關鍵步驟]
    Step2b --> RestoreHV[設置 HV_SEL_Pin = false<br/>5V 模式]

    LogError --> Step3[步驟3: 設置狀態]
    RestoreHV --> Step3

    Step3 --> ReturnGeneral[返回 General<br/>狀態: 綠色]

    ReturnGeneral --> EnableVerify[恢復寄存器驗證<br/>IsVerifyRegister = true]

    EnableVerify --> End([結束])

    style ReturnGeneral fill:#50C878,color:#fff
    style RestoreHV fill:#50C878,color:#fff,stroke:#2E8B57,stroke-width:3px
    style Step1 fill:#E6F3FF
    style Step2a fill:#E6F3FF
    style Step2b fill:#90EE90
    style Step3 fill:#E6F3FF
    style LogError fill:#FFD700,color:#000
```

#### G8202L 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **步驟數** | 5 步驟 + 清理 | 3 步驟 |
| **解鎖序列** | 0x0A, 0xCE | 0x00, 0x00 (可選，清除) |
| **I2C 地址** | 固定 (Device) | 固定 (Device) |
| **GPIO 控制** | HV_SEL_Pin = true (HV ON) | HV_SEL_Pin = false (HV OFF) |
| **驗證步驟** | 驗證 0x83 讀寫功能 | 無驗證 |
| **延遲總計** | 0ms (I2C Send 內建) | 1ms + I2C Send |
| **可能返回值** | "BackDoor" 或錯誤 | "General" (總是成功) |
| **錯誤處理** | goto 清理代碼 | 容錯設計 |
| **成功狀態** | 藍色 (BackDoor) | 綠色 (General) |
| **執行時間** | ~150ms | ~51ms |
| **核心機制** | HV 模式 + 解鎖序列 + 驗證 | **關閉 HV 模式（硬件級）** |
| **特點** | 嚴格驗證讀寫功能 | 即使 GPIO null 也設置為 General |

---

## UI 狀態指示器

兩個方法會更新以下 UI 屬性來指示當前狀態：

| 屬性 | 值 | 顏色 | 說明 |
|------|-----|------|------|
| `BackDoorStatus` | `"BackDoor"` | 藍色 (Blue) | 成功進入後門模式（僅 Enter 方法返回） |
| `BackDoorStatus` | `"General"` | 綠色 (Green) | 設備在一般模式 |
| `BackDoorStatus` | `"NACK"` | 紅色 (Red) | I2C 通信失敗或操作失敗 |

**對應的顏色屬性**：`BackDoorStatusColor`

**狀態轉換流程**：

```
一般模式 (General)
    ↓ EnterBackDoorModeAsync() 成功
後門模式 (BackDoor)
    ↓ ExitBackDoorModeAsync() 成功
一般模式 (General)
```

**錯誤狀態**：
- 任何步驟的 I2C 通信失敗都會返回 `"NACK"`（紅色）
- 需要重新執行對應的方法來恢復狀態

---

## 使用範例

### 基本使用

#### 進入後門模式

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

#### 退出後門模式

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
    // 例如：讀寫隱藏寄存器
    // await I2C.Send(0x80, new byte[] { 0x0A });
    // var result = await I2C.Get(0x83, 1);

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
int successCount = 0;
int failCount = 0;

for (int i = 0; i < 10; i++)
{
    // 進入
    string enterStatus = await EnterBackDoorModeAsync();
    LogHelper.Information($"[{i+1}/10] 進入: {enterStatus}");

    if (enterStatus == "BackDoor")
    {
        await Task.Delay(100); // 延遲

        // 退出
        string exitStatus = await ExitBackDoorModeAsync();
        LogHelper.Information($"[{i+1}/10] 退出: {exitStatus}");

        if (exitStatus == "General")
        {
            successCount++;
        }
        else
        {
            failCount++;
        }
    }
    else
    {
        failCount++;
    }

    await Task.Delay(100); // 延遲
}

LogHelper.Information($"測試完成 - 成功: {successCount}, 失敗: {failCount}");
```

---

## 重要事項與注意點

### 1. 寄存器驗證控制

**執行期間**：
- 禁用寄存器驗證 (`IsVerifyRegister = false`)
- 避免在後門模式切換過程中觸發額外的讀取驗證
- 減少 I2C 總線流量

**完成後**：
- 恢復寄存器驗證 (`IsVerifyRegister = true`)

### 2. I2C 通信延遲

**G8200**：
- 地址切換後延遲 100ms（3次）
- TestDevice 延遲 50-100ms
- 步驟間延遲確保芯片有足夠時間處理

**G8202P**：
- I2C Send 延遲 50ms
- 最短的延遲時間（最簡單的流程）

**G8202L**：
- I2C Send 延遲 50ms
- 額外的 1ms 處理延遲
- HV 模式切換無額外延遲

### 3. 錯誤處理策略

**G8200**：
- 多重驗證機制（前後都檢查設備狀態）
- 任何步驟失敗都返回 "NACK"
- 使用 `break` 語句退出 switch

**G8202P**：
- 簡單的單步驗證
- 只在 I2C 通信失敗時返回 "NACK"
- 使用 `break` 語句退出 switch

**G8202L**：
- 容錯設計：即使 GPIO 為 null 也設置為 "General"（僅退出時）
- 使用 `goto END_G8202L_SET_BACKDOOR` 確保清理代碼執行
- 無論成功或失敗，都會恢復 HV_SEL_Pin 狀態

### 4. 與進入流程的對稱性

| 芯片型號 | 進入命令 | 退出命令 | 地址切換 | 驗證 |
|---------|---------|---------|---------|------|
| G8200 | 0x40, 0x80 | 0x00 | ✅ 是 | ✅ 前後驗證 |
| G8202P | 0xAB, 0xBA | 0x00 | ❌ 否 | ❌ 無 |
| G8202L | HV ON + 序列 | 序列 + HV OFF | ❌ 否 | ✅ 進入時驗證 |

### 5. GPIO 控制（僅 G8202L）

**進入時**：
- 必須啟用 HV 模式才能訪問後門寄存器
- 操作完成後必須恢復到 5V 模式（使用 goto 確保執行）

**退出時**：
- 關閉 HV 模式是退出的核心機制，寄存器序列是輔助性的
- 即使 GPIO 為 null 也會設置狀態為 "General"

### 6. 設備測試

- 使用 `I2C.TestDevice()` 驗證設備是否響應
- 使用 `I2C.Send()` 和 `I2C.Get()` 進行寄存器讀寫
- 所有 I2C 操作都是非同步的

---

## 調試與故障排除

### 常見問題

| 問題 | 可能原因 | 解決方案 |
|------|---------|---------|
| **G8200 返回 "NACK"** | I2C 通信失敗 | 檢查 I2C 連接、地址設定、上拉電阻 |
| **G8200 停留在後門模式** | 退出命令未成功 | 檢查延遲時間、I2C Send 是否返回 ACK |
| **G8200 卡在 "General"** | 解鎖序列未正確執行 | 檢查延遲時間、I2C Send 是否成功 |
| **G8202P 進入失敗** | I2C 寫入失敗 | 檢查設備地址、寄存器訪問權限 |
| **G8202P 退出失敗** | I2C 寫入失敗 | 檢查設備地址、寄存器訪問權限 |
| **G8202L HV_SEL_Pin null** | GPIO 未初始化 | 檢查 GpioViewModel 初始化 |
| **G8202L 驗證失敗** | 寄存器 0x83 讀寫異常 | 確認 HV 模式已啟用、檢查電源 |
| **G8202L 仍在後門模式** | HV 未關閉 | 驗證 GPIO 控制是否正常 |

### 調試步驟

#### 1. 檢查當前模式

```csharp
// G8200: 測試兩個地址
bool atDevice = await I2C.TestDevice(GlobalConstants.g8200DeviceAddress);
bool atBackdoor = await I2C.TestDevice(GlobalConstants.g8200BackdoorAddress);

LogHelper.Information($"Device Address: {atDevice}");
LogHelper.Information($"Backdoor Address: {atBackdoor}");

// G8202P / G8202L: 測試設備地址
bool atDevice = await I2C.TestDevice(GlobalConstants.g8202pDeviceAddress);
LogHelper.Information($"Device Address: {atDevice}");
```

#### 2. 監控狀態變化

```csharp
// 進入前
LogHelper.Information($"進入前狀態: {BackDoorStatus}");
string enterResult = await EnterBackDoorModeAsync();
LogHelper.Information($"進入後狀態: {enterResult}");

// 退出前
LogHelper.Information($"退出前狀態: {BackDoorStatus}");
string exitResult = await ExitBackDoorModeAsync();
LogHelper.Information($"退出後狀態: {exitResult}");
```

#### 3. 驗證 GPIO 狀態（G8202L）

```csharp
if (GpioViewModel.HV_SEL_Pin != null)
{
    bool hvState = await GpioViewModel.HV_SEL_Pin.ReadAsync();
    LogHelper.Information($"HV_SEL_Pin 狀態: {hvState}");
    // false = 5V 模式（一般模式）
    // true = HV 模式（後門模式）
}
else
{
    LogHelper.Warning("HV_SEL_Pin 未初始化");
}
```

#### 4. 啟用詳細日誌

```csharp
// 啟用後門模式標誌（如果有）
StaticProperty.IsBackDoorMode = true;

// 觀察關鍵步驟
LogHelper.Information($"I2C Address: 0x{StaticProperty.I2cAddress:X2}");
LogHelper.Information($"BackDoorStatus: {BackDoorStatus}");
```

### 故障排除流程圖

```
退出/進入失敗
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
  ↓
檢查電源和硬件連接
```

---

## 性能與時序分析

### 執行時間估算

#### EnterBackDoorModeAsync()

| 芯片型號 | 最佳情況 | 最壞情況 | 平均時間 | 備註 |
|---------|---------|---------|---------|------|
| **G8200** | ~100ms（已在後門模式） | ~400ms（完整進入流程） | ~250ms | 包含 3 次 TestDevice |
| **G8202P** | ~100ms | ~100ms | ~100ms | 最快的進入流程 |
| **G8202L** | ~150ms | ~150ms | ~150ms | 包含 HV 控制和驗證 |

**G8200 時序分解（最壞情況）**：
- 步驟 1：TestDevice (100ms) + Delay (100ms) = 200ms
- 步驟 2：Send (50ms) = 50ms
- 步驟 3：Send (50ms) = 50ms
- 步驟 4：TestDevice (50ms) = 50ms
- 步驟 5：TestDevice (100ms) = 100ms
- **總計**：~450ms（包含內部處理時間）

#### ExitBackDoorModeAsync()

| 芯片型號 | 最佳情況 | 最壞情況 | 平均時間 | 備註 |
|---------|---------|---------|---------|------|
| **G8200** | ~100ms（已在一般模式） | ~450ms（完整退出流程） | ~250ms | 包含 3 次延遲 |
| **G8202P** | ~50ms | ~50ms | ~50ms | 最快的退出流程 |
| **G8202L** | ~51ms | ~51ms | ~51ms | 包含 1ms 延遲 + I2C |

**G8200 時序分解（最壞情況）**：
- 步驟 1：TestDevice (100ms) + Delay (100ms) = 200ms
- 步驟 2：TestDevice (50ms) + Delay (100ms) = 150ms
- 步驟 3：Send (50ms) + Delay (100ms) = 150ms
- 步驟 4：TestDevice (100ms) = 100ms
- **總計**：~600ms（包含內部處理時間）

### 延遲時間對比

| 芯片型號 | 進入延遲 | 退出延遲 | 說明 |
|---------|---------|---------|------|
| **G8200** | 100ms (1次) | 300ms (3次) | 退出需要更多延遲確保狀態切換 |
| **G8202P** | 100ms (I2C Send) | 50ms (I2C Send) | 內建於 I2C 通信中 |
| **G8202L** | 0ms (I2C Send 內建) | 1ms + I2C Send | 額外的處理延遲 |

### 進入 vs 退出性能對比

| 特性 | EnterBackDoorModeAsync | ExitBackDoorModeAsync |
|------|----------------------|----------------------|
| **G8200 步驟數** | 5 | 4 |
| **G8202P 步驟數** | 3 | 3 |
| **G8202L 步驟數** | 5 + 清理 | 3 |
| **驗證複雜度** | 高（進入需多重驗證） | 中（退出相對簡單） |
| **執行時間** | 較長 | 較短（G8202P/L）或較長（G8200） |
| **錯誤處理** | 嚴格（進入失敗即退出） | 寬鬆（G8202L 容錯） |

---

## 安全注意事項

### 1. 後門模式風險

- **安全性**：後門模式允許訪問隱藏寄存器，可能影響芯片安全性
- **建議**：在生產環境中禁用或限制後門模式訪問
- **訪問控制**：考慮添加密碼保護或權限驗證

### 2. HV 模式（G8202L）

- **風險**：長時間處於 HV 模式可能損壞芯片
- **建議**：務必及時退出後門模式，恢復到 5V 模式
- **監控**：添加超時機制，防止 HV 模式長時間啟用

### 3. 循環測試

- **風險**：頻繁的進入/退出可能導致芯片過熱
- **建議**：添加適當的延遲（建議至少 100ms）
- **限制**：限制測試次數，避免連續長時間測試

### 4. 錯誤恢復

- **NACK 狀態**：如果返回 "NACK"，建議重新執行方法或重置設備
- **狀態確認**：操作前後都應確認設備狀態
- **日誌記錄**：記錄所有後門模式操作，便於追蹤問題

### 5. GPIO 控制（G8202L）

- **初始化檢查**：確保 `HV_SEL_Pin` 已正確初始化
- **狀態恢復**：使用 `goto` 確保 GPIO 狀態一定會恢復
- **電源管理**：HV 模式可能消耗更多電力，注意電源供應

---

## 版本歷史

| 日期 | 版本 | 變更內容 |
|------|------|---------|
| 2026-01-20 | v2.0 | 合併進入和退出文檔，新增 Mermaid 流程圖和對比表 |
| 2025-12-16 | v1.0 | 添加完整的 XML 文檔註釋和內聯註釋（原始版本） |

---

## 相關文檔

### 專案文檔
- `CLAUDE.md` - 專案整體架構文檔
- `README.md` - 專案說明文件
- `PROJECT_STATUS.md` - 專案狀態和進度

### 技術文檔
- `GlobalConstants.cs` - I2C 地址常量定義
- `I2C.cs` - I2C 通信協議實現
- `GpioViewModel.cs` - GPIO 控制實現

### 相關方法
- `BackDoorLoopTestAsync(int delay)` - 後門模式進入/退出循環測試
  - 功能：測試後門模式切換的穩定性和可靠性
  - 位置：同一文件 `G8xxxViewModel.cs`

---

**文件創建日期**：2026-01-20
**原始程式碼位置**：`G8xxxViewModel.cs:3818-4272`
**註釋語言**：繁體中文
**文檔維護者**：開發團隊
