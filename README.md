# GmtTestTool - 微控制器暫存器通用測試工具

這是一個基於 WPF (.NET 9.0) 的通用微控制器暫存器視覺化、編輯與測試工具。它透過 JSON 檔案定義暫存器結構，支援多種 MCU 系列，並提供 USB (HID/CDC) 與 Serial Port 等硬體通訊介面。

## 核心功能

### 1. 暫存器視覺化與操作
*   **動態樹狀結構**：根據 JSON 定義檔自動生成 Peripheral → Register → Field 的三層結構。
*   **即時讀寫**：支援單一暫存器或整批周邊模組的讀取與寫入。
*   **位元欄位 (Field) 解析**：自動將暫存器數值解析為具體的位元欄位，並提供 CheckBox 方便開關/設定。
*   **數值變更高亮**：當前數值與參考基準值不同時自動變色（紅色），並可隨時重置基準。
* **企業視覺識別**：主視窗整合企業 Logo 與應用程式圖示，提供專業的使用者介面。
* **統一介面佈局**：所有測試工具（I2C, UART, HID）採用一致的設計語彙與佈局邏輯（左側配置、右側操作），降低使用者學習成本。
* **多格式顯示支援**：測試工具支援 Hex、Decimal (0-255) 與 String (ASCII/UTF-8) 格式，滿足不同通訊協議的除錯需求。
* **組件版本追蹤**：主視窗標題列自動顯示目前組件版本號（Assembly Version），方便版本識別與回報。

### 2. 智慧啟動流程 (Startup Flow)
為了確保硬體與軟體狀態同步，程式實作了嚴格的順序啟動邏輯：
1.  **USB 自動偵測**：啟動後自動掃描 `usbconfig.json` 定義的裝置，並執行 5 秒自動偵測流程。
2.  **韌體版本檢查**：連線成功後自動讀取硬體版本，並與 `system.json` 的目標版本比對。若版本不符，會主動提示使用者更新韌體。
3.  **自動載入晶片**：最後根據 `system.json` 的 `chipFamily` 與 `chipName` 自動載入對應的暫存器定義檔。

### 3. 自動化設定 (`system.json`)
*   **自動發現定義檔**：啟動時根據 `chipFamily` 自動搜尋並載入對應的 `.json` 檔案。
*   **嵌入式資源機制**：內建常用晶片定義（GXXXX、MXXXX、AT24C02），減少部署檔案，同時支援用戶自訂覆蓋。
*   **智慧型晶片選擇**：優先尊重 `system.json` 的 `chipName` 設定，若未指定則自動恢復上次使用的晶片。
*   **環境參數配置**：支援韌體版本記錄、串接模式 (Cascade) 與工廠模式 (Factory) 等全域設定。

### 4. 晶片定義編輯器 (Chips Editor)
*   **GUI 編輯介面**：內建完整的編輯器，支援新增、刪除、重排 Device、Chip、Peripheral、Register 與 Field。
*   **屬性設定**：直觀配置位址 (Address)、位元遮罩 (Mask)、預設值與存取權限。

### 5. 測試與除錯工具
*   **韌體更新工具 (Firmware Update)**：
    *   **完整協議支援**：內建對應 `BootLoader.cs` 的通訊協定，支援進入 Bootloader、Flash 擦除、數據燒錄與重置。
    *   **數據編碼**：自動進行 `XOR 0xFF` 編碼以符合傳輸規格。
    *   **分段傳輸與校驗**：支援 1024-byte 分段寫入及 `GMTboot:` ACK 回傳驗證。
    *   **自動重連**：支援裝置重啟後的自動模式切換（Normal ↔ Bootloader RAW 模式）。
*   **控制台與日誌系統**：
    *   **即時顯示**：多色 Log 顯示不同等級訊息。
    *   **儲存日誌**：工具列新增「儲存日誌」功能，可將控制台內容匯出為 `.log` 檔案。
    *   **樣式配置**：支援字體、字號調整，以及時間戳記開關。
*   **暫存器測試工作台 (Test Bench)**：可建立自定義測試清單，支援批次讀寫與自動化驗證。
*   **HID 測試工具**：支援 HID 報告監控、多模式發送與過濾。
* **UART over HID 測試工具**：提供獨立參數配置（Baud, Parity, StopBits），具備雙區塊收發介面，支援 **Hex** 與 **String** 發送，以及 **Hex、Decimal、String** 三種接收顯示格式。
* **I2C 測試工具**：提供底層 I2C 指令發送與 EEPROM 讀寫測試，支援調整時脈、延遲、超時與頁大小。與 UART 工具採用**統一介面佈局**，並支援相同的多格式讀寫選項。
* **PWM 測試工具**：
    *   **即時同步控制**：頻率、佔空比、反相設定變更時立即同步至硬體，無需手動點擊初始化或設定按鈕。
    *   **高精度微調**：提供微調按鈕與預設佔空比選項 (0%, 25%, 50%, 75%, 100%)。
    *   **解析度顯示**：根據系統時脈自動計算並顯示當前頻率下的 PWM 解析度與步數。
    *   **自動初始化**：在 Normal 模式連線時自動偵測並初始化預設 PWM 通道。
* **標籤欄位監控 (Tagged Fields)**：利用 Tag 屬性跨暫存器監控特定功能的位元狀態（如 Error、Status）。
* **M8322CA 專屬測試面板**：
    *   **手動佈局能力**：採用像素級 Canvas 定位，允許在 XAML 中直接精確指定每個暫存器欄位的座標與尺寸。
    *   **規格化命名**：欄位屬性遵循 `fieldXXYY` 命名規範（地址+偏移），與硬體手冊完全對應。
    *   **抗競態同步機制**：引入 `CancellationToken` 任務取消與 `ChipLoadedMessage` 非同步訊息協定，確保在高頻切換晶片或啟動過程中資料的完整性與顯示穩定。
    *   **自動隱藏機制**：支援晶片型號動態匹配，非 M8322CA 模式下自動徹底隱藏相關欄位。
    *   **速度曲線調校 (Speed Curve Tuning)**：
        *   **多模式支援**：完整支援 COO、CCO、COP、OOO 四種速度曲線模式，每種模式擁有獨立且精確的 UI 佈局。
        *   **可拖曳畫布 (Draggable Canvas)**：在工程模式下，所有參數控制項與圖表均可透過滑鼠拖曳調整位置，實現像素級的 UI 對齊。
        *   **即時動態繪圖**：整合 ScottPlot 5，根據 XP/YP/RP 參數即時繪製速度曲線，支援 OOO 模式的階梯狀啟動與虛線顯示。
        *   **智慧參數計算**：自動計算起轉/停轉點、RPM 預估值，並處理 OOO 模式下的特殊暫存器映射與公式反轉。

### 6. 高效能繪圖模組 (Plotting Module)
基於 ScottPlot 5.0 開發的高性能示波器風格繪圖介面，具備以下特點：
*   **示波器級視覺化**：支援即時數據串流、互動式圖例 (WPF Overlay)、雙 Y 軸 (Left/Right) 顯示與自動縮放。
*   **非同步 API 架構**：提供線程安全的 `IPlotService` 介面，支援 `AddDataPointAsync`、`UpdateSignalDataAsync` 等非同步操作，完全與 UI 解耦。
*   **極致效能優化**：
    *   **渲染節流 (Throttling)**：固定 30 FPS 渲染頻率，避免高頻數據凍結介面。
    *   **數據抽取 (Decimation)**：智慧 Min-Max 演算法，支援 10 萬點以上流暢顯示與互動。
    *   **並行處理**：使用 `ConcurrentQueue` 緩衝數據，消除跨執行緒競爭。
*   **進階測量功能**：
    *   **雙游標系統 (C0/C1)**：支援程式化位置設定與自動吸附 (Snapping)。
    *   **即時量測**：狀態列即時顯示游標座標與 Delta (ΔX, ΔY) 差值。
    *   **高精度模式**：可獨立設定座標軸與游標的小數位數。
*   **互動體驗**：優化的訊號選取演算法 (200px 感應區) 與事件處理，解決了傳統圖表控制項在拖拽與平移間的衝突。

### 7. 硬體通訊與安全
*   **統一硬體控制服務 (`IHardwareControlService`)**：
    *   **單一入口**：整合 MCU 控制、PWM 管理與暫存器通訊協議建立，簡化開發流程。
    *   **MCU 系統控制**：直接存取 GPIO、Relay、System Reset 與 Memory/Flash。
    *   **PWM 資源管理**：統一管理 MCU Timer 與外部晶片 (UART/I2C) 的 PWM 通道，支援頻率/佔空比即時調整與自動初始化。
    *   **混合數據傳輸**：支援 HID 混合封包 (Mixed Data Report)，高效傳輸 MCU 記憶體數據。
*   **多協定分層架構**：支援 UART/I2C over USB/HID 與 UART over USB/CDC (Virtual COM)。
*   **事件驅動 HID**：採用非輪詢讀取機制，極低 CPU 佔用且即時響應（支援 ID 0xA1, 0xA2, 0xA3, 0xB0）。
*   **自動連線與熱插拔**：背景掃描 USB 裝置，支援斷線自動重連。
*   **版本化 Registry 儲存**：設定儲存於 `Software\GmtTestTool260101`。

## 快速開始

### 環境需求
*   Windows 10 / 11
*   .NET 9.0 Runtime

### 編譯與執行
```bash
# 還原相依套件並編譯
dotnet restore
dotnet build

# 執行應用程式
dotnet run
```

## 專案結構概覽

```
GmtTestTool/
├── Assets/                      # 圖片、圖示與視覺資源 (WPF Resource)
├── Models/                      # 資料模型 (JSON 對應、系統設定)
├── ViewModels/                  # MVVM 邏輯層
├── Views/                       # WPF 視窗與自定義控制項
├── Services/                    # 核心服務 (硬體通訊、韌體更新、電源管理)
│   ├── Hardware/                # 硬體實作 (McuService, PwmService, Transport)
│   └── Interfaces/              # 服務介面 (IHardwareControlService, IPwm)
├── Helpers/                     # 輔助工具 (CRC, Register Lookup, 嵌入式資源)
├── chips/                       # 晶片定義檔 (作為嵌入式資源，可被覆蓋)
├── configuration/               # 設定檔 (usb, i2c, uart, system)
├── firmware/                    # 韌體更新用的二進位檔案
└── README.md                    # 本文件
```

## 使用指南

### 1. 啟動流程與自動載入
程式啟動後會依序執行以下流程：
1.  **偵測硬體**：顯示 USB 偵測進度視窗（若啟用自動連線）。
2.  **驗證版本**：比對裝置韌體與系統預期版本。
3.  **初始化視圖**：載入 `system.json` 指定的晶片 JSON 檔案並展開暫存器列表。

**資產管理 (WPF Resource)：**
*   **Assets 目錄**：存放所有的 UI 圖示與圖片（如 `GMT_LOGO.ico`, `gmt_horizonaltal_logo.png`）。
*   **建置動作**：所有位於 `Assets/` 的檔案均設為 `Resource`，可直接在 XAML 中透過 `/Assets/filename` 引用。

**晶片定義檔載入機制（嵌入式資源）：**
*   **內建定義**：GXXXX.json、MXXXX.json、AT24C02.json 已作為嵌入式資源內建於程式中，無需額外部署。
*   **覆蓋機制**：如需自訂晶片定義，只需在執行檔目錄建立 `chips/` 資料夾並放置同名 JSON 檔案，程式會優先載入文件系統版本。

### 2. 操作模式切換
現在支援在應用程式的**任何視窗**（包含主視窗與所有子工具視窗）中使用以下全域熱鍵：
*   `CTRL+SHIFT+ALT+F11`: 切換至 **BackDoor Mode**。
*   `CTRL+SHIFT+ALT+F1`: 切換至 **Engineering Mode**。

### 3. 韌體更新
透過「工具箱 -> 韌體更新」進入介面，選擇 `.bin` 檔案後即可開始自動更新流程。過程中可透過「控制台」觀察詳細通訊日誌。

---
*文件更新日期：2026-01-09 (Implemented Global Hotkeys and M8322CA specialized test features)*