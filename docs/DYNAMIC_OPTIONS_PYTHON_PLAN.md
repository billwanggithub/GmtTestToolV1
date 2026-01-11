# Implementation Plan: Dynamic OptionsMap via IronPython

## 1. 需求分析與 MVVM 設計

### 核心概念
*   **動態邏輯**：利用 Python 腳本生成包含 `index` 與 `value` 的字典清單 (`List<Dictionary>`)。
*   **自動識別 (Auto-Detection)**：`JsonParser` 將偵測腳本回傳的資料結構：
    *   若元素包含 `index` 與 `value` 鍵值 -> 自動轉換為 `OptionsMap` (ComboBoxList)。
    *   若元素僅為普通數值/字串 -> 自動轉換為 `Options` (ItemList)。
*   **嵌入式引擎**：使用 **IronPython** 直接在 .NET process 內執行，無需外部安裝 Python。

### MVVM 架構
*   **Models (`JsonModels.cs`)**：
    *   新增 `OptionsPythonData` 類別 (屬性: `ScriptName`)。
    *   `FieldData` 新增 `OptionsPython` 屬性。
*   **Services (`IronPythonService.cs`)**：
    *   負責執行腳本並將 Python 的 `IronPython.Runtime.PythonDictionary` 轉換為 C# 可讀格式。
    *   介面 `IPythonService` 定義 `Task<List<object>?> RunScriptAsync(string scriptName);`。
*   **ViewModels (`FieldEditDialogViewModel.cs`)**：
    *   新增 `OptionsPython` 的編輯支援。

## 2. Python 腳本規範 (Script Protocol)

腳本必須定義一個名為 `items` 的變數作為回傳結果。

### A. 一般選項 (Simple Options)
```python
items = ["Disable", "Enable"]
# 或
items = [f"Level {i}" for i in range(5)]
```

### B. 動態映射 (Dynamic OptionsMap)
必須包含 `index` 與 `value` 兩個 key (大小寫不敏感)。

```python
# 範例：動態生成非線性的頻率對照表
items = []
frequencies = [1000, 2500, 5000, 10000]

for freq in frequencies:
    item = {
        'index': freq,           # 暫存器數值
        'value': f"{freq/1000} kHz" # UI 顯示文字
    }
    items.append(item)
```

## 3. UI 佈局規劃 (XAML Structure)

在 `FieldEditDialog.xaml` 中新增設定區塊。

*   **容器**：使用 `<DockPanel>`。
*   **控制項**：
    *   `TextBox`: 綁定 `OptionsPython.ScriptName`。
    *   **Binding**: `UpdateSourceTrigger=LostFocus`。
    *   **Behavior**: 使用 `TextBoxBehavior` 綁定 Enter 鍵觸發 LostFocus。

## 4. 檔案變更清單

| 類別 | 檔案路徑 | 說明 |
| :--- | :--- | :--- |
| **Project** | `GmtTestTool.csproj` | 新增 `IronPython` NuGet 套件。 |
| **Models** | `Models/JsonModels.cs` | 定義 `OptionsPythonData` 結構。 |
| **Services** | `Services/Interfaces/IPythonService.cs` | 定義介面。 |
| **Services** | `Services/Infrastructure/IronPythonService.cs` | 實作 IronPython 引擎與資料轉換。 |
| **Services** | `Services/Data/JsonParser.cs` | 整合 Python 執行結果，實作 List/Map 自動判斷邏輯。 |
| **ViewModels** | `ViewModels/FieldEditDialogViewModel.cs` | 支援 `OptionsPython` 編輯。 |
| **Views** | `Views/Dialogs/FieldEditDialog.xaml` | 新增 UI 編輯區塊。 |

## 5. 實作步驟 (Step-by-Step)

1.  **安裝與設定**：
    *   安裝 `IronPython` NuGet 套件。
    *   建立 `IPythonService` 介面與實作。
    *   註冊 DI Container。
2.  **核心邏輯 (Service & Parser)**：
    *   實作 `RunScriptAsync` 處理腳本載入與執行。
    *   在 `JsonParser` 新增 `ApplyPythonOptions` 方法，包含 Duck Typing 邏輯來區分 Map/List。
3.  **UI 整合**：
    *   更新 `FieldEditDialog` 相關檔案，加入腳本名稱編輯欄位。
4.  **驗證**：
    *   建立測試腳本 `scripts/formulas/test_map.py` 進行驗證。

## 6. Coding Standards (Review)

*   **Async/Await**: 所有檔案讀取與腳本執行皆需非同步。
*   **MVVM**: 使用 `CommunityToolkit.Mvvm`，屬性使用標準 `{ get; set; }` 除非需通知。
*   **UI**: 嚴格遵守 `UpdateSourceTrigger=LostFocus` 與 DockPanel 佈局。
