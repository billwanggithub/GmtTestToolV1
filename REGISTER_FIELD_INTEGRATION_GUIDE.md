# 暫存器與欄位物件整合指南 (Register & Field Integration Guide)

本文件說明如何在 GmtTestTool 專案中，將暫存器 (Register) 或欄位 (Field) 物件整合到新的 UserControl 或視窗中。本專案採用 **WPF + MVVM (CommunityToolkit.Mvvm)** 架構。

## 1. 核心模型說明

在開始之前，請確保您了解以下核心模型：

- **`RegisterModel`**: 代表一個硬體暫存器，包含位址、值、以及其下的欄位列表。
- **`FieldModel`**: 代表暫存器中的特定位元欄位 (Bit Field)，包含偏移量 (Offset)、長度 (Size) 與目前的數值。
- **`RegisterItemViewModel`**: 這是 UI 層級的包裝器，用於 TreeView 展示，它可以代表 Peripheral, Register 或 Field。

## 2. 在 ViewModel 中引入資料

若要在新的 UserControl 中使用這些物件，通常需要在該 UserControl 的 ViewModel 中定義對應的屬性或集合。

### 範例：定義選中的暫存器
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

## 3. 在 XAML 中顯示暫存器/欄位

為了保持 UI 一致性，建議複用現有的樣式或 DataTemplate。

### A. 使用 ContentControl 顯示單一暫存器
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

### B. 使用 ItemsControl 顯示欄位列表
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

## 4. 實作自動更新機制

當您修改 `FieldModel.Value` 時，`RegisterModel` 必須感知到變化並重新計算其 `Value`。反之亦然。

本專案已在 `RegisterModel.cs` 中實作了此邏輯。當您將欄位物件放入 UI 時，請確保：

1. **雙向綁定 (TwoWay Binding)**: 確保 TextBox 或 CheckBox 的 `Text` 或 `IsChecked` 使用 `Mode=TwoWay`。
2. **事件掛載**: 在 ViewModel 初始化暫存器物件後，應掛載 `PropertyChanged` 事件以處理硬體同步（如果需要）。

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

## 5. 複用 RegisterViewUserControl (推薦)

如果您需要一個完整的、帶有樹狀結構的暫存器檢視器，可以直接在其他視窗中嵌入 `RegisterViewUserControl`。

```xml
xmlns:views="clr-namespace:GmtTestTool.Views"

<!-- 在視窗中嵌入 -->
<views:RegisterViewUserControl DataContext="{Binding MyRegisterViewModel}"/>
```

## 6. 常見注意事項

- **數值進制轉換**: 顯示暫存器位址或數值時，請務必使用 `Resources/Converters.xaml` 中定義的 `HexConverter`。
- **欄位遮罩 (Masking)**: 修改 `FieldModel` 時，系統會自動根據 `Offset` 和 `Size` 處理位元運算，您不需手動撰寫 `&` 或 `|` 運算。
- **執行緒安全**: 若從背景執行緒（如硬體讀取回調）更新數值，請確保使用 `App.Current.Dispatcher.Invoke()` 或在 ViewModel 中使用 `RelayCommand` 的非同步機制。

## 7. 進階操作：程式化存取 (Programmatic Access)

當您需要透過程式碼查找特定的暫存器或欄位時，建議使用專案中提供的 `RegisterLookupHelper` 靜態類別。

### A. 檢查是否已載入晶片定義
在存取暫存器樹之前，應先檢查是否有選中晶片。

```csharp
// 在 ViewModel 中檢查
if (registerViewViewModel.SelectedChip == null || registerViewViewModel.RegisterTree.Count == 0)
{
    // 尚未載入晶片定義
    return;
}
```

### B. 使用 RegisterLookupHelper (推薦)

`RegisterLookupHelper` 封裝了遍歷樹狀結構的邏輯，讓代碼更簡潔。

#### 1. 透過位址查找暫存器
```csharp
using GmtTestTool.Helpers;

uint targetAddr = 0x0014; // 絕對位址
var tree = registerViewViewModel.RegisterTree;

RegisterModel? register = RegisterLookupHelper.FindRegisterByAddress(tree, targetAddr);

if (register != null)
{
    // 取得暫存器成功
}
```

#### 2. 透過位址與索引/名稱查找欄位
```csharp
// 方式一：透過索引 (例如第 0 個欄位)
FieldModel? fieldByIndex = RegisterLookupHelper.FindFieldByAddressAndIndex(tree, targetAddr, 0);

// 方式二：透過名稱 (不區分大小寫)
FieldModel? fieldByName = RegisterLookupHelper.FindFieldByAddressAndName(tree, targetAddr, "ENABLE");

if (fieldByName != null)
{
    fieldByName.Value = true; // 修改欄位，暫存器數值會同步更新
}
```

#### 3. 取得 UI ViewModel 項目
如果您需要控制 UI 行為（例如選中某個節點或展開它）：
```csharp
RegisterItemViewModel? itemVM = RegisterLookupHelper.FindRegisterViewModelByAddress(tree, targetAddr);
if (itemVM != null)
{
    itemVM.IsSelected = true;
    itemVM.IsExpanded = true;
}
```


