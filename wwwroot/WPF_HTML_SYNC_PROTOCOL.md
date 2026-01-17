# WPF <=> HTML 同步通訊協議規範 (SignalR)

本文件定義了 GmtTestTool 中 WPF 應用程式與 HTML 介面之間的通訊協議與資料結構。

## 📡 核心技術
- **傳輸層**: SignalR (WebSockets 優先)
- **埠號**: 預設 5050 (http://localhost:5050)
- **Hub 路徑**: `/speedcurvehub`

## 🔄 雙向同步機制

### 1. WPF -> HTML (下行)
WPF 負責通知所有連線的客戶端欄位變更。

| 訊息名稱 | 資料結構 | 觸發時機 |
| :--- | :--- | :--- |
| `FieldUpdated` | `(string fieldId, object value)` | 單一欄位變更 (經防抖) |
| `FullStateUpdated` | `Dictionary<string, object?>` | * 初次連線<br>* 手動重新整理<br>* 關鍵模式切換 |

### 2. HTML -> WPF (上行)
HTML 負責將使用者操作發回 WPF。

| 訊息名稱 | 資料結構 | 處理邏輯 |
| :--- | :--- | :--- |
| `UpdateField` | `(string fieldId, object value)` | WPF 接收後更新對應的 `FieldModel.NumericValue` |
| `RequestFullState` | (無) | 請求 WPF 廣播當前所有狀態 |

---

## 🛠 重要同步規範

### 📌 防抖與節流 (Throttling)
- **WPF 端**:
    - **廣播節流**: 使用 `System.Threading.Timer` (200ms) 合併連續的廣播請求。
    - **快取檢查**: 使用內容深度比較 (`AreDictionariesEqual`)，若數值內容未變，則 100ms 內不重複廣播。
- **HTML 端**:
    - **同步鎖 (isSyncing)**: 當正在處理來自 WPF 的更新時，全域旗標 `isSyncing` 設為 true，期間產生的 `change` 事件不會發回 WPF，防止死循環。

### 📌 欄位映射規則 (Field Mapping)
HTML 端的 `fieldMappings` 字典負責將 HTML 標籤 ID 映射至 WPF 控制名稱。
- **一對多支援**: 一個 WPF 欄位可以對應到多個 HTML 元件（例如 `Field0800` 對應 `coo-yp2`, `cco-yp2`, `ooo-yp2`）。

### 📌 列表同步 (Dropdowns)
- WPF 廣播時會包含以 `List` 結尾的鍵值（例如 `Field0500List`），內容為物件陣列 `[{ index: 0, value: "COO" }, ...]`。
- HTML 收到後會執行 `populateDropdown` 動態重建下拉選單選項。

---

## 📈 圖表渲染協議
WPF 每秒（或在數值變更時）會計算並發送 `ChartPoints` 欄位。
- **格式**: `[{ x: 0, y: 10 }, { x: 50, y: 50 }, ...]` (座標範圍 0-100)。
- **渲染**: HTML 收到後調用 `updateChart()` 並透過 Canvas 重新渲染折線圖。

## 🔐 安全性與生命週期
- **緩存控制**: 所有 HTTP 回應頭均強制加上 `no-cache`, `no-store` 以確保瀏覽器抓取到最新的 JS/CSS。
- **資源釋放**: WPF APP 退出時會調用 `SpeedCurveWebService.Dispose()`，確保 Kestrel 伺服器正確關閉並釋放埠號。

---
*文件更新日期: 2026-01-16*
