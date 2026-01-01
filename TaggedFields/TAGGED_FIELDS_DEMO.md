# Tagged Fields Demo 功能說明

本文件說明 `TaggedFieldsDemo` 的運作原理及其背後的 `TaggedFieldsViewModel` 機制。

## 1. 概述

在暫存器定義中，某些欄位 (Field) 可能具有共同的特性或用途，但分佈在不同的暫存器或周邊模組中。我們可以使用 **Tag** 屬性將這些欄位進行邏輯分組。

`TaggedFieldsDemo` 展示了如何：
1.  掃描並收集所有可用的 Tags。
2.  利用 `TaggedFieldsViewModel` 動態篩選並顯示具有特定 Tag 的所有欄位。
3.  監控這些欄位的數值變更。

## 2. 核心組件

### 2.1 `TaggedFieldsViewModel` (ViewModels/TaggedFieldsViewModel.cs)
這是此功能的核心 ViewModel。
*   **`MonitoredFields`**: 一個 `ObservableCollection<RegisterItemViewModel>`，儲存當前被監控的欄位項目。這些項目直接來自於主暫存器樹狀結構，因此數值會即時同步。
*   **`LoadFields(tree, tags)`**: 接收暫存器樹狀結構和一組 Tags，利用 `RegisterLookupHelper` 找出所有符合的欄位並加入 `MonitoredFields`。
*   **`RegisterAction(tag, action)`**: 允許註冊回呼函式 (Callback)。當具有特定 Tag 的欄位數值發生變更時，自動執行指定的動作。
*   **`OnFieldPropertyChanged`**: 內部事件處理器，監聽 `FieldModel` 的 `Value` 或 `NumericValue` 變更事件。

### 2.2 `TaggedFieldsView` (Views/TaggedFieldsView.xaml)
這是一個可重用的 UserControl。
*   使用 `ItemsControl` 顯示 `MonitoredFields` 集合。
*   利用 `SimpleFieldNodeTemplate` (定義於 `RegisterTemplates.xaml`) 來呈現每個欄位。這確保了外觀與主暫存器列表一致，且支援編輯功能。

### 2.3 `RegisterLookupHelper` (Helpers/RegisterLookupHelper.cs)
提供靜態查找方法：
*   **`FindFieldViewModelsByTag`**: 遞迴遍歷暫存器樹狀結構 (Peripheral -> Register -> Field)，尋找 `Tag` 屬性符合目標字串的欄位項目。

### 2.4 `TaggedFieldsDemoViewModel` (TaggedFieldsDemo/TaggedFieldsDemoViewModel.cs)
这是 Demo 視窗的 ViewModel，負責演示流程：
*   **`InitializeAsync`**: 確保暫存器資料已載入 (若未載入則嘗試載入 `MXXXX.json`)。
*   **`RandomizeFieldsCommand`**: 
    1. 掃描整個暫存器樹，收集所有非空的 Tag。
    2. 隨機選取最多 5 個不同的 Tag。
    3. 呼叫 `_taggedFieldsVM.LoadFields()` 來顯示這些 Tag 對應的欄位。

## 3. 運作流程 (Demo)

1.  **啟動**: 使用者開啟 `TaggedFieldsDemoWindow`。
2.  **初始化**: `TaggedFieldsDemoViewModel` 檢查 `RegisterViewViewModel` 是否已有資料。
3.  **隨機選取**: 使用者點擊 "Randomize Fields" 按鈕。
4.  **篩選**: 
    *   VM 收集所有 Tags。
    *   隨機挑選一組 Tags (例如 "MotorControl", "SensorInput")。
    *   呼叫 `TaggedFieldsViewModel.LoadFields`。
5.  **顯示**: 
    *   `TaggedFieldsViewModel` 清除舊的監控欄位。
    *   使用 `RegisterLookupHelper` 找到所有 Tag 為 "MotorControl" 或 "SensorInput" 的欄位 ViewModel。
    *   將它們加入 `MonitoredFields`。
    *   `TaggedFieldsView` 自動更新 UI，顯示這些欄位。
6.  **互動**: 
    *   由於顯示的是 `RegisterItemViewModel` 的參考，使用者在 Demo 視窗中修改數值，主視窗的數值也會同步更新（反之亦然）。

## 4. 如何在專案中使用

若您想要在應用程式的其他部分使用此功能（例如建立一個專門顯示 "ErrorStatus" Tag 的面板）：

```csharp
// 1. 取得或建立 TaggedFieldsViewModel 實例
var taggedVM = new TaggedFieldsViewModel(_logger);

// 2. 準備要顯示的 Tags
var targetTags = new List<string> { "ErrorStatus", "SystemHealth" };

// 3. 載入欄位 (需要傳入主暫存器樹)
taggedVM.LoadFields(mainViewModel.RegisterTree, targetTags);

// 4. (可選) 註冊變更事件
taggedVM.RegisterAction("ErrorStatus", (field) => {
    if (field.Value) {
        Console.WriteLine($"警告: {field.Name} 發生錯誤！");
    }
});

// 5. 將 View 綁定到此 ViewModel
myView.DataContext = taggedVM;
```
