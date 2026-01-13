# GmtTestTool - 微控制器暫存器通用測試工具

這是一個基於 **WPF (.NET 9.0)** 的通用微控制器暫存器視覺化、編輯與測試工具。它透過 JSON 檔案定義暫存器結構，支援多種 MCU 系列，並提供 USB (HID/CDC) 與 Serial Port 等硬體通訊介面。

## 🚀 核心功能

### 1. 暫存器視覺化與操作
*   **動態樹狀結構**：根據 JSON 定義檔自動生成 Peripheral → Register → Field 的三層結構。
*   **即時讀寫**：支援單一暫存器或整批周邊模組的讀取與寫入。
*   **位元欄位 (Field) 解析**：自動將暫存器數值解析為具體的位元欄位，並提供 CheckBox 方便設定。
*   **數值變更高亮**：當前數值與參考基準值不同時自動變色（紅色），並可隨時重置基準。
* **企業視覺識別**：主視窗整合企業 Logo，採用專業的工業級 UI 設計。

### 2. 智慧啟動流程 (Startup Flow)
1.  **USB 自動偵測**：啟動後自動掃描 `usbconfig.json` 定義的裝置。
2.  **韌體版本檢查**：連線後讀取硬體版本，並與 `system.json` 目標版本比對。
3.  **自動載入晶片**：根據 `system.json` 設定自動載入對應的暫存器定義檔 (.json)。

### 3. 操作模式與安全性 (Operation Mode)
*   **模式切換**：支援透過全域熱鍵在**任何視窗**進行切換：
    *   `CTRL+SHIFT+ALT+F11`: **BackDoor Mode** (顯示 Tag 為 "backdoor" 的周邊)。
    *   `CTRL+SHIFT+ALT+F1`: **Engineering Mode**。
*   **數據競爭保護 (Anti-Race Condition)**：
    *   **輸入保護**：當使用者聚焦於暫存器欄位進行編輯時，系統會自動標記 `IsEditing` 狀態，防止背景硬體自動更新沖掉尚未完成的輸入內容。
    *   **更新抑制**：實作內部更新抑制旗標，徹底消除 UI 與 Model 之間的更新風暴與無限迴圈。
*   **執行緒安全**：所有硬體存取（I2C/UART/PWM）皆受 `SemaphoreSlim` 保護，確保多緒環境下的封包順序與穩定。

### 4. 高效能繪圖模組 (Plotting Module - ScottPlot 5)
*   **即時監控**：支援 30 FPS 渲染節流，在大數據量下保持流暢。
*   **雙游標系統**：支援座標量測、Delta 計算與高精度數值顯示。
*   **磁吸式互動 UX (Magnetic Snap)**：
    *   **游標開啟時**：左鍵點擊圖表任何位置皆會自動捕捉最近的游標並跟隨拖曳（200px 半徑）；右鍵定義為**平移 (Pan)**。
    *   **游標關閉時**：恢復為傳統的左鍵平移與右鍵框選縮放。
*   **數據一致性**：對繪圖數據流實施了 `SyncLock` 保護，確保在背景匯出 CSV 檔案時，前端繪圖與數據更新不會發生線程衝突。
*   **曲線特性**：速度曲線（Speed Curve）預設採用**折線圖 (Piece-wise linear)**，確保與硬體步進邏輯一致。

### 5. 測試工具集
*   **零警告編譯**：全面優化 Nullability 與類型匹配，確保專案具備高品質的代碼基準。
*   **CRC 穩定性與同步**：
    *   **絕對位址排序**：修正全域 CRC 演算法，改採絕對位址排序，確保跨周邊 CRC 計算結果與 Legacy 規範完全一致。
    *   **大量更新優化**：在載入配置、批次讀取與重置期間實施 CRC 更新抑制，大幅提升操作流暢度並解決顯示不同步問題。
*   **韌體更新**：支援 Bootloader 模式下的數據編碼傳輸與 Flash 燒錄。
*   **UART / I2C 測試**：統一佈局，支援 Hex/Decimal/String 多格式顯示。
*   **PWM 測試**：支援頻率與佔空比的即時同步與高精度微調。
*   **M8322CA 專屬面板**：支援速度曲線模式 (COO, CCO, COP, OOO) 的視覺化調試。

## 🛠 開發規範 (Developer Guidelines)

為維持專案品質，開發時請遵循以下慣例：

*   **MVVM 架構**：使用 `CommunityToolkit.Mvvm`。
    *   優先使用 `[ObservableProperty]` 與 `[RelayCommand]`。
    *   ViewModel 不得直接參照 View。
*   **UI 設計**：
    *   優先使用 `<DockPanel>` 進行佈局。
    *   所有 `TextBox` 綁定應設定 `UpdateSourceTrigger=LostFocus`。
    *   實作 Enter 鍵觸發 LostFocus 的行為，確保「按下 Enter 即套用」。
*   **硬體通訊**：
    *   所有 I/O 操作必須為非同步 (`Async/Await`)。
    *   存取硬體匯流排前必須使用 `await _semaphore.WaitAsync()` 進行鎖定。
*   **設定管理**：
    *   所有設定檔皆位於 `configuration/` 資料夾。

## 📂 專案結構

```
GmtTestTool/
├── Assets/                      # 圖片、Logo 與視覺資源
├── Models/                      # Data Models 與全域常數
├── ViewModels/                  # MVVM 邏輯層
├── Views/                       # WPF 視窗與自定義控制項
├── Services/                    # 核心服務 (Hardware, Plot, Data)
├── Helpers/                     # 輔助工具 (CRC, Regex Parser, SpeedCurveHelper)
├── chips/                       # 晶片定義 JSON 檔案
├── configuration/               # 系統、USB、I2C、UART 配置檔
└── README.md                    # 本文件
```

## 🚀 快速開始

```bash
# 還原相依套件
dotnet restore

# 編譯專案
dotnet build

# 執行應用程式
dotnet run
```

---
*上次更新日期：2026-01-13 (Updated for CRC synchronization and performance optimization)*