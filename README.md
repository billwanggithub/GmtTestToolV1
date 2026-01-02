# GmtTestTool - 微控制器暫存器通用測試工具

這是一個基於 WPF (.NET 9.0) 的通用微控制器暫存器視覺化、編輯與測試工具。它透過 JSON 檔案定義暫存器結構，支援多種 MCU 系列，並提供 USB (HID/CDC) 與 Serial Port 等硬體通訊介面。

## 核心功能

### 1. 暫存器視覺化與操作
*   **動態樹狀結構**：根據 JSON 定義檔自動生成 Peripheral → Register → Field 的三層結構。
*   **即時讀寫**：支援單一暫存器或整批周邊模組的讀取與寫入。
*   **位元欄位 (Field) 解析**：自動將暫存器數值解析為具體的位元欄位，並提供 CheckBox 方便開關/設定。
*   **數值變更高亮**：當前數值與參考基準值不同時自動變色（紅色），並可隨時重置基準。

### 2. 自動化啟動與設定 (`system.json`)
*   **自動發現定義檔**：啟動時根據 `chipFamily` 自動搜尋並載入對應的 `.json` 檔案。
*   **智慧型晶片選擇**：優先尊重 `system.json` 的 `chipName` 設定，若未指定則自動恢復上次使用的晶片。
*   **環境參數配置**：支援韌體版本記錄、串接模式 (Cascade) 與工廠模式 (Factory) 等全域設定。

### 3. 晶片定義編輯器 (Chips Editor)
*   **GUI 編輯介面**：內建完整的編輯器，支援新增、刪除、重排 Device、Chip、Peripheral、Register 與 Field。
*   **屬性設定**：直觀配置位址 (Address)、位元遮罩 (Mask)、預設值與存取權限。

### 4. 測試與除錯工具
*   **暫存器測試工作台 (Test Bench)**：可建立自定義測試清單，支援批次讀寫與自動化驗證。
*   **HID 測試工具 (NEW)**：
    *   **即時監控**：支援 HID 報告即時監控模式，不佔用 CPU 輪詢。
    *   **多模式發送**：提供原始 HID 報告 (Raw) 與 UART 協定命令 (Text/Hex) 雙模式發送。
    *   **智慧過濾**：可根據 Protocol ID (0xA1, 0xA3, 0xB0) 進行接收過濾，或選擇 Raw 模式觀察完整封包（自動處理 HID Report ID 跳過）。
    *   **數據統計與格式**：即時 Tx/Rx 位元組計數（具備獨立重置），支援時間戳記、位元組空格、及換行符 (LF/CRLF) 配置。
    *   **檔案操作**：支援發送資料的載入/儲存，以及接收資料的記錄存檔。
*   **UART over HID 測試工具 (NEW)**：
    *   **專屬配置**：提供獨立的 UART 參數設定介面（鮑率、同位檢查、停止位）。
    *   **雙區塊介面**：採用左側配置、右側資料收發的直觀佈局。
    *   **原始資料收發**：支援文字與十六進位模式的 Raw UART 資料發送與即時接收監控（支援 ID 0xA3 封包解析）。
    *   **自動同步**：接收視窗支援自動捲動與時間戳記。
    *   **持久化設定**：參數可儲存至 `uartconfig.json` 並於啟動時自動載入。
*   **I2C 測試工具**：提供底層 I2C 指令發送，支援調整時脈、延遲與超時，參數與主畫面自動同步。
*   **標籤欄位監控 (Tagged Fields)**：利用 Tag 屬性跨暫存器監控特定功能的位元狀態（如 Error、Status）。

### 5. 硬體通訊與安全
*   **多協定分層架構**：支援 UART/I2C over USB/HID 與 UART over USB/CDC (Virtual COM)。
*   **事件驅動 HID**：採用非輪詢讀取機制，極低 CPU 佔用且即時響應。
*   **自動連線與熱插拔**：背景掃描 USB 裝置，支援斷線自動重連。
*   **版本化 Registry 儲存**：設定儲存於 `Software\GmtTestTool260101`，啟動時自動清理舊版無用登錄項。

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
├── Models/                      # 資料模型 (JSON 對應、系統設定)
│   ├── SystemSettings.cs        # system.json 模型
│   └── GlobalConstants.cs       # 全域常數 (Registry Path 等)
├── ViewModels/                  # MVVM 邏輯層 (RegisterView, Main, ChipsEditor 等)
├── Views/                       # WPF 視窗與自定義控制項
├── Services/                    # 核心服務 (硬體通訊、電源管理、操作模式)
├── Helpers/                     # 輔助工具 (CRC, Register Lookup)
├── TaggedFields/                # 標籤欄位功能模組
├── system.json                  # 啟動自動化設定
├── usbconfig.json               # USB VID/PID 與掃描過濾設定
├── i2cconfig.json               # I2C 協定參數設定
└── uartconfig.json              # UART 協定參數設定
```

## 使用指南

### 1. 啟動與自動載入
程式啟動後會檢查 `system.json`：
1. 若 `chipFamily` 有值（如 `MXXXX`），會自動搜尋目錄下包含該名稱的 JSON 並載入。
2. 若 `chipName` 有值，會強制選中該晶片並更新登錄表。
3. 若 `chipName` 為空，則會自動載入上次關閉程式前選中的晶片。

### 2. 操作模式切換
*   `User Mode`: 預設模式，自動隱藏 Tag 為 `backdoor` 的周邊。
*   快速鍵切換進階模式：
    *   `CTRL+SHIFT+ALT+F11`: 切換至 **BackDoor Mode**。
    *   `CTRL+SHIFT+ALT+F1`: 切換至 **Engineering Mode**。

### 3. 硬體通訊
*   點擊狀態列的 USB 圖示或使用「ToolBox -> USB 連接」配置連線。
*   支援自動寫入 (Auto Write) 與寫入後自動驗證 (Auto Verify)。

---
*文件更新日期：2026-01-02*
