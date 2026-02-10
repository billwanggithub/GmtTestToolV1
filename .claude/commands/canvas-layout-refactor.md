---
description: 將任意 UserControl 轉換為可拖曳/縮放的 Canvas 佈局系統
---

# Canvas Layout Refactor

將目標 UserControl 轉換為使用 Viewbox → ListBox → Canvas 的可拖曳/縮放佈局。

**目標檔案**: $ARGUMENTS (UserControl 的 XAML 路徑，例如 `Views/M8322ca/SomeControl.xaml`)

---

## 前提條件

- 目標必須是一個 UserControl（.xaml + .xaml.cs）
- 對應的 ViewModel 必須存在（用於 `IsEditMode` 綁定）
- `Helpers/CanvasEditBehavior.cs` 已存在於專案中
- `Resources/RegisterTemplates.xaml` 中已定義 `CanvasFieldTemplate`（全域資源）

---

## 步驟 1：分析目標 XAML

1. 讀取目標 XAML 檔案和對應的 code-behind
2. 識別所有需要成為獨立可拖曳項目的子元素
3. 記錄每個子元素的：
   - 目前的大概位置和尺寸
   - 內容類型（RegisterItemViewModel 綁定、Image、自訂內容等）
   - `x:Name`（如果有的話）
4. 識別對應的 ViewModel 類別名稱（從 `d:DataContext` 或 code-behind 推斷）

---

## 步驟 2：在 UserControl.Resources 加入 DraggableItemStyle

在 `<UserControl.Resources>` 中加入以下完整的 Style。如果已經有 `<ResourceDictionary>`，合併進去；如果沒有，建立一個。

```xml
<Style x:Key="DraggableItemStyle" TargetType="ListBoxItem">
    <Setter Property="Padding" Value="0" />
    <Setter Property="Background" Value="Transparent" />
    <Setter Property="BorderThickness" Value="0" />
    <Setter Property="HorizontalContentAlignment" Value="Stretch" />
    <Setter Property="VerticalContentAlignment" Value="Stretch" />
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="ListBoxItem">
                <Grid>
                    <Border
                        x:Name="OuterBorder"
                        Background="{TemplateBinding Background}"
                        BorderBrush="Transparent"
                        BorderThickness="1">
                        <ContentPresenter />
                    </Border>

                    <!--  Resize Thumb at Bottom-Right  -->
                    <Thumb
                        x:Name="ResizeThumb"
                        Width="10"
                        Height="10"
                        HorizontalAlignment="Right"
                        VerticalAlignment="Bottom"
                        Cursor="SizeNWSE"
                        DragDelta="ResizeThumb_DragDelta"
                        Visibility="Collapsed">
                        <Thumb.Template>
                            <ControlTemplate>
                                <Border Background="#88CCFF" CornerRadius="2" />
                            </ControlTemplate>
                        </Thumb.Template>
                    </Thumb>
                </Grid>
                <ControlTemplate.Triggers>
                    <MultiDataTrigger>
                        <MultiDataTrigger.Conditions>
                            <Condition Binding="{Binding IsMouseOver, RelativeSource={RelativeSource Self}}" Value="True" />
                            <Condition Binding="{Binding DataContext.IsEditMode, RelativeSource={RelativeSource AncestorType=UserControl}}" Value="True" />
                        </MultiDataTrigger.Conditions>
                        <Setter TargetName="OuterBorder" Property="BorderBrush" Value="#88CCFF" />
                        <Setter TargetName="OuterBorder" Property="Background" Value="#1088CCFF" />
                        <Setter TargetName="OuterBorder" Property="Cursor" Value="SizeAll" />
                    </MultiDataTrigger>
                    <DataTrigger Binding="{Binding DataContext.IsEditMode, RelativeSource={RelativeSource AncestorType=UserControl}}" Value="True">
                        <Setter TargetName="ResizeThumb" Property="Visibility" Value="Visible" />
                    </DataTrigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 確認 xmlns 宣告

確保 UserControl 根元素包含：
```xml
xmlns:helpers="clr-namespace:GmtTestTool.Helpers"
```

---

## 步驟 3：將內容包裹在 Viewbox → ListBox → Canvas 結構中

把原有的 UserControl 內容全部替換為以下結構框架：

```xml
<Viewbox x:Name="MainViewbox" Stretch="Uniform" VerticalAlignment="Top" HorizontalAlignment="Left">
    <ListBox
        x:Name="CanvasListBox"
        Padding="0"
        Background="White"
        BorderThickness="0"
        ItemContainerStyle="{StaticResource DraggableItemStyle}"
        helpers:CanvasEditBehavior.EnableDeleteKey="True"
        PreviewMouseLeftButtonDown="ListBox_PreviewMouseLeftButtonDown"
        PreviewMouseLeftButtonUp="ListBox_PreviewMouseLeftButtonUp"
        PreviewMouseMove="ListBox_PreviewMouseMove"
        ScrollViewer.HorizontalScrollBarVisibility="Disabled"
        ScrollViewer.VerticalScrollBarVisibility="Disabled">

        <ListBox.ItemsPanel>
            <ItemsPanelTemplate>
                <Canvas
                    Width="{CANVAS_WIDTH}"
                    Height="{CANVAS_HEIGHT}"
                    Background="Transparent" />
            </ItemsPanelTemplate>
        </ListBox.ItemsPanel>

        <!-- Items go here (Step 4) -->

    </ListBox>
</Viewbox>
```

**Canvas 尺寸計算**：在步驟 4 完成後，根據所有 ListBoxItem 的位置 + 尺寸計算 bounding box，然後加上 20px padding。公式：
- `CANVAS_WIDTH = max(item.Left + item.Width) + 20`
- `CANVAS_HEIGHT = max(item.Top + item.Height) + 20`

---

## 步驟 4：將每個子元素轉換為 ListBoxItem

### 4a. 綁定到 RegisterItemViewModel 的欄位（使用 CanvasFieldTemplate）

```xml
<ListBoxItem
    x:Name="{FIELD_NAME}_Field"
    Canvas.Left="{X}"
    Canvas.Top="{Y}"
    Width="220"
    Height="30"
    Content="{Binding FieldXXYY}"
    ContentTemplate="{StaticResource CanvasFieldTemplate}" />
```

- `CanvasFieldTemplate` 是全域資源（定義在 `Resources/RegisterTemplates.xaml`）
- **內部結構**：`Viewbox Stretch="Fill"` 包裹 `Width=CanvasFieldWidth, Height=40` 的內容
- 容器尺寸：**Width=220, Height=30**（Viewbox 將 350×40 縮放到 220×30）
- 如果需要不同寬度，在 `UserControl.Resources` 覆蓋 `CanvasFieldWidth`：
  ```xml
  <sys:Double x:Key="CanvasFieldWidth">350</sys:Double>
  ```
  並確保加入 `xmlns:sys="clr-namespace:System;assembly=mscorlib"`

### 4b. Image 內容

```xml
<ListBoxItem
    x:Name="{DESCRIPTION}Image_Container"
    Canvas.Left="{X}"
    Canvas.Top="{Y}"
    Width="{W}"
    Height="{H}">
    <Image Source="pack://application:,,,/Assets/{IMAGE_FILE}" Stretch="Uniform" />
</ListBoxItem>
```

- 圖片不受對齊規則約束，尺寸和位置自由設定
- 圖片放置在其關聯欄位的下方，Top = 關聯欄位.Top + 關聯欄位.Height + 2

### 4c. 自訂內容（ComboBox、DockPanel 等）

⚠️ **關鍵：必須與 CanvasFieldTemplate 使用相同的 Viewbox 縮放比例**

`CanvasFieldTemplate` 的內部結構是 `Viewbox Stretch="Fill"` 包裹 `Width=CanvasFieldWidth(350), Height=40`。
自訂內容**必須**使用相同的 `Width` 和 `Height`，否則文字和控件會比其他欄位更大或更小。

```xml
<ListBoxItem
    x:Name="{DESCRIPTION}_Container"
    Canvas.Left="{X}"
    Canvas.Top="{Y}"
    Width="220"
    Height="30">
    <Viewbox Stretch="Fill">
        <DockPanel Width="{StaticResource CanvasFieldWidth}" Height="40">
            <TextBlock
                Width="210"
                DockPanel.Dock="Left"
                Style="{StaticResource PurpleLabelStyle}"
                Text="標籤文字" />
            <ComboBox VerticalContentAlignment="Center"
                      SelectedIndex="{Binding SomeProperty, Mode=TwoWay}">
                <ComboBoxItem Content="Option A" />
                <ComboBoxItem Content="Option B" />
            </ComboBox>
        </DockPanel>
    </Viewbox>
</ListBoxItem>
```

**錯誤範例**（會導致控件比其他欄位更大）：
```xml
<!-- ❌ 錯誤：DockPanel 使用任意尺寸，Viewbox 縮放比例不同 -->
<Viewbox Stretch="Fill">
    <DockPanel Width="220" Height="40">  <!-- 220≠350，縮放比例不同 -->
```

```xml
<!-- ❌ 錯誤：沒有 Viewbox，控件以原始尺寸渲染 -->
<DockPanel>
    <TextBlock ... />  <!-- 原始大小，比 CanvasFieldTemplate 內的文字大 -->
</DockPanel>
```

**規則總結**：
1. 外層 ListBoxItem: `Width="220" Height="30"`（與 CanvasFieldTemplate 欄位相同）
2. 內層 Viewbox: `Stretch="Fill"`
3. 內層 DockPanel: `Width="{StaticResource CanvasFieldWidth}" Height="40"`（與 CanvasFieldTemplate 內部相同）
4. 標籤 TextBlock Width 根據文字長度調整（約 160~210），佔 CanvasFieldWidth 的比例

### 4d. 文字標籤

```xml
<ListBoxItem
    x:Name="{DESCRIPTION}_Label"
    Canvas.Left="{X}"
    Canvas.Top="{Y}"
    Width="{W}"
    Height="30">
    <TextBlock Text="Section Title" FontWeight="Bold" FontSize="14" />
</ListBoxItem>
```

### 命名規則

- 欄位：`{FieldName}_Field`（例如 `FloatingOption_Field`）
- 圖片：`{Description}Image_Container`
- 自訂控件：`{Description}_Container`
- 標籤：`{Description}_Label`
- 所有 `x:Name` 必須唯一（用於 ExportLayout/ImportLayout）

---

## 步驟 4.5：佈局對齊規則

⚠️ **除了圖片外，所有欄位必須左右及上下對齊**

### 統一行列網格

所有欄位（CanvasFieldTemplate 和自訂內容）使用統一的行列網格：

- **左欄**: `Canvas.Left="10"`, `Width="220"`
- **右欄**: `Canvas.Left="280"`, `Width="220"`
- **統一行高**: `Height="30"`
- **統一行距 (pitch)**: `32`（30px 高度 + 2px 間距）
- **起始行**: `Canvas.Top="5"`

### 水平對齊

同一行的左右欄位必須有**相同的 Top 值**：

```xml
<!--  Row 0  Top=5  -->
<ListBoxItem Canvas.Left="10"  Canvas.Top="5" ... />  <!-- 左 -->
<ListBoxItem Canvas.Left="280" Canvas.Top="5" ... />  <!-- 右 -->

<!--  Row 1  Top=37  -->
<ListBoxItem Canvas.Left="10"  Canvas.Top="37" ... /> <!-- 左 -->
<ListBoxItem Canvas.Left="280" Canvas.Top="37" ... /> <!-- 右 -->
```

### 垂直等距

欄位之間的間距必須一致（pitch=32）：

```
Top 計算公式：Top(n) = Top(0) + n × pitch
    Row 0: Top = 5
    Row 1: Top = 5 + 32 = 37
    Row 2: Top = 5 + 64 = 69
    Row 3: Top = 5 + 96 = 101
    ...
```

### 圖片例外

圖片不受對齊規則約束，但應遵循以下原則：
- 圖片 Top = 上方欄位.Top + 上方欄位.Height + 2（緊接在關聯欄位下方）
- 圖片下方的下一個欄位 Top = 圖片.Top + 圖片.Height + 2
- 左右欄位的圖片應盡量在**相同的行**開始，維持視覺對稱

### XAML 組織方式

按**行**排列 ListBoxItem（左右並列），而非按欄分組：

```xml
<!--  Row 0  Top=5  -->
<ListBoxItem Canvas.Left="10"  Canvas.Top="5" ... />   <!-- 左欄 -->
<ListBoxItem Canvas.Left="280" Canvas.Top="5" ... />   <!-- 右欄 -->

<!--  Row 1  Top=37  (Left: image, Right: field)  -->
<ListBoxItem Canvas.Left="10"  Canvas.Top="37" ...>    <!-- 左欄圖片 -->
    <Image ... />
</ListBoxItem>
<ListBoxItem Canvas.Left="280" Canvas.Top="37" ... />  <!-- 右欄欄位 -->

<!--  Row 5  Top=197  -->
<ListBoxItem Canvas.Left="10"  Canvas.Top="197" ... /> <!-- 左欄 -->
<ListBoxItem Canvas.Left="280" Canvas.Top="197" ... /> <!-- 右欄 -->
```

### 佈局計算範例

左欄 7 fields + 2 images，右欄 10 fields + 1 image：

```
Top   Left (x=10)              Right (x=280)
───── ──────────────────────── ────────────────────────
  5   Field A                  Field X
 37   ┌Image (h60)             Field Y
 69   │                        Field Z
101   Field B                  Field W
133   ┌Image (h60)             ┌Image (h50)
197   Field C                  Field V
229   Field D                  Field U
261   Field E                  Field T
293   Field F                  Field S
325   Field G                  Field R
357                            Field Q
389                            Field P
```

---

## 步驟 5：加入 code-behind 拖曳/縮放邏輯

替換 code-behind 為以下模板，將 `{ControlName}` 和 `{ViewModelType}` 替換為實際值：

```csharp
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views.{Namespace};

public partial class {ControlName} : UserControl
{
    private bool _isDragging;
    private Point _dragStartPoint;
    private double _initialX;
    private double _initialY;
    private ListBoxItem? _draggedItem;

    public {ControlName}()
    {
        InitializeComponent();
    }

    // === Drag Logic ===

    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not {ViewModelType} vm || !vm.IsEditMode) return;

        DependencyObject source = (DependencyObject)e.OriginalSource;
        if (IsInteractive(source)) return;

        _draggedItem = FindVisualParent<ListBoxItem>(source);
        if (_draggedItem != null)
        {
            _dragStartPoint = e.GetPosition(CanvasListBox);
            _initialX = Canvas.GetLeft(_draggedItem);
            _initialY = Canvas.GetTop(_draggedItem);

            if (double.IsNaN(_initialX)) _initialX = 0;
            if (double.IsNaN(_initialY)) _initialY = 0;

            _isDragging = true;
            CanvasListBox.SelectedItem = _draggedItem;
            _draggedItem.Focus();
            e.Handled = true;
        }
    }

    private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed && _draggedItem != null)
        {
            Point currentPoint = e.GetPosition(CanvasListBox);
            double deltaX = currentPoint.X - _dragStartPoint.X;
            double deltaY = currentPoint.Y - _dragStartPoint.Y;

            Canvas.SetLeft(_draggedItem, _initialX + deltaX);
            Canvas.SetTop(_draggedItem, _initialY + deltaY);
        }
    }

    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _draggedItem = null;
    }

    // === Resize Logic ===

    private (double ScaleX, double ScaleY) GetScaleFactors()
    {
        if (MainViewbox.Child is FrameworkElement content && content.ActualWidth > 0 && content.ActualHeight > 0)
        {
            double scaleX = MainViewbox.ActualWidth / content.ActualWidth;
            double scaleY = MainViewbox.ActualHeight / content.ActualHeight;
            return (scaleX, scaleY);
        }
        return (1.0, 1.0);
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is not {ViewModelType} vm || !vm.IsEditMode) return;

        if (sender is Thumb thumb)
        {
            var item = FindVisualParent<ListBoxItem>(thumb);
            if (item != null)
            {
                var (scaleX, scaleY) = GetScaleFactors();
                if (scaleX <= 0) scaleX = 1;
                if (scaleY <= 0) scaleY = 1;

                double deltaX = e.HorizontalChange / scaleX;
                double deltaY = e.VerticalChange / scaleY;

                double currentW = double.IsNaN(item.Width) ? item.ActualWidth : item.Width;
                double currentH = double.IsNaN(item.Height) ? item.ActualHeight : item.Height;

                double newWidth = currentW + deltaX;
                double newHeight = currentH + deltaY;

                if (newWidth > 20) item.Width = newWidth;
                if (newHeight > 20) item.Height = newHeight;
            }
        }
    }

    // === Interactive Element Detection ===

    private static bool IsInteractive(DependencyObject source)
    {
        if (source == null) return false;
        if (FindVisualParent<ComboBox>(source) != null) return true;
        if (FindVisualParent<TextBox>(source) != null) return true;
        if (FindVisualParent<Button>(source) != null) return true;
        if (FindVisualParent<CheckBox>(source) != null) return true;
        if (FindVisualParent<Thumb>(source) != null) return true;
        return false;
    }

    // === Export / Import Layout ===

    public string ExportLayout()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<!-- GmtTestTool Layout Export ({ControlName}) -->");
        sb.AppendLine("<Viewbox xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"");
        sb.AppendLine("         xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
        sb.AppendFormat("         Stretch=\"{0}\">\n", MainViewbox.Stretch);

        foreach (var item in CanvasListBox.Items)
        {
            if (item is ListBoxItem lbi && !string.IsNullOrEmpty(lbi.Name))
            {
                double left = Canvas.GetLeft(lbi);
                double top = Canvas.GetTop(lbi);
                double width = lbi.ActualWidth > 0 ? lbi.ActualWidth : lbi.Width;
                double height = lbi.ActualHeight > 0 ? lbi.ActualHeight : lbi.Height;

                string deleteNote = lbi.Visibility == Visibility.Collapsed
                    ? " <!-- DELETED: remove this item from XAML -->"
                    : "";
                sb.AppendFormat("    <ListBoxItem x:Name=\"{0}\" Canvas.Left=\"{1:F1}\" Canvas.Top=\"{2:F1}\" Width=\"{3:F1}\" Height=\"{4:F1}\" />{5}\n",
                    lbi.Name, left, top, width, height, deleteNote);
            }
        }

        sb.AppendLine("</Viewbox>");
        return sb.ToString();
    }

    public void ImportLayout(string xaml)
    {
        try
        {
            var matches = System.Text.RegularExpressions.Regex.Matches(xaml,
                @"<ListBoxItem\s+x:Name=""([^""]+)""\s+Canvas\.Left=""([^""]+)""\s+Canvas\.Top=""([^""]+)""\s+Width=""([^""]+)""\s+Height=""([^""]+)""");

            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                string name = match.Groups[1].Value;
                if (double.TryParse(match.Groups[2].Value, out double left) &&
                    double.TryParse(match.Groups[3].Value, out double top) &&
                    double.TryParse(match.Groups[4].Value, out double width) &&
                    double.TryParse(match.Groups[5].Value, out double height))
                {
                    if (FindName(name) is ListBoxItem element)
                    {
                        Canvas.SetLeft(element, left);
                        Canvas.SetTop(element, top);
                        element.Width = width;
                        element.Height = height;
                    }
                }
            }
        }
        catch
        {
            // Layout import is non-critical
        }
    }

    // === Helpers ===

    private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null && child is not T)
        {
            child = VisualTreeHelper.GetParent(child);
        }
        return child as T;
    }
}
```

---

## 步驟 6：確認 ViewModel 支援 IsEditMode

檢查目標 ViewModel 是否已有 `IsEditMode` 屬性。如果沒有，加入：

```csharp
[ObservableProperty]
private bool _isEditMode;
```

ViewModel 必須是 `partial class`（CommunityToolkit.Mvvm 需求）。

---

## 步驟 7：計算 Canvas 尺寸

完成所有 ListBoxItem 配置後，掃描所有項目：

1. 對每個項目，計算 `right = Canvas.Left + Width` 和 `bottom = Canvas.Top + Height`
2. `Canvas Width = max(right 值) + 20`
3. `Canvas Height = max(bottom 值) + 20`
4. 更新 XAML 中的 `<Canvas Width="..." Height="...">`

---

## 步驟 8：驗證

1. **建置**: `dotnet build` 確認無編譯錯誤
2. **執行**: 啟動應用程式，導航到轉換後的控制項
3. **功能測試**:
   - 正常模式：控制項正常顯示，拖曳被禁用
   - Edit Mode：開啟 `IsEditMode` 後可拖曳和縮放
   - Delete：Edit Mode 下選中項目按 Delete 鍵可隱藏
   - Export：呼叫 `ExportLayout()` 取得 XAML 快照
   - Import：將 exported XAML 傳入 `ImportLayout()` 可還原佈局

---

## Export 格式規格

```xml
<!-- GmtTestTool Layout Export (ControlName) -->
<Viewbox xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
         Stretch="Uniform">
    <ListBoxItem x:Name="Field1_Field" Canvas.Left="10.0" Canvas.Top="10.0" Width="220.0" Height="40.0" />
    <ListBoxItem x:Name="Field2_Field" Canvas.Left="10.0" Canvas.Top="60.0" Width="220.0" Height="40.0" />
    <ListBoxItem x:Name="DeletedItem_Container" Canvas.Left="0.0" Canvas.Top="0.0" Width="100.0" Height="50.0" /> <!-- DELETED: remove this item from XAML -->
</Viewbox>
```

### 套用 exported 佈局到 XAML

讀取 export 輸出後，更新原始 XAML 中每個 `<ListBoxItem>` 的 `Canvas.Left`、`Canvas.Top`、`Width`、`Height` 屬性值。標記為 `<!-- DELETED -->` 的項目應從 XAML 中移除。

---

## 參考檔案

| 檔案 | 用途 |
|------|------|
| `Views/M8314aa/DriveParametersControl.xaml` | **主要參考**：完整的 Canvas 佈局 XAML |
| `Views/M8314aa/DriveParametersControl.xaml.cs` | **主要參考**：完整的 code-behind 實作 |
| `Views/M8322ca/OutputDriverControl.xaml` | 另一個 Canvas 佈局範例 |
| `Views/M8322ca/OutputDriverControl.xaml.cs` | 另一個 code-behind 範例 |
| `Helpers/CanvasEditBehavior.cs` | Delete 鍵行為（附加屬性） |
| `Resources/RegisterTemplates.xaml` | `CanvasFieldTemplate` 全域資源定義 |
| `Services/Infrastructure/LayoutSerializationService.cs` | 通用佈局序列化服務 |
| `docs/WPF_CANVAS_LAYOUT_GUIDE.md` | Canvas 佈局基礎概念文件 |

---

## 常見問題

### Q: ComboBox/TextBox 在 Edit Mode 下無法操作？
A: `IsInteractive()` 方法負責偵測互動元素並跳過拖曳。確保包含了所有需要的控件類型（ComboBox, TextBox, Button, CheckBox, Thumb）。

### Q: Viewbox 內 Resize 不精確？
A: `GetScaleFactors()` 計算 Viewbox 的縮放比例，`ResizeThumb_DragDelta` 用此比例修正 delta。如果 Viewbox 尚未 layout（ActualWidth == 0），回退到 1.0。

### Q: CanvasFieldTemplate 的內容太寬/太窄？
A: 在 `UserControl.Resources` 中覆蓋 `CanvasFieldWidth` 值：
```xml
<sys:Double x:Key="CanvasFieldWidth">350</sys:Double>
```

### Q: 自訂內容（ComboBox/CheckBox）比其他欄位更大？
A: 自訂內容的 Viewbox 內部尺寸必須與 `CanvasFieldTemplate` 一致（`Width=CanvasFieldWidth, Height=40`）。
常見錯誤：
- 使用 `<DockPanel Width="220" Height="40">` → 縮放比例不同，文字更大
- 沒有 `Viewbox` 包裹 → 控件以原始尺寸渲染，完全不縮放
- 正確做法：`<Viewbox Stretch="Fill"><DockPanel Width="{StaticResource CanvasFieldWidth}" Height="40">`

### Q: 左右欄位沒有對齊？
A: 所有欄位（除圖片外）必須使用統一的行網格。同一行的左右欄位必須有相同的 `Canvas.Top` 值。
使用 pitch=32 計算：`Top(n) = 5 + n × 32`。XAML 按行排列（左右並列），而非按欄分組。
詳見步驟 4.5 的佈局對齊規則。
