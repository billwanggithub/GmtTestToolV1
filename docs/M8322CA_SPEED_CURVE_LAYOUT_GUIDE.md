# M8322CA Speed Curve Layout Guide (XAML Pattern)

本文件說明 M8322CA Speed Curve 控制項 (COP, CCO, OOO, COO) 的 XAML 佈局規則與實作模式。此模式採用 **"ListBox + Canvas"** 組合，並透過 **"Viewbox Nesting"** 技術達成精確的絕對定位、等比例縮放與高度統一。

## 1. 核心佈局規則 (Standard Layout Rules)

為了確保介面美觀且具備一致的互動行為，所有視圖物件必須遵循以下規範：

### 1.1 高度與尺寸規範
*   **統一高度**: 所有暫存器欄位物件 (Field) 與自定義顯示物件 (如 RPM 顯示、ComboBox) 的容器初始高度均設定為 **40px**。
*   **例外項目**: 
    *   **繪圖區 (WpfPlot)**: 尺寸由 XAML 獨立定義 (通常為 680x450)。
    *   **狀態彙整區 (Status Box)**: 高度設定為 **80px** (雙行佈局)。
*   **參考寬度**: 側邊欄位通常設定為 **220px**。

### 1.2 垂直對齊規範
*   所有內部的 `TextBlock` 與 `TextBox` 必須設定 **`VerticalAlignment="Center"`**，確保標籤與數值在 40px 的空間中完美居中。

---

## 2. 核心容器模式 (Core Container Pattern)

### 2.1 結構層次
採用 `ListBox` 作為 Canvas 容器，並在每個 `ListBoxItem` 中使用 `Viewbox` 進行封裝。

```xml
<ListBox x:Name="CanvasListBox">
    <ListBox.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Width="1000" Height="700" Background="Transparent" />
        </ItemsPanelTemplate>
    </ListBox.ItemsPanel>

    <!-- 範例：一個標準物件容器 -->
    <ListBoxItem Canvas.Left="10" Canvas.Top="220" Width="220" Height="40">
        <Viewbox Stretch="Fill">
            <!-- 內部的 Panel 必須設定固定的參考尺寸 (Source Size) -->
            <DockPanel Width="220" Height="40">
                <TextBlock VerticalAlignment="Center" ... />
                <TextBox VerticalAlignment="Center" ... />
            </DockPanel>
        </Viewbox>
    </ListBoxItem>
</ListBox>
```

---

## 3. 資源定義 (Resources)

### 3.1 CanvasFieldTemplate (欄位物件範本)
為了讓暫存器欄位在縮放時保持比例且高度一致，範本中必須明確設定 `Width` 與 `Height`：

```xml
<DataTemplate x:Key="CanvasFieldTemplate">
    <Viewbox Stretch="Fill">
        <ContentControl
            Width="220"
            Height="40"
            Content="{Binding}"
            ContentTemplate="{StaticResource SimpleFieldNodeTemplate}" />
    </Viewbox>
</DataTemplate>
```
*   **為什麼要設 Width/Height?**: `SimpleFieldNodeTemplate` 內含長度不一的文字，若不固定寬高，`Viewbox` 會根據文字長度產生不同的縮放比例，導致視覺上的高度不一。

### 3.2 統一樣式 (Style)
所有文字框應套用 **`RegisterTextBoxStyle`** 以消除 Padding 導致的微小高度偏差。

---

## 4. 實作模式 (Implementation Pattern)

### 4.1 直接欄位綁定
```xml
<ListBoxItem x:Name="YP2_Container" 
             Canvas.Left="10" Canvas.Top="25" Width="220" Height="40"
             Content="{Binding Field0800}" 
             ContentTemplate="{StaticResource CanvasFieldTemplate}"/>
```

### 4.2 複合控制項 (如 RPM 顯示)
```xml
<ListBoxItem x:Name="RP2_Rpm_Container" Canvas.Left="10" Canvas.Top="220" Width="220" Height="40">
    <Viewbox Stretch="Fill">
        <DockPanel Width="220" Height="40">
            <TextBlock Text="RP2" VerticalAlignment="Center" ... />
            <TextBox Style="{StaticResource RegisterTextBoxStyle}" 
                     VerticalAlignment="Center" ... />
        </DockPanel>
    </Viewbox>
</ListBoxItem>
```

### 4.3 狀態彙整區 (Status Box)
```xml
<ListBoxItem x:Name="border_Container" Canvas.Left="10" Canvas.Top="550" Width="520" Height="80">
    <Viewbox Stretch="Fill">
        <StackPanel Orientation="Horizontal" Width="520" Height="80">
            <!-- 雙行佈局內容 -->
        </StackPanel>
    </Viewbox>
</ListBoxItem>
```

### 4.4 圖形示意物件 (Image Scaling)
當頁面包含 Datasheet 的電路圖或時序圖時，必須同樣使用 `Viewbox` 封裝，以確保縮放比例與控制項同步：

```xml
<ListBoxItem x:Name="L_Floating_Img" Canvas.Left="20" Canvas.Top="60" Width="420" Height="180">
    <Viewbox Stretch="Fill">
        <Image Source="..." Width="420" Height="180" Stretch="Uniform"/>
    </Viewbox>
</ListBoxItem>
```

---

## 5. 拖拽與縮放互動 (Interaction)

### 5.1 編輯模式
當 ViewModel 的 `IsEditMode` 為 True 時，`DraggableItemStyle` 會觸發：
1.  顯示 **Orange 框線** 與 **背景色**。
2.  顯示右下角的 **ResizeThumb**。
3.  允許使用者直接在畫布上拖拽 `ListBoxItem` 以調整 `Canvas.Left/Top`。

### 5.2 縮放機制
由於物件包裹在 `Viewbox Stretch="Fill"` 中，當使用者拉動 `ResizeThumb` 改變 `ListBoxItem` 的 `Width/Height` 時，內部的控制項會隨之等比例放大或縮小。

---

## 6. 互動邏輯實作 (Interaction Implementation)

為了支援物件的拖拽與縮放，Code-behind (`.xaml.cs`) 必須實作相關的滑鼠事件處理。

### 6.1 物件拖拽 (Drag Logic)
拖拽功能由 `ListBox` 的 `PreviewMouse` 事件驅動：

1.  **按下滑鼠 (`PreviewMouseLeftButtonDown`)**:
    *   檢查 `IsEditMode` 是否啟用。
    *   **排除互動控制項**: 呼叫 `IsInteractive()` 檢查點擊目標是否為 `TextBox`、`ComboBox` 或 `Thumb`。如果是，則**不觸發拖拽**以允許正常輸入。
    *   記錄初始滑鼠位置與物件的 `Canvas.Left/Top`。
2.  **移動滑鼠 (`PreviewMouseMove`)**:
    *   計算滑鼠位移量 (Delta)。
    *   更新 `Canvas.SetLeft` 與 `Canvas.SetTop`。
3.  **放開滑鼠 (`PreviewMouseLeftButtonUp`)**:
    *   結束拖拽狀態。

### 6.2 物件縮放 (Resize Logic)
縮放功能透過 `ListBoxItem` 樣板中的 `ResizeThumb` 實作：

*   **DragDelta 事件**: 監聽手柄的移動。
*   **比例補償**: 由於外層有 `Viewbox`，縮放時必須呼叫 `GetScaleFactors()` 來修正位移量，否則縮放速度會與滑鼠不一致。

```csharp
private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
{
    var (scaleX, scaleY) = GetScaleFactors();
    double deltaX = e.HorizontalChange / scaleX;
    double deltaY = e.VerticalChange / scaleY;
    
    item.Width += deltaX;
    item.Height += deltaY;
}
```

## 7. 比例換算與修正 (Scale Compensation)

當整個視圖位於 `Viewbox` 內時，畫布的像素座標與螢幕實際像素不對等。必須透過以下方法取得縮放比例：

```csharp
private (double ScaleX, double ScaleY) GetScaleFactors()
{
    if (MainViewbox.Child is FrameworkElement content)
    {
        double scaleX = MainViewbox.ActualWidth / content.ActualWidth;
        double scaleY = MainViewbox.ActualHeight / content.ActualHeight;
        return (scaleX, scaleY);
    }
    return (1.0, 1.0);
}
```

## 8. 佈局匯出 (Layout Exporting)

為了方便開發者將視覺調整後的座標存回程式碼，視圖應實作 `ExportLayout()` 方法：

*   遍歷 `CanvasListBox.Items`。
*   讀取每個項目的 `Canvas.Left`, `Canvas.Top`, `Width`, `Height`。
*   產生對應的 XAML 標籤字串，供開發者貼回 XAML 檔案。

