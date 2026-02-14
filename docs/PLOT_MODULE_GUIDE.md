# Plot Module Developer Guide

本文件為 GmtTestTool 繪圖模組的完整開發者指南，整合自多份文件，涵蓋架構、API、互動設計、游標量測、效能最佳化等主題。

**Consolidated from:**
- `Plot_Module_using_ScottPlot.md`
- `plot_interaction_design_guide.md`
- `PLOT_CURSOR_IMPLEMENTATION.md`
- `PLOT_AUTOSCALE_IMPLEMENTATION.md`
- `PLOT_SELECTION_ALGORITHM.md`
- `HANDOFF_Rectangle_Zoom_Bug.md`

---

## 目錄

1. [Overview & Architecture](#1-overview--architecture)
2. [IPlotService API Reference](#2-iplotservice-api-reference)
3. [Interaction Design](#3-interaction-design)
4. [Signal Selection Algorithm](#4-signal-selection-algorithm)
5. [Auto-Scaling & Axis Management](#5-auto-scaling--axis-management)
6. [Cursor & Measurement System](#6-cursor--measurement-system)
7. [Rendering Pipeline](#7-rendering-pipeline)
8. [Legend & Context Menu](#8-legend--context-menu)
9. [Troubleshooting & Known Issues](#9-troubleshooting--known-issues)
10. [Verification Checklist](#10-verification-checklist)
11. [Best Practices](#11-best-practices)
12. [File Map](#12-file-map)

---

## 1. Overview & Architecture

This module provides a high-performance, oscilloscope-like plotting interface using **ScottPlot 5**. It is designed to visualize live data streams, similar to instruments like Tektronix or LeCroy oscilloscopes, integrated within the GmtTestTool MVVM architecture.

### Features

- **Live Data Support**: Efficiently handles streaming data, appending new points to the end.
- **Interactive WPF Legend**: Draggable overlay with CheckBoxes for visibility toggling and signal selection.
- **Active Signal Highlighting**: Selecting a signal increases its line width and synchronizes its color with the corresponding Y-Axis.
- **High-Performance Data Pipeline**: 30 FPS throttled rendering, `ConcurrentQueue` batch processing, efficient FIFO trimming.
- **Async API Service**: Fully asynchronous `IPlotService` for controlling the plot from any part of the application.
- **Decoupled Architecture**: Uses `WeakReferenceMessenger` (CommunityToolkit.Mvvm) to broadcast data points and commands.
- **Centralized Resource Management**: Signal names, simulation parameters, and cursor/axis precision styles managed via `PlotConstants.cs` and `PlotMessages.cs`.
- **Cursor & Measurement System**: Tracking cursor, two independent crossline cursors (C0, C1), live toolbar measurements, configurable precision.
- **Visual & Interaction Controls**: Scoped event handling at `WpfPlot` control level, smart legend sync for export, refactored toolbar.

### Architecture Layers

#### 1. Service & Messaging Layer
- **`IPlotService` / `PlotService`**: UI-agnostic layer that dispatches `PlotMessage` commands.
- **`ConcurrentQueue`**: High-speed buffer that receives data points from any thread without hitting the Dispatcher.

#### 2. Resource Management
- **`PlotConstants.cs`**: Static constants for shared signal names, colors, interactive thresholds, and default precision settings.
- **`PlotMessages.cs`**: Centralized string templates for coordinate display and delta measurements.

#### 3. ViewModel Layer
- **`PlotViewModel`**: The core renderer (Singleton). Implements `IRecipient<PlotMessage>` and handles the throttled render loop (30 FPS), interactive mouse logic, and axis tick formatting.
- **`CrosslineModel`**: Encapsulates visual components (VerticalLine, HorizontalLine, Text) for a single measurement cursor.

### Component Relationship

```mermaid
graph TD
    A["PlotViewUserControl"] -->|滑鼠事件| B["PlotViewModel"]
    B -->|CursorModeChanged| A
    A -->|Enable/Disable| C["ScottPlot UserInputProcessor"]
    B -->|繪圖指令| D["ScottPlot Plot"]
    B -->|狀態管理| E["PlotInteractionMode"]
    B -->|軸控制| F["ApplyAxisLimits"]
```

### Integration Example

Any module can drive the plot by injecting `IPlotService`:

```csharp
public async Task OnHardwareDataReceived(double value) {
    await _plotService.AddDataPointAsync(PlotConstants.SignalSine, DateTime.Now.ToOADate(), value);
}
```

### Dependencies

- **ScottPlot.WPF** (v5.1.57)
- **CommunityToolkit.Mvvm** (v8.4.0)

---

## 2. IPlotService API Reference

The module is controlled via the `IPlotService` singleton, providing high-level control over data, visuals, and measurements.

### Signal Management
- `Task AddSignalAsync(string name, bool useRightAxis = false, string? logFilePath = null)`: Registers a new trace.
- `Task DeleteSignalAsync(string name)`: Removes a trace and its associated data.
- `Task SetSignalVisibilityAsync(string signalName, bool isVisible)`: Toggles trace visibility.
- `Task SetSignalColorAsync(string signalName, string hexColor)`: Updates trace color dynamically.

### Data Operations
- `Task AddDataPointAsync(string signalName, double x, double y)`: Thread-safe buffered data insertion.
- `Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data)`: Replaces a signal's entire data buffer.
- `Task ClearAllDataAsync()`: Resets data buffers for all signals.
- `Task ClearSignalDataAsync(string signalName)`: Resets data for a specific trace.

### View & Interaction Control
- `Task ResetZoomAsync()`: Auto-scales both X and Y axes to fit all visible data.
- `Task SetAutoAxisAsync(bool autoY)`: Configures whether Y-axes should automatically scale during live updates.
- `Task SetYAxisLimitsAsync(double? leftMin, double? leftMax, double? rightMin, double? rightMax)`: Manually sets Y-axis bounds.
- `Task SetPrecisionAsync(int axisX, int axisY, int cursorX, int cursorY)`: Configures decimal places for axes and cursors (use `-1` to skip).

### Cursor & Measurement API
- `Task SetCursorVisibilityAsync(bool isVisible)`: Programmatically toggles the cursor system.
- `Task SetCursorPositionAsync(double x, int cursorIndex = 0)`: Moves a measurement cursor to a target X coordinate with auto-snap.

### Exporting
- `Task ExportImageAsync(string path, int width = 800, int height = 600)`: Saves plot to image (auto-includes legend).
- `Task ExportCsvAsync(string path)`: Exports all raw signal data to CSV.

---

## 3. Interaction Design

### 3.1 Design Goals

1. **模式化互動**: 根據游標模式 (Cursor Mode) 提供不同的滑鼠互動行為
2. **智慧縮放**: 垂直縮放應只影響選中訊號的 Y 軸，而非同時縮放所有軸
3. **效能優化**: 避免與 ScottPlot 內建處理器衝突，確保流暢的使用者體驗
4. **一致性**: 在不同模式間切換時，行為應該直觀且可預測

### 3.2 Dual-Mode Interaction Table

圖表具有兩種操作模式，由 **Cursor** 核取方塊 (`IsShowCursor`) 控制：

| 操作 | 一般模式 (Cursor OFF) | 游標模式 (Cursor ON) |
|------|----------------------|---------------------|
| **左鍵拖曳** | 平移 (Pan) | 拖曳游標線 C0/C1（磁吸捕捉） |
| **右鍵拖曳** | 選框縮放 (Box Zoom) | 平移 (Pan) |
| **右鍵點擊** | 開啟右鍵選單 | 開啟右鍵選單 |
| **滾輪** | 水平縮放 | 水平縮放 |
| **Ctrl + 滾輪** | 智慧垂直縮放 | 智慧垂直縮放 |
| **雙擊** | 全景恢復 (Fit All) | 全景恢復 (Fit All) |
| **滑鼠移動** | （無） | 追蹤游標 + Tooltip |
| **滑鼠離開** | （無） | 隱藏 Tooltip |

### 3.3 State Machine

`PlotViewModel` 使用 `PlotInteractionMode` 列舉管理互動狀態：

```mermaid
stateDiagram-v2
    [*] --> None
    None --> DraggingCursor: 左鍵點擊 Crossline (游標模式)
    None --> Panning: 左鍵 (非游標) / 右鍵 (游標)
    None --> ZoomingRect: 右鍵 (一般模式)
    DraggingCursor --> None: 滑鼠放開
    Panning --> None: 滑鼠放開
    ZoomingRect --> None: 滑鼠放開
```

### 3.4 Mouse Event Flow

#### MouseDown

事件流程：`WpfPlot1.PreviewMouseDown` → View code-behind → `PlotViewModel.OnChartMouseDown()`

依序執行三個檢查：

1. **雙擊偵測**：兩次按下間隔 ≤ 500ms → `_plot.Axes.AutoScale()` 全景恢復
2. **游標拖曳啟動**：`GetLineUnderMouse()` 做磁吸捕捉（200px 感應範圍），命中 → `DraggingCursor` 模式
3. **平移或選框縮放**：

| 條件 | 動作 |
|------|------|
| 一般模式 + 左鍵 | 進入 `Panning` 模式 |
| 游標模式 + 右鍵 | 進入 `Panning` 模式 |
| 一般模式 + 右鍵 | 進入 `ZoomingRect` 模式 |

#### MouseMove

座標系統使用兩組：
- **primaryCoords**：基於全域軸（用於平移/縮放）
- **signalCoords**：基於 `SelectedSignal` 所屬的 XY 軸（用於游標追蹤）

| 狀態 | 行為 |
|------|------|
| 閒置 + 游標模式 | `GetNearestPoint()` 吸附到資料點，更新追蹤標記和 Tooltip |
| 拖曳游標線 | 吸附到資料點，更新 crossline 位置和 ΔX/ΔY |
| 平移 | 計算偏移量更新軸範圍 |
| 選框縮放 | 繪製半透明藍色矩形 |

#### MouseUp

| 結束的模式 | 動作 |
|-----------|------|
| `ZoomingRect` | 套用選框縮放範圍、關閉 Auto Y-Axis、更新 Y 軸屬性 |
| `Panning` / `DraggingCursor` | 釋放滑鼠捕捉 |

**右鍵選單邏輯**：若是右鍵且為「點擊」（非拖曳，移動 < 5px），不設定 `e.Handled = true`，讓 WPF ContextMenu 正常顯示。

#### MouseWheel

- **水平縮放（預設）**：以滑鼠位置為中心，乘以縮放因子（放大 0.9，縮小 1.1）
- **智慧垂直縮放 (Ctrl + 滾輪)**：
  1. 首次縮放時自動關閉 Y 軸自動對齊，從可見訊號計算 Y 範圍快照
  2. 有 `SelectedSignal` → 縮放該訊號所屬的 Y 軸；無選中訊號 → 依滑鼠位置判定左/右軸
  3. 以滑鼠 Y 位置為中心進行縮放
  4. 更新對應的 `LeftYAxisMin/Max` 或 `RightYAxisMin/Max` 屬性

### 3.5 ScottPlot UserInputProcessor Management

**完全禁用** `UserInputProcessor`，所有互動由自訂邏輯處理：

```csharp
// PlotViewUserControl.xaml.cs
private void UpdateUserInputProcessor(bool isShowCursor)
{
    WpfPlot1.UserInputProcessor.Disable();
}
```

滑鼠事件必須標記為已處理以防止 ScottPlot 攔截：

```csharp
private void WpfPlot1_MouseWheel(object sender, MouseWheelEventArgs e)
{
    if (_viewModel != null)
    {
        _viewModel.OnChartMouseWheel(sender, e, WpfPlot1);
        e.Handled = true;
    }
}
```

### 3.6 Cursor Mode Change Notification

```csharp
// PlotViewModel.cs
public event EventHandler<bool>? CursorModeChanged;

partial void OnIsShowCursorChanged(bool value)
{
    CursorModeChanged?.Invoke(this, value);
}

// PlotViewUserControl.xaml.cs — subscribe/unsubscribe on DataContextChanged
```

---

## 4. Signal Selection Algorithm

### 核心問題

在處理高頻馬達測試數據時，傳統繪圖互動面臨兩個挑戰：
1. **選取困難**：數據抽取 (Decimation) 後數據點稀疏，傳統點擊命中測試要求精確點擊
2. **操作衝突**：左鍵同時負責平移、拖拽游標和切換訊號

### 線段插值選取演算法 (Linear Interpolation Selection)

捨棄傳統的點搜尋，改採基於幾何的插值演算法，將點擊視為對「連續波形」的操作：

1. **範圍搜尋**：取得滑鼠 X/Y 座標
2. **相鄰點定位**：在 DisplayData 中搜尋包圍滑鼠 X 的兩個相鄰數據點 $P_1(x_1, y_1)$ 與 $P_2(x_2, y_2)$
3. **線性插值**：
   $$ Y_{target} = y_1 + (y_2 - y_1) \times \frac{X_{mouse} - x_1}{x_2 - x_1} $$
4. **像素距離計算**：將 $(X_{mouse}, Y_{target})$ 轉換回螢幕像素座標，計算垂直像素距離 $\Delta Y_{pixel}$
5. **寬容判定**：若 $\Delta Y_{pixel} < 200px$，判定為選中該訊號

**參數**：`ViewModels/PlotViewModel.cs` → `GetNearestSignal(Pixel mousePixel)` → `MaxVerticalDist = 200`

### Event Priority Hierarchy

| 優先級 | 互動 | 判定 | 關鍵操作 |
|--------|------|------|---------|
| 1 | 游標拖拽 | `GetLineUnderMouse` 檢查 | 鎖定游標物件 |
| 2 | 訊號選取 | 線段插值演算法 | `e.Handled = true` 阻止平移 |
| 3 | 圖表平移/縮放 | 前兩者皆未觸發 | 交由自訂平移邏輯處理 |

---

## 5. Auto-Scaling & Axis Management

### Overview

自動縮放系統確保資料在繪圖區域內始終可見且適當框架，支援：
1. **Unified Auto-scaling**: 同步 Y 軸調整
2. **Dual Y-Axes**: 左軸（主軸）和右軸（副軸）獨立縮放
3. **Interactive Auto-scale**: 雙擊即可全景恢復
4. **Optimized Margin Logic**: 5% 邊距避免資料觸及邊界

### Core Logic: `ApplyAxisLimits()`

在 30 FPS 渲染循環中執行：

```csharp
private void ApplyAxisLimits()
{
    var visibleSignals = Signals.Where(s => s.IsVisible && s.DisplayData.Count > 0).ToList();

    if (IsAutoYAxisEnabled)
    {
        var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
        AutoFitY(_plot.Axes.Left, leftSignals);

        var rightSignals = visibleSignals.Where(s => s.UseRightAxis).ToList();
        AutoFitY(_plot.Axes.Right, rightSignals);
    }
}
```

### Margin Calculation: `AutoFitY()`

5% 邊距演算法，提供專業示波器感：

```csharp
private void AutoFitY(ScottPlot.IYAxis axis, List<PlotSignal> signals)
{
    double min = signals.SelectMany(s => s.DisplayData).Min(p => p.Y);
    double max = signals.SelectMany(s => s.DisplayData).Max(p => p.Y);

    if (Math.Abs(max - min) < 1e-9) { max += 1.0; min -= 1.0; }

    double range = max - min;
    double margin = range * 0.05;
    _plot.Axes.SetLimitsY(min - margin, max + margin, axis);
}
```

### Y 軸模式

| 模式 | 行為 |
|------|------|
| Auto (預設) | 根據可見訊號自動計算 Y 範圍，含 5% 邊距 |
| Manual | 使用左側/右側面板的 Min/Max 輸入值 |

**自動 → 手動觸發**：Ctrl + 滾輪垂直縮放、選框縮放
**手動 → 自動觸發**：點擊「Fit All」或雙擊

### Fit All (全景恢復)

觸發：選單 / 右鍵選單 / 雙擊。行為：強制開啟 `IsAutoYAxisEnabled` → `ApplyAxisLimits()` → `RequestRefresh()`

### Performance Optimizations

1. **DisplayData vs. RawData**: 使用已抽取的 DisplayData 計算，避免掃描百萬級原始資料
2. **Throttling**: 每幀計算一次（33ms），無論有多少資料到達
3. **Lazy Refresh**: 使用旗標避免無變更時重複計算

---

## 6. Cursor & Measurement System

### 組成元件

每個游標 (C0, C1) 由 `CrosslineModel` 組成：

| 元件 | 說明 |
|------|------|
| `vLine` | 垂直虛線，可拖動 |
| `hLine` | 水平虛線，自動跟隨資料 Y 值 |
| `xText` | 頂部文字標籤 ("C0" / "C1") |
| `point` | 記錄的資料點座標 |

### 勾選游標時的初始化

當使用者勾選 Cursor (unchecked → checked)：
1. 顯示所有 crossline 元件
2. **重設 C0/C1 到資料邊緣**：C0 → 最左側資料點，C1 → 最右側資料點
3. 使用 `GetNearestPoint()` 吸附到真實資料點
4. 更新頂部文字標籤位置

### 拖曳游標行為

- 磁吸範圍 200px
- 拖曳期間自動吸附到 `SelectedSignal` 的最近資料點
- 水平線自動跟隨資料 Y 值
- Tooltip 和狀態列即時更新

### 狀態列顯示

- **CursorStatusText** (金色)：`Cursor: X, Y` — 目前追蹤點座標
- **MeasurementStatusText** (青色)：`C0: (X, Y)  C1: (X, Y)  ΔX: ...  ΔY: ...` — 量測結果

---

## 7. Rendering Pipeline

30 FPS `DispatcherTimer`（33ms 間隔）驅動：

```
OnRenderTick()
  │
  ├── 1. 處理 ConcurrentQueue 中的待處理資料
  │     ├── _dataBuffer       (單點新增)
  │     └── _batchUpdateBuffer (批次更新)
  │
  ├── 2. RawData → DisplayData 同步
  │     └── 若啟用 Decimation 且點數 > 5000 → Min-Max 抽取至 2000 點
  │
  ├── 3. ApplyAxisLimits()
  │     ├── X 軸: AutoScaleX
  │     └── Y 軸: Auto 或 Manual
  │
  └── 4. _refreshAction() → WpfPlot.Refresh()
```

**Live 開關**：`IsLiveRefreshEnabled` 為 `false` 時，渲染循環暫停。

---

## 8. Legend & Context Menu

### WPF 覆蓋層圖例

使用 WPF `Border` + `ListBox` 覆蓋在 ScottPlot 上方（非 ScottPlot 內建圖例），支援：

- 勾選/取消勾選訊號可見性
- 點擊選取 `SelectedSignal`（選中訊號加粗至 3.0px）
- **可拖曳**：透過 `TranslateTransform` 實現自由拖動定位

### 拖曳邏輯

在 `PlotViewUserControl.xaml.cs` 中實作：
- `Legend_MouseLeftButtonDown`：記錄起始位置，捕捉滑鼠
- `Legend_MouseMove`：更新 `LegendTransform.X/Y` 偏移
- `Legend_MouseLeftButtonUp`：釋放滑鼠

點擊 CheckBox 或 ListBoxItem 不會觸發拖曳（透過 `e.OriginalSource` 排除）。

### 訊號選取與高亮

**選取方式**：圖例 ListBox 點擊 / 右鍵選單「選擇訊號」/ Signals 選單 ListBox

**選取效果**：
- 選中訊號：線寬加粗至 3.0px
- 取消選取：恢復為 1.5px
- Y 軸高亮：選中訊號所屬的 Y 軸以訊號顏色標示

### 右鍵選單

| 項目 | 行為 |
|------|------|
| 儲存圖片 | `SaveFileDialog` → `ExportPlotImageAsync` |
| 複製到剪貼簿 | 擷取 Plot 位圖 → `Clipboard.SetImage` |
| 匯出 CSV | `SaveFileDialog` → `ExportCsvAsync` |
| 在新視窗開啟 | 擷取位圖 → 開啟獨立 `Window` 顯示靜態圖 |
| 選擇訊號 | 動態子選單 |
| 清除所有資料 | `ClearAllDataCommand` |
| 互動說明 | 動態內容，根據 `IsShowCursor` 切換 |
| 全景恢復 | `ResetZoomCommand` |

---

## 9. Troubleshooting & Known Issues

### 9.1 Solved Issues

#### 問題 1: 第一次垂直縮放倍率錯誤

**現象**：首次 Ctrl+滾輪垂直縮放時，兩個 Y 軸都被縮放到錯誤範圍（-1.0 到 1.0）。

**根本原因**：`IsAutoYAxisEnabled = true` 時，`_plot.Axes.Left.Min/Max` 返回預設值（-1.2 到 1.2），非實際顯示範圍。關閉自動模式後 `ApplyAxisLimits` 使用錯誤的屬性值。

**解決方案**：從訊號的 `DisplayData` 直接計算真實範圍，分軸處理，持久化到對應屬性。

#### 問題 2: Ctrl+滾輪同時觸發水平和垂直縮放

**原因**：ScottPlot 的 `UserInputProcessor` 在處理滾輪事件。

**解決方案**：完全禁用 `UserInputProcessor` + 標記 `e.Handled = true`。

#### 問題 3: 非游標模式下無法使用 ScottPlot 預設互動

**嘗試**：在非游標模式下啟用 `UserInputProcessor`。

**問題**：無法禁用特定互動，全有或全無。

**最終方案**：完全自訂所有互動，不依賴 ScottPlot 內建處理器。

### 9.2 Open Issues

#### Rectangle Zoom (選框放大) Known Issue

**Date:** 2026-01-18
**Status:** Pending Fix

Rectangle Zoom feature has remaining issues reported during testing.

**Current Implementation:**
- Mode: `PlotInteractionMode.ZoomingRect`
- Trigger: Right-click drag in Non-Cursor Mode
- Logic: `HandleInteractionStart` → `HandleZoomingRect` → `ApplyZoomRect`

**Areas to Investigate:**
1. **Coordinate Conversion**: `GetCoordinates` may use wrong axes (Left vs Right)
2. **Zoom Logic Conflict**: `ApplyAxisLimits` might reset zoom before `IsAutoYAxisEnabled` is cleared
3. **Visual Glitches**: Rectangle might persist or flicker
4. **Axis Sync**: `LeftYAxisMin/Max` properties might not match the visual zoom
5. **Reverse Dragging**: Bottom-right to top-left corner cases

---

## 10. Verification Checklist

測試前準備：開啟 Plot 視窗，新增至少一個含資料的訊號。

### 一般模式 (Cursor OFF)

- [ ] **左鍵拖曳**：圖表平移，鬆開後停在新位置
- [ ] **右鍵拖曳**：出現藍色半透明選框，鬆開後縮放至框選範圍
- [ ] **右鍵拖曳（微小範圍）**：拖曳距離極小時不縮放（防誤觸）
- [ ] **右鍵點擊（不拖曳）**：顯示右鍵選單
- [ ] **滾輪上**：以滑鼠位置為中心水平放大
- [ ] **滾輪下**：以滑鼠位置為中心水平縮小
- [ ] **Ctrl + 滾輪**：垂直縮放，Auto Y-Axis 自動關閉
- [ ] **雙擊**：全景恢復（Fit All），所有軸回到完整資料範圍

### 游標模式 (Cursor ON)

- [ ] **勾選 Cursor**：C0 出現在最左側資料點，C1 出現在最右側資料點
- [ ] **取消勾選 Cursor**：所有游標元件隱藏
- [ ] **滑鼠移動**：追蹤標記（紅色圓圈）吸附到 SelectedSignal 最近資料點
- [ ] **滑鼠移動**：Tooltip 跟隨顯示座標值
- [ ] **滑鼠離開圖表**：Tooltip 隱藏
- [ ] **左鍵拖曳**：拖曳最近的游標線 (C0 或 C1)，吸附到資料點
- [ ] **拖曳游標線**：狀態列即時更新 C0、C1 座標與 ΔX、ΔY
- [ ] **右鍵拖曳**：平移（非選框縮放）
- [ ] **右鍵點擊**：顯示右鍵選單
- [ ] **滾輪**：水平縮放（與一般模式相同）
- [ ] **Ctrl + 滾輪**：垂直縮放（與一般模式相同）
- [ ] **雙擊**：全景恢復

### 縮放與軸管理

- [ ] **選框縮放後**：Auto Y-Axis checkbox 變為未勾選
- [ ] **Ctrl + 滾輪後**：Auto Y-Axis checkbox 變為未勾選
- [ ] **手動輸入 Y 軸 Min/Max**：按 Enter 或 Tab 後圖表更新（Auto 需關閉）
- [ ] **勾選 Auto Y-Axis**：Y 軸恢復自動範圍，Min/Max 輸入框變灰
- [ ] **Fit All（選單）**：X 和 Y 軸都恢復完整範圍，Auto Y-Axis 開啟
- [ ] **Fit All（雙擊）**：行為同上
- [ ] **連續平移後 Fit All**：確認能正確恢復（非停留在平移位置）

### 智慧垂直縮放

- [ ] **選中左軸訊號 + Ctrl 滾輪**：僅左軸縮放
- [ ] **選中右軸訊號 + Ctrl 滾輪**：僅右軸縮放
- [ ] **無選中訊號 + Ctrl 滾輪（滑鼠在左半）**：左軸縮放
- [ ] **無選中訊號 + Ctrl 滾輪（滑鼠在右半）**：右軸縮放

### 訊號管理

- [ ] **圖例勾選/取消**：訊號顯示/隱藏
- [ ] **圖例點擊訊號**：該訊號線寬加粗，對應 Y 軸變色
- [ ] **圖例拖曳**：圖例面板可自由拖動位置
- [ ] **圖例拖曳不誤觸**：點擊 CheckBox 不觸發拖曳
- [ ] **右鍵選單 → 選擇訊號**：切換 SelectedSignal
- [ ] **Signals 選單 → Delete Signal**：訊號從圖表移除

### 右鍵選單功能

- [ ] **儲存圖片**：開啟存檔對話框，可儲存 PNG/JPG
- [ ] **複製到剪貼簿**：貼上到其他程式可看到圖表
- [ ] **匯出 CSV**：開啟存檔對話框，CSV 格式正確 (Signal,X,Y)
- [ ] **在新視窗開啟**：獨立視窗顯示靜態截圖
- [ ] **清除所有資料**：圖表清空，訊號保留但無資料
- [ ] **互動說明文字**：一般模式和游標模式顯示不同提示

### 顯示設定

- [ ] **Show Legend 開/關**：圖例覆蓋層顯示/隱藏
- [ ] **Show Grid 開/關**：網格線顯示/隱藏
- [ ] **Show Outline 開/關**：軸框線顯示/隱藏
- [ ] **Live 開/關**：關閉時圖表凍結，開啟後恢復即時更新
- [ ] **修改 Max Pts**：超出上限的舊資料被裁剪

### 邊界情況

- [ ] **無資料時勾選 Cursor**：不崩潰，游標留在預設位置
- [ ] **無訊號時操作**：所有互動不崩潰
- [ ] **單一資料點**：游標可吸附到該點，ΔX/ΔY 為 0
- [ ] **兩個訊號使用不同 Y 軸**：切換 SelectedSignal 後水平線跟隨正確軸
- [ ] **右軸面板**：僅在有右軸訊號時顯示

---

## 11. Best Practices

### 狀態管理

```csharp
// 使用明確的狀態列舉
private enum PlotInteractionMode { None, DraggingCursor, Panning, ZoomingRect }

// 狀態轉換要清晰
_interactionMode = PlotInteractionMode.Panning;  // MouseDown
_interactionMode = PlotInteractionMode.None;     // MouseUp
```

### 軸範圍同步

**任何修改軸範圍的操作，都必須同步更新對應的屬性**：

```csharp
// ✅ 正確：同時更新屬性
_plot.Axes.SetLimitsY(newMin, newMax, targetAxis);
if (isRightAxis) { RightYAxisMin = newMin; RightYAxisMax = newMax; }
else { LeftYAxisMin = newMin; LeftYAxisMax = newMax; }
```

`ApplyAxisLimits` 會在每次渲染時被調用，屬性值不正確會覆蓋手動設置。

### 事件處理

- 在 `OnDataContextChanged` 中先取消訂閱舊 ViewModel 再訂閱新的
- 使用 `e.Handled = true` 防止事件繼續傳播

### 效能考量

- 先過濾可見訊號再迭代（避免重複計算）
- `DisplayData` 使用 `List<Coordinates>` 而非 `IEnumerable`
- 大數據集使用 Min-Max 抽取 (Decimation)

### 核心設計決策

1. **完全自訂互動**: 不依賴 ScottPlot 的 `UserInputProcessor`
2. **智慧軸選擇**: 根據訊號或滑鼠位置選擇要縮放的 Y 軸
3. **真實數據源**: 從訊號數據計算軸範圍，而非依賴軸屬性
4. **事件驅動**: 使用事件實現 ViewModel 與 View 的解耦

---

## 12. File Map

| 檔案 | 職責 |
|------|------|
| `Views/PlotViewUserControl.xaml` | UI 佈局、選單、Tooltip 覆蓋層、圖例 |
| `Views/PlotViewUserControl.xaml.cs` | 事件轉發、圖例拖曳、檔案對話框 |
| `ViewModels/PlotViewModel.cs` | 互動狀態機、游標量測、軸管理、渲染管線 |
| `ViewModels/PlotTestViewModel.cs` | API-Driven Test Simulation |
| `Models/CrosslineModel.cs` | 游標線資料模型 (vLine, hLine, xText, point) |
| `Models/PlotSignal.cs` | 訊號模型 (RawData, DisplayData, Scatter 綁定) |
| `Models/PlotConstants.cs` | 常數定義 (顏色、閾值、精度預設值) |
| `Models/PlotMessages.cs` | PlotMessage 訊息類型與 Payload 定義 |
| `Services/Interfaces/IPlotService.cs` | Public Async API Contract |
| `Services/Data/PlotService.cs` | High-Performance API Implementation |
| `Views/PlotTestWindow.xaml` | Test Window |

---

*Consolidated: 2026-02-14*
*Source files: Plot_Module_using_ScottPlot.md, plot_interaction_design_guide.md, PLOT_CURSOR_IMPLEMENTATION.md, PLOT_AUTOSCALE_IMPLEMENTATION.md, PLOT_SELECTION_ALGORITHM.md, HANDOFF_Rectangle_Zoom_Bug.md*
