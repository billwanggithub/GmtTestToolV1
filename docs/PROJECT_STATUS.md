# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-03
> **Current Phase:** Deployment Optimization & Embedded Resources

## 🛠 Technical Context (Environment)
* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm)
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI
* **Deployment:** Single-file publish supported (with manual expression evaluation fallback)

## 📋 Active Task List (Kanban)
### 🔄 In Progress (正在進行)
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發

### ⏳ Pending (待辦)
- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)

### ✅ Recently Completed (最近完成)
- [x] **嵌入式資源系統實作** (2026-01-03):
    - 將 chips 資料夾的 JSON 檔案 (GXXXX.json, MXXXX.json, AT24C02.json) 作為嵌入式資源內建於 EXE (~630KB)
    - 實作 `EmbeddedResourceHelper` 提供載入優先順序：文件系統 → 嵌入式資源
    - 允許用戶覆蓋內建定義（在 chips/ 資料夾放置同名檔案）
    - 修改 `JsonParser.cs` 和 `RegisterViewViewModel.cs` 支援嵌入式資源
    - 更新 README.md 和 CLAUDE.md 文件說明
- [x] **單一檔案發布優化** (2026-01-03):
    - 修正 IL3000 警告 (Assembly.Location 問題)
    - 優化 `JsonParser.cs` 的 ScriptOptions 初始化邏輯
    - 自動偵測單一檔案發布模式，回退到手動運算式評估
    - 改善日誌訊息（中文化、降低噪音）
    - 確保單一檔案發布與一般發布功能完全相同
- [x] **主視窗版本號顯示**:
    - 重構 `MainWindow.xaml` 將標題與 `MainViewModel.WindowTitle` 進行綁定。
    - 在 `MainViewModel` 中實作組件版本 (Assembly Version) 讀取邏輯。
    - 標題格式統一為 `GMT Test Tool v{Major}.{Minor}.{Build}.{Revision}`。
- [x] **韌體更新功能實作**:
    - 根據 `BootLoader.cs` 實作協議 (XOR 編碼、1024B 分段、ACK 校驗)。
    - 強化 `HidDeviceInstance` 支援 RAW 模式傳輸。
    - 整合 `FirmwareUpdateUserControl` 介面。
- [x] **控制台日誌儲存**: 工具列新增「儲存日誌」按鈕，支援導出 `.log` 檔案。
- [x] **README 更新**: 完整記錄新功能的技術規格。
- [x] **專案結構整合**: 完成服務註冊與主視窗功能表連結。

## 🚧 Current Obstacles / Known Issues (卡點)
* **Solved:** 修正了 `InitializeComponent` 與 `x:Name` 成員找不到的問題（主因是 obj/bin 快取損壞，已透過清除與重新建置修復）。
* **Solved:** 修正了 HID 簡單模式 (Simple Mode) 下無法將原始數據導向 `FlashQueue` 的邏輯問題。
* **Solved:** 修正了單一檔案發布時的 IL3000 警告 (Assembly.Location 問題)。
* **Solved:** 修正了單一檔案發布時 ScriptOptions 初始化失敗導致錯誤日誌過多的問題。

## 📝 Handoff Notes (交接筆記)
* **嵌入式資源系統**:
    - chips/ 資料夾的 JSON 現已內建於 EXE，減少部署檔案
    - 用戶仍可在 chips/ 資料夾放置自訂 JSON 覆蓋內建版本
    - `EmbeddedResourceHelper.LoadJsonFile()` 自動處理載入邏輯
    - 參考文件：README.md (用戶指南)、CLAUDE.md (技術細節)

* **單一檔案發布支援**:
    - 已完全支援單一檔案發布模式
    - Roslyn Scripting 不可用時，自動回退到手動運算式評估
    - 兩種模式功能完全相同，日誌級別已優化
    - 編譯：0 個警告，0 個錯誤

* **下一步計畫**:
    1. 進行韌體更新的實際硬體測試，驗證從 Normal 模式切換至 Bootloader 模式的重連時序是否足夠。
    2. 觀察 1024-byte 塊寫入後的 ACK 回傳穩定性，必要時在 `FirmwareUpdateService` 增加重試機制 (Retry Logic)。

* **技術重點**:
    - 韌體更新必須在 `usbconfig.json` 中配置正確的 Bootloader PID (目前為 22362)，且其 `UseReportHeader` 必須設為 `false`。
    - 晶片定義 JSON 現在優先從文件系統載入，找不到時自動使用嵌入式資源。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.
