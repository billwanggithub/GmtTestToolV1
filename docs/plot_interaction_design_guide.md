# Plot Module 互動設計指南

## 文件資訊
- **建立日期**: 2026-01-17
- **版本**: 1.0
- **作者**: Motor Test APP Development Team
- **相關模組**: PlotViewModel, PlotViewUserControl

---

## 目錄
1. [設計目標](#設計目標)
2. [架構概覽](#架構概覽)
3. [互動模式](#互動模式)
4. [技術實作](#技術實作)
5. [關鍵問題與解決方案](#關鍵問題與解決方案)
6. [最佳實踐](#最佳實踐)

---

## 設計目標

### 核心需求
1. **模式化互動**: 根據游標模式 (Cursor Mode) 提供不同的滑鼠互動行為
2. **智慧縮放**: 垂直縮放應只影響選中訊號的 Y 軸，而非同時縮放所有軸
3. **效能優化**: 避免與 ScottPlot 內建處理器衝突，確保流暢的使用者體驗
4. **一致性**: 在不同模式間切換時，行為應該直觀且可預測

### 設計原則
- **單一職責**: 每個方法只處理一種互動類型
- **狀態管理**: 明確的狀態機制，避免狀態混亂
- **事件驅動**: 使用事件通知機制實現 ViewModel 與 View 的解耦
- **防禦性編程**: 處理邊界情況，確保穩定性

---

## 架構概覽

### 組件關係

```mermaid
graph TD
    A["PlotViewUserControl"] -->|滑鼠事件| B["PlotViewModel"]
    B -->|CursorModeChanged| A
    A -->|Enable/Disable| C["ScottPlot UserInputProcessor"]
    B -->|繪圖指令| D["ScottPlot Plot"]
    B -->|狀態管理| E["PlotInteractionMode"]
    B -->|軸控制| F["ApplyAxisLimits"]
```

### 關鍵類別

#### PlotViewModel
- **職責**: 管理繪圖邏輯、互動狀態、軸範圍
- **關鍵屬性**:
  - `IsShowCursor`: 游標模式開關
  - `SelectedSignal`: 當前選中的訊號
  - `LeftYAxisMin/Max`, `RightYAxisMin/Max`: Y 軸範圍
  - `IsAutoYAxisEnabled`: 自動 Y 軸對齊開關

#### PlotViewUserControl
- **職責**: 處理 WPF 滑鼠事件，控制 ScottPlot 互動處理器
- **關鍵方法**:
  - `UpdateUserInputProcessor`: 根據模式啟用/停用 ScottPlot 處理器
  - `OnCursorModeChanged`: 響應游標模式變更

---

## 互動模式

### 模式對照表

| 模式 | 左鍵 | 右鍵 | 滾輪 | Ctrl+滾輪 |
|------|------|------|------|-----------|
| **非游標模式** | 平移 | - | 水平縮放 | 智慧垂直縮放 |
| **游標模式** | 游標拖曳/訊號選取 | 平移 | 水平縮放 | 智慧垂直縮放 |

### 狀態機

```mermaid
stateDiagram-v2
    [*] --> None
    None --> DraggingCursor: 左鍵點擊 Crossline (游標模式)
    None --> Panning: 左鍵 (非游標) / 右鍵 (游標)
    DraggingCursor --> None: 滑鼠放開
    Panning --> None: 滑鼠放開
```

### 互動流程

#### 1. 平移 (Panning)

**觸發條件**:
- 非游標模式: 左鍵拖曳
- 游標模式: 右鍵拖曳

**實作流程**:
```csharp
// 1. 記錄起始位置
panStartPixel = mousePhysical;
panStartCoords = _plot.GetCoordinates(panStartPixel);

// 2. 記錄原始軸範圍
var limits = _plot.Axes.GetLimits();
origXmin = limits.Left;
// ... 其他軸

// 3. 在 MouseMove 中計算偏移
var delta = _plot.GetCoordinates(mousePhysical) - panStartCoords;
_plot.Axes.SetLimits(
    origXmin - delta.X, 
    origXmax - delta.X,
    origYmin - delta.Y, 
    origYmax - delta.Y
);
```

#### 2. 水平縮放 (Horizontal Zoom)

**觸發條件**: 滾輪滾動（無 Ctrl）

**實作邏輯**:
```csharp
private void ZoomHorizontal(Pixel pixel, double factor)
{
    var axis = _plot.Axes.Bottom;
    double mouseX = _plot.GetCoordinates(pixel, axis, _plot.Axes.Left).X;
    
    // 以滑鼠位置為中心進行縮放
    _plot.Axes.SetLimitsX(
        mouseX - (mouseX - axis.Min) * factor, 
        mouseX + (axis.Max - mouseX) * factor, 
        axis
    );
}
```

**縮放因子**:
- 向上滾動 (放大): `factor = 0.9`
- 向下滾動 (縮小): `factor = 1.1`

#### 3. 智慧垂直縮放 (Intelligent Vertical Zoom)

**觸發條件**: Ctrl + 滾輪滾動

**軸選擇邏輯**:
```mermaid
graph TD
    A["Ctrl+滾輪"] --> B{有選中訊號?}
    B -->|是| C["使用訊號的 Y 軸"]
    B -->|否| D{滑鼠位置}
    D -->|左半部| E["縮放左軸"]
    D -->|右半部| F["縮放右軸"]
```

**關鍵實作**:
```csharp
// 1. 判斷目標軸
if (SelectedSignal != null)
{
    targetAxis = SelectedSignal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
}
else
{
    var plotCenter = _plot.Axes.Bottom.Min + plotWidth / 2;
    targetAxis = mouseX > plotCenter ? _plot.Axes.Right : _plot.Axes.Left;
}

// 2. 執行縮放
double mouseY = _plot.GetCoordinates(pixel, _plot.Axes.Bottom, targetAxis).Y;
double newMin = mouseY - (mouseY - targetAxis.Min) * factor;
double newMax = mouseY + (targetAxis.Max - mouseY) * factor;
_plot.Axes.SetLimitsY(newMin, newMax, targetAxis);

// 3. 更新屬性以持久化
if (isRightAxis)
{
    RightYAxisMin = newMin;
    RightYAxisMax = newMax;
}
else
{
    LeftYAxisMin = newMin;
    LeftYAxisMax = newMax;
}
```

---

## 技術實作

### 1. ScottPlot 互動處理器管理

#### 問題
ScottPlot 的 `UserInputProcessor` 會攔截滑鼠事件，導致自訂邏輯無法執行。

#### 解決方案
**完全禁用** `UserInputProcessor`，所有互動由自訂邏輯處理。

```csharp
// PlotViewUserControl.xaml.cs
private void UpdateUserInputProcessor(bool isShowCursor)
{
    // 始終禁用 ScottPlot 的內建處理器
    WpfPlot1.UserInputProcessor.Disable();
}
```

#### 滑鼠事件處理
```csharp
// 確保滑鼠滾輪事件被標記為已處理
private void WpfPlot1_MouseWheel(object sender, MouseWheelEventArgs e)
{
    if (_viewModel != null)
    {
        _viewModel.OnChartMouseWheel(sender, e, WpfPlot1);
        e.Handled = true; // 防止 ScottPlot 處理
    }
}
```

### 2. 自動 Y 軸與手動縮放的協調

#### 核心機制

**ApplyAxisLimits 方法**:
```csharp
private void ApplyAxisLimits()
{
    // 左 Y 軸
    if (IsAutoYAxisEnabled)
    {
        var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
        AutoFitY(_plot.Axes.Left, leftSignals);
    }
    else
    {
        // 使用手動設定的範圍
        _plot.Axes.SetLimitsY(LeftYAxisMin, LeftYAxisMax, _plot.Axes.Left);
    }
    
    // 右 Y 軸 (同理)
}
```

#### 關鍵點
- `ApplyAxisLimits` 在每次 `OnRenderTick` 時被調用
- 當 `IsAutoYAxisEnabled = false` 時，使用 `LeftYAxisMin/Max` 和 `RightYAxisMin/Max` 屬性
- **必須確保這些屬性值正確**，否則會覆蓋手動縮放

### 3. 游標模式變更通知

#### 事件機制
```csharp
// PlotViewModel.cs
public event EventHandler<bool>? CursorModeChanged;

partial void OnIsShowCursorChanged(bool value)
{
    // ... 其他邏輯
    CursorModeChanged?.Invoke(this, value);
}
```

```csharp
// PlotViewUserControl.xaml.cs
private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
{
    if (e.OldValue is PlotViewModel oldVm)
    {
        oldVm.CursorModeChanged -= OnCursorModeChanged;
    }
    
    if (e.NewValue is PlotViewModel vm)
    {
        _viewModel = vm;
        _viewModel.CursorModeChanged += OnCursorModeChanged;
        UpdateUserInputProcessor(_viewModel.IsShowCursor);
    }
}
```

---

## 關鍵問題與解決方案

### 問題 1: 第一次垂直縮放倍率錯誤

#### 現象
第一次按 Ctrl+滾輪進行垂直縮放時，兩個 Y 軸都被縮放到錯誤的範圍（例如都變成 -1.0 到 1.0）。

#### 根本原因

1. **軸屬性值不可靠**:
   - 當 `IsAutoYAxisEnabled = true` 時，`_plot.Axes.Left.Min/Max` 返回的是**預設值**（-1.2 到 1.2）
   - 這些值並非實際顯示的範圍

2. **ApplyAxisLimits 覆蓋**:
   - 關閉 `IsAutoYAxisEnabled` 後，`ApplyAxisLimits` 會使用 `LeftYAxisMin/Max` 和 `RightYAxisMin/Max`
   - 如果這些屬性是預設值，兩個軸都會被設置為錯誤的範圍

#### 診斷過程

**日誌輸出**:
```
保存軸範圍 - Left: [-1.20, 1.20], Right: [-1.20, 1.20]
縮放 左 軸: [-1.05, 1.11]
```

**實際應該是**:
```
保存軸範圍 - Left: [-10.00, 10.00], Right: [-25.00, 25.00]
```

#### 解決方案

**從訊號數據計算真實範圍**:

```csharp
private void ZoomVertical(Pixel pixel, double factor)
{
    if (IsAutoYAxisEnabled)
    {
        IsAutoYAxisEnabled = false;
        
        // 從可見訊號計算實際範圍
        var visibleSignals = Signals
            .Where(s => s.IsVisible && s.Scatter != null && s.DisplayData.Count > 0)
            .ToList();
        
        if (visibleSignals.Any())
        {
            // 計算左軸範圍
            var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
            if (leftSignals.Any())
            {
                double leftMin = double.MaxValue;
                double leftMax = double.MinValue;
                foreach (var signal in leftSignals)
                {
                    foreach (var coord in signal.DisplayData)
                    {
                        if (coord.Y < leftMin) leftMin = coord.Y;
                        if (coord.Y > leftMax) leftMax = coord.Y;
                    }
                }
                LeftYAxisMin = leftMin;
                LeftYAxisMax = leftMax;
            }
            
            // 計算右軸範圍（同理）
            // ...
        }
    }
    
    // 繼續縮放邏輯...
}
```

#### 為什麼這樣有效

1. **真實數據源**: 直接從訊號的 `DisplayData` 計算範圍，保證準確性
2. **分軸處理**: 分別計算左右軸的範圍，避免混淆
3. **持久化**: 將計算結果存入 `LeftYAxisMin/Max` 和 `RightYAxisMin/Max`
4. **防止覆蓋**: `ApplyAxisLimits` 使用正確的範圍，不會影響未縮放的軸

### 問題 2: Ctrl+滾輪同時觸發水平和垂直縮放

#### 現象
按住 Ctrl + 滾輪時，圖表同時進行水平和垂直縮放。

#### 原因
ScottPlot 的 `UserInputProcessor` 在處理滾輪事件，即使我們的自訂邏輯也在處理。

#### 解決方案

1. **完全禁用 UserInputProcessor**:
```csharp
WpfPlot1.UserInputProcessor.Disable();
```

2. **標記事件為已處理**:
```csharp
private void WpfPlot1_MouseWheel(object sender, MouseWheelEventArgs e)
{
    if (_viewModel != null)
    {
        _viewModel.OnChartMouseWheel(sender, e, WpfPlot1);
        e.Handled = true; // 關鍵：防止事件繼續傳播
    }
}
```

3. **在 ViewModel 中也標記**:
```csharp
public void OnChartMouseWheel(...)
{
    // ... 處理邏輯
    e.Handled = true; // 雙重保險
}
```

### 問題 3: 非游標模式下無法使用 ScottPlot 預設互動

#### 初始設計
原計畫在非游標模式下啟用 `UserInputProcessor`，使用 ScottPlot 預設的平移和縮放。

#### 遇到的問題
- 無法找到禁用特定互動（如滾輪縮放）的 API
- `UserInputProcessor` 是全有或全無的設計
- 啟用後會攔截所有滑鼠事件

#### 最終方案
**完全自訂所有互動**，不依賴 ScottPlot 的內建處理器：
- 優點: 完全控制，行為一致
- 缺點: 需要自行實作平移邏輯
- 結果: 更可預測，更容易維護

---

## 最佳實踐

### 1. 狀態管理

#### 使用明確的狀態列舉
```csharp
private enum PlotInteractionMode 
{ 
    None,           // 無互動
    DraggingCursor, // 拖曳游標
    Panning         // 平移
}
```

#### 狀態轉換要清晰
```csharp
// MouseDown
_interactionMode = PlotInteractionMode.Panning;

// MouseUp
_interactionMode = PlotInteractionMode.None;
```

### 2. 軸範圍同步

#### 原則
**任何修改軸範圍的操作，都必須同步更新對應的屬性**。

```csharp
// ❌ 錯誤：只設置軸，不更新屬性
_plot.Axes.SetLimitsY(newMin, newMax, targetAxis);

// ✅ 正確：同時更新屬性
_plot.Axes.SetLimitsY(newMin, newMax, targetAxis);
if (isRightAxis)
{
    RightYAxisMin = newMin;
    RightYAxisMax = newMax;
}
else
{
    LeftYAxisMin = newMin;
    LeftYAxisMax = newMax;
}
```

#### 為什麼重要
`ApplyAxisLimits` 會在每次渲染時被調用，如果屬性值不正確，會覆蓋手動設置的範圍。

### 3. 事件處理

#### 防止事件洩漏
```csharp
private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
{
    // 先取消訂閱舊的
    if (e.OldValue is PlotViewModel oldVm)
    {
        oldVm.CursorModeChanged -= OnCursorModeChanged;
    }
    
    // 再訂閱新的
    if (e.NewValue is PlotViewModel vm)
    {
        vm.CursorModeChanged += OnCursorModeChanged;
    }
}
```

#### 標記事件為已處理
```csharp
// 防止事件繼續傳播到其他處理器
e.Handled = true;
```

### 4. 效能考量

#### 避免重複計算
```csharp
// ❌ 錯誤：每次都重新計算
foreach (var signal in Signals)
{
    if (signal.IsVisible && signal.Scatter != null && signal.DisplayData.Count > 0)
    {
        // ...
    }
}

// ✅ 正確：先過濾一次
var visibleSignals = Signals
    .Where(s => s.IsVisible && s.Scatter != null && s.DisplayData.Count > 0)
    .ToList();

foreach (var signal in visibleSignals)
{
    // ...
}
```

#### 使用適當的數據結構
- `DisplayData` 使用 `List<Coordinates>` 而非 `IEnumerable`，避免多次枚舉
- 大數據集使用 Min-Max 抽取（Decimation）

### 5. 除錯技巧

#### 使用診斷日誌
```csharp
_logger.Information($"保存軸範圍 - Left: [{LeftYAxisMin:F2}, {LeftYAxisMax:F2}], Right: [{RightYAxisMin:F2}, {RightYAxisMax:F2}]");
_logger.Information($"縮放 {(isRightAxis ? "右" : "左")} 軸: [{newMin:F2}, {newMax:F2}]");
```

#### 驗證假設
- 不要假設軸的 Min/Max 屬性總是正確
- 不要假設事件會按預期順序觸發
- 使用日誌驗證實際行為

---

## 總結

### 核心設計決策

1. **完全自訂互動**: 不依賴 ScottPlot 的 `UserInputProcessor`
2. **智慧軸選擇**: 根據訊號或滑鼠位置選擇要縮放的 Y 軸
3. **真實數據源**: 從訊號數據計算軸範圍，而非依賴軸屬性
4. **事件驅動**: 使用事件實現 ViewModel 與 View 的解耦

### 關鍵學習

1. **第三方庫的限制**: ScottPlot 的軸屬性在自動模式下不可靠
2. **狀態同步的重要性**: 軸範圍必須在屬性和實際軸之間保持同步
3. **防禦性編程**: 不要假設，要驗證
4. **診斷先行**: 使用日誌快速定位問題

### 未來改進方向

1. **單元測試**: 為關鍵邏輯（如 `ZoomVertical`）添加測試
2. **效能監控**: 追蹤大數據集下的縮放效能
3. **使用者回饋**: 收集實際使用情況，持續優化互動體驗
4. **文件完善**: 保持本文件與程式碼同步更新

---

## 參考資料

- [ScottPlot 官方文檔](https://scottplot.net/)
- [WPF 滑鼠事件處理](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/events-wpf)
- [MVVM 模式最佳實踐](https://learn.microsoft.com/en-us/dotnet/architecture/maui/mvvm)

---

**文件版本歷史**:
- v1.0 (2026-01-17): 初始版本，記錄完整的設計與實作細節
