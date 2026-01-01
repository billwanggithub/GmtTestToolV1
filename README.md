# GmtTestTool - 微控制器暫存器通用測試工具

這是一個基於 WPF (.NET 9.0) 的通用微控制器暫存器視覺化、編輯與測試工具。它透過 JSON 檔案定義暫存器結構，支援多種 MCU 系列，並提供 USB (HID/CDC) 與 Serial Port 等硬體通訊介面。

## 核心功能

### 1. 暫存器視覺化與操作
*   **動態樹狀結構**：根據 JSON 定義檔自動生成 Peripheral → Register → Field 的三層結構。
*   **即時讀寫**：支援單一暫存器或整批周邊模組的讀取與寫入。
*   **位元欄位 (Field) 解析**：自動將暫存器數值解析為具體的位元欄位，並提供 CheckBox 方便開關/設定。
*   **數值變更高亮**：
    *   **紅色**：當前數值與參考基準值不同時自動變色。
    *   **重置顏色**：可設定當前數值為新的基準（變回黑色），方便追蹤後續變化。

### 2. 晶片定義編輯器 (Chips Editor)
*   **No-Code JSON 編輯**：內建完整的 GUI 編輯器，無需手動修改 JSON 文字檔。
*   **結構管理**：可新增、刪除、重排 Device、Chip、Peripheral、Register 與 Field。
*   **屬性設定**：直觀設定位址 (Address)、位元遮罩 (Mask)、預設值等屬性。

### 3. 測試與除錯工具
*   **暫存器測試工作台 (Test Bench)**：
    *   可將常用的暫存器加入「測試清單」。
    *   支援批次讀寫測試，適合產線或重複性驗證。
*   **I2C 測試工具**：
    *   提供底層 I2C 指令發送功能。
    *   可調整 I2C 時脈、位址長度與 Timeouts，並與主畫面同步設定。
*   **標籤欄位監控 (Tagged Fields)**：
    *   支援跨暫存器/跨周邊的邏輯分組（例如將所有 "Error" 相關欄位加上 Tag）。
    *   可統一監控與篩選特定 Tag 的欄位狀態。

### 4. 硬體通訊架構
*   **多協定支援**：
    *   **UART over USB/HID**
    *   **I2C over USB/HID**
    *   **UART over USB/CDC (Virtual COM)**
*   **事件驅動 HID**：採用非輪詢 (Non-polling) 的非同步讀取機制，極低 CPU 佔用。
*   **自動連線**：支援 USB 熱插拔偵測與自動重連 (依據 `usbconfig.json` 設定)。

### 5. 操作模式 (Operation Modes)
*   **User Mode**：一般使用者模式，隱藏敏感或內部測試用的暫存器 (透過 Tag 過濾)。
*   **Engineering / Backdoor Mode**：解鎖所有暫存器與進階功能。
*   *狀態會自動儲存於系統登錄檔 (Registry)。*

## 快速開始

### 環境需求
*   Windows 10 / 11
*   .NET 9.0 Runtime

### 編譯與執行
```bash
# 還原相依套件
dotnet restore

# 編譯專案
dotnet build

# 執行應用程式
dotnet run
```

## 專案結構概覽

```
GmtTestTool/
├── Models/                      # 資料模型 (JSON 對應、硬體參數)
├── ViewModels/                  # MVVM 邏輯層
│   ├── MainViewModel.cs         # 應用程式入口 VM
│   ├── RegisterViewViewModel.cs # 核心暫存器樹狀邏輯
│   ├── ChipsEditorViewModel.cs  # JSON 定義檔編輯器
│   ├── RegisterTestViewModel.cs # 測試工作台邏輯
│   └── ...
├── Views/                       # WPF 視窗與使用者控制項
│   ├── ChipsEditorWindow.xaml   # 編輯器視窗
│   └── ...
├── Services/                    # 核心服務
│   ├── UsbHidTransport.cs       # USB HID 底層傳輸 (HidSharp)
│   ├── UartProtocolService.cs   # UART 封包處理
│   ├── IOperationModeService.cs # 操作模式管理
│   └── ...
├── Helpers/                     # 輔助工具 (CRC, Register Lookup)
├── TaggedFields/                # 標籤欄位功能模組
├── system.json                  # 系統全域設定 (韌體版本、預設晶片、模式設定)
├── MXXXX.json                   # 預設暫存器定義檔
├── usbconfig.json               # USB 連線設定 (VID/PID)
└── i2cconfig.json               # I2C 參數設定
```

## 使用指南

### 1. 載入與瀏覽
啟動程式後，左側樹狀選單顯示目前的晶片結構。上方下拉選單可切換不同的晶片型號 (定義於 JSON)。

### 2. 修改暫存器
*   **直接輸入**：在 Hex 欄位輸入數值 (如 `0x1A`) 並按 Enter。
*   **位元切換**：展開暫存器，勾選/取消勾選個別 Field，數值會自動計算更新。
*   **寫入硬體**：修改後數值尚未寫入晶片，需點擊「寫入」按鈕 (W) 才會發送指令。

### 3. 使用編輯器
點擊工具列的「編輯定義」按鈕開啟 Chips Editor。
*   左側為結構樹，右側為屬性編輯區。
*   編輯完成後點擊「儲存」即可更新 JSON 檔案並即時套用至主畫面。

## 開發者資訊

*   **日誌系統**：整合 Serilog，支援檔案日誌與即時 Console 視窗輸出。
*   **相依性注入**：使用 `Microsoft.Extensions.DependencyInjection` 管理服務生命週期。
*   **MVVM**：基於 `CommunityToolkit.Mvvm` (Source Generators) 構建。

---
*文件更新日期：2026-01-02*