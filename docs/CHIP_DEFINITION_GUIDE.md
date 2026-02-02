# Chip Definition Guide

Complete guide for creating and maintaining chip definition JSON files.

## 目錄

- [概述](#概述)
- [JSON 架構](#json-架構)
- [欄位說明](#欄位說明)
- [常見模式](#常見模式)
- [最佳實務](#最佳實務)
- [驗證工具](#驗證工具)

---

## 概述

晶片定義檔案使用 JSON 格式描述微控制器的暫存器結構，支援嵌入式資源和檔案系統覆蓋。

### 嵌入式資源優先級

**載入順序**：檔案系統 → 嵌入式資源

```
開發環境：
bin/Debug/net9.0-windows/chips/MyChip.json  ← 優先載入（測試用）
    ↓ 不存在時
專案嵌入式資源: chips/MyChip.json          ← 備用載入

生產環境：
MyApp.exe（內含嵌入式 JSON）
MyApp_Data/chips/MyChip.json               ← 使用者覆蓋（可選）
```

### 新增晶片定義

1. **開發階段**：
   - 將 JSON 放在 `chips/` 資料夾
   - 在 `.csproj` 中加入：`<EmbeddedResource Include="chips\YourChip.json" />`
   - 建置後會嵌入執行檔

2. **測試階段**：
   - **選項 1**：放在 `bin/Debug/net9.0-windows/chips/`（覆蓋嵌入式）
   - **選項 2**：重新建置更新嵌入式資源

3. **生產階段**：
   - 使用者可在執行檔旁的 `chips/` 資料夾放置自訂 JSON
   - 優先於嵌入式資源

**參考**：`Helpers/EmbeddedResourceHelper.cs`

---

## JSON 架構

### 最小可用範例

```json
{
  "devices": [
    {
      "name": "M8322 Series",
      "chips": [
        {
          "name": "M8322CA",
          "hardwareVersion": "1.0",
          "addressSize": 8,
          "valueSize": 8,
          "peripherals": [
            {
              "name": "Control Registers",
              "baseAddress": 0,
              "tag": "",
              "registers": [
                {
                  "name": "CTRL_REG",
                  "addressOffset": 0,
                  "defaultValue": 0,
                  "access": "RW",
                  "description": "主控制暫存器",
                  "fields": [
                    {
                      "name": "ENABLE",
                      "bitOffset": 0,
                      "bitWidth": 1,
                      "description": "啟用位元"
                    },
                    {
                      "name": "MODE",
                      "bitOffset": 1,
                      "bitWidth": 2,
                      "options": [
                        {"value": 0, "label": "Mode 0"},
                        {"value": 1, "label": "Mode 1"},
                        {"value": 2, "label": "Mode 2"}
                      ]
                    }
                  ]
                }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

### 層級結構

```
devices[]                    ← 設備系列陣列
  └─ chips[]                ← 晶片變體陣列
      ├─ addressSize        ← 位址顯示寬度 (8/16/32)
      ├─ valueSize          ← 數值顯示寬度 (8/16/32)
      └─ peripherals[]      ← 周邊模組陣列
          ├─ baseAddress    ← 周邊基礎位址
          ├─ tag            ← 特殊標記（如 "backdoor"）
          └─ registers[]    ← 暫存器陣列
              ├─ addressOffset   ← 暫存器位址偏移
              ├─ access          ← 存取權限 (RW/RO/WO)
              ├─ defaultValue    ← 預設值（用於 Reset）
              └─ fields[]        ← 位元欄位陣列
                  ├─ bitOffset   ← 位元起始位置 (LSB = 0)
                  ├─ bitWidth    ← 位元寬度 (1-32)
                  └─ options[]   ← 下拉選單選項（可選）
```

---

## 欄位說明

### Device Level

| 欄位 | 類型 | 必填 | 說明 |
|------|------|------|------|
| `name` | string | ✅ | 設備系列名稱（如 "M8322 Series"） |
| `chips` | array | ✅ | 該系列的晶片變體陣列 |

### Chip Level

| 欄位 | 類型 | 必填 | 說明 | 範例 |
|------|------|------|------|------|
| `name` | string | ✅ | 晶片完整名稱 | "M8322CA" |
| `hardwareVersion` | string | ✅ | 硬體版本 | "1.0" |
| `addressSize` | int | ✅ | 位址顯示寬度（影響日誌格式） | 8, 16, 32 |
| `valueSize` | int | ✅ | 數值顯示寬度（影響日誌格式） | 8, 16, 32 |
| `peripherals` | array | ✅ | 周邊模組陣列 | [...] |

**addressSize / valueSize 影響**：
- `addressSize: 8` → 日誌顯示 `0x10`（2位十六進位）
- `addressSize: 16` → 日誌顯示 `0x0010`（4位十六進位）
- `addressSize: 32` → 日誌顯示 `0x00000010`（8位十六進位）

### Peripheral Level

| 欄位 | 類型 | 必填 | 說明 | 範例 |
|------|------|------|------|------|
| `name` | string | ✅ | 周邊模組名稱 | "Control Registers" |
| `baseAddress` | uint | ✅ | 周邊基礎位址 | 0, 0x1000 |
| `tag` | string | ❌ | 特殊標記 | "backdoor" |
| `registers` | array | ✅ | 暫存器陣列 | [...] |

**實際位址計算**：`實際位址 = baseAddress + addressOffset`

**特殊 Tag**：
- `"backdoor"` → 僅在 Engineering Mode 顯示
- `""` (空字串) → 所有模式顯示

### Register Level

| 欄位 | 類型 | 必填 | 說明 | 範例 |
|------|------|------|------|------|
| `name` | string | ✅ | 暫存器名稱 | "CTRL_REG" |
| `addressOffset` | uint | ✅ | 相對於 baseAddress 的偏移 | 0, 0x10 |
| `defaultValue` | uint | ✅ | 預設值（Reset 操作使用） | 0, 0x5A |
| `access` | string | ✅ | 存取權限 | "RW", "RO", "WO" |
| `description` | string | ❌ | 暫存器說明 | "主控制暫存器" |
| `fields` | array | ✅ | 位元欄位陣列 | [...] |

**存取權限說明**：
- `"RW"` (Read-Write)：可讀可寫
- `"RO"` (Read-Only)：僅可讀（AutoVerify 跳過）
- `"WO"` (Write-Only)：僅可寫

### Field Level

| 欄位 | 類型 | 必填 | 說明 | 範例 |
|------|------|------|------|------|
| `name` | string | ✅ | 欄位名稱 | "ENABLE" |
| `bitOffset` | int | ✅ | 位元起始位置（LSB = 0） | 0, 7 |
| `bitWidth` | int | ✅ | 位元寬度（1-32） | 1, 8 |
| `description` | string | ❌ | 欄位說明 | "啟用位元" |
| `options` | array | ❌ | 下拉選單選項 | [{value, label}] |

**位元範圍計算**：
- `bitOffset: 2, bitWidth: 3` → 位元 [4:2]
- LSB（最低有效位）= bit 0
- MSB（最高有效位）= bit (bitOffset + bitWidth - 1)

### Option Level (選項欄位專用)

| 欄位 | 類型 | 必填 | 說明 | 範例 |
|------|------|------|------|------|
| `value` | int | ✅ | 數值 | 0, 1, 2 |
| `label` | string | ✅ | 顯示標籤 | "Normal Mode" |

---

## 常見模式

### 1. 位元欄位（單一位元開關）

```json
{
  "name": "ENABLE",
  "bitOffset": 0,
  "bitWidth": 1,
  "description": "啟用位元（1 = 啟用, 0 = 禁用）"
}
```

**UI 呈現**：CheckBox
**數值範圍**：0-1

---

### 2. 數值欄位（多位元數值）

```json
{
  "name": "CLOCK_DIV",
  "bitOffset": 2,
  "bitWidth": 3,
  "description": "時脈分頻係數（0-7）"
}
```

**UI 呈現**：TextBox（十六進位 + 十進位）
**數值範圍**：0-7（3 位元 = 2³ = 8 種狀態）

---

### 3. 選項欄位（下拉選單）

```json
{
  "name": "MODE",
  "bitOffset": 4,
  "bitWidth": 2,
  "options": [
    {"value": 0, "label": "Normal"},
    {"value": 1, "label": "Sleep"},
    {"value": 2, "label": "Standby"},
    {"value": 3, "label": "Reserved"}
  ],
  "description": "操作模式選擇"
}
```

**UI 呈現**：ComboBox（下拉選單）
**數值範圍**：0-3（2 位元 = 2² = 4 種狀態）

**注意**：
- 選項數量應該 ≤ 2^bitWidth
- 如果選項數量 < 2^bitWidth，未列出的值為保留值

---

### 4. 唯讀狀態暫存器

```json
{
  "name": "STATUS_REG",
  "addressOffset": 1,
  "defaultValue": 0,
  "access": "RO",
  "description": "狀態暫存器（唯讀）",
  "fields": [
    {
      "name": "BUSY",
      "bitOffset": 0,
      "bitWidth": 1,
      "description": "忙碌標誌（1 = 忙碌）"
    },
    {
      "name": "ERROR",
      "bitOffset": 1,
      "bitWidth": 1,
      "description": "錯誤標誌（1 = 錯誤）"
    }
  ]
}
```

**特點**：
- `access: "RO"` → UI 顯示為灰色（禁用寫入）
- AutoVerify 跳過驗證
- 可讀取但不可寫入

---

### 5. Backdoor 周邊（僅 Engineering Mode 顯示）

```json
{
  "name": "Security Registers",
  "baseAddress": 255,
  "tag": "backdoor",
  "registers": [
    {
      "name": "KEY_REG",
      "addressOffset": 0,
      "defaultValue": 0,
      "access": "RW",
      "description": "安全金鑰暫存器",
      "fields": [
        {
          "name": "KEY",
          "bitOffset": 0,
          "bitWidth": 32,
          "description": "32-bit 金鑰"
        }
      ]
    }
  ]
}
```

**顯示規則**：
- `tag: "backdoor"` + Operation Mode = Engineering → 顯示
- 其他模式 → 隱藏

**用途**：隱藏敏感暫存器（如安全金鑰、測試暫存器）

---

### 6. 多位元組暫存器（32-bit）

```json
{
  "name": "TIMER_COUNT",
  "addressOffset": 0x10,
  "defaultValue": 0,
  "access": "RW",
  "description": "計時器計數值（32-bit）",
  "fields": [
    {
      "name": "COUNT",
      "bitOffset": 0,
      "bitWidth": 32,
      "description": "32-bit 計數值"
    }
  ]
}
```

**注意**：
- 如果 `valueSize: 8`，需要 4 個連續位址（0x10, 0x11, 0x12, 0x13）
- 建議使用 `valueSize: 32` 匹配暫存器寬度

---

### 7. 保留位元處理

```json
{
  "name": "CONFIG_REG",
  "addressOffset": 0x20,
  "defaultValue": 0,
  "access": "RW",
  "description": "配置暫存器",
  "fields": [
    {
      "name": "ENABLE",
      "bitOffset": 0,
      "bitWidth": 1
    },
    {
      "name": "RESERVED_1_3",
      "bitOffset": 1,
      "bitWidth": 3,
      "description": "保留（必須寫入 0）"
    },
    {
      "name": "MODE",
      "bitOffset": 4,
      "bitWidth": 2
    }
  ]
}
```

**最佳實務**：
- 明確標記保留位元：`RESERVED_<start>_<end>`
- 在 description 中說明限制（如 "必須寫入 0"）
- 考慮在 RegisterModel 中新增 WritableMask 屬性

---

## 最佳實務

### 命名慣例

| 項目 | 慣例 | 範例 | 避免 |
|------|------|------|------|
| **Device** | 系列名稱 | "M8322 Series" | "m8322", "M8322CA" |
| **Chip** | 完整型號 | "M8322CA" | "CA", "8322" |
| **Peripheral** | 功能描述 + Registers | "Control Registers" | "CTRL", "Regs" |
| **Register** | 全大寫 + 底線 | "CTRL_REG", "STATUS_REG" | "ctrlReg", "StatusRegister" |
| **Field** | 全大寫（簡短） | "ENABLE", "MODE" | "EnableBit", "mode" |
| **Reserved** | RESERVED_<start>_<end> | "RESERVED_1_3" | "RES", "RSV", "X" |

### 位址組織

```json
{
  "peripherals": [
    {
      "name": "Control Registers",
      "baseAddress": 0,
      "registers": [
        {"addressOffset": 0x00, "name": "CTRL"},
        {"addressOffset": 0x01, "name": "STATUS"},
        {"addressOffset": 0x02, "name": "CONFIG"}
      ]
    },
    {
      "name": "Data Registers",
      "baseAddress": 0x10,
      "registers": [
        {"addressOffset": 0x00, "name": "DATA_IN"},
        {"addressOffset": 0x01, "name": "DATA_OUT"}
      ]
    }
  ]
}
```

**優點**：
- 清晰的功能分組
- 易於計算實際位址（0x10 + 0x00 = 0x10）
- 支援周邊模組重新映射

### 描述文字

```json
{
  "name": "MOTOR_SPEED",
  "bitOffset": 0,
  "bitWidth": 8,
  "description": "馬達速度控制 (0-255, 單位: RPM/10, 0 = 停止)"
}
```

**包含資訊**：
- 功能說明
- 數值範圍
- 單位和換算
- 特殊值含義

### 選項標籤

```json
{
  "options": [
    {"value": 0, "label": "Normal Mode (default)"},
    {"value": 1, "label": "Low Power Mode"},
    {"value": 2, "label": "Test Mode (engineering only)"}
  ]
}
```

**提示**：
- 標記預設值
- 說明限制（如僅限 Engineering Mode）
- 使用清晰描述而非縮寫

---

## 驗證工具

### 線上 JSON 驗證器

1. **JSONLint**: https://jsonlint.com/
   - 檢查 JSON 語法錯誤
   - 格式化輸出

2. **JSON Schema Validator**: https://www.jsonschemavalidator.net/
   - 驗證結構完整性
   - 檢查必填欄位

### 應用程式內驗證

```csharp
// 在 RegisterViewViewModel 中測試載入
try
{
    var chipInfo = EmbeddedResourceHelper.GetAvailableChips()
        .FirstOrDefault(c => c.Name == "M8322CA");

    if (chipInfo != null)
    {
        var peripherals = JsonParser.ParseJsonFile(chipInfo.JsonFile);
        _logger.Information($"成功載入晶片定義：{peripherals.Count} 個周邊");
    }
}
catch (Exception ex)
{
    _logger.Error(ex, "載入晶片定義失敗");
}
```

**檢查 ConsoleWindow 輸出**：
- 解析錯誤訊息
- 欄位缺失警告
- 數值範圍錯誤

### 常見錯誤

| 錯誤訊息 | 原因 | 解決方案 |
|---------|------|---------|
| `Unexpected token }` | JSON 語法錯誤 | 檢查多餘的逗號、括號不匹配 |
| `Cannot find chip 'XXX'` | 檔名不符 | 確認 JSON 檔名與 chip.name 一致 |
| `Invalid addressOffset` | 負數或超出範圍 | addressOffset 必須 ≥ 0 |
| `bitWidth out of range` | 位元寬度錯誤 | bitWidth 必須 1-32 |
| `bitOffset + bitWidth > 32` | 位元範圍超出 | 檢查位元欄位定義 |

---

## 範例：完整晶片定義

參考現有完整範例：

- **MXXXX.json** (`chips/MXXXX.json`)
  - M8322 系列完整定義
  - 包含多個周邊模組
  - 示範 backdoor 周邊

- **GXXXX.json** (`chips/GXXXX.json`)
  - GXXXX 系列定義
  - 多晶片變體
  - 周邊基礎位址映射

---

## 相關文件

- [CLAUDE.md](../CLAUDE.md) - 主要開發指南
- [REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md](../REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md) - 暫存器系統開發指南
- [EmbeddedResourceHelper.cs](../Helpers/EmbeddedResourceHelper.cs) - 嵌入式資源載入
- [JsonParser.cs](../Helpers/JsonParser.cs) - JSON 解析實作

---

**最後更新**：2026-02-02
**維護者**：開發團隊
