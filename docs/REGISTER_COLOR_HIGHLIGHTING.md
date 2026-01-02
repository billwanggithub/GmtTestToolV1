# 暫存器數值變更標示與顏色重置功能說明

本文件說明 GmtTestTool 中的暫存器數值變更標示（紅色高亮）與顏色重置功能的操作方式與實作細節。

## 1. 功能概述

此功能旨在協助使用者快速識別暫存器數值的變化。
- **紅色高亮**：當暫存器的當前數值與「參考基準值」不同時，數值文字會自動變為紅色。
- **黑色 (預設)**：當數值與「參考基準值」相同時，顯示為黑色。
- **重置顏色**：使用者可以手動將當前的所有數值設定為新的「參考基準值」，此時所有文字會變回黑色。

## 2. 使用者操作指南

### 2.1 數值變更偵測
當發生以下情況時，系統會自動比對數值：
- **讀取 (Read)**：從硬體讀取到新數值時。
- **寫入 (Write)**：使用者手動修改數值或寫入硬體時。
- **編輯**：在介面上直接輸入數值時。

若新數值與基準值不同，該暫存器的數值欄位會立即顯示為**紅色**。若數值改回與基準值相同，則會自動變回**黑色**。

### 2.2 重置顏色 (Reset Color)
在工具列上新增了一個 **「重置顏色」** 按鈕（位於「寫入全部」按鈕右側）。
- 點擊此按鈕後，系統會將當前介面上的所有暫存器數值視為新的「基準」。
- 所有紅色標示的數值會立即變回黑色。
- 後續的變更將會與這個新的基準進行比較。

## 3. 技術實作細節

### 3.1 ViewModel 層級 (`RegisterItemViewModel.cs`)

核心邏輯位於 `RegisterItemViewModel` 中，負責個別暫存器的狀態追蹤。

*   **`_previousValue`**：私有變數，用於儲存「參考基準值」。
*   **`SaveCurrentValueAsReference()`**：
    *   將 `_previousValue` 更新為當前的 `Register.Value`。
    *   將 `Register.ValueColor` 強制設為 `"Black"`。
*   **`CheckValueChange()`**：
    *   比較 `Register.Value` 與 `_previousValue`。
    *   若不同，設定 `Register.ValueColor = "Red"`。
    *   若相同，設定 `Register.ValueColor = "Black"`。
*   **自動觸發**：
    *   在 `FromRegister` 方法中，訂閱了 `Register.PropertyChanged` 事件。
    *   每當 `Value` 屬性變更時，會自動呼叫 `CheckValueChange()`，確保介面顏色即時更新。

### 3.2 控制邏輯 (`RegisterViewViewModel.cs`)

負責整體的批次操作與命令綁定。

*   **`ResetColorCommand`**：
    *   綁定至 UI 的「重置顏色」按鈕。
    *   遍歷 `RegisterTree` 中的所有 `RegisterItemViewModel`。
    *   對每個項目呼叫 `SaveCurrentValueAsReference()`，達成全域重置的效果。
*   **移除手動干預**：
    *   移除了 `Refresh` (讀取) 方法中舊有的手動設定顏色邏輯，改為完全依賴 `RegisterItemViewModel` 的自動偵測機制，使程式碼更簡潔且行為一致。

### 3.3 使用者介面 (`RegisterViewUserControl.xaml`)

*   新增了一個按鈕綁定至 `ResetColorCommand`。
*   暫存器的 `TextBox` 綁定至 `Register.ValueColor`，以實現動態變色。

## 4. 範例情境

1.  **初始狀態**：載入 JSON，所有數值為預設值，顏色為黑色。
2.  **讀取硬體**：點擊「讀取全部」，發現暫存器 `0x00` 的值從 `0` 變為 `1`。
    *   結果：暫存器 `0x00` 的數值顯示為 `1` 並呈現**紅色**。
3.  **確認變更**：使用者檢視變更後，點擊「重置顏色」。
    *   結果：暫存器 `0x00` 的數值仍為 `1`，但顏色變回**黑色**。現在 `1` 是新的基準值。
4.  **再次變更**：使用者將 `0x00` 手動改回 `0`。
    *   結果：數值顯示為 `0` 並呈現**紅色**（因為與新的基準 `1` 不同）。
