# M8322CA 專屬測試面板實作計畫書 (Implementation Plan)

## 1. 概述 (Overview)
本計畫旨在為 M8322CA 晶片建立一個具備「手動佈局能力」且「規格精確」的調試視窗。該視窗允許開發者在 XAML 中直接指定暫存器欄位的座標與尺寸，並透過標準模板維持與主介面一致的互動邏輯。

## 2. 核心架構設計 (Core Architecture)

### 2.1 命名規範 (Naming Convention)
所有欄位屬性嚴格遵循 **`fieldXXYY`** 規則，以便於硬體規格對照：
*   **`XX`**: 暫存器地址的 2 位十六進位 (例如：`02`, `82`)。
*   **`YY`**: 位元偏移 (Bit Offset) 的 2 位十進位 (例如：`00`, `07`)。

### 2.2 視圖模型 (ViewModel) - `M8322caViewModel`
*   **屬性類型**：使用 `RegisterItemViewModel?`，直接引用全域 `RegisterTree` 中的現有物件，確保數據狀態與主畫面同步。
*   **非同步同步機制 (Sync Logic)**：
    *   為了解決非同步載入導致的競態條件（Race Condition），引入了 **`ChipLoadedMessage`** 通訊機制。
    *   **發送端**：`RegisterViewViewModel` 在暫存器樹狀結構完全建立、更新格式並套用過濾後，才廣播載入完成訊息。
    *   **接收端**：`MainViewModel` 監聽該訊息，確保在資料 100% 準備就緒後才觸發 `M8322caViewModel.BindFields`。
*   **綁定邏輯**：
    *   當收到匹配的晶片載入訊息時，透過 `RegisterLookupHelper` 尋找並賦值。
    *   當晶片不匹配時，所有屬性自動設為 `null`。

### 2.3 介面設計 (View) - `M8322caTestUserControl`
*   **佈局容器**：採用 `Canvas` 放置於 `ScrollViewer` 內，支援像素級的絕對定位。
*   **手動佈局 (Manual Layout)**：開發者可在 XAML 中為每個 `ContentControl` 直接指定 `Canvas.Left`, `Canvas.Top`, `Width` 與 `Height`。
*   **自動隱藏機制 (Auto-Hide)**：實作 `AutoHideStyle` 監控 `Content` 屬性。當內容為 `null`（即非 M8322CA 晶片模式）時，自動將 `Visibility` 設為 `Collapsed`，徹底清理介面。

## 3. 視覺與模板策略 (Visual Strategy)

### 3.1 外殼包裝 (`CardWrapperTemplate`)
*   提供極簡的白色背景與灰色邊框 (`Border`)。
*   **移除** 縮放邏輯 (`Viewbox`) 與裝飾圓點，確保在各種尺寸設定下視覺效果一致且穩定。

### 3.2 核心內容 (`SimpleFieldNodeTemplate`)
*   完全重用專案標準欄位模板，確保操作體驗一致。
*   **顯示優先順序**：
    1.  若定義中包含 `OptionsMap` 或 `Options` -> 優先顯示 **ComboBox** (下拉選單)。
    2.  若無選項且 `BitWidth == 1` -> 顯示 **CheckBox** (勾選框)。
    3.  若無選項且 `BitWidth > 1` -> 顯示 **TextBox** (數值輸入)。

## 4. 手動佈局範例 (XAML Example)

開發者可直接在 `Views/M8322caTestUserControl.xaml` 中調整位置：

```xml
<!-- 範例：精確定位 LA_sel 欄位 -->
<ContentControl
    Canvas.Left="20"
    Canvas.Top="220"
    Width="250"
    Height="40"
    Content="{Binding Field0203}"
    ContentTemplate="{StaticResource CardWrapperTemplate}"
    Style="{StaticResource AutoHideStyle}" />
```

## 5. 檔案變更清單 (File Manifest)
*   **`Models/ChipMessages.cs`**: 新增 `ChipLoadedMessage` 以實現非同步同步。
*   **`Helpers/RegisterLookupHelper.cs`**: 新增按位址與位移尋找 ViewModel 的輔助方法。
*   **`ViewModels/M8322caViewModel.cs`**: 實作 18 個專屬屬性、資料綁定邏輯與結果日誌記錄。
*   **`Views/M8322caTestUserControl.xaml`**: 實作 Canvas 佈局、卡片模板與自動隱藏樣式。
*   **`ViewModels/MainViewModel.cs`**: 實作 Messenger 監聽邏輯以確保綁定時機正確。
*   **`Services/Infrastructure/ServiceCollectionExtensions.cs`**: 註冊 DI 服務實體。

---
*文件更新日期：2026-01-06 (修正非同步載入隨機遺失欄位問題)*