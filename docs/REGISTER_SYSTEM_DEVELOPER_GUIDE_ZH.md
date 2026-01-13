# GmtTestTool 暫存器系統開發指南 (Register System Developer Guide)

本文件整合了暫存器系統的核心架構、整合指南以及實際操作流程範例。旨在協助開發者理解 `RegisterItemViewModel` 的運作原理，並學會如何將其整合至應用程式的其他部分。

---

## 目錄

1. [RegisterItemViewModel 架構與實作說明](#1-registeritemviewmodel-架構與實作說明)
2. [暫存器與欄位物件整合指南](#2-暫存器與欄位物件整合指南)
- [流程範例：將欄位新增至測試視窗](#3-流程範例將欄位新增至測試視窗)
- [4. 暫存器載入與儲存規範](#4-暫存器載入與儲存規範)

---

## 1. RegisterItemViewModel 架構與實作說明

### 1.1 概述

`RegisterItemViewModel` 是本專案中最核心的 UI 資料包裝器 (Wrapper)。它在 WPF 的 `TreeView` 與底層資料模型 (`PeripheralModel`, `RegisterModel`, `FieldModel`) 之間扮演橋樑角色。

本類別採用 **組合模式 (Composite Pattern)** 設計，使用單一類別來代表樹狀結構中的不同層級，而不是為每一層設計不同的 ViewModel。這大幅簡化了 XAML 的資料綁定 (Binding) 與樣式管理。

### 1.2 核心架構

#### 單一類別，三種角色

`RegisterItemViewModel` 的行為由 `ItemType` 屬性決定：

```csharp
public enum ItemType
{
    Peripheral, // 根節點：周邊/模組 (例如 GPIOA)
    Register,   // 中間節點：暫存器 (例如 MODER)
    Field       // 葉節點：位元欄位 (例如 PIN0)
}
```

根據不同的 `ItemType`，該物件會持有對應模型的引用，但只有相關的模型會被填充：

| ItemType | 對應模型 (Model) | 描述 |
| :--- | :--- | :--- |
| **Peripheral** | `Peripheral` | 代表硬體模組，包含多個暫存器。 |
| **Register** | `Register` | 代表特定的位址位偏移量，包含多個位元欄位。 |
| **Field** | `Field` | 代表暫存器中的特定位元段 (Bit-segment)。 |

#### 靜態工廠模式

為了確保物件狀態的正確性，本類別強制使用靜態工廠方法進行實例化：

*   `FromPeripheral(PeripheralModel model)`：建立周邊節點。
*   `FromRegister(RegisterModel model, PeripheralModel parent)`：建立暫存器節點。
*   `FromField(FieldModel model, RegisterModel parent)`：建立欄位節點。

### 1.3 載入與初始化流程 (Loading Flow)

當使用者從下拉選單選擇一個 Chip 時，系統會啟動以下流程，將靜態的 JSON 資料轉換為具備反應式的 UI 樹狀結構。

1.  **JSON 解析**: `JsonParser` 讀取選定的 JSON 檔案 (如 `M8322CA.json`)，並將其反序列化為原始模型物件 (`PeripheralModel[]` -> `RegisterModel[]` -> `FieldModel[]`)。
2.  **樹狀結構建構**: 在 `RegisterViewViewModel.LoadRegisterTree()` 中，系統會遞迴轉換這些模型：
    *   **轉換周邊 (Peripheral)**：為 JSON 中的每個 Peripheral 建立一個 `pNode`。
    *   **轉換暫存器 (Register)**：為該周邊下的每個 Register 建立一個 `rNode`，並將其加入 `pNode.Children`。
    *   **轉換欄位 (Field)**：為暫存器下的每個 Field 建立一個 `fNode`，並將其加入 `rNode.Children`。

最後將所有 `pNode` 加入 `RegisterTree` 集合中，UI 上的 `TreeView` 便會自動呈現。

### 1.4 數值同步機制 (Synchronization)

`RegisterItemViewModel` 最關鍵的職責是確保 **位元欄位 (Field)** 與 **暫存器 (Register)** 數值之間的連動。

#### 案例 A：使用者修改位元欄位 (Field -> Register)
1.  **UI 互動**：使用者勾選 Checkbox 或修改數值。
2.  **欄位更新**：底層 `FieldModel.NumericValue` 發生改變。
3.  **事件傳遞**：`RegisterItemViewModel` 監聽到其 `Field` 模型的屬性變更。
4.  **連動運算**：父級 `RegisterModel` 會根據該欄位的 `BitOffset` 與 `BitWidth` 重新計算總值：
    *   使用 **遮罩 (Mask)** 清除舊位元。
    *   使用 **位移 (Shift)** 將新值放入正確位置。
5.  **UI 更新**：暫存器節點的顯示數值同步更新。

#### 案例 B：使用者直接輸入暫存器數值 (Register -> Field)
1.  **UI 互動**：使用者在暫存器文字框輸入 "0xFF"。
2.  **暫存器更新**：`RegisterModel.Value` 更新。
3.  **欄位拆解**：`RegisterModel` 會遍歷旗下所有 `FieldModel`，根據各欄位的定義提取對應位元。
4.  **UI 更新**：所有所屬的位元欄位 (如 Checkbox) 會自動勾選或取消勾選。

### 1.5 數值格式切換

`RegisterItemViewModel` 負責處理資料的呈現格式。當 `GlobalFormat` (十六進位、十進位、二進位) 改變時：
1.  根節點調用 `UpdateFormat(newFormat)`。
2.  此方法會遞迴對所有 `Children` 調用 `UpdateFormat`。
3.  每個節點發出 `PropertyChanged` 通知，告知 UI 重新讀取 `FormattedValue`。
4.  UI 上的文字會即時更新 (例如從 "0xA" 變為 "10" 或 "1010")。

---

## 2. 暫存器與欄位物件整合指南

本節說明如何在 GmtTestTool 專案中，將暫存器 (Register) 或欄位 (Field) 物件整合到新的 UserControl 或視窗中。

### 2.1 核心模型回顧

*   **`RegisterModel`**: 代表一個硬體暫存器，包含位址、值、以及其下的欄位列表。
*   **`FieldModel`**: 代表暫存器中的特定位元欄位 (Bit Field)，包含偏移量 (Offset)、長度 (Size) 與目前的數值。
*   **`RegisterItemViewModel`**: UI 層級的包裝器，用於 TreeView 展示。

### 2.2 在 ViewModel 中引入資料

若要在新的 UserControl 中使用這些物件，通常需要在該 UserControl 的 ViewModel 中定義對應的屬性或集合。

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

public partial class MyNewViewModel : ObservableObject
{
    [ObservableProperty]
    private RegisterModel? _targetRegister;

    [ObservableProperty]
    private FieldModel? _targetField;
}
```

### 2.3 在 XAML 中顯示暫存器/欄位

為了保持 UI 一致性，建議複用現有的樣式或 DataTemplate。

#### A. 使用 ContentControl 顯示單一暫存器
如果您只想顯示特定暫存器的詳細資訊（如名稱、位址、目前值），可以使用 `ContentControl` 並配合 `DataTemplate`。

```xml
<!-- 在 Resources 中定義 Template (可參考 RegisterViewUserControl.xaml) -->
<UserControl.Resources>
    <DataTemplate x:Key="RegisterDetailTemplate" DataType="{x:Type models:RegisterModel}">
        <StackPanel Orientation="Horizontal">
            <TextBlock Text="{Binding Name}" FontWeight="Bold" Width="100"/>
            <TextBlock Text="{Binding AddressOffset, StringFormat=0x{0:X4}}" Width="80"/>
            <TextBox Text="{Binding Value, Converter={StaticResource HexConverter}}" Width="100"/>
        </StackPanel>
    </DataTemplate>
</UserControl.Resources>

<!-- 在 UI 中使用 -->
<ContentControl Content="{Binding TargetRegister}" 
                ContentTemplate="{StaticResource RegisterDetailTemplate}"/>
```

#### B. 使用 ItemsControl 顯示欄位列表
暫存器通常包含多個欄位，可以使用 `ItemsControl` 或 `ListView` 來呈現。

```xml
<GroupBox Header="暫存器欄位">
    <ItemsControl ItemsSource="{Binding TargetRegister.Fields}">
        <ItemsControl.ItemTemplate>
            <DataTemplate DataType="{x:Type models:FieldModel}">
                <Grid Margin="2">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto" MinWidth="80"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <TextBlock Text="{Binding Name}" VerticalAlignment="Center"/>
                    <TextBox Grid.Column="1" Text="{Binding Value}" Width="50" Margin="5,0"/>
                </Grid>
            </DataTemplate>
        </ItemsControl.ItemTemplate>
    </ItemsControl>
</GroupBox>
```

### 2.4 實作自動更新機制

當您修改 `FieldModel.Value` 時，`RegisterModel` 必須感知到變化並重新計算其 `Value`。反之亦然。本專案已在 `RegisterModel.cs` 中實作了此邏輯。

**注意事項**：
1.  **雙向綁定 (TwoWay Binding)**: 確保 TextBox 或 CheckBox 的 `Text` 或 `IsChecked` 使用 `Mode=TwoWay`。
2.  **事件掛載**: 在 ViewModel 初始化暫存器物件後，應掛載 `PropertyChanged` 事件以處理硬體同步（如果需要）。

```csharp
// 在 ViewModel 中監聽值改變
partial void OnTargetRegisterChanged(RegisterModel? value)
{
    if (value != null)
    {
        value.PropertyChanged += (s, e) => {
            if (e.PropertyName == nameof(RegisterModel.Value))
            {
                // 當暫存器數值改變時，執行硬體寫入或其他邏輯
                _logger.Information($"Register {value.Name} changed to {value.Value:X}");
            }
        };
    }
}
```

### 2.5 複用 RegisterViewUserControl (推薦)

如果您需要一個完整的、帶有樹狀結構的暫存器檢視器，可以直接在其他視窗中嵌入 `RegisterViewUserControl`。

```xml
xmlns:views="clr-namespace:GmtTestTool.Views"

<!-- 在視窗中嵌入 -->
<views:RegisterViewUserControl DataContext="{Binding MyRegisterViewModel}"/>
```

### 2.6 常見注意事項

-   **數值進制轉換**: 顯示暫存器位址或數值時，請務必使用 `Resources/Converters.xaml` 中定義的 `HexConverter`。
-   **欄位遮罩 (Masking)**: 修改 `FieldModel` 時，系統會自動根據 `Offset` 和 `Size` 處理位元運算。
-   **執行緒安全**: 若從背景執行緒（如硬體讀取回調）更新數值，請確保使用 `App.Current.Dispatcher.Invoke()` 或 ViewModel 的非同步機制。

### 2.7 進階操作：程式化存取 (Programmatic Access)

建議使用 `RegisterLookupHelper` 靜態類別來查找特定暫存器或欄位。

#### 透過位址查找暫存器
```csharp
using GmtTestTool.Helpers;

uint targetAddr = 0x0014; // 絕對位址
var tree = registerViewViewModel.RegisterTree;
RegisterModel? register = RegisterLookupHelper.FindRegisterByAddress(tree, targetAddr);
```

#### 透過位址與索引/名稱查找欄位
```csharp
// 方式一：透過位元位移 (Bit Offset)
FieldModel? fieldByOffset = RegisterLookupHelper.FindFieldByAddressAndBitOffset(tree, targetAddr, 0);

// 方式二：透過名稱 (不區分大小寫)
FieldModel? fieldByName = RegisterLookupHelper.FindFieldByAddressAndName(tree, targetAddr, "ENABLE");
```

---

## 3. 流程範例：將欄位新增至測試視窗

本節展示一個實際的跨 ViewModel 整合範例：使用者如何將「暫存器檢視 (Register View)」中的欄位加入到「測試視窗 (Test View)」。

### 3.1 流程圖

```mermaid
graph TD
    subgraph UI_RegisterView ["使用者介面 (RegisterViewUserControl.xaml)"]
        A[使用者右鍵點擊欄位節點] --> B[選單開啟]
        B --> C[使用者點擊 '加入測試視窗']
    end

    subgraph VM_RegisterView ["RegisterViewViewModel.cs"]
        C -->|命令: AddToTestViewCommand| D["AddToTestView(item)"]
        D -->|檢查項目類型| E{"項目是欄位嗎?"}
        E -- 是 --> F[尋找父層 Peripheral 與 Register]
        F --> G["計算絕對位址<br/>(BaseAddress + Offset)"]
        G --> H["呼叫 _registerTestViewModel.<br/>AddTestFieldByAddressAndName(...)"]
    end

    subgraph VM_RegisterTest ["RegisterTestViewModel.cs"]
        H --> I["AddTestFieldByAddressAndName<br/>(tree, address, fieldName)"]
        I --> J["呼叫 RegisterLookupHelper.<br/>FindFieldViewModelByAddressAndName"]
    end

    subgraph Helper ["RegisterLookupHelper.cs"]
        J --> K[在 RegisterTree 中搜尋位址]
        K --> L[找到 Register]
        L --> M[在 Register 中透過名稱尋找 Field]
        M --> N{找到 Field?}
    end

    subgraph VM_RegisterTest_Update ["RegisterTestViewModel.cs (更新)"]
        N -- 是 --> O["回傳 RegisterItemViewModel (Field)"]
        O --> P["AddTestItem(item)"]
        P --> Q["加入 'TestItems' ObservableCollection"]
    end

    subgraph UI_RegisterTest ["使用者介面 (RegisterTestView.xaml)"]
        Q -->|集合變更事件| R[ItemsControl 更新]
        R --> S["套用 DataTemplate: 'FieldTemplate'"]
        S --> T["渲染欄位控制項<br/>(CheckBox/TextBox/ComboBox)"]
    end
```

---

## 4. 暫存器載入與儲存規範

為了確保配置檔案的安全性、版本追蹤與硬體相容性，所有暫存器快照 (Snapshot) 的載入與儲存必須遵循以下規範。

### 4.1 儲存規範 (Save Rules)

*   **中繼資料 (Metadata)**：儲存檔案必須包含以下關鍵資訊：
    *   `ChipTag`: 晶片型號標記 (例如 "M8322CA")。
    - `RegisterCrc`: 存檔時所有非 Backdoor 暫存器的 CRC16 校驗值。
    - `AppVersion`: 儲存時的軟體版本。
    - `FirmwareVersion`: 儲存時連線裝置的韌體版本。
    - `Timestamp`: 儲存的時間戳記。
*   **加密行為**:
    - **User Mode (使用者模式)**: 強制對檔案進行 AES 加密。UI 上應隱藏加密選項並預設開啟。
    - **Non-User Mode (非使用者模式)**: 在儲存前應彈出對話方塊詢問使用者是否需要加密。

### 4.2 載入規範 (Load Rules)

*   **解密行為**:
    - **User Mode**: 支援自動偵測。若檔案已加密則自動解密，否則按一般 JSON 讀取。
    - **Non-User Mode**: 支援自動偵測。若檔案已加密則自動解密，否則按一般 JSON 讀取。
*   **晶片標記 (Chip Tag) 比對邏輯**:
    - **User Mode**:
        - 若型號不相符，提示 **"晶片版本不合"** 並終止載入。
    - **Non-User Mode**:
        - 若型號不相符，應主動提示檔案與目前晶片的差異。
        - **互動規範**: 彈出詢問對話方塊，詢問使用者是否要「自動切換晶片」並繼續載入數值。**此功能透過 MainViewModel.GlobalSelectChipAsync 實作全域系列切換與導航聯動。**

### 4.3 技術實作參考

*   **加密服務**: `ISnapshotService` 與 `SnapshotService` 負責底層的 AES 加解密與 JSON 偵測。
*   **快照包裝**: `IChipSnapshotService` 與 `ChipSnapshotService` 負責組合 Metadata、計算 CRC 以及產生建議檔名。
*   **UI 邏輯**: `RegisterViewViewModel` 負責根據 `OperationMode` 執行上述載入與儲存的互動邏輯。


### 3.2 詳細步驟說明

1.  **使用者動作**: 使用者在 `RegisterViewUserControl.xaml` 的 `TreeView` 中與介面互動，右鍵點擊一個 Field 節點，並選擇 "Add to Test View" (加入測試視窗)。
2.  **命令執行**: 觸發 `RegisterViewViewModel` 中的 `AddToTestViewCommand`，並將選中的 `RegisterItemViewModel` 作為參數傳遞。
3.  **位址解析**:
    *   ViewModel 識別該項目為 **Field** (欄位)。
    *   向上遍歷樹狀結構以尋找父層 **Register** (暫存器) 與 **Peripheral** (周邊)。
    *   計算絕對位址：`Peripheral.BaseAddress + Register.AddressOffset`。
4.  **跨 ViewModel 通訊**: `RegisterViewViewModel` 呼叫注入的 `RegisterTestViewModel` 上的 `AddTestFieldByAddressAndName` 方法。
5.  **查找 (Lookup)**: `RegisterTestViewModel` 使用靜態的 `RegisterLookupHelper`，透過位址與欄位名稱在資料結構中定位確切的 ViewModel 實例。這確保了測試視窗引用的是與主視窗 **相同** 的實例 (保持數值同步)。
6.  **集合更新**: 找到的項目被加入到 `TestItems` ObservableCollection 中。
7.  **UI 渲染**: `RegisterTestView.xaml` 偵測到集合變更，並使用定義在其資源中的 `FieldTemplate` 渲染新項目。
