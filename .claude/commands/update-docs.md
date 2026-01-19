---
description: 全面的工作流程，更新專案文件（README、PROJECT_STATUS、CLAUDE.md）以反映近期變更
---

# Update Documentation

這個命令引導更新核心專案文件的流程，確保它與程式碼庫變更保持同步。

## 觸發時機
當使用者說**「update documents」**或**「update documentation」**時使用此命令。

## 檢查清單

你必須檢查以下檔案的更新。如果在程式碼庫中發現的變更未反映在這些文件中，請更新它們。

### 1. `docs/PROJECT_STATUS.md`（交接與狀態）
- **Recently Completed**：將已完成的項目從「In Progress」或「Pending」移至「Recently Completed」。新增今天日期的新完成任務
- **Current Obstacles**：更新任何已解決或新的障礙
- **Handoff Notes**：新增會話期間做出的任何關鍵架構變更或決策
- **Version**：更新頂部的「Last Updated」時間戳記

### 2. `CLAUDE.md`（上下文與架構）
- **Latest Updates**：在「Latest Updates」下新增條目，總結關鍵技術變更（重構、新功能、錯誤修復）
- **Core Architecture**：如果主要架構模式發生變更（例如：新 Service、新通用模式），更新相關部分

### 3. `README.md`（一般概覽）
- **Features**：如果新增了新功能，更新「Core Features」或「Technical Stack」
- **Version**：更新檔案底部的「Version」和「Last Updated」日期
- **Performance**：如果進行了效能優化，在「Performance Optimization」部分記錄它們

### 4. 其他相關文件
- 檢查 `docs/` 資料夾中可能受近期變更影響的其他特定文件（例如：`docs/M8322CA_SpeedCurve_UI_Update_Report.md`、`CLAUDE.md`）

## 執行流程

1. **分析**：使用 `git log` 或你的對話歷史檢查近期變更
2. **編輯 PROJECT_STATUS.md**：更新狀態、障礙和完成清單
3. **編輯 CLAUDE.md**：將技術細節附加到「Latest Updates」
4. **編輯 README.md**：同步版本和高階功能描述
5. **提交**：建立單一 commit，訊息為：`更新文件：README、PROJECT_STATUS 和 CLAUDE.md`
