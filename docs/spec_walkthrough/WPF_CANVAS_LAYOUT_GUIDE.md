# WPF Canvas 絕對定位佈局指南 (Canvas Absolute Positioning Guide)

本文件說明如何在 WPF 中使用 `Canvas` 進行精確的絕對座標佈局，以及在實際開發中的應用場景與注意事項。

## 1. 基礎概念 (Core Concepts)

`Canvas` 是 WPF 中最基礎的佈局容器，它允許開發者透過指定 `Left` (左) 與 `Top` (上) 座標來決定子元件的確切位置。

### 關鍵屬性 (Attached Properties)
*   **`Canvas.Left`**: 指定元件左側邊緣距離 Canvas 左側的像素距離。
*   **`Canvas.Top`**: 指定元件頂部邊緣距離 Canvas 頂部的像素距離。
*   **`Canvas.Right`**: (較少用) 指定元件右側邊緣距離 Canvas 右側的距離。
*   **`Canvas.Bottom`**: (較少用) 指定元件底部邊緣距離 Canvas 底部的距離。

> **注意**: 通常只使用 `Left/Top` 或 `Right/Bottom` 其中一組，混用可能導致行為不可預期或元件被拉伸。

---

## 2. 實作範例 (Implementation Examples)

### 2.1 基礎 XAML 語法

```xml
<Canvas Width="400" Height="300" Background="#F0F0F0">
    <!-- 紅色方塊：位於 (50, 50) -->
    <Rectangle Canvas.Left="50" Canvas.Top="50"
               Width="100" Height="50" Fill="Red" />

    <!-- 藍色圓形：位於 (200, 100) -->
    <Ellipse Canvas.Left="200" Canvas.Top="100"
             Width="80" Height="80" Fill="Blue" />
             
    <!-- 文字標籤：位於 (50, 120) -->
    <TextBlock Canvas.Left="50" Canvas.Top="120" 
               Text="Hello Canvas!" FontWeight="Bold"/>
</Canvas>
```

### 2.2 搭配 ItemsControl 進行動態佈局

當需要根據資料集合動態產生元件並指定位置時，`Canvas` 常作為 `ItemsPanel` 使用。

```xml
<ItemsControl ItemsSource="{Binding MyItems}">
    <!-- 1. 指定 ItemsPanel 為 Canvas -->
    <ItemsControl.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Width="500" Height="500" Background="White"/>
        </ItemsPanelTemplate>
    </ItemsControl.ItemsPanel>

    <!-- 2. 在 ItemContainerStyle 中綁定座標 -->
    <ItemsControl.ItemContainerStyle>
        <Style TargetType="ContentPresenter">
            <Setter Property="Canvas.Left" Value="{Binding X}" />
            <Setter Property="Canvas.Top" Value="{Binding Y}" />
        </Style>
    </ItemsControl.ItemContainerStyle>

    <!-- 3. 定義每個項目的外觀 -->
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <Ellipse Width="20" Height="20" Fill="Green"/>
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

---

## 3. 實務應用場景 (Use Cases)

1.  **圖表與繪圖 (Diagrams & Plots)**: 
    *   繪製波形圖、散佈圖、電路圖等需要精確座標的圖形。
    *   本專案的 `PlotViewUserControl` 在游標繪製層即使用了類似概念。

2.  **儀表板 (Dashboards)**:
    *   模擬實體硬體面板，例如在軟體中重現 PCB 上的 LED 指示燈位置。

3.  **拖放操作 (Drag & Drop UI)**:
    *   允許使用者自由移動元件的編輯器介面。

---

## 4. 優缺點分析 (Pros & Cons)

| 優點 (Pros) | 缺點 (Cons) |
|:---|:---|
| **精確控制**: 可達成像素級的精確定位。 | **缺乏響應式**: 視窗縮放時，內容不會自動重排或調整大小。 |
| **高效能**: 佈局邏輯最簡單，渲染效能通常優於 Grid。 | **維護成本高**: 新增或移除元件時，需手動重新計算所有座標。 |
| **重疊支援**: 允許元件自由堆疊 (Z-Order)。 | **內容溢出**: 若內容超出 Canvas 範圍，預設不會顯示捲軸 (需外包 `ScrollViewer`)。 |

---

## 5. 本專案中的應用建議

在 **GmtTestTool** 中，若需開發「模擬真實晶片接腳圖」或「視覺化暫存器映射圖」時，`Canvas` 是最佳選擇。

例如，若要顯示 M8322CA 晶片的實體接腳狀態：

```xml
<Canvas Width="300" Height="300">
    <!-- 晶片本體 -->
    <Rectangle Canvas.Left="100" Canvas.Top="100" Width="100" Height="100" Fill="Gray"/>
    
    <!-- Pin 1 (GPIO 0) -->
    <Ellipse Canvas.Left="90" Canvas.Top="110" Width="10" Height="10" 
             Fill="{Binding Gpio0, Converter={StaticResource BoolToColorConverter}}"/>
             
    <!-- Pin 2 (GPIO 1) -->
    <Ellipse Canvas.Left="90" Canvas.Top="130" Width="10" Height="10" 
             Fill="{Binding Gpio1, Converter={StaticResource BoolToColorConverter}}"/>
</Canvas>
```

## 6. 排版小技巧

*   **自動置中**: Canvas 本身不支援內容置中。若需置中，需自行計算座標 `(CanvasWidth - ItemWidth) / 2`。
*   **Z-Index**: 使用 `Canvas.ZIndex` 屬性控制元件的前後順序 (數值越大越上層)。
*   **ScrollViewer**: 務必將 Canvas 放入 `ScrollViewer` 中，以免視窗縮小時內容被裁切。

```xml
<ScrollViewer HorizontalScrollBarVisibility="Auto" VerticalScrollBarVisibility="Auto">
    <Canvas Width="1000" Height="1000">
        <!-- 大型內容 -->
    </Canvas>
</ScrollViewer>
```

---

## 7. 案例分析：PlotViewUserControl 中的互動層

本專案的繪圖模組 (`PlotViewUserControl`) 展示了 `Canvas` 在高效能互動介面中的典型應用。

### 核心機制
底層的波形圖由 ScottPlot 引擎渲染（圖片或向量），而 **互動式的游標（垂直線、水平線、文字標籤）** 則疊加在一個透明的 `Canvas` 上。

### 為什麼這樣做？
1.  **極速響應**: 游標移動時，只需更新 `Canvas` 上少數元件的 `Canvas.Left` / `Canvas.Top`，而無需重新渲染整張圖表（ScottPlot 渲染 10 萬點非常耗時）。
2.  **解耦 (Decoupling)**: ScottPlot 負責「資料」，`Canvas` 負責「互動」。

### 實作邏輯 (簡化版)

**XAML 結構:**
```xml
<Grid>
    <!-- 底層：ScottPlot 控制項 (負責渲染大量數據) -->
    <WpfPlot x:Name="MainPlot" />

    <!-- 頂層：透明 Canvas (負責游標與測量標籤) -->
    <Canvas x:Name="InteractionCanvas" Background="Transparent" IsHitTestVisible="False">
        <!-- 垂直游標線：位置由程式綁定 -->
        <Line x:Name="VerticalCursor" 
              Canvas.Left="{Binding CursorX_Pixel}" 
              Y1="0" Y2="{Binding ElementName=InteractionCanvas, Path=ActualHeight}"
              Stroke="Red" StrokeThickness="1" />
              
        <!-- 游標數值標籤：跟隨滑鼠位置 -->
        <Border Canvas.Left="{Binding LabelX}" Canvas.Top="{Binding LabelY}">
            <TextBlock Text="{Binding CursorValueText}" Background="Yellow"/>
        </Border>
    </Canvas>
</Grid>
```

**座標轉換流程:**
1.  **監聽滑鼠**: 取得畫面上像素座標 `(x, y)`。
2.  **數值轉換**: 透過 `_plot.GetCoordinates(pixel)` 將像素轉為電壓/時間數值。
3.  **UI 更新**: ViewModel 計算新的像素位置，透過 `Canvas.Left` 綁定即時移動線段。

這就是文檔中提到的「類似概念」—— **不依賴自動排版，而是由開發者根據邏輯介入，直接給予元件明確的像素座標**。

---

## 8. 進階應用：複雜表單與控制項容器 (Advanced Control Layouts)

在 M8322CA 的 **速度曲線設定 (Speed Curve)** 與 **輸出驅動 (Output Driver)** 頁面中，我們採用了「ListBox + Canvas」的模式來實現高度客製化的表單佈局。

### 應用情境
當介面需要模仿 Datasheet 中的電路圖、時序圖，且需要在特定位置放置可互動的 `ComboBox` 或 `TextBox` 時，標準的 Grid/StackPanel 佈局會變得極為複雜且難以維護。此時使用 Canvas 絕對定位是更佳選擇。

### 實作模式
使用 `ListBox` 作為容器，並將其 `ItemsPanel` 替換為 `Canvas`。這允許我們直接在 `ListBoxItem` 上設定 `Canvas.Left/Top`，同時保留 ListBox 的選取與樣式功能。

**XAML 範例 (參考 `SpeedCurveCopControl.xaml`):**

```xml
<ListBox x:Name="CanvasListBox" Width="1000" Height="700">
    <!-- 1. 將面板換成 Canvas -->
    <ListBox.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Width="1000" Height="700" Background="Transparent" />
        </ItemsPanelTemplate>
    </ListBox.ItemsPanel>
    
    <!-- 2. 定義可拖曳/選取的樣式 (Optional) -->
    <ListBox.ItemContainerStyle>
        <Style TargetType="ListBoxItem">
            <!-- 這裡可以定義選取時的邊框或其他效果 -->
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="ListBoxItem">
                        <Border x:Name="OuterBorder" Background="Transparent">
                            <ContentPresenter />
                        </Border>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </ListBox.ItemContainerStyle>

    <!-- 3. 直接放置控制項並指定座標 -->
    
    <!-- 圖片背景或圖表 -->
    <ListBoxItem Canvas.Left="250" Canvas.Top="15">
        <Border BorderBrush="#CCC" BorderThickness="1">
            <scott:WpfPlot x:Name="SpeedCurvePlot" Width="680" Height="450" />
        </Border>
    </ListBoxItem>

    <!-- 綁定欄位的控制項 -->
    <ListBoxItem Canvas.Left="10" Canvas.Top="25" Width="220" Height="40"
                 Content="{Binding Field0800}" 
                 ContentTemplate="{StaticResource CanvasFieldTemplate}"/>

    <!-- 自定義組合控制項 -->
    <ListBoxItem Canvas.Left="10" Canvas.Top="255" Width="220" Height="30">
        <DockPanel LastChildFill="True">
            <TextBlock Text="閉環轉速" Background="DarkGreen" Foreground="White" Width="100"/>
            <ComboBox ItemsSource="{Binding M8322RpmSettingCloseLoop}" ... />
        </DockPanel>
    </ListBoxItem>
</ListBox>
```

### 優點
1.  **直觀對照**: 開發者可以拿著 UI 設計圖或 Datasheet，直接量測像素座標並填入 XAML。
2.  **層次分明**: 背景圖、圖表、控制項可以透過 Z-Order 自由堆疊。
3.  **易於調整**: 若需微調某個按鈕位置，只需修改兩個數字 (Left/Top)，不會影響其他元件的排版 (不像 Grid 行列牽一髮動全身)。