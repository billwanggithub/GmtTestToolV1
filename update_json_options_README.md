# MXXXX.json 選項更新工具使用說明

## 簡介

`update_json_options.py` 是一個自動化工具，用於從舊版 C# 模型檔案 (`MxxxxModel.cs`) 提取選項列表並更新到新版 JSON 格式 (`MXXXX.json`)。

## 功能

- 從 `MxxxxModel.cs` 提取以下類型的選項：
  - **ItemList** → 轉換為 `options` (字串/數字陣列)
  - **ComboBoxList** → 轉換為 `optionsMap` (索引-值映射)
  - **Enumerable.Range** → 轉換為 `optionsFormula` (計算公式)

- 支援兩個晶片的選項提取：
  - M8322CA (行 4201-5177)
  - M8421BA (行 5980-6850)

- 自動處理特殊情況：
  - SpeedProfile 枚舉轉換（SpeedProfile.COO → "COO"）
  - 混合型別列表（字串、整數、浮點數）
  - 多行 ItemList

## 使用方法

### 基本用法

```bash
python update_json_options.py
```

### 執行流程

1. **備份** - 自動建立 `MXXXX.json.backup`
2. **提取** - 從 `MxxxxModel.cs` 解析選項資料
3. **更新** - 將選項添加到 `MXXXX.json`
4. **報告** - 輸出詳細的統計報告

### 輸出範例

```
MXXXX.json 選項更新工具
時間: 2025-12-25 18:05:39
============================================================
開始從 MxxxxModel.cs 提取選項資料...
  M8322CA: 找到 10 個暫存器
  M8421BA: 找到 10 個暫存器
提取完成！共找到 47 個暫存器的選項資料

開始更新 MXXXX.json...
已備份原檔案至: D:\...\MXXXX.json.backup

處理晶片: M8322CA
  [+] 添加 options 到 REG00.OLT Mode
  [+] 添加 optionsMap 到 REG03.Align Current(mA)
  ...

============================================================
統計報告
============================================================
總共處理的 fields:          64
新增 options:               46
新增 optionsMap:            1
新增 optionsFormula:        0
跳過已存在的:               0
無法匹配的:                 0
錯誤數量:                   0
============================================================

[完成] 所有操作完成！
```

## 轉換規則

### 1. options (固定列表)

**C# 程式碼:**
```csharp
ItemList = new() { "Disable", "Enable" }
```

**JSON 輸出:**
```json
"options": ["Disable", "Enable"]
```

### 2. optionsMap (索引映射)

**C# 程式碼:**
```csharp
ComboBoxList = new()
{
    new() { Index = 3, Value = 250 },
    new() { Index = 0, Value = 400 },
    new() { Index = 1, Value = 700 },
    new() { Index = 2, Value = 1000 }
}
```

**JSON 輸出:**
```json
"optionsMap": [
    {"index": 3, "value": 250},
    {"index": 0, "value": 400},
    {"index": 1, "value": 700},
    {"index": 2, "value": 1000}
]
```

### 3. optionsFormula (計算公式)

**C# 程式碼:**
```csharp
ItemList = Enumerable.Range(0, 64)
    .Select(i => $"{i * 0.782:F3}")
    .Cast<object?>()
    .ToList()
```

**JSON 輸出:**
```json
"optionsFormula": {
    "start": 0,
    "count": 64,
    "step": 0.782,
    "offset": 0,
    "format": "F3"
}
```

## 特殊處理

### SpeedProfile 枚舉

**C# 程式碼:**
```csharp
ItemList = new()
{
    SpeedProfile.COO,
    SpeedProfile.CCO,
    SpeedProfile.OOO,
    SpeedProfile.COP
}
```

**轉換結果:**
```json
"options": ["COO", "CCO", "OOO", "COP"]
```

### 混合型別

**C# 程式碼:**
```csharp
ItemList = new() { "0.5", "1", "2", "3", "4", "6", "8", "10" }
```

**轉換結果:**
```json
"options": ["0.5", "1", "2", "3", "4", "6", "8", "10"]
```

## 優先順序

當一個 field 同時有多種選項定義時，處理優先順序為：

1. **ComboBoxList** (optionsMap) - 最高優先級
2. **Enumerable.Range** (optionsFormula)
3. **ItemList** (options) - 最低優先級

這確保了註解掉的 ItemList 不會覆蓋有效的 ComboBoxList。

## 欄位匹配

腳本使用以下規則匹配 JSON 中的 fields：

1. 優先使用 `Tag` 屬性匹配
2. 如果沒有 `Tag`，則使用 `Name` 屬性匹配
3. 支援 M8322CA (有 Tag) 和 M8421BA (只有 Name)

## 注意事項

1. **不覆蓋已存在的選項** - 如果 JSON 中的 field 已經有選項，腳本會跳過
2. **自動備份** - 每次執行都會備份原始檔案
3. **錯誤處理** - 解析失敗會記錄但不會中斷執行
4. **編碼支援** - 正確處理中文字元

## 檔案路徑

- **來源檔案**: `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXXV1\Models\MxxxxModel.cs`
- **目標檔案**: `D:\github\Motor_Test_APP\GmtTestToolV1\MXXXX.json`
- **備份檔案**: `D:\github\Motor_Test_APP\GmtTestToolV1\MXXXX.json.backup`

## 統計資料

本次執行結果：
- 處理了 64 個 fields
- 新增了 46 個 options
- 新增了 1 個 optionsMap
- 支援 2 個晶片 (M8322CA, M8421BA)
- 涵蓋 20 個暫存器 (每個晶片 10 個)

## 維護

如需修改腳本行為，請編輯 `update_json_options.py`：

- 修改來源範圍：調整 `start_line` 和 `end_line` 參數
- 添加新晶片：在 `extract_all_options()` 中調用 `_extract_register_options()`
- 調整解析邏輯：修改 `_parse_single_field()` 方法

---

**建立日期**: 2025-12-25
**版本**: 1.0
**作者**: Claude Code
