---
description: 分析 Viewbox+Canvas 佈局的 UserControl，計算最佳 Canvas 尺寸以消除死角空間，使內容充滿可用視窗區域
---

# Fit Canvas to Window

分析使用 `Viewbox Stretch="Fill"` + `ListBox` + `Canvas` 佈局的 UserControl，計算最佳 Canvas 尺寸以消除死角空間。

**目標檔案**: $ARGUMENTS (一個或多個 XAML 路徑，以空格分隔，例如 `Views/M8314aa/SpeedCurveCcoControl.xaml Views/M8314aa/SpeedCurveCooControl.xaml`)

如果 `$ARGUMENTS` 為空，詢問使用者要處理哪些檔案。

---

## 原理

這些 UserControl 使用 `Viewbox Stretch="Fill"` 包裹一個固定尺寸的 Canvas。Viewbox 會將整個 Canvas 縮放以填滿父容器。如果 Canvas 尺寸大於實際內容所需，就會產生死角空間（dead space），使所有控件看起來比必要的更小。

**關鍵公式**：
- 縮放比例 = 可用空間 / Canvas 尺寸
- Canvas 尺寸越大 → 縮放比例越小 → 控件越小 → 死角越多
- Canvas 尺寸越接近內容邊界 → 縮放比例越大 → 控件越大 → 填滿視窗

---

## 步驟 1：讀取並分析 XAML

對每個目標檔案：

1. 讀取完整的 XAML 檔案
2. 找到以下三個同步的尺寸值：
   - `d:DesignWidth` / `d:DesignHeight`（UserControl 屬性）
   - `ListBox` 的 `Width` / `Height`
   - `Canvas`（在 `ItemsPanelTemplate` 內）的 `Width` / `Height`
3. 列出所有 `ListBoxItem` 的位置和尺寸：
   - `Canvas.Left` (X)
   - `Canvas.Top` (Y)
   - `Width` (W)
   - `Height` (H)
   - `x:Name`（用於識別）

---

## 步驟 2：計算內容邊界

對每個 ListBoxItem 計算其右邊界和下邊界：

```
rightEdge = Canvas.Left + Width
bottomEdge = Canvas.Top + Height
```

找出所有項目的最大值：

```
maxRight  = max(所有 ListBoxItem 的 rightEdge)
maxBottom = max(所有 ListBoxItem 的 bottomEdge)
```

**注意**：
- 忽略沒有明確 `Width`/`Height` 的項目（如純文字圖例），這些通常很小
- 對使用小數點座標的項目（如 `Canvas.Left="14.7"`），向上取整計算

---

## 步驟 3：計算建議的 Canvas 尺寸

```
建議寬度 = ceil(maxRight / 10) * 10 + 10    # 向上取整到 10 的倍數，加 10px 邊距
建議高度 = ceil(maxBottom / 10) * 10 + 10   # 同上
```

**範例**：
- maxRight = 928 → ceil(928/10)*10 + 10 = 930 + 10 = **940**
- maxBottom = 595 → ceil(595/10)*10 + 10 = 600 + 10 = **610**

---

## 步驟 4：產生分析報告

對每個檔案產生表格，格式如下：

```
## {檔案名稱}

### 當前尺寸
Canvas: {currentWidth} × {currentHeight}

### ListBoxItem 邊界分析

| 元素名稱 | Left | Top | Width | Height | Right Edge | Bottom Edge |
|----------|------|-----|-------|--------|------------|-------------|
| Plot     | 240  | 25  | 690   | 440    | 930        | 465         |
| XP2      | 696  | 478 | 220   | 40     | 916        | 518         |
| Warning  | 530  | 534 | 400   | 80     | 930        | 614         |
| Status   | 10   | 570 | 520   | 80     | 530        | 650         |
| ...      | ...  | ... | ...   | ...    | ...        | ...         |

### 計算結果
Max Right Edge:  {maxRight}  → 建議寬度: {proposedWidth}  (節省 {currentWidth - proposedWidth}px)
Max Bottom Edge: {maxBottom} → 建議高度: {proposedHeight} (節省 {currentHeight - proposedHeight}px)

### 需要調整的元素
（列出需要向左移動的元素，使其右邊界不超過建議寬度）
```

---

## 步驟 5：使用者確認後執行修改

呈現所有檔案的分析報告，請使用者確認後再修改。

### 5a. 更新 Canvas 尺寸（3 處必須同步）

```xml
<!-- 1. UserControl 的 d:DesignWidth/d:DesignHeight -->
d:DesignHeight="{proposedHeight}"
d:DesignWidth="{proposedWidth}"

<!-- 2. ListBox 的 Width/Height -->
<ListBox Width="{proposedWidth}" Height="{proposedHeight}" ...>

<!-- 3. Canvas 的 Width/Height（在 ItemsPanelTemplate 內） -->
<Canvas Width="{proposedWidth}" Height="{proposedHeight}" ... />
```

### 5b. 調整超出邊界的元素位置

如果寬度縮減，需要向左移動那些右邊界超出新 Canvas 寬度的元素：

**移動策略**（按優先級）：

1. **Plot（圖表）**：優先通過 `Left 向左移 + Width 增加` 來填滿可用空間
   - 新 Left = 原 Left - 減少的寬度量（但不小於左側控件的右邊界 + 10）
   - 新 Width = 新 Canvas 寬度 - 新 Left - 10（右側保留 10px 邊距）
2. **底部控件行**（XP1, XP2, Shutdown 等）：整體向左移動相同的偏移量
3. **圖例文字**（Open Loop / Close Loop）：與 Plot 左邊界對齊
4. **警告框**（Warning）：向左移動，確保 Left + Width ≤ Canvas 寬度 - 10

**不移動的元素**：
- 左側控件欄（Left=10~15 的元素）— 已經靠左
- Status Box（通常也在左側）

### 5c. 位置對齊原則

- 所有調整後的 Left 值取整到整數
- 如果原始值有小數（如 `14.7`），保持小數
- Plot 右邊界與 Canvas 右邊界保持 10px 邊距
- 底部控件行的最右邊元素（通常是 XP2）的右邊界（Left+Width）應接近但不超過 Canvas 寬度 - 10

---

## 步驟 6：驗證

1. **邊界檢查**：確認所有 ListBoxItem 的 `Left + Width ≤ Canvas Width` 和 `Top + Height ≤ Canvas Height`
2. **建置驗證**：`dotnet build` 確認無編譯錯誤
3. **產出摘要**：

```
## 修改摘要

| 檔案 | 原始尺寸 | 新尺寸 | 寬度節省 | 高度節省 |
|------|---------|--------|---------|---------|
| CCC  | 1000×700 | 940×660 | 60px   | 40px   |
| CCO  | 1000×700 | 940×600 | 60px   | 100px  |
| ...  | ...      | ...    | ...     | ...    |
```

---

## 常見場景

### 場景 1：僅縮減高度（底部死角）

Canvas 高度遠大於內容所需。常見於 Status Box 下方有大量空白。

- 只需更新三處高度值
- 無需移動任何元素

### 場景 2：僅縮減寬度（右側死角）

Canvas 寬度遠大於內容右邊界。如截圖中顯示的右側空白。

- 更新三處寬度值
- 向左移動底部控件行
- 擴展 Plot 寬度以利用空間

### 場景 3：同時縮減寬度和高度

兩個方向都有死角。

- 先處理寬度（移動元素）
- 再處理高度（通常不需移動）
- 最後統一更新三處尺寸

### 場景 4：內容已充滿 Canvas

分析後發現建議尺寸與當前尺寸相同或差異 ≤ 10px。

- 報告「此控件已最佳化，無需調整」
- 不做任何修改

---

## 參考範例

以下是已完成最佳化的控件及其尺寸，可作為同類控件的參考：

| 控件 | Canvas 尺寸 | 內容區域 | 邊距 |
|------|------------|---------|------|
| M8314AA OOO | 940 × 620 | 930 × 615 | 10px / 5px |
| M8314AA CCO | 940 × 600 | 930 × 595 | 10px / 5px |
| M8314AA COO | 940 × 640 | 930 × 630 | 10px / 10px |
| M8314AA CCC | 940 × 660 | 930 × 650 | 10px / 10px |
| M8322CA CCO | 1000 × 610 | 990 × 600 | 10px / 10px |

---

## 注意事項

- **三處尺寸必須同步**：`d:DesignWidth/Height`、`ListBox Width/Height`、`Canvas Width/Height` 必須設為相同的值
- **Viewbox Stretch 模式**：`Fill` 會分別縮放 X/Y 軸（可能輕微變形），`Uniform` 保持等比縮放（保留最大死角方向的邊距）。本工具假設使用 `Fill` 模式
- **不修改元素尺寸**：除了 Plot 的 Width 可以擴展外，其他元素的 Width/Height 保持不變
- **不修改 code-behind**：此工具只修改 XAML 檔案
