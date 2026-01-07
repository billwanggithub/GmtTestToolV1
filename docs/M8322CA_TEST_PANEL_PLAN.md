# M8322CA 專屬測試面板實作計畫書 (Implementation Plan)

## 1. 概述 (Overview)
本計畫旨在為 M8322CA 晶片建立一個具備「手動佈局能力」且「規格精確」的調試視窗。該視窗允許開發者在 XAML 中直接指定暫存器欄位的座標與尺寸，並透過標準模板維持與主介面一致的互動邏輯。

## 2. 核心架構設計 (Core Architecture)

### 2.1 命名規範 (Naming Convention)
所有欄位屬性嚴格遵循 **`fieldXXYY`** 規則，以便於開發者在 XAML 中快速識別：
*   **`XX`**: 暫存器地址的 2 位十六進位 (例如：`02`, `82`)。
*   **`YY`**: 位元偏移 (Bit Offset) 的 2 位十進位 (例如：`00`, `07`)。

### 2.2 任務取消與同步機制 (Concurrency & Sync)
*   **任務取消 (Task Cancellation)**：
    *   在 `RegisterViewViewModel` 中引入了 `CancellationTokenSource`。
    *   每當 `SelectedChip` 變更時，系統會立即取消先前的載入任務，確保不會有舊晶片的資料在非同步過程中意外覆蓋新晶片的樹狀結構。
*   **原子化更新 (Atomic Update)**：
    *   載入過程中先建立本地暫存列表，確認資料完整且未被取消後，才一次性更新 `RegisterTree`。
*   **自主同步 (Self-Binding)**：
    *   `M8322caViewModel` 持有 `RegisterViewViewModel` 引用，並在構造時訂閱 `ChipLoadedMessage`。
    *   無論視窗何時開啟，一旦收到載入完成廣播，ViewModel 就會自動執行 `UpdateBinding`。

### 2.3 視圖模型 (ViewModel) - `M8322caViewModel`
*   **屬性類型**：使用 `RegisterItemViewModel?`，直接引用全域樹狀結構中的現有物件。
*   **診斷日誌**：每次綁定都會回報成功與遺失欄位數量 (目標 34 個)，遺失的欄位會具名記錄於 Console 以利追蹤。

### 2.4 介面設計 (View) - `M8322caTestUserControl`
*   **佈局容器**：**[已變更]** 改採 `WrapPanel` 搭配 `GroupBox` 進行邏輯分組 (Speed Curve, System Config 等)，取代原定的 Canvas 絕對定位，以提升維護性與響應能力。
*   **自動隱藏機制 (Auto-Hide)**：實作全域樣式 `AutoHideStyle` (位於 `App.xaml`)。當 `Content` 為 `null` 時，該樣式會將控制項設為 `Collapsed`。

## 3. 視覺與模板策略 (Visual Strategy)

### 3.1 外殼包裝 (`CardWrapperTemplate`)
*   **全域靜態資源**：已移至 `Resources/RegisterTemplates.xaml` 以供全專案共享。
*   **緊湊型佈局 (Compact Layout)**：內容直接呈現，不含額外的背景或邊框。
*   不含縮放與修飾點，確保在 XAML 手動絕對佈局下的視覺精確度與高密度排列。

### 3.2 核心內容 (`SimpleFieldNodeTemplate`)
*   重用標準模板，優先顯示下拉選單 (ComboBox)，若無選項則依位元寬度顯示 CheckBox 或 TextBox。

## 4. 檔案變更清單 (File Manifest)
*   `Models/ChipMessages.cs`: 定義載入完成訊號。
*   `Helpers/RegisterLookupHelper.cs`: 新增按位址與位移尋找 ViewModel 的方法。
*   `ViewModels/M8322caViewModel.cs`: 實作 34 個專屬屬性 (含 CMD Type) 與自主同步邏輯。
*   `Views/M8322caTestUserControl.xaml`: 實作 WrapPanel 分組佈局與自動隱藏樣式。
*   `ViewModels/RegisterViewViewModel.cs`: 實作任務取消與原子化更新邏輯。

---
*文件更新日期：2026-01-07 (更新為 WrapPanel 佈局與 34 個欄位)*