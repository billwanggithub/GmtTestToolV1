# Chip Architecture Mapping Memo (MXXXX & GXXXX)

本文件定義了 GmtTestTool 內各晶片系列與型號對應的 ViewModel 與 View 映射關係。

## 1. 導航層級架構 (Navigation Hierarchy)

應用程式採用「系列 (Family) -> 具體型號 (Chip)」的兩層式動態路由架構：
1.  **MainViewModel**: 讀取 `appsettings.json`，載入對應的 Family Controller。
2.  **Family Controller**: 載入 JSON 定義檔，並根據選中型號建立特定的具體 ViewModel。

---

## 2. MXXXX 系列映射 (MXXXX.json)

由 `MxxxxViewModel` 負責管理。針對重點開發型號提供專屬介面，其餘型號使用通用暫存器視圖。

| 晶片型號 (Chip Name) | ViewModel 類型 | 顯示視圖 (View / UserControl) | 說明 |
| :--- | :--- | :--- | :--- |
| **M8322CA** | `M8322caViewModel` | **`M8322caUserControl`** | **專屬開發介面**：包含速度曲線、輸出驅動控制等高級功能。 |
| **M8322BB** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | **通用介面**：顯示標準暫存器樹 (Register View)。 |
| **M8421AA** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | 通用介面。 |
| **M8421BA** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | 通用介面。 |
| **M8314AA** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | 通用介面。 |

---

## 3. GXXXX 系列映射 (GXXXX.json)

由 `GenericChipFamilyViewModel` 負責管理。目前全系列採用通用映射。

| 晶片型號 (Chip Name) | ViewModel 類型 | 顯示視圖 (View / UserControl) | 說明 |
| :--- | :--- | :--- | :--- |
| **G8200** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | **通用介面**：顯示標準暫存器樹 (Register View)。 |
| **G8202L** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | 通用介面。 |
| **G8202P** | `GenericSpecificChipViewModel` | `GenericSpecificChipView` | 通用介面。 |

---

## 4. 技術實作細節 (Implementation Details)

### 分流邏輯 (Routing Logic)
在 `MxxxxViewModel.cs` 或 `GenericChipFamilyViewModel.cs` 中執行個體化：
```csharp
if (chipName == "M8322CA") {
    // 取得 DI 容器中的專屬實例
    CurrentChip = _serviceProvider.GetRequiredService<M8322caViewModel>();
} else {
    // 建立通用實例並注入暫存器引擎
    CurrentChip = new GenericSpecificChipViewModel(chipName, _registerViewViewModel);
}
```

### 視圖映射 (XAML Templates)
WPF 透過 `DataTemplate` 根據 ViewModel 類型自動切換視圖：
*   **專屬視圖**: 定義於 `MxxxxView.xaml` 的 Resources 中。
*   **通用視圖**: 定義於 `App.xaml` 的全域 Resources 中，內容為 `GenericSpecificChipView.xaml`（內嵌 `RegisterViewUserControl`）。

---

## 5. 未來擴充建議

若要為新晶片（例如 `G8200`）建立專屬 UI：
1.  建立 `G8200ViewModel` 繼承自 `ISpecificChipViewModel`。
2.  建立 `G8200UserControl` 並在 XAML 中定義其 `DataTemplate`。
3.  在 `GenericChipFamilyViewModel` 的 `OnSelectedChipChanged` 加入針對 `"G8200"` 的判斷邏輯。
