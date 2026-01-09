# Draggable Canvas Layout Implementation Guide

本指南詳細說明如何在 WPF 應用程式中實作「可拖曳畫布 (Draggable Canvas)」佈局。此架構專為需要固定佈局、但在開發或測試階段需要自由調整位置的場景設計。

## 1. 核心架構 (Core Architecture)

此佈局模式結合了 `ListBox` 的狀態管理（選擇、樣式）與 `Canvas` 的絕對定位能力。

*   **View (XAML)**: 
    *   使用 `ListBox` 作為容器。
    *   將 `ItemsPanel` 替換為 `Canvas`。
    *   **靜態定義**: 直接在 XAML 中硬編碼 `ListBoxItem` 及其 `Canvas.Left`, `Canvas.Top`, `Width`, `Height`。
*   **Interaction**: 透過 `Code-Behind` 處理滑鼠拖曳事件，直接操控 `Canvas` 附加屬性，實現「即時拖曳、座標保存在 XAML」的效果。

---

## 2. XAML 實作細節

在 XAML 中硬編碼位置的核心在於「脫離自動佈局」並「手動指定座標」。實作步驟如下：
1. **容器轉型**：將 `ListBox` 的 `ItemsPanel` 設定為 `Canvas`，這會啟用 `Canvas.Left` 與 `Canvas.Top` 附加屬性。
2. **手動指定座標**：直接在 XAML 中定義 `ListBoxItem`，並透過附加屬性指定其在畫布上的像素位置。
3. **顯式宣告尺寸**：由於 `Canvas` 不具備自動撐開功能，必須手動設定 `Width` 與 `Height`。

### 2.1 ListBox 佈局與靜態項目
將 `ListBox` 轉化為畫布容器，並直接定義內容。

```xml
<ListBox x:Name="CanvasListBox" 
         PreviewMouseLeftButtonDown="ListBox_PreviewMouseLeftButtonDown"
         PreviewMouseMove="ListBox_PreviewMouseMove">
    
    <!-- 1. 佈局容器改為 Canvas -->
    <ListBox.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Background="White" />
        </ItemsPanelTemplate>
    </ListBox.ItemsPanel>

    <!-- 2. 容器樣式設定 -->
    <ListBox.ItemContainerStyle>
        <Style TargetType="ListBoxItem">
            <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
            <Setter Property="VerticalContentAlignment" Value="Stretch"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="ListBoxItem">
                        <Border x:Name="OuterBorder" Background="Transparent">
                            <ContentPresenter />
                        </Border>
                        <!-- Triggers for Hover/Selection (參見原始代碼) -->
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </ListBox.ItemContainerStyle>

    <!-- 3. 硬編碼靜態項目 (Static Items) -->
    <ListBoxItem Canvas.Left="10" Canvas.Top="10" Width="200" Height="40"
                 Content="{Binding MyField}" 
                 ContentTemplate="{StaticResource FieldTemplate}"/>
                 
    <ListBoxItem Canvas.Left="250" Canvas.Top="10" Width="500" Height="400"
                 ContentTemplate="{StaticResource PlotTemplate}">
        <ListBoxItem.Content>
            <viewModels:RegisterItemViewModel Type="Plot" DisplayName="My Plot"/>
        </ListBoxItem.Content>
    </ListBoxItem>
</ListBox>
```

### 2.2 關鍵屬性定義 (Key Properties)
在靜態模式下，每個 `ListBoxItem` 都視為一個獨立的圖層物件，需透過以下屬性控制：

*   **`Canvas.Left` / `Canvas.Top`**: 
    *   定義物件左上角相對於畫布原點 (0,0) 的絕對位置 (像素)。
    *   這是在 XAML 中「硬編碼」的核心屬性。
*   **`Width` / `Height`**: 
    *   **必須顯式設定**。
    *   由於 `Canvas` 不提供自動佈局 (Auto Layout)，且內容對齊設為 `Stretch`，若未指定尺寸，某些內容 (如圖表) 可能會塌陷。
*   **`Panel.ZIndex`**: 
    *   (選用) 控制堆疊順序。數值越大越上層，可用於處理重疊物件。

### 2.3 為什麼選擇硬編碼座標？
*   **直觀維護**：開發者可以直接在 XAML 中看到 UI 的階層結構與大致位置，不需跳轉至 ViewModel。
*   **開發效能**：免去在 ViewModel 中維護複雜的座標集合屬性（如 `ObservableCollection` 內的 `X`, `Y`）。
*   **精確佈局**：對於測試面板或儀表板，絕對座標能確保控制項永遠出現在預期位置，不會受窗口縮放或內容長短影響。

---

## 3. Code-Behind 拖曳邏輯 (靜態模式)

當佈局為硬編碼時，拖曳邏輯必須直接操作 `Canvas` 屬性。

### 3.1 下載與移動處理
```csharp
private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    // 衝突排除邏輯 (排除 TextBox, Plot 內部區域等)
    DependencyObject source = (DependencyObject)e.OriginalSource;
    if (IsInteractiveControl(source)) return;

    ListBoxItem? item = FindVisualParent<ListBoxItem>(source);
    if (item != null)
    {
        _dragStartPoint = e.GetPosition(CanvasListBox);
        // 直接從 Canvas 取得當前位置
        _initialX = Canvas.GetLeft(item);
        _initialY = Canvas.GetTop(item);
        
        // 處理 NaN 情況
        if (double.IsNaN(_initialX)) _initialX = 0;
        if (double.IsNaN(_initialY)) _initialY = 0;

        _isDragging = true;
        CanvasListBox.SelectedItem = item;
    }
}

private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
{
    if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
    {
        ListBoxItem? item = FindVisualParent<ListBoxItem>((DependencyObject)e.OriginalSource);
        if (item != null)
        {
            Point currentPoint = e.GetPosition(CanvasListBox);
            // 計算並直接設定 Canvas 座標
            Canvas.SetLeft(item, _initialX + (currentPoint.X - _dragStartPoint.X));
            Canvas.SetTop(item, _initialY + (currentPoint.Y - _dragStartPoint.Y));
        }
    }
}
```

---

## 4. 開發與調校流程 (Development Workflow)

採用「硬編碼座標」並不代表必須憑空猜測數值。建議採用以下流程進行 UI 設計：

1.  **初步估算 (Initial Guess)**: 在 XAML 中填入大概的 `Canvas.Left/Top` 與 `Width/Height`。
2.  **執行時調整 (Runtime Adjustment)**: 啟動應用程式，利用已實作的拖曳功能，直接在畫面上將元件拖放到理想位置。
3.  **獲取座標 (Get Coordinates)**: 
    *   方法 A (目測): 觀察相對位置。
    *   方法 B (日誌): 在 `MouseUp` 事件中 `Debug.WriteLine` 輸出當前 Item 的 `Canvas.GetLeft/Top` 數值。
4.  **回寫 XAML (Update XAML)**: 將滿意的座標數值填回 XAML 檔案，完成定版。

---

## 5. 兩種模式的選擇 (Static vs Dynamic)

| 特性 | 靜態模式 (Static - 目前採用的) | 動態模式 (Dynamic) |
| :--- | :--- | :--- |
| **定義位置** | XAML (`ListBoxItem`) | ViewModel (`ObservableCollection`) |
| **適用場景** | 介面面板固定，只需精確調整位置 | 項目數量不固定 (例如從資料庫讀取) |
| **維護性** | 直觀，直接在 XAML 看到 UI 結構 | 邏輯複雜，但擴充性高 |
| **拖曳實作** | 使用 `Canvas.SetLeft` | 綁定 ViewModel 的 `X/Y` 屬性 |

---

## 6. 常見問題與解決方案

### Q4: 為什麼圖表 (Plot) 是隱形的或只看到 Header？
**A:** 這通常是因為 `ListBoxItem` 的內容對齊預設為 `Left/Top`。當您手動指定 `ListBoxItem` 的 `Width/Height` 時，內部的 `WpfPlot` 若沒有設定 `HorizontalContentAlignment="Stretch"`，可能會塌陷至零尺寸。請確保 `ItemContainerStyle` 中包含 `Stretch` 設定。

### Q5: 拖曳後重啟程式，位置會還原嗎？
**A:** 是的。目前的「硬編碼模式」拖曳僅供**執行時動態調整**以便找尋最佳座標。調整滿意後，請手動將畫面上理想的座標數值寫回 XAML 的 `Canvas.Left` 與 `Canvas.Top` 中。