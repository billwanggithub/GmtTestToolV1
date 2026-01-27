# 韌體更新流程說明 (Firmware Update Workflow)

本文件詳述 **GmtTestTool** 內部從應用程式啟動到韌體更新完成的完整邏輯流程。

---

## 1. 偵測與觸發階段 (Detection Phase)

### 啟動觸發
系統在初始化或 USB 連線成功後，會由 `MainViewModel` 呼叫 `CheckForFirmwareUpdateAsync` 方法。

### 版本比對邏輯
1. **讀取當前版本**：從 `UsbConnectionViewModel.FirmwareVersion` 取得硬體回傳的版本號。
2. **讀取目標版本**：從 `configuration/appsettings.json` (透過 `SystemSettings.Load()`) 取得預期版本。
3. **判斷不符**：若 `當前版本 != 目標版本` 且當前版本不為空，則觸發更新流程。

---

## 2. 使用者互動階段 (User Interaction)

### 彈出詢問
系統會彈出 `CustomMessageBox` 提示使用者：「偵測到韌體版本不符...是否立即更新？」。

*   **使用者選擇 [是 (Yes)]**：進入 **強制更新模式 (Mandatory Update Mode)**。
*   **使用者選擇 [否 (No)]**：跳過檢查，允許使用者繼續使用系統（記錄日誌：使用者跳過更新）。

---

## 3. 強制更新模式 (Mandatory Update Mode)

當使用者點選「是」後，系統執行以下自動化步驟：

### UI 鎖定 (Z-Index Overlay)
1. `MainViewModel.IsFirmwareMismatch` 設為 `true`。
2. `MainWindow.xaml` 偵測到屬性變更，顯示位於最上層 (`Panel.ZIndex="1000"`) 的半透明遮罩層。
3. 主介面的 `DockPanel` 的 `IsEnabled` 設為 `false`，鎖定所有選單與操作。

### 檔案自動定位
1. 系統搜尋路徑：`{AppBaseDir}/firmware/`。
2. 搜尋規則：優先找檔名為 `GMT_FW_{TargetVersion}.bin` 的檔案；若無，則進行模糊搜尋包含版本號的 `.bin` 檔案。

### 自動執行
1. 初始化 `FirmwareUpdateViewModel` (若尚未初始化)。
2. 將定位到的檔案路徑賦值給 `FirmwareUpdateVM.FirmwarePath`。
3. **自動觸發**：直接調用 `FirmwareUpdateVM.StartUpdateCommand.ExecuteAsync(null)` 開始燒錄。

---

## 4. 燒錄執行階段 (Execution Phase)

由 `FirmwareUpdateService` 與 `FirmwareUpdateViewModel` 協作完成：
1. **進度回饋**：更新 UI 的 `Progress` 條與 `StatusMessage`。
2. **底層通訊**：
    *   進入 Bootloader。
    *   傳輸韌體數據區塊。
    *   驗證數據完整性。
3. **完成判定**：燒錄成功後，`FirmwareUpdateVM.IsUpdateSuccess` 設為 `true`。

---

## 5. 完成與解除鎖定 (Finalization Phase)

### 解鎖按鈕
更新成功後，遮罩層內會顯示 **「完成並進入系統」** 按鈕。

### 系統還原
1. 使用者點擊按鈕，執行 `MainViewModel.FinalizeUpdateCommand`。
2. `IsFirmwareMismatch` 設為 `false`。
3. 遮罩層消失，主介面 `IsEnabled` 回復為 `true`，使用者恢復正常操作。

---

## 6. 手動操作備註
*   **瀏覽檔案**：在更新介面點擊「Browse」時，系統會自動跳轉至 `{AppBaseDir}/firmware/` 目錄，確保使用者能快速找到正確的韌體。
*   **日誌記錄**：所有關鍵步驟（版本比對、開始更新、更新成功、跳過更新）皆會記錄於 `ILogger` 以供追蹤。
