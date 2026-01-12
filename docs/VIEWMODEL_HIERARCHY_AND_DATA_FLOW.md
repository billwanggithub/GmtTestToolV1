# GmtTestTool 視圖階層與資料流架構說明

本文件詳細說明 **GmtTestTool** 專案中從頂層視窗到具體晶片控制介面的架構設計、ViewModel 階層以及資料傳遞流程。

## 1. 視圖階層結構 (UI Hierarchy)

應用程式採用 **ViewModel-First** 模式，透過巢狀的導覽結構層層遞進。

### 第一層：殼層 (Shell Layer)
*   **View**: `MainWindow.xaml`
*   **ViewModel**: `MainViewModel.cs`
*   **職責**: 
    *   全域選單 (Menu) 與工具列切換。
    *   狀態列 (StatusBar) 顯示 (USB 連線、操作模式)。
    *   **核心容器**: 使用 `<ContentControl Content="{Binding CurrentFamilyViewModel}" />` 作為動態內容導覽點。

### 第二層：晶片家族層 (Chip Family Layer)
*   **View**: `M8322View.xaml` 或 `GenericChipFamilyView.xaml`
*   **ViewModel**: 實作 `IChipFamilyViewModel` 的類別 (如 `M8322ViewModel`)
*   **職責**: 
    *   管理該家族下的所有晶片型號 (`AvailableChips`)。
    *   整合 **通用暫存器視圖** 與 **特定晶片功能視圖**。
    *   透過 `DataTemplate` 在 `MainWindow` 的 `ContentControl` 中自動渲染。

### 第三層：晶片功能與暫存器層 (Specific & Register Layer)
*   **View**: `M8322caView.xaml` 與 `RegisterView.xaml`
*   **ViewModel**: `ISpecificChipViewModel` 與 `RegisterViewViewModel`
*   **職責**: 
    *   `RegisterViewViewModel`: 提供樹狀結構的暫存器讀寫介面。
    *   `SpecificChipViewModel`: 提供針對該型號優化的高階控制 UI (如繪圖、儀表板)。

---

## 2. 動態視圖切換機制 (ContentControl)

`MainWindow` 透過 `ContentControl` 配合 `DataTemplate` 達成無縫頁面切換：

```xml
<!-- MainWindow.xaml 資源定義 -->
<Window.Resources>
    <!-- 當 CurrentFamilyViewModel 是 M8322ViewModel 時，顯示 M8322View -->
    <DataTemplate DataType="{x:Type vmFamilies:M8322ViewModel}">
        <viewFamilies:M8322View />
    </DataTemplate>
</Window.Resources>

<!-- MainWindow.xaml 佈局 -->
<ContentControl Content="{Binding CurrentFamilyViewModel}" />
```

---

## 3. 資料結構階層 (Data Structure)

資料結構由頂層向下遞迴，最終對應到 JSON 定義的位元結構：

1.  **MainViewModel** (根節點)
    └── **IChipFamilyViewModel** (家族節點)
        ├── **RegisterViewViewModel** (暫存器引擎)
        │   └── **RootNodes** (ObservableCollection<RegisterItemViewModel>)
        │       └── **Device** (晶片)
        │           └── **Peripheral** (周邊模組，如 GPIO)
        │               └── **Register** (暫存器，持有 Address/Value)
        │                   └── **Field** (位元欄位，持有 BitOffset/Length)
        └── **ISpecificChipViewModel** (特定邏輯)
            └── **M8322caViewModel** (透過 Lookup 與暫存器引擎同步數據)

---

## 4. 資料流向 (Data Flow)

### 4.1 指令發送流 (UI -> Hardware)
1.  **View**: 使用者在 UI 點擊按鈕或修改數值。
2.  **ViewModel**: `RegisterItemViewModel` 計算新的十六進位數值，並呼叫 `_hardwareService.WriteRegisterAsync()`。
3.  **Protocol Layer**: `I2cOverHidService` 將暫存器地址與數值封裝成硬體指令格式。
4.  **Transport Layer**: `UsbHidTransport` 使用 `SemaphoreSlim` 鎖定匯流排，透過 `HidSharp` 發送 HID Report。
5.  **Hardware**: MCU 接收指令並執行 I2C/UART 實體寫入。

### 4.2 數據回傳流 (Hardware -> UI)
1.  **Interrupt**: `UsbHidTransport` 的非同步監聽執行緒收到 USB 中斷數據。
2.  **Parser**: `HidReportParser` 識別封包類型並放入 `ConcurrentQueue`。
3.  **Response**: `I2cOverHidService` 取得回傳數據並解析回暫存器數值。
4.  **Sync**: `RegisterItemViewModel` 更新 `Value` 屬性，觸發 `UpdateFieldsFromValue()`。
5.  **UI Render**: 透過 `INotifyPropertyChanged` 自動更新介面上的欄位與狀態。

### 4.3 內部同步流 (Internal Sync)
*   **SpecificViewModel** 透過 `RegisterLookupHelper` 監聽 **RegisterViewViewModel** 中的特定暫存器變更。
*   當底層暫存器數值改變時，高階 UI (如轉速表、電流限制指示燈) 會自動連動更新。
