# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-03
> **Current Phase:** Hardware Startup Sequence Implementation

## 🛠 Technical Context (Environment)
* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm)
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI
* **Deployment:** Single-file publish supported

## 📋 Active Task List (Kanban)
### 🔄 In Progress (正在進行)
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發

### ⏳ Pending (待辦)
- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)

### ✅ Recently Completed (最近完成)
- [x] **硬體自動初始化序列實作** (2026-01-03):
    - 建立 `IHardwareInitializationService` 與 `HardwareInitializationService`，統一管理硬體啟動流程。
    - 實作自動初始化序列：GPIO (16 個) → I2C → PWM TIMER 0。
    - 整合到 `UsbConnectionViewModel`，在 USB 設備連接（Normal 模式）後自動執行。
    - 所有初始化參數從配置檔讀取：`i2cconfig.json`, `pwmconfig.json`。
    - 支援錯誤容忍：單一步驟失敗不中斷整個序列。
    - 建立完整文檔 `docs/HARDWARE_STARTUP_SEQUENCE.md`，包含流程圖、參數表、日誌範例。
- [x] **GPIO 讀取命令修正** (2026-01-03):
    - 修正 GPIO 讀取命令格式：`GPIO:get:` → `GPIO:get?:`（缺少問號導致韌體無回應）。
    - 簡化回應解析邏輯，使用 switch pattern matching。
- [x] **PWM 配置檔整合** (2026-01-03):
    - 修改 `HardwareInitializationService` 從 `pwmconfig.json` 讀取 PWM TIMER 0 初始化參數。
    - 修改 `PwmTestViewModel` 在啟動時自動載入配置檔並顯示載入狀態。
    - 實作屬性變更自動保存機制（頻率、佔空比、反相設定）。
    - 使用 `_isInitializing` 旗標避免載入時觸發自動保存。
- [x] **GPIO 測試窗口尺寸調整** (2026-01-03):
    - 調整 `GpioTestWindow` 尺寸從 960x700 改為 680x590，符合 UI 設計。
- [x] **PWM 測試工具即時同步實作** (2026-01-03):
    - 在 `PwmTestViewModel` 中實作 `ApplyPwmSettingsAsync`，當頻率、佔空比、反相設定或通道變更時，自動且即時地將設定同步至硬體。
    - 移除微調與設定指令中多餘的硬體呼叫，改由屬性變更事件觸發。
    - 更新 `README.md` 強調 PWM 工具的即時同步與高精度微調特性。
- [x] **PWM 測試工具介面優化** (2026-01-03):
    - 採用 "Left Config / Right Operation" 標準佈局，與 I2C/UART 工具風格統一。
    - 將頻率設定移至左側配置區，突顯右側 Duty Cycle 操作區。
    - 優化微調按鈕與預設值群組的視覺排列。
- [x] **PWM 設定持久化 (`pwmconfig.json`)** (2026-01-03):
    - 建立 `PwmConfig` 模型，支援儲存頻率、佔空比、極性與自定義預設值列表。
    - 程式啟動時自動載入 `configuration/pwmconfig.json`，若不存在則建立預設設定。
    - 實作 PWM 參數變更後的自動存檔機制 (僅更新預設值列表)。
    - 新增手動「載入/儲存配置」功能，允許使用者完整備份與還原當前測試狀態 (包含頻率、佔空比)。
    - UI 支援動態載入預設佔空比按鈕 (Default: 10%~90%)，並可直接編輯與儲存。
    - 修正 `PwmConfig` 反序列化時的重複項目問題 (ObjectCreationHandling.Replace)。
- [x] **PWM 測試工具佈局響應式優化** (2026-01-03):
    - 引入 `SizeToContent` 並移除固定視窗大小，解決彈出視窗時底部留白問題。
    - 恢復 `Viewbox` 容器並設定 `Stretch="Uniform"`，確保視窗縮小時內容可等比例縮放而不被裁切。
    - 調整預設值區域佈局，將「自定義預設值」移至「快速設定」下方，解決文字被遮擋問題。
- [x] **I2C/UART 測試工具佈局重排與格式優化** (2026-01-03):
    - 重新佈局 `I2cTestUserControl.xaml` 使其與 `UartTestUserControl.xaml` 風格一致，將配置移至左側並將讀寫區改為左右並列。
    - 兩者均新增寫入格式 (Hex, String) 與讀取格式 (Hex, Decimal, String) 的動態切換支援，將 CheckBox 替換為 ComboBox。
    - 統一工具列與配置面板介面，提升操作一致性。
- [x] **硬體服務架構整合** (2026-01-03):
    - 建立 `IHardwareControlService` 統一入口，整合 `IMcuService` (系統控制) 與 `IPwmService` (資源管理)。
    - 移除 `HardwareServiceFactory`，將協議工廠邏輯併入 `HardwareControlService`。
    - 實作 `McuService` 功能：GPIO、PWM、Relay、System Reset。
    - 實作 PWM 抽象層：統一管理 `PwmTimer` (MCU) 與 `PwmMxxxx` (Chip) 資源。
- [x] 實作 PWM 初始化指令 `PWM:init` 與自動連線初始化流程 (Normal 模式限定)。
- [x] 修正 PWM 系統時鐘頻率為 96MHz 以符合硬體規格。
- [x] **GPIO 測試工具實作** (2026-01-03):
    - 參考舊專案 `GpioPage.xaml`，實作了功能一致的 `GpioTestUserControl` 與 ViewModel。
    - 支援 GPIO 模式切換 (`GPIO:mode1` 指令)、讀寫控制、以及配置的儲存與載入。
    - 內建 STM32F411CE 的預設 GPIO 列表。
    - 支援 MCU 混合數據傳輸 (`SendMixedDataAsync`)，用於高效記憶體寫入。
    - 更新 `RegisterViewViewModel` 以使用新的統一服務架構。
- [x] **UI 品牌化與資源管理** (2026-01-03):
    - 建立 `Assets` 資料夾統一管理圖片與圖示。
    - 設定全域 `Window` 樣式與應用程式圖示。
    - 修正圖片資源的 Build Action 為 `Resource`。
- [x] **專案檔案清理** (2026-01-03):
    - 移除未使用的 `assets_temp` 目錄與過時韌體檔案。
    - 清理 `.csproj` 專案檔。
- [x] **嵌入式資源系統實作** (2026-01-03):
    - 將 chips 資料夾的 JSON 檔案作為嵌入式資源內建於 EXE。
    - 實作 `EmbeddedResourceHelper` 提供載入優先順序。
- [x] **單一檔案發布優化** (2026-01-03):
    - 修正 IL3000 警告與 ScriptOptions 初始化邏輯。

## 🚧 Current Obstacles / Known Issues (卡點)
* **Resolved:** GPIO 讀取逾時問題已解決（命令格式缺少問號）。
* **Resolved:** `HardwareServiceFactory` 造成的服務碎片化問題已解決，現在統一由 `HardwareControlService` 管理所有硬體資源與協議建立。
* **Note:** `UsbCdcTransport` 目前尚未支援 `SendMixedDataAsync` (拋出 NotSupportedException)，因 CDC 模式協議尚未定義混合傳輸格式。
* **Note:** 編譯時如果應用程式正在運行，會因為檔案鎖定而失敗，需先關閉應用程式再編譯。

## 📝 Handoff Notes (交接筆記)
* **硬體自動初始化序列已完成**:
    - 實作了完整的硬體啟動流程：USB 連接 → 韌體查詢 → GPIO 初始化 → I2C 初始化 → PWM TIMER 0 初始化。
    - 所有初始化參數從配置檔讀取，支援動態調整無需重新編譯。
    - 建立了詳細的技術文檔 `docs/HARDWARE_STARTUP_SEQUENCE.md`，包含：
        - 完整的啟動流程圖（ASCII 藝術）
        - 每個階段的詳細說明和參數表
        - 配置檔案格式和優先級
        - 錯誤處理策略和常見問題排查
        - 自訂初始化的指南

* **配置檔管理完善**:
    - PWM 配置現在支援啟動時自動載入和修改時自動保存。
    - 所有配置檔位於 `configuration/` 目錄：`usbconfig.json`, `i2cconfig.json`, `pwmconfig.json`, `uartconfig.json`。
    - 配置優先級：Chip JSON > 配置檔 > 程式碼預設值。

* **已修正的問題**:
    - GPIO 讀取命令格式錯誤（缺少問號 `?`）導致的逾時問題。
    - GPIO 測試窗口尺寸已調整為更合適的比例（680x590）。

* **下一步建議**:
    - **實機測試**：使用實際硬體測試完整的自動初始化序列，驗證所有步驟都正常工作。
    - **日誌驗證**：檢查應用程式日誌，確認初始化序列的日誌輸出符合預期。
    - **配置測試**：修改配置檔（例如調整 PWM 預設頻率和佔空比），驗證配置正確載入和應用。
    - **錯誤情境測試**：測試各種錯誤情境（設備未連接、配置檔損壞等），驗證錯誤處理機制。
    - **效能優化**：如需要，可考慮實作「多封包快取優化」以提升大量資料讀寫效能。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.
