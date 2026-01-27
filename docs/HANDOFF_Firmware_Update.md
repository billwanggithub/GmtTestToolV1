# 韌體更新流程與架構說明 (Firmware Update Process & Architecture)

本文件詳細記錄了 GmtTestTool 的韌體更新機制，包含手動更新與自動強制更新的流程、關鍵修復點以及狀態機邏輯。

## 🚀 1. 核心邏輯 (Core Logic)

### 1.1 裝置模式 (Device Modes)
MCU 裝置有兩種運作模式，系統需根據 PID 進行區分處理：

| 模式 (Mode) | PID | 描述 | 行為規範 |
|:---:|:---:|:---|:---|
| **Normal** | `0x5750` | 正常 APP 模式 | ✅ **允許** 查詢韌體版本 (`VERSION?`)<br>✅ **允許** 執行硬體初始化 (GPIO/I2C)<br>✅ **允許** 版本比對 |
| **Boot** | `0x575A` | Bootloader 模式 | ⛔ **禁止** 查詢韌體版本 (避免佔用 HID)<br>⛔ **禁止** 硬體初始化<br>✅ **僅允許** `FirmwareUpdateService` 進行燒錄 |

### 1.2 版本檢測機制 (Version Detection)
- **觸發時機**: 
  1. 應用程式啟動 (`PerformStartupFlowAsync`)
  2. USB 裝置插入/重連 (`UsbConnectionViewModel.OnDeviceConnected`)
- **判斷邏輯**:
  - 若偵測到 **Normal** 裝置 → 發送 `VERSION?` 查詢版本。
  - 若偵測到 **Boot** 裝置 → **跳過**查詢（防止與燒錄流程衝突）。
- **比對邏輯**:
  - 當收到版本號時，與 `appsettings.json` 的 `FirmwareVersion` 比對。
  - 若不符 → 設置 `IsFirmwareMismatch = true` 並觸發自動更新。

---

## 🔄 2. 更新流程詳解 (Update Workflows)

### 2.1 手動更新 (Manual Update)
使用者透過 UI 選擇檔案並點擊更新。

1. **啟動**: 使用者觸發 `StartUpdateCommand`。
2. **準備**: 讀取 bin 檔並進行 XOR 編碼。
3. **進入 Bootloader**: 發送 `RTC:set` 與 `*RST` 命令。
4. **等待重連**: 
   - 裝置重啟為 BOOT 模式。
   - `UsbConnectionViewModel` 偵測到 Boot 裝置，**跳過版本查詢**。
5. **燒錄**: `FirmwareUpdateService` 獨佔 HID 通道進行燒錄 (0% -> 100%)。
6. **重啟**: 發送 `ResetMcuAsync` 命令。
7. **完成**: 提示使用者手動重新插拔 USB（若系統未自動重新枚舉）。

### 2.2 自動強制更新 (Auto/Mandatory Update)
當偵測到版本不符時自動觸發。

1. **觸發**: `MainViewModel` 偵測到 `FirmwareVersion` 與目標不符。
2. **鎖定**: 設定 `_isFirmwareUpdating = true`，**暫停**所有自動版本檢查。
3. **執行更新**: 呼叫 `FirmwareUpdateViewModel.StartUpdateCommand`。
4. **流程控制**: 
   - 與手動更新相同（進入 Boot → 燒錄 → 重啟）。
   - **關鍵點**: 此時 `UsbConnectionViewModel` 雖然會看到 Boot 裝置，但因 `_isFirmwareUpdating` 旗標與 DeviceName 判斷，不會干擾燒錄。
5. **等待恢復**: 
   - 燒錄完成後，進入**智能等待迴圈** (最多 30秒)。
   - 持續檢查裝置是否回到 **Normal** 模式。
   - 若偵測到 Boot 模式，繼續等待不報錯。
6. **驗證**: 
   - 裝置變為 Normal 模式。
   - 系統查詢新版本號。
   - 比對成功 → 解除 `IsFirmwareMismatch` 鎖定，恢復正常操作。

### 2.3 Bootloader 救援模式 (Bootloader Rescue Mode)
當啟動時即使未執行燒錄，裝置也可能處於 Bootloader 模式（例如先前的更新失敗）。
1.  **偵測**: `MainViewModel.PerformStartupFlowAsync` 在啟動時偵測到 Boot 裝置。
2.  **提示**: 彈出提示詢問使用者是否修復。
3.  **修復**: 使用者同意後，直接開啟 `FirmwareUpdateWindow`。
4.  **特殊流程**:
    - 因為已在 Boot 模式，`FirmwareUpdateService` 接收參數 `skipBootloaderEntry=true`。
    - **跳過** `RTC:set` (進入 Bootloader) 和等待重連步驟。
    - 直接開始燒錄。

---

## 🛠 3. 關鍵修復紀錄 (Critical Fixes)

在此功能的開發過程中，我們解決了以下關鍵問題，這些規則**不可被回退**：

### ✅ Fix 1: 防止 HID 通道衝突 (HID Conflict Prevention)
- **問題**: 自動更新時，`FirmwareUpdateService` 正在燒錄，但 `UsbConnectionViewModel` 同時嘗試發送 `VERSION?`，導致衝突失敗。
- **規則**: 在 `UsbConnectionViewModel.OnDeviceConnected` 中強制檢查：
  ```csharp
  if (deviceName == "Normal") {
      await QueryFirmwareVersionAsync(); // 只有 Normal 模式才查詢 !!!
  } else {
      // Boot 模式絕對不要查詢，避免干擾燒錄
  }
  ```

### ✅ Fix 2: 韌體更新中的狀態隔離
- **問題**: 更新過程中裝置重啟重連，會觸發 `MainViewModel` 的重複版本檢查，導致對話框無限彈出。
- **規則**: 引入 `_isFirmwareUpdating` 旗標。
  ```csharp
  if (!_isFirmwareUpdating && !isBootDevice) {
       await CheckForFirmwareUpdateAsync();
  }
  ```

### ✅ Fix 3: 智能等待邏輯 (Smart Wait Logic)
- **問題**: 更新後裝置會先進入 Bootloader 再進入 App，若太快檢查會讀到錯誤的 Bootloader 版本號。
- **規則**: 更新後必須等待裝置明確進入 **Normal 模式**。
  ```csharp
  // 虛擬碼邏輯
  while (WaitTime < 30s) {
      if (Device == "Normal") break; // 成功
      if (Device == "Boot") continue; // 還在開機中，繼續等
  }
  ```

### ✅ Fix 4: 移除不穩定的寫入延遲
- **問題**: 在燒錄 100% 後加入 `Task.Delay(2000)` 導致手動更新失敗。
- **規則**: 燒錄完成後應立即發送 Reset 命令，不需額外延遲。若 USB 未重連，提示使用者手動插拔即可。

### ✅ Fix 5: Transport 層終極防禦 (Transport Layer Protection)
這是解決「Boot 模式下收到不相關指令導致死機」的 **最核心修復**。
- **問題**: 應用程式啟動時，會嘗試自動初始化硬體 (GPIO/UART/PWM)。若裝置處於 Boot 模式，這些指令會破壞 Bootloader 狀態。
- **解決方案**: 在 `UsbHidTransport.SendCommandAsync` (所有 HID 通訊的必經之路) 實作白名單攔截。
- **邏輯**:
  ```csharp
  if (IsBootDevice() && !IsAllowedInBootMode(command)) {
      Logger.Warning("[BootProtection] 攔截非法指令...");
      return; // 靜默丟棄！
  }
  ```
- **白名單 (Allowed Commands)**:
    - `RTC:set`: 進入 Bootloader
    - `*RST`: 重啟
    - `MEMORY:`: Flash 讀寫
    - `CHECKSUM:`: 校驗
    - `APP:`: 跳轉 APP
- **效果**: 確保 Boot 裝置 **只會收到** 韌體更新相關指令，其他如 GPIO 配置、UART 設定等全被隔離，保證更新過程的絕對純淨與穩定。

---

## 📝 4. 相關檔案 (Related Files)

- **`ViewModels/MainViewModel.cs`**: 
  - 管理自動更新流程狀態機。
  - 處理更新後的重新連接與驗證邏輯。
- **`ViewModels/UsbConnectionViewModel.cs`**: 
  - 負責韌體版本查詢。
  - **關鍵修改**: 僅對 "Normal" 裝置查詢版本。
- **`Services/Infrastructure/FirmwareUpdateService.cs`**: 
  - 執行低階 HID 燒錄指令。
  - 處理進入 Bootloader 與重啟邏輯。
- **`Services/Hardware/UsbHidTransport.cs`**:
  - 負責 USB 通訊。
  - **關鍵修改**: 實作 Boot 模式下的指令白名單攔截機制。
- **`configuration/usbconfig.json`**: 
  - 定義 Normal (`0x5750`) 與 Boot (`0x575A`) 裝置的識別規則。

## 🔍 5. 代碼重構筆記 (Refactoring Notes)
針對 `FirmwareUpdateService` 與 `UsbHidTransport` 進行了現代化重構 (2026-01-17)：
- **FirmwareUpdateService**:
    - 使用 `System.Buffers.Binary.BinaryPrimitives` 處理 Endianness，取代手動位移運算。
    - 使用 C# Range Syntax (`data[start..end]`) 簡化陣列切片。
    - 使用 `Array.Fill` 現代化 API。
- **UsbHidTransport**:
    - 引入 `ExecuteWithTimeoutAsync` 統一處理 HID 讀寫超時。
    - 引入 `GetDeviceOrThrow` 集中處理空值檢查。
    - 最佳化 `IsAllowedInBootMode` 的指令比對效能。
    - 這些重構**保留了所有 Bootloader 保護邏輯**，僅提升代碼可讀性與維護性。
