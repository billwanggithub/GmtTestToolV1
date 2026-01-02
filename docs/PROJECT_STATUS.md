# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-03
> **Current Phase:** UI/UX Refinement & Asset Management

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
- [x] **UI 品牌化與資源管理** (2026-01-03):
    - 建立 `Assets` 資料夾統一管理圖片與圖示。
    - 在 `App.xaml` 中設定全域 `Window` 樣式，統一所有視窗的圖示。
    - 將 `gmt_horizonaltal_logo.png` 加入主視窗頂部，並調整版面使其靠右顯示。
    - 設定 `GMT_LOGO.ico` 為應用程式的執行檔圖示。
    - 修正圖片無法顯示的問題，將 `Assets` 資料夾的 Build Action 從 `EmbeddedResource` 改為 `Resource`。
- [x] **專案檔案清理** (2026-01-03):
    - 移除未使用的 `assets_temp` 空目錄。
    - 刪除過時的韌體備份檔案 (`*_org.bin`)。
    - 刪除不再使用的 `scripts/ChipTest.xml` 和 `scripts/ConvertToXml.cs`。
    - 清理 `.csproj` 專案檔，移除對已刪除檔案和不存在資料夾的引用。
    - 將一次性的文件 `ITEMLIST_CONVERSION_COMPLETE.md` 歸檔至 `docs/archive`。
- [x] **README 更新** (2026-01-03):
    - 更新專案結構圖，加入 `Assets` 目錄。
    - 新增「資產管理」章節，說明圖片資源的使用方式。
    - 修正描述，使文件內容與當前 UI 一致。
- [x] **嵌入式資源系統實作** (2026-01-03):
    - 將 chips 資料夾的 JSON 檔案作為嵌入式資源內建於 EXE。
    - 實作 `EmbeddedResourceHelper` 提供載入優先順序：文件系統 → 嵌入式資源。
- [x] **單一檔案發布優化** (2026-01-03):
    - 修正 IL3000 警告 (Assembly.Location 問題)。
    - 優化 `JsonParser.cs` 的 ScriptOptions 初始化邏輯。

## 🚧 Current Obstacles / Known Issues (卡點)
* **Solved:** 修正了 Logo 圖片在主視窗無法顯示的問題。主因為專案檔 (`.csproj`) 中 `Assets` 資料夾的 Build Action 被設為 `EmbeddedResource`，而 WPF 的 `Image` 控制項預期 `Resource`。已修正完畢。
* **Solved:** 修正了單一檔案發布時的 IL3000 警告 (Assembly.Location 問題)。
* **Solved:** 修正了 HID 簡單模式下無法將原始數據導向 `FlashQueue` 的邏輯問題。

## 📝 Handoff Notes (交接筆記)
* **專案清理與品牌化已完成**:
    - 專案已移除多個未使用或過時的檔案，結構更加清晰。
    - 應用程式已加入企業 Logo 與圖示，視覺上更為統一。
    - 所有 UI 資源皆存放於 `Assets` 資料夾，並設定為 `Resource` 建置動作，可在 XAML 中直接引用。

* **下一步計畫**:
    - 專案維護與品牌化任務已告一段落。
    - 可繼續進行韌體更新的硬體實測，或根據待辦清單開發新功能。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.