# 優化的訊號選取演算法與事件處理 (Optimized Signal Selection & Event Handling)

## 1. 簡介
在高效能繪圖模組 (Plotting Module) 中，為了提供類似專業示波器的操作體驗，我們針對「訊號選取」與「互動衝突」進行了深度優化。本文件詳細說明了背後的演算法邏輯與事件處理機制。

## 2. 核心問題
在處理高頻馬達測試數據時，傳統繪圖互動面臨兩個主要挑戰：
1.  **選取困難**：當啟用數據抽取 (Decimation) 後，螢幕上的數據點變得稀疏。傳統的「點擊命中 (Point Hit-Testing)」要求使用者必須精確點擊在數據點上，這在波形快速變動或點數較少時非常困難。
2.  **操作衝突**：滑鼠左鍵同時負責「平移圖表 (Panning)」、「拖拽游標 (Cursor Dragging)」與「切換訊號 (Signal Selection)」，容易造成誤觸（例如想選訊號卻變成拖動圖表）。

## 3. 解決方案：線段插值選取演算法 (Linear Interpolation Selection)

我們捨棄了傳統的點搜尋，改採用基於幾何的插值演算法，將點擊視為對「連續波形」的操作。

### 演算法步驟
1.  **範圍搜尋**：當滑鼠點擊時，取得滑鼠游標的 X 座標 ($X_{mouse}$) 與 Y 座標 ($Y_{mouse}$)。
2.  **相鄰點定位**：在每個訊號的顯示數據 (DisplayData) 中，利用 X 座標快速搜尋（Binary Search 或 Linear Search），找到包圍 $X_{mouse}$ 的兩個相鄰數據點 $P_1(x_1, y_1)$ 與 $P_2(x_2, y_2)$。
3.  **線性插值 (Interpolation)**：計算滑鼠 X 位置在波形連線上的理論 Y 值 ($Y_{target}$)。
    $$ Y_{target} = y_1 + (y_2 - y_1) \times \frac{X_{mouse} - x_1}{x_2 - x_1} $$
4.  **像素距離計算**：將虛擬的目標點 $(X_{mouse}, Y_{target})$ 轉換回螢幕像素座標，並計算與滑鼠實際點擊位置的垂直像素距離 ($\Delta Y_{pixel}$)。
5.  **寬容判定 (Hit Testing)**：若 $\Delta Y_{pixel}$ 小於設定的感應閥值 (**200px**)，則判定為選中該訊號。系統會選取所有候選訊號中距離最近的一個。

### 參數設定
*   **檔案位置**: `ViewModels/PlotViewModel.cs`
*   **方法**: `GetNearestSignal(Pixel mousePixel)`
*   **感應閥值**: `const double MaxVerticalDist = 200;` (大幅提升選取容錯率)

## 4. 事件優先級處理 (Event Priority Handling)

為了在這個單一畫布上實現多種互動，我們建立了一套嚴格的事件攔截機制。

### 優先級順序 (由高至低)
1.  **游標拖拽 (Cursor Dragging)**
    *   **判定**：滑鼠是否懸停在垂直游標線 (Vertical Line) 的感應區內。
    *   **行為**：鎖定游標物件，進入拖拽模式。
    *   **實作**：`GetLineUnderMouse` 檢查。

2.  **訊號選取 (Signal Selection)**
    *   **判定**：若未觸發游標，則執行上述「線段插值演算法」。
    *   **行為**：
        *   將該訊號設為 `SelectedSignal`。
        *   加粗線條並更新 Y 軸關聯顏色。
        *   **關鍵操作**：設定 `e.Handled = true`。
    *   **目的**：阻止事件繼續傳遞給底層圖表庫，避免同時觸發平移。

3.  **圖表平移 (Panning / Zooming)**
    *   **判定**：前兩者皆未觸發。
    *   **行為**：交由 ScottPlot 內建的 `WpfPlot` 處理標準的平移縮放操作。

### 實作細節
*   **View 層 (`PlotViewUserControl.xaml.cs`)**：
    使用 `PreviewMouseDown` 事件來攔截操作，根據 ViewModel 回傳的處理結果決定是否中斷事件冒泡。
    ```csharp
    // 虛擬碼示意
    if (ViewModel.TrySelectSignal(mousePos)) {
        e.Handled = true; // 阻止圖表平移
    }
    ```

## 5. 總結
這套機制成功將專業儀器的操作手感帶入 WPF 應用程式，解決了稀疏數據難以互動的問題，並確保了複雜操作下的流暢性與準確性。
