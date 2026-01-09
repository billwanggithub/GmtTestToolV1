# Draggable Canvas Layout Implementation Guide

本指南詳細說明如何在 WPF 應用程式中實作「可拖曳畫布 (Draggable Canvas)」佈局。此架構參考自 `M8322caTestUserControl.xaml` 的實作，專為需要自由佈局、動態物件管理且具備操作模式（User/Engineering Mode）區隔的場景設計。

## 1. 核心架構 (Core Architecture)

此佈局模式的核心在於利用 `ListBox` 的資料綁定優勢，配合 `Canvas` 的絕對定位能力。

*   **View (XAML)**: 使用 `ListBox`，將其 `ItemsPanel` 替換為 `Canvas`。
*   **ViewModel**: 維護一個 `ObservableCollection<RegisterItemViewModel>`，每個項目包含座標 (`X`, `Y`) 與尺寸 (`Width`, `Height`)。
*   **Interaction**: 透過 `Code-Behind` 處理滑鼠拖曳事件，並根據 `User Mode` 狀態鎖定互動。

---

## 2. XAML 實作細節

### 2.1 ListBox 佈局設定
將 `ListBox` 轉化為畫布容器的關鍵在於 `ItemsPanel` 與 `ItemContainerStyle`。

```xml
<ListBox x:Name="CanvasListBox" 
         ItemsSource="{Binding VisualItems}"
         ItemTemplateSelector="{StaticResource MyItemTemplateSelector}">
    
    <!-- 1. 將佈局容器改為 Canvas -->
    <ListBox.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Background="White" MouseLeftButtonDown="Canvas_MouseLeftButtonDown"/>
        </ItemsPanelTemplate>
    </ListBox.ItemsPanel>

    <!-- 2. 綁定 Item 的座標與尺寸 -->
    <ListBox.ItemContainerStyle>
        <Style TargetType="ListBoxItem">
            <Setter Property="Canvas.Left" Value="{Binding X, Mode=TwoWay}"/>
            <Setter Property="Canvas.Top" Value="{Binding Y, Mode=TwoWay}"/>
            <Setter Property="Width" Value="{Binding Width, Mode=TwoWay}"/>
            <Setter Property="Height" Value="{Binding Height, Mode=TwoWay}"/>
            
            <!-- 重要：確保內容填充容器，否則 Plot 等控制項可能因尺寸為 0 而不顯示 -->
            <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
            <Setter Property="VerticalContentAlignment" Value="Stretch"/>
            
            <!-- 重定義 Template 以實作「User Mode 隱形效果」 -->
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="ListBoxItem">
                        <Border x:Name="OuterBorder" 
                                Background="Transparent" 
                                Padding="{TemplateBinding Padding}">
                            <ContentPresenter />
                        </Border>
                        <ControlTemplate.Triggers>
                            <!-- 僅在非 User Mode (Engineering) 下顯示 Hover/Selection 背景 -->
                            <MultiDataTrigger>
                                <MultiDataTrigger.Conditions>
                                    <Condition Binding="{Binding IsMouseOver, RelativeSource={RelativeSource Self}}" Value="True"/>
                                    <Condition Binding="{Binding DataContext.IsUserMode, RelativeSource={RelativeSource AncestorType=UserControl}}" Value="False"/>
                                </MultiDataTrigger.Conditions>
                                <Setter TargetName="OuterBorder" Property="Background" Value="#F0F8FF"/>
                                <Setter TargetName="OuterBorder" Property="BorderBrush" Value="#AADDFF"/>
                                <Setter TargetName="OuterBorder" Property="BorderThickness" Value="1"/>
                            </MultiDataTrigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </ListBox.ItemContainerStyle>
</ListBox>
```

### 2.2 DataTemplates (物件樣板)
針對不同類型的物件（數值欄位、圖表）定義專屬樣板。

*   **欄位樣板 (Field)**: 簡潔，無邊框，直接顯示內容。
*   **圖表樣板 (Plot)**: 包含一個 **Header (Drag Handle)**，讓使用者可以拖曳整個複雜控制項而不影響內部互動。

```xml
<DataTemplate x:Key="CanvasPlotTemplate">
    <Grid Background="White">
        <Border BorderBrush="#CCC" BorderThickness="1">
            <DockPanel LastChildFill="True">
                <!-- 拖曳手柄 (Drag Handle) -->
                <Border DockPanel.Dock="Top" Background="#EEE" Cursor="SizeAll" Padding="5,2">
                    <TextBlock Text="{Binding DisplayName}" FontWeight="Bold"/>
                </Border>
                <!-- 實際內容 -->
                <scott:WpfPlot Name="MyPlot" ... />
            </DockPanel>
        </Border>
    </Grid>
</DataTemplate>
```

---

## 3. Code-Behind 拖曳邏輯

為了效能與精確控制，拖曳邏輯建議在 View 層 (`.xaml.cs`) 實作。

### 3.1 關鍵事件處理
*   **`PreviewMouseLeftButtonDown`**: 判斷是否開始拖曳。
    *   **User Mode 檢查**: 若為 User Mode，直接返回（禁止移動）。
    *   **衝突排除**: 若點擊的是 `TextBox`、`Button` 或 `Plot` 內部區域，則不啟動拖曳（保留該控制項的原生行為）。
    *   **啟動拖曳**: 記錄起始點，並呼叫 `CaptureMouse()`。

```csharp
private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    // 1. 模式檢查
    if (DataContext is MyViewModel vm && vm.IsUserMode) return;

    // 2. 衝突排除 (點擊互動元件不拖曳)
    DependencyObject source = (DependencyObject)e.OriginalSource;
    if (FindVisualParent<TextBox>(source) != null || FindVisualParent<Button>(source) != null) return;
    
    // 3. 圖表特殊處理 (只允許拖曳 Header)
    // 若點擊的是 Plot 本體但不是 Header，則不拖曳
    if (FindVisualParent<WpfPlot>(source) != null) return; 

    // 4. 啟動拖曳
    var item = FindVisualParent<ListBoxItem>(source);
    if (item != null && item.DataContext is RegisterItemViewModel data)
    {
        _dragStartPoint = e.GetPosition(CanvasListBox);
        _initialX = data.X;
        _initialY = data.Y;
        _isDragging = true;
        // ItemContainerStyle 已綁定 X/Y，無需手動更新 Transform
    }
}
```

*   **`PreviewMouseMove`**: 計算位移並更新 ViewModel 資料。
```csharp
private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
{
    if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
    {
        // 取得當前 Item Context
        // 計算 Delta: currentPoint - _dragStartPoint
        // 更新: data.X = _initialX + deltaX
    }
}
```

---

## 4. 完整範本 (Scaffold)

若要建立新的可拖曳視圖，請複製並修改以下範本。

### 4.1 ViewModel 範本
```csharp
public partial class DraggableCanvasViewModel : ObservableObject
{
    private readonly IOperationModeService _modeService;
    public ObservableCollection<CanvasItemViewModel> Items { get; } = new();
    public bool IsUserMode => _modeService.CurrentMode == OperationMode.UserMode;

    public DraggableCanvasViewModel(IOperationModeService modeService)
    {
        _modeService = modeService;
        _modeService.PropertyChanged += (s, e) => 
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
                OnPropertyChanged(nameof(IsUserMode));
        };
    }
}
```

### 4.2 Item ViewModel 範本
確保實作 `INotifyPropertyChanged` 以支援雙向綁定。
```csharp
public partial class CanvasItemViewModel : ObservableObject
{
    [ObservableProperty] double _x;
    [ObservableProperty] double _y;
    [ObservableProperty] double _width;
    [ObservableProperty] double _height;
    // ... 其他業務屬性
}
```

---

## 5. 常見問題與解決方案

### Q1: 為什麼 User Mode 下滑鼠移過去沒有反應？
**A:** 這是設計好的行為。在 `ListBox.ItemContainerStyle` 的 `ControlTemplate` 中使用了 `MultiDataTrigger`，只有當 `IsUserMode == False` 時，Hover 觸發器才會生效並改變背景色。

### Q2: 為什麼無法拖曳圖表？
**A:** 請確認您是否點擊了圖表的 **Header (Drag Handle)** 區域。直接點擊圖表內容區 (WpfPlot) 會被視為圖表操作 (Zoom/Pan)，Code-behind 中的邏輯會排除這種情況以避免衝突。

### Q3: 為什麼 TextBox 無法輸入？
**A:** 請檢查 `PreviewMouseLeftButtonDown` 中的衝突排除邏輯。必須明確檢查 `OriginalSource` 是否為 `TextBox`，若是則直接 `return`，讓事件繼續傳遞給 TextBox 處理。

### Q4: 為什麼圖表 (Plot) 是隱形的或只看到 Header？
**A:** 這通常是因為 `ListBoxItem` 的內容對齊預設為 `Left/Top`。當您手動指定 `ListBoxItem` 的 `Width/Height` 時，內部的 `WpfPlot` 若沒有設定 `HorizontalContentAlignment="Stretch"`，可能會塌陷至零尺寸。請確保 `ItemContainerStyle` 中包含 `Stretch` 設定。
