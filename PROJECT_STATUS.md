# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-02
> **Current Phase:** Feature Implementation & Hardware Integration

## 🛠 Technical Context (Environment)
* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm)
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI

## 📋 Active Task List (Kanban)
### 🔄 In Progress (正在進行)
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發

### ⏳ Pending (待辦)
- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)

### ✅ Recently Completed (最近完成)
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

## 📝 Handoff Notes (交接筆記)
* **下一步計畫**: 
    1. 進行韌體更新的實際硬體測試，驗證從 Normal 模式切換至 Bootloader 模式的重連時序是否足夠。
    2. 觀察 1024-byte 塊寫入後的 ACK 回傳穩定性，必要時在 `FirmwareUpdateService` 增加重試機制 (Retry Logic)。
* **技術重點**: 韌體更新必須在 `usbconfig.json` 中配置正確的 Bootloader PID (目前為 22362)，且其 `UseReportHeader` 必須設為 `false`。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.
