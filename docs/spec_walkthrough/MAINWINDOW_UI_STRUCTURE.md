# MainWindow UI 結構整理

**建立日期**: 2026-01-25  
**版本**: v1.5  
**適用版本**: GmtTestTool v3.6.2+

---

## 📋 目錄

1. [整體結構](#整體結構)
2. [Menu 選單](#menu-選單)
3. [Toolbar 工具列](#toolbar-工具列)
4. [Context Menu 右鍵選單](#context-menu-右鍵選單)
5. [Status Bar 狀態列](#status-bar-狀態列)
6. [Visibility 控制邏輯](#visibility-控制邏輯)
7. [相關屬性總覽](#相關屬性總覽)

---

## 整體結構

MainWindow 採用 DockPanel 佈局，分為以下主要區塊：

```
┌─────────────────────────────────────────────────┐
│  Top Area: Menu, Chip Selection, Registers &   │
│            Logo (DockPanel)                     │
│  - Menu Bar (Left)                              │
│  - Firmware Button (Left)                       │
│  - Chip Selection (Right)                       │
│  - Registers Button (Right)                     │
│  - CRC Displays (Right)                         │
│  - Logo (Right)                                 │
├─────────────────────────────────────────────────┤
│                                                 │
│  Main Content Area (ContentControl)             │
│  - Routes to Family-specific Views              │
│                                                 │
├─────────────────────────────────────────────────┤
│  Bottom Area: Status Bar                       │
│  - USB Connection Status                        │
│  - Operation Mode (BackDoor/Engineering/User)   │
│  - Auto Write Status                            │
│  - Verify Status                                │
│  - Loading Indicator                            │
└─────────────────────────────────────────────────┘
```

### Context Menu (右鍵選單)
- 附加到最外層 DockPanel
- 提供編輯模式和佈局匯出功能

---

## Menu 選單

### 1. File(_F)

| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| Load Register Definition(_O)... | `LoadFileCommand` | `ShowModeSensitiveMenu` | 載入暫存器定義檔 |
| Security Tools ➜ | (Sub-menu) | `IsEngineeringMode` | 加密工具集（Engineering Mode 限定） |
| ├─ Encrypt File... | `EncryptFileCommand` | - | 加密檔案 |
| ├─ Decrypt File... | `DecryptFileCommand` | - | 解密檔案 |
| └─ Encryption Mode ➜ | - | - | 選擇加密方法 |
| 儲存配置(_S)... | `CurrentFamilyViewModel.SaveSnapshotCommand` | - | 儲存當前配置快照 |
| 載入配置(_L)... | `CurrentFamilyViewModel.LoadSnapshotCommand` | - | 載入配置快照 |

**Security Tools 子選單結構**:
```
Encryption Mode:
  ├─ AES (Advanced)     [IsCheckable, IsChecked=IsAesMethodSelected]
  └─ XOR (Stream)       [IsCheckable, IsChecked=IsXorMethodSelected]
```

#### 加密方法說明

**AES (Advanced Encryption Standard)**:
- **用途**：暫存器配置檔案的預設加密方法
- **適用場景**：
  - 讀取/寫入暫存器數值快照 (Snapshot)
  - 加密/解密檔案操作 (Encrypt/Decrypt File)
  - 暫存器配置的安全儲存
- **安全性**：高安全性，適合敏感數據保護
- **模式限制**：User Mode 強制使用 AES 加密處理所有暫存器檔案

**XOR (Stream Cipher)**:
- **用途**：**日誌檔案自動加密**
- **適用場景**：
  - **自動加密**：應用程式日誌檔案（User/BackDoor Mode 自動啟用）
  - **手動加密**：加密除錯/診斷日誌檔案（Engineering Mode 可選用）
  - 非關鍵資料的快速加密
- **安全性**：較低，僅適合非敏感資料
- **模式限制**：
  - **自動加密**：User/BackDoor Mode 強制啟用（無法關閉）
  - **手動加密**：僅在 Engineering Mode 可選用
- **重要提醒**：**不適用於暫存器數值加密**

**預設行為**:
- **User Mode**：
  - 暫存器檔案：強制使用 AES 加密
  - **應用程式日誌：自動使用 XOR 加密**（檔名格式：`app-{timestamp}_encrypted.log`）
- **BackDoor Mode**：
  - 暫存器檔案：使用者可自由選擇加密方法
  - **應用程式日誌：自動使用 XOR 加密**（檔名格式：`app-{timestamp}_encrypted.log`）
- **Engineering Mode**：
  - 暫存器檔案：使用者可自由選擇加密方法
  - **應用程式日誌：明文輸出**（檔名格式：`app-{timestamp}.log`）
  - 手動加密日誌檔案：可選擇 XOR 進行快速加密

---

#### 加密/解密功能流程

##### Encrypt File 加密流程

**檔案類型支援**: `.log`, `.json`（透過 `EncryptDecryptFileFilter`）

**執行步驟**:
1. **檔案選擇**: 開啟檔案選擇對話框
2. **加密狀態檢查**: 使用 `FileHelper.AutoDetectAndDecrypt()` 檢測檔案是否已加密
   - **已加密**: 顯示警告並停止操作
     - User Mode: "This file is already encrypted."
     - BackDoor/Engineering Mode: "This file is already encrypted using AES/XOR."
   - **未加密**: 繼續加密流程
3. **加密執行**: 使用使用者選擇的加密方法（`SelectedEncryptionMethod`）
   - **AES**: 呼叫 `FileHelper.EncryptFile(inputFile, outputFile)`
   - **XOR**: 呼叫 `FileHelper.Xor(fileData)`
4. **檔名處理**: 自動產生輸出檔名
   - 格式: `{原始檔名}_encrypted{原始副檔名}`
   - 範例: `test.json` → `test_encrypted.json`
5. **成功訊息**:
   - User Mode: 隱藏加密方法技術細節
   - BackDoor/Engineering Mode: 顯示使用的加密方法

**防呆機制**:
- ✅ **重複加密保護**: 防止對已加密檔案再次加密
- ✅ **副檔名保留**: 保持原始副檔名（`.log`, `.json`），不強制使用 `.enc`

---

##### Decrypt File 解密流程

**檔案類型支援**: `.log`, `.json`, `.*`（透過 `EncryptDecryptFileFilter`）

**執行步驟**:
1. **檔案選擇**: 開啟檔案選擇對話框
2. **自動偵測加密**: 使用 `FileHelper.AutoDetectAndDecrypt()` 自動識別加密類型
   - **偵測順序**:
     1. 未加密的 JSON 檔案（開頭為 `{` 或 `[`，且格式有效）
     2. AES 加密的 JSON 檔案（解密後為有效 JSON）
     3. XOR 加密的 LOG、文字檔案（解密後為可讀文字）
     4. 未加密的文字檔案（可讀文字，控制字元 <10%）
     5. 無法識別的格式（可能損壞或不支援）
3. **狀態判斷**:
   - **未加密 (`None`)**: 顯示警告並停止操作
     - "This file is not encrypted.\n\nPlease select an encrypted file to decrypt."
   - **無法識別 (`Unknown`)**: 顯示錯誤訊息
     - "Failed to decrypt file. The file may be:\n• Corrupted\n• Using an unsupported encryption method\n• Not a valid encrypted file"
   - **已加密 (`AES`/`XOR`)**: 繼續解密流程
4. **解密執行**: 使用偵測到的加密方法自動解密（無需使用者選擇）
5. **檔名處理**: 智慧產生輸出檔名
   - 自動移除 `_encrypted` 後綴（如果存在）
   - 格式: `{處理後檔名}_decrypted{原始副檔名}`
   - 範例: `test_encrypted.json` → `test_decrypted.json`
6. **成功訊息**:
   - User Mode: 隱藏技術細節
   - BackDoor/Engineering Mode: 顯示偵測到的加密方法

**智慧功能**:
- ✅ **自動偵測加密方法**: 無需使用者手動選擇 AES/XOR
- ✅ **支援混合格式**: JSON 與文字檔案自動識別
- ✅ **檔名智慧處理**: 自動移除 `_encrypted` 後綴
- ✅ **副檔名保留**: 保持原始副檔名（`.log`, `.json`）
- ✅ **防呆機制**: 防止解密未加密檔案、檢測損壞檔案

**技術實作**:
- 核心引擎: `FileHelper.AutoDetectAndDecrypt()`
- 驗證工具: `FileHelper.IsValidJson()`, `FileHelper.IsReadableText()`
- 支援格式: JSON (`.json`), 文字檔案 (`.log`)

---

#### 加密/解密訊息顯示策略

| 操作 | 狀態 | User Mode 訊息 | BackDoor/Engineering Mode 訊息 |
|------|------|----------------|-------------------------------|
| **Encrypt** | 已加密 | "This file is already encrypted." | "This file is already encrypted using AES/XOR." |
| **Encrypt** | 成功 | "Encryption Successful\n\nEncrypted file saved to:\n{path}" | "Encryption Successful (AES/XOR)\n\nEncrypted file saved to:\n{path}" |
| **Decrypt** | 未加密 | "This file is not encrypted.\n\nPlease select an encrypted file to decrypt." | 同左 |
| **Decrypt** | 成功 | "Decryption Successful\n\nDecrypted file saved to:\n{path}" | "Decryption Successful\n\nMethod: Decrypted using AES/XOR\nDecrypted file saved to:\n{path}" |
| **Decrypt** | 無法識別 | "Failed to decrypt file. The file may be:\n• Corrupted\n• Using an unsupported encryption method\n• Not a valid encrypted file" | 同左 |

**設計原則**:
- **User Mode**: 隱藏所有技術細節（加密方法、演算法名稱）
- **BackDoor/Engineering Mode**: 顯示完整技術資訊供偵錯使用

---

### 2. Tools

#### View & Edit 區塊
| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| View & Edit ➜ | (Sub-menu) | `ShowModeSensitiveMenu` | 檢視與編輯工具 |
| ├─ Register View | `OpenRegisterViewCommand` | - | 開啟暫存器檢視 |
| └─ Chips Editor | `OpenChipsEditorCommand` | - | 開啟晶片編輯器 |

#### Communication 區塊
| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| Communication ➜ | (Sub-menu) | - | 通訊工具 |
| ├─ USB Connection | `OpenUsbConnectionCommand` | `IsEngineeringMode` | USB 連線設定 |
| ├─ I2C Test | `OpenI2cTestCommand` | `ShowI2cTest` | I2C 測試工具 |
| ├─ UART Test (HID) | `OpenUartTestCommand` | `ShowUartTests` | UART HID 測試 |
| ├─ UART Test (CDC) | `OpenUartCdcCommand` | `ShowUartTests` | UART CDC 測試 |
| └─ HID Test | `OpenHidTestCommand` | `IsEngineeringMode` | HID 原始測試 |

#### Peripheral 區塊
| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| Peripheral ➜ | (Sub-menu) | - | 周邊測試工具 |
| ├─ PWM Test | `OpenPwmTestCommand` | `ShowPwmTest` | PWM 測試工具 |
| └─ GPIO Test | `OpenGpioTestCommand` | `ShowGpioTest` | GPIO 測試工具 |

#### Test 區塊 (Engineering 模式專用)
| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| Test ➜ | (Sub-menu) | `IsEngineeringMode` | 開發測試工具 |
| ├─ Plot Test | `OpenPlotTestCommand` | - | ScottPlot 測試 |
| ├─ M8322CA Specific Test | `OpenM8322caTestCommand` | `Collapsed` | 晶片專屬測試 |
| └─ API Test ➜ | (Sub-menu) | `IsEngineeringMode` | API 測試工具 |
|    ├─ UART HID API Test | `OpenUartHidApiTestCommand` | - | UART HID API |
|    └─ M8XXX API Test | `OpenMxxxxApiTestCommand` | - | MXXXX 系列 API |

#### System 區塊
| 項目 | Command | Visibility 控制 | 說明 |
|------|---------|----------------|------|
| System ➜ | (Sub-menu) | - | 系統設定 |
| ├─ Settings ➜ | - | - | 系統設定 |
| │  └─ Prevent Sleep Mode | - | - | 防止系統休眠 (IsCheckable) |
| └─ Console(_C) | `OpenConsoleCommand` | - | 開啟控制台視窗 |

---

依晶片家族和操作模式分類

| 選單項目 | 晶片家族 | User Mode | BackDoor Mode | Engineering Mode |
|---------|---------|-----------|---------------|------------------|
| I2C Test | GXXXX | ✅ VISIBLE | ✅ VISIBLE | ✅ VISIBLE |
| I2C Test | MXXXX | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |
| I2C Test | Others | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |
| UART Test (HID) | GXXXX | ❌ Hidden | ❌ Hidden | ✅ VISIBLE |
| UART Test (HID) | MXXXX | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |
| UART Test (HID) | Others | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |
| UART Test (CDC) | GXXXX | ❌ Hidden | ❌ Hidden | ✅ VISIBLE |
| UART Test (CDC) | MXXXX | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |
| UART Test (CDC) | Others | ❌ Hidden | ✅ VISIBLE | ✅ VISIBLE |

## Toolbar 工具列

### Top Area Toolbar

**左側區域** (DockPanel.Dock="Left" 或預設填充):
1. **Menu Bar** (見下方 Menu 選單章節)
2. **Firmware Button** (橙色醒目按鈕)
   - Command: `OpenFirmwareUpdateCommand`
   - 樣式: 橙色背景 (#FF9800)、無邊框
   - 圖示: &#xE895; (Segoe MDL2 Assets)
   - 文字: "Firmware"

**右側區域** (DockPanel.Dock="Right"，按從右到左順序排列):
1. **Logo**
   - 圖片: `/Assets/gmt_horizonaltal_logo.png`
   - 高度: 40px
   
2. **CRC Displays** (兩個並排的 Badge)
   - **FileCRC** (灰色 Badge #888)
     - Binding: `CurrentFamilyViewModel.RegisterView.FileCrc`
     - Visibility: `NotNullToVisibilityConverter`
   - **ChipCRC** (藍色 Badge, PrimaryBrush)
     - Binding: `CurrentFamilyViewModel.RegisterView.ChipCrc`
     - Visibility: `NotNullToVisibilityConverter`

3. **Registers Button** (藍色醒目按鈕)
   - Command: `OpenRegisterViewCommand`
   - Visibility: `IsChipSelectionVisible`
   - 樣式: 藍色背景 (PrimaryBrush)、無邊框
   - 圖示: &#xE8A7; (Segoe MDL2 Assets)
   - 文字: "Registers"

4. **Chip Selection** (ComboBox + Label)
   - Visibility: `IsChipSelectionVisible`
   - IsEnabled: `IsChipSelectionEnabled`
   - ItemsSource: `CurrentFamilyViewModel.AvailableChips`
   - SelectedItem: `CurrentFamilyViewModel.SelectedChip`
   - Width: 150px

---

## Context Menu 右鍵選單

附加到最外層 DockPanel，提供進階編輯功能：

| 項目 | IsCheckable | IsChecked Binding | Visibility 控制 | 說明 |
|------|------------|-------------------|----------------|------|
| Edit Mode | Yes | `IsEditMode` | `IsBackDoorOrEngineeringMode` | 編輯模式開關 |
| (Separator) | - | - | `IsBackDoorOrEngineeringMode` | 分隔線 |
| Preview & Export Layout | No | - | `IsBackDoorOrEngineeringMode` | 預覽並匯出佈局 |

**Command**:
- Preview & Export Layout: `PreviewLayoutCommand`

---

## Status Bar 狀態列

| 區塊 | 顯示內容 | Binding | 樣式控制 | 說明 |
|------|---------|---------|---------|------|
| USB 連線狀態 | 圖示 + 文字 | `UsbIsConnected` (Bool)<br>`UsbConnectionStatusText` (String) | 綠色 (已連線) / 紅色 (未連線) | USB 連線狀態指示 |
| 操作模式 | 文字 | `OperationModeStatusText` | 藍色粗體 | 顯示當前模式 (User/BackDoor/Engineering) |
| Auto Write | 圖示 + 文字 | `RegisterView.AutoWrite` | 綠色 (啟用) / 灰色 (停用) | 自動寫入狀態 |
| Verify | 圖示 + 文字 | `RegisterView.AutoVerify` | 綠色 (啟用) / 灰色 (停用) | 驗證狀態 |
| 載入指示 | "Loading..." | `IsBusy` | 橙色文字 | 載入中指示器 |

**圖示說明**:
- USB: &#xE88E; (Segoe MDL2 Assets)
- Auto Write: &#xE70F; (Segoe MDL2 Assets)
- Verify: &#xE73E; (Segoe MDL2 Assets)

**ToolTip**:
- USB 連線狀態: Binding = `UsbConnectionDetails`
- Auto Write: "Auto Write Status"
- Verify: "Auto Verify Status"

---

## Visibility 控制邏輯

### 核心控制屬性

#### 1. 操作模式相關

| 屬性 | 定義 | 用途 |
|------|------|------|
| `IsBackDoorOrEngineeringMode` | `CurrentMode != UserMode` | 控制進階功能顯示 (BackDoor/Engineering 都顯示) |
| `IsEngineeringMode` | `CurrentMode == EngineeringMode` | 控制最高權限功能 (只有 Engineering 顯示) |

#### 2. 晶片系列相關

| 屬性 | 定義 | 用途 |
|------|------|------|
| `IsGxxxxChipSelected` | `CurrentFamilyViewModel is GxxxxViewModel` | 判斷是否為 GXXXX 晶片 |
| `ShowGxxxxEngineeringMenu` | `IsEngineeringMode && IsGxxxxChipSelected` | GXXXX 晶片專屬選單 (只在 Engineering 顯示) |

#### 3. 組合控制屬性

| 屬性 | 定義 | 邏輯說明 |
|------|------|---------|
| `ShowModeSensitiveMenu` | `IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode` | **關鍵差異點**:<br>- GXXXX: 只在 Engineering 顯示<br>- 其他晶片: BackDoor/Engineering 都顯示 |
| `ShowI2cTest` | `IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode` | **I2C Test 控制**:<br>- GXXXX: **所有模式都顯示** (User/BackDoor/Engineering)<br>- 其他晶片: **只在 BackDoor/Engineering 顯示** |
| `ShowGpioTest` | `IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode` | **關鍵差異點**:<br>- GXXXX: 所有模式都顯示<br>- 其他晶片: BackDoor/Engineering 顯示 |
| `ShowUartTests` | `IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode` | **UART Tests 控制**:<br>- GXXXX: **只在 Engineering 顯示**<br>- 其他晶片: **BackDoor/Engineering 都顯示** |
| `ShowPwmTest` | `IsGxxxxChipSelected ? ShowGxxxEngineeringMenu : IsBackDoorOrEngineeringMode` | **關鍵差異點**:<br>- GXXXX: 只在 Engineering 顯示<br>- 其他晶片: BackDoor/Engineering 都顯示 |

#### 4. Chip Selection 控制

| 屬性 | 定義 | 邏輯說明 |
|------|------|---------|
| `IsChipSelectionVisible` | 複雜邏輯 (見下方) | 控制 Chip ComboBox 和 Registers Button 的顯示 |
| `IsChipSelectionEnabled` | `!(CurrentFamilyViewModel is GxxxxViewModel gvm && gvm.IsMultiChipMode)` | GXXXX 多晶片模式時停用 ComboBox |

**IsChipSelectionVisible 邏輯**:
```csharp
public bool IsChipSelectionVisible
{
    get
    {
        // 優先級 1: GXXXX 多晶片模式 → 隱藏
        if (CurrentFamilyViewModel is GxxxxViewModel gvm)
        {
            if (gvm.IsMultiChipMode || gvm.MultiChipTabs.Count > 0)
                return false;
        }

        // 優先級 2: BackDoor/Engineering 模式 → 顯示
        if (IsBackDoorOrEngineeringMode) return true;

        // 優先級 3: MXXXX 系列且為 User 模式 → 隱藏
        return CurrentFamilyViewModel?.FamilyName != "MXXXX";
    }
}
```

**ShowUartTests 邏輯**:
```csharp
public bool ShowUartTests
{
    get
    {
        // GXXXX 晶片：只在 Engineering Mode 顯示
        if (IsGxxxxChipSelected)
            return ShowGxxxxEngineeringMenu;
        
        // MXXXX 晶片：在 BackDoor Mode 或 Engineering Mode 都顯示
        if (CurrentFamilyViewModel is Families.MxxxxViewModel)
            return IsBackDoorOrEngineeringMode;
        
        // 其他晶片：維持原邏輯（BackDoor/Engineering 都顯示）
        return IsBackDoorOrEngineeringMode;
    }
}
```

---

### Visibility 控制矩陣

#### 依操作模式分類

| 功能 | User Mode | BackDoor Mode | Engineering Mode | 備註 |
|------|-----------|---------------|------------------|------|
| **Menu: File** | | | | |
| Load Register Definition | ❌ | ❌ (GXXXX)<br>✅ (Others) | ✅ | GXXXX 根據 `ShowModeSensitiveMenu` |
| Security Tools | ❌ | ❌ | ✅ | **Engineering Mode 限定** |
| Encrypt/Decrypt File | ❌ | ❌ | ✅ | Security Tools 子選單 |
| Encryption Mode | ❌ | ❌ | ✅ | AES (暫存器) / XOR (日誌) |
| Save/Load Snapshot | ✅ | ✅ | ✅ | 所有模式都顯示 |
| **Menu: Tools** | | | | |
| View & Edit | ❌ (GXXXX)<br>✅ (Others) | ✅ | ✅ | GXXXX 根據 `ShowModeSensitiveMenu` |
| USB Connection | ❌ | ❌ | ✅ | 只有 Engineering |
| I2C Test | ✅ (GXXXX)<br>❌ (Others) | ✅ | ✅ | **GXXXX 所有模式都顯示**<br>其他晶片只在 BackDoor/Engineering 顯示 |
| UART Tests | ❌ (All) | ❌ (GXXXX)<br>✅ (MXXXX)<br>✅ (Others) | ✅ | **GXXXX 只在 Engineering 顯示**<br>**MXXXX 在 BackDoor/Engineering 顯示**<br>其他晶片在 BackDoor/Engineering 顯示 |
| HID Test | ❌ | ❌ | ✅ | 只有 Engineering |
| PWM Test | ❌ (GXXXX)<br>❌ (Others) | ✅ (Others) | ✅ | GXXXX 只在 Engineering 顯示 |
| GPIO Test | ✅ (GXXXX)<br>❌ (Others) | ✅ | ✅ | GXXXX 所有模式都顯示 |
| Test Menu | ❌ | ❌ | ✅ | 只有 Engineering |
| System | ✅ | ✅ | ✅ | 所有模式都顯示 |
| Settings | ✅ | ✅ | ✅ | Prevent Sleep Mode 選項 |
| Console | ✅ | ✅ | ✅ | 所有模式都顯示 |
| **Context Menu** | | | | |
| Edit Mode | ❌ | ✅ | ✅ | BackDoor/Engineering |
| Preview Layout | ❌ | ✅ | ✅ | BackDoor/Engineering |
| **Toolbar** | | | | |
| Chip Selection | ❌ (MXXXX)<br>✅ (Others) | ✅ | ✅ | MXXXX User 模式隱藏;<br>GXXXX 多晶片模式隱藏 |

---

### 依晶片系列分類 (User Mode)

| 功能 | MXXXX | GXXXX | 其他系列 |
|------|-------|-------|---------|
| Load Register Definition | ❌ | ❌ | ❌ |
| Security Tools | ❌ | ❌ | ❌ |
| View & Edit | ❌ | ❌ | ❌ |
| I2C Test | ❌ | ✅ | ❌ |
| UART Tests | ❌ | ❌ | ❌ |
| PWM Test | ❌ | ❌ | ❌ |
| GPIO Test | ❌ | ✅ | ❌ |
| Chip Selection | ❌ | ✅* | ✅ |

*註: GXXXX 在多晶片模式時隱藏 Chip Selection

### 依晶片系列分類 (BackDoor Mode)

| 功能 | MXXXX | GXXXX | 其他系列 |
|------|-------|-------|---------|
| Load Register Definition | ✅ | ❌ | ✅ |
| Security Tools | ❌ | ❌ | ❌ |
| View & Edit | ✅ | ❌ | ✅ |
| I2C Test | ✅ | ✅ | ✅ |
| UART Tests | **✅** | ❌ | ✅ |
| PWM Test | ❌ | ❌ | ✅ |
| GPIO Test | ✅ | ✅ | ✅ |
| Chip Selection | ✅ | ✅* | ✅ |

**重點差異**: 
- **MXXXX** 在 BackDoor Mode 顯示 UART Tests，但 GXXXX 仍然隱藏（需 Engineering Mode）
- **Security Tools** 在所有晶片系列的 BackDoor Mode 均隱藏，僅在 Engineering Mode 顯示

---

## 相關屬性總覽

### MainViewModel 核心屬性

#### 視窗管理
- `WindowTitle` (string): 視窗標題 (包含版本號與韌體版本)
- `IsBusy` (bool): 載入中狀態
- `IsEditMode` (bool): 編輯模式開關
- `IsFirmwareMismatch` (bool): 韌體版本不符標記
- `FirmwareUpdateVM` (FirmwareUpdateViewModel?): 韌體更新 ViewModel

#### 內容導航
- `CurrentFamilyViewModel` (IChipFamilyViewModel): 當前晶片系列 ViewModel
- `RegisterView` (RegisterViewViewModel): 暫存器檢視 ViewModel (透過 CurrentFamilyViewModel 代理)

#### 操作模式 (透過 IOperationModeService)
- `OperationModeStatusText` (string): 操作模式狀態文字
- `IsBackDoorOrEngineeringMode` (bool): 是否為 BackDoor 或 Engineering 模式
- `IsEngineeringMode` (bool): 是否為 Engineering 模式

#### 晶片系列判斷
- `IsGxxxxChipSelected` (bool): 是否為 GXXXX 晶片
- `ShowGxxxxEngineeringMenu` (bool): GXXXX 晶片專屬選單控制

#### 組合顯示控制
- `ShowModeSensitiveMenu` (bool): 模式敏感選單顯示
- `ShowI2cTest` (bool): I2C 測試顯示
- `ShowGpioTest` (bool): GPIO 測試顯示
- `ShowUartTests` (bool): UART 測試顯示
- `ShowPwmTest` (bool): PWM 測試顯示

#### Chip Selection 控制
- `IsChipSelectionVisible` (bool): Chip ComboBox 可見性
- `IsChipSelectionEnabled` (bool): Chip ComboBox 啟用狀態

#### USB 連線
- `UsbIsConnected` (bool): USB 連線狀態
- `UsbConnectionStatusText` (string): USB 連線狀態文字
- `UsbConnectionDetails` (string): USB 連線詳細資訊
- `ConnectedFirmwareVersion` (string?): 目前連線裝置的韌體版本

#### 加密設定 (UI State)
- `SelectedEncryptionMethod` (EncryptionMethod): 選擇的加密方法 (AES/XOR)
- `IsAesMethodSelected` (bool): 是否選擇 AES 加密
- `IsXorMethodSelected` (bool): 是否選擇 XOR 加密
- `IsLogEncryptionEnabled` (bool): 是否啟用日誌加密

#### 系統設定
- `PreventSleepMode` (bool): 防止系統休眠 (使用 `UserPreferencesService` 持久化)

---

### 子視窗管理 (私有欄位)

MainViewModel 管理以下子視窗的生命週期：

- `_consoleWindow` (ConsoleWindow): 控制台視窗
- `_chipsEditorWindow` (ChipsEditorWindow): 晶片編輯器
- `_usbConnectionWindow` (UsbConnectionWindow): USB 連線視窗
- `_i2cTestWindow` (I2cTestWindow): I2C 測試視窗
- `_hidTestWindow` (HidTestWindow): HID 測試視窗
- `_uartTestWindow` (UartTestWindow): UART HID 測試視窗
- `_uartCdcWindow` (UartCdcWindow): UART CDC 測試視窗
- `_pwmTestWindow` (PwmTestWindow): PWM 測試視窗
- `_gpioTestWindow` (GpioTestWindow): GPIO 測試視窗
- `_firmwareUpdateWindow` (FirmwareUpdateWindow): 韌體更新視窗
- `_registerViewWindow` (RegisterViewWindow): 暫存器檢視視窗
- `_registerTestWindow` (RegisterTestWindow): 暫存器測試視窗
- `_plotTestWindow` (PlotTestWindow): 繪圖測試視窗
- `_m8322caTestWindow` (M8322caTestWindow): M8322CA 專屬測試視窗
- `_uartHidApiTestWindow` (UartHidApiTestWindow): UART HID API 測試
- `_mxxxxApiTestWindow` (MxxxxApiTestWindow): MXXXX API 測試
- `_rpmPlotWindow` (RpmPlotWindow): RPM 繪圖視窗

**視窗管理模式**:
- 使用 `OpenWindow<T>()` 泛型方法統一管理
- 單例模式: 同一視窗只能開啟一個實例
- 自動激活: 重複開啟時自動聚焦現有視窗
- 生命週期: 視窗關閉時自動清理參考

---

## 熱鍵綁定

MainWindow 支援全域熱鍵切換操作模式：

| 熱鍵 | Command | 功能 |
|------|---------|------|
| `CTRL+SHIFT+ALT+F11` | `ToggleBackDoorModeCommand` | 切換 BackDoor 模式 |
| `CTRL+SHIFT+ALT+F1` | `ToggleEngineeringModeCommand` | 切換 Engineering 模式 |

**特點**:
- 全域熱鍵: 在任何視窗都可觸發 (透過主視窗的 InputBindings)
- 切換邏輯: UserMode ↔ BackDoor/Engineering

---

## 覆蓋層 (Overlay)

### Firmware Update Mandatory Overlay

當 `IsFirmwareMismatch` 為 `true` 時顯示，阻擋所有 UI 互動：

**結構**:
```
Grid (Panel.ZIndex=1000, Background=#AA000000)
└─ Border (半透明黑色背景 + 陰影)
   └─ StackPanel
      ├─ Title: "韌體強制更新 (Mandatory Update Required)"
      ├─ Message: 版本不符說明
      ├─ FirmwareUpdateUserControl (嵌入式更新控制項)
      └─ Button: "完成並進入系統" (更新成功後顯示)
```

**Visibility 控制**:
- `IsFirmwareMismatch` = true → 顯示覆蓋層，底層 DockPanel 停用 (IsEnabled=false)
- `IsFirmwareMismatch` = false → 隱藏覆蓋層，底層正常運作

**相關 Command**:
- `FinalizeUpdateCommand`: 完成韌體更新並解鎖系統

---

## 附錄

### 核心服務依賴 (MainViewModel Constructor)

MainViewModel 透過建構子注入以下核心服務：

| 服務 | 介面/類型 | Lifetime | 職責 |
|------|----------|----------|------|
| **ILogger** | `ILogger` | Singleton | 結構化日誌記錄 (Serilog) |
| **IServiceProvider** | `IServiceProvider` | - | 服務定位器，用於建立子視窗與 ViewModel |
| **RegisterViewViewModel** | `RegisterViewViewModel` | Singleton | 暫存器檢視核心引擎 |
| **UsbConnectionViewModel** | `UsbConnectionViewModel` | Singleton | USB 連線狀態管理 |
| **IOperationModeService** | `IOperationModeService` | Singleton | 操作模式管理 (User/BackDoor/Engineering) |
| **LayoutSerializationService** | `LayoutSerializationService` | Singleton | XAML 佈局序列化與匯出 |
| **IHardwareInitializationService** | `IHardwareInitializationService` | Singleton | 硬體初始化協調器 |
| **IChipStateService** | `IChipStateService` | Singleton | 全域晶片狀態管理與變更通知 |
| **IMessenger** | `IMessenger` | Singleton | MVVM 訊息傳遞 (CommunityToolkit) |
| **ConfigurationManager** | `ConfigurationManager` | Singleton | 統一配置管理器 (i2c/uart/pwm 配置遷移) |
| **UserPreferencesService** | `UserPreferencesService` | Singleton | 使用者偏好設定持久化 (PreventSleepMode 等) |

**服務取得方式**:
- 大部分透過建構子注入
- `UserPreferencesService` 透過 `_serviceProvider.GetRequiredService<UserPreferencesService>()` 延遲載入

### Converter 清單

MainWindow 使用以下轉換器：

| Converter | 用途 | 範例 |
|-----------|------|------|
| `BooleanToVisibilityConverter` | bool → Visibility | true → Visible, false → Collapsed |
| `InverseBooleanConverter` | bool 反轉 | true → false |
| `NotNullToVisibilityConverter` | 非空檢查 → Visibility | null → Collapsed |
| `NumericEqualityToVisibilityConverter` | 數值相等判斷 (未在 MainWindow 使用，但在子控制項使用) | Mode=0 → Visible |

### StaticResource 清單

| Resource Key | 類型 | 用途 |
|--------------|------|------|
| `PrimaryBrush` | SolidColorBrush | 主要品牌色 (藍色) |
| `SurfaceBrush` | SolidColorBrush | 表面背景色 |
| `BoolToVisibilityConverter` | Converter | bool → Visibility 轉換 |
| `InverseBooleanConverter` | Converter | bool 反轉 |
| `NotNullToVisibilityConverter` | Converter | 非空檢查 |
| `ActionButtonStyle` | Style | 動作按鈕樣式 |

### 事件訂閱

MainViewModel 訂閱以下事件：

1. **IOperationModeService.PropertyChanged**
   - 監聽: `CurrentMode`, `ModeStatusText`
   - 更新: 操作模式相關屬性、所有選單顯示控制屬性 (`ShowGxxxxEngineeringMenu`, `ShowModeSensitiveMenu`, `ShowI2cTest`, `ShowGpioTest`, `ShowUartTests`, `ShowPwmTest`)
   - 觸發: 當切換到 `UserMode` 時自動關閉編輯模式 (`IsEditMode = false`)

2. **UsbConnectionViewModel.PropertyChanged**
   - 監聽: `IsConnected`, `ConnectedDeviceName`, `ConnectionStatus`, `FirmwareVersion`
   - 更新: USB 狀態、視窗標題、韌體版本檢查
   - 觸發: 韌體版本變更時執行自動版本比對 (跳過更新中與 BOOT 模式裝置)

3. **IChipStateService.ChipChanged**
   - 監聽: 全域晶片變更事件
   - 觸發: 跨系列晶片切換導航 (`GlobalSelectChipAsync`)
   - 保護: 2 秒冷卻時間防止重複觸發

4. **IMessenger (WeakReferenceMessenger)**
   - `AddRegisterToTestMessage`: 自動開啟 Register Test Window
   - `PlotMessage`: 處理繪圖視窗開啟請求 (RPM Plot Window)
   - `EditModeChangedMessage`: 廣播編輯模式變更 (由 `IsEditMode` 屬性觸發)

5. **CurrentFamilyViewModel.PropertyChanged**
   - 監聽: `RegisterView`, `IsMultiChipMode`, `MultiChipTabs`
   - 更新: RegisterView 代理、Chip Selection 可見性

6. **UserPreferencesService (間接)**
   - `PreventSleepMode` 屬性變更時透過 `UserPreferencesService` 持久化設定
   - 使用 Fire-and-forget 模式避免阻塞 UI

### 初始化流程

**InitializeAsync() 執行順序**:
1. 開啟控制台視窗 (用於捕捉啟動日誌)
2. 執行啟動流程 (`PerformStartupFlowAsync`)
   - **Configuration Manager 初始化**：載入並遷移配置檔案 (i2c, uart, pwm)
   - **USB 自動偵測**：掃描並連接 HID 裝置
   - **韌體版本檢查**：查詢硬體版本並與目標版本比對 (跳過 BOOT 模式裝置)
   - **硬體初始化**：透過 `IHardwareInitializationService` 初始化硬體
   - **暫存器引擎初始化**：初始化 `RegisterViewViewModel`
3. 導航至晶片系列 (`RouteToChipFamilyAsync`)
   - 根據 `SystemSettings.ChipFamily` 載入對應的 Family ViewModel
   - 呼叫 `CurrentFamilyViewModel.InitializeAsync()` (OPT-2 統一初始化)

**CleanupCommand 清理流程**:
1. 關閉所有子視窗 (`CloseAllChildWindows`)
2. 恢復系統休眠設定 (`RestoreSleep` via `ISystemPowerService`)

---

## 日誌檔案自動加密

### 加密行為

**應用程式日誌檔案根據操作模式自動加密**：

| 操作模式 | 加密方法 | 檔名格式 | 說明 |
|---------|---------|---------|------|
| **User Mode** | **XOR** | `app-{timestamp}_encrypted.log` | 自動加密，無法關閉 |
| **BackDoor Mode** | **XOR** | `app-{timestamp}_encrypted.log` | 自動加密，無法關閉 |
| **Engineering Mode** | **無** | `app-{timestamp}.log` | 明文輸出，方便除錯 |

### 實作細節

**技術架構**:
- **LoggerService 動態切換**：根據操作模式動態創建加密/明文日誌引擎
- **XorEncryptedFileSink**：自訂 Serilog Sink，直接控制 XOR 加密過程
- **模式切換即時生效**：切換操作模式時立即關閉舊日誌檔案，創建新日誌檔案

**XOR 加密實作**:
```csharp
// 核心引擎：XorEncryptedFileSink
// - 繞過 StreamWriter 緩衝問題
// - 直接控制加密過程，確保 byte 對齊
// - 使用 GlobalConstants.Security.DefaultAESKey 作為 XOR key

public void Emit(LogEvent logEvent)
{
    // 格式化日誌到記憶體 StringWriter
    using (var stringWriter = new StringWriter())
    {
        _formatter.Format(logEvent, stringWriter);
        byte[] plainBytes = Encoding.UTF8.GetBytes(stringWriter.ToString());
        
        // XOR 加密（與 FileHelper.Xor 一致）
        byte[] encryptedBytes = new byte[plainBytes.Length];
        for (int i = 0; i < plainBytes.Length; i++)
        {
            encryptedBytes[i] = (byte)(plainBytes[i] ^ _xorKey[(_totalBytesWritten + i) % _xorKey.Length]);
        }
        
        _fileStream.Write(encryptedBytes, 0, encryptedBytes.Length);
        _totalBytesWritten += plainBytes.Length;
    }
}
```

**關鍵技術決策**:
- ✅ **繞過 StreamWriter 緩衝**：直接寫入加密 bytes，避免緩衝區導致 key 索引錯位
- ✅ **全域位置追蹤**：`_totalBytesWritten` 追蹤檔案寫入位置，確保 XOR key stream 連續性
- ✅ **與 FileHelper.Xor 一致**：使用相同的 key 處理邏輯（`PadRight(16).Substring(0, 16)`）

**模式切換流程**:
1. **LoggerService 訂閱 `IOperationModeService.PropertyChanged`**
2. **偵測到模式變更**：
   - 關閉舊日誌引擎（`Dispose()`）
   - 判斷新模式是否需要加密（`shouldEncrypt = CurrentMode != EngineeringMode`）
   - 創建新日誌引擎（`InitializeLogger(shouldEncrypt)`）
   - 記錄模式切換日誌：`[SYSTEM] Log encryption mode switched to: Encrypted (XOR) / Plaintext`

**解密加密日誌**:
- 使用「File → Security Tools → Decrypt File」功能
- `AutoDetectAndDecrypt()` 自動識別 XOR 加密
- 支援日誌檔案解密（非 JSON 格式的可讀文字）

---

## 版本歷史

| 版本 | 日期 | 變更內容 |
|------|------|---------|
| v1.0 | 2026-01-25 | 初始版本，完整整理 MainWindow UI 結構 |
| v1.1 | 2026-01-25 | **更新 ShowUartTests 邏輯**：<br>- 新增 MXXXX 晶片專屬判斷<br>- MXXXX 在 BackDoor Mode 顯示 UART Tests<br>- 更新事件訂閱說明：PropertyChanged 通知所有選單控制屬性<br>- 新增 BackDoor Mode 晶片系列分類表 |
| v1.2 | 2026-01-25 | **核心服務與初始化流程更新**：<br>- 新增 ConfigurationManager 整合說明 (配置遷移機制)<br>- 新增 UserPreferencesService 持久化設定 (PreventSleepMode)<br>- 新增 ConnectedFirmwareVersion 屬性<br>- 強化事件訂閱說明 (冷卻時間、Fire-and-forget 模式)<br>- 更新啟動流程細節 (跳過 BOOT 模式裝置韌體檢查)<br>- 新增 Security Tools 子選單項目 (Encrypt/Decrypt File, Encryption Mode) |
| v1.3 | 2026-01-25 | **UI 結構簡化**：<br>- 取消 Secondary Toolbar (次級工具列)<br>- 將 Chip Selection 和 Registers Button 移至 Top Area<br>- 簡化整體佈局結構，減少層級<br>- 更新整體結構圖與 Toolbar 章節說明<br>**加密方法說明文件化**：<br>- 新增「加密方法說明」章節<br>- 釐清 AES vs XOR 使用場景與限制<br>- AES：暫存器配置檔預設加密方法（User Mode 強制）<br>- XOR：僅限日誌檔案加密（Engineering Mode 限定） |
| v1.4 | 2026-01-25 | **加密/解密功能完整流程文件化**：<br>- 新增「加密/解密功能流程」完整章節<br>- **Encrypt File 流程**：檔案狀態檢查、防呆機制、檔名處理<br>- **Decrypt File 流程**：自動偵測加密方法、智慧檔名處理、支援混合格式<br>- **AutoDetectAndDecrypt 偵測順序**：JSON → AES → XOR (LOG/文字) → 文字檔案 → Unknown<br>- **訊息顯示策略**：User Mode 隱藏技術細節 vs BackDoor/Engineering Mode 顯示完整資訊<br>- **技術實作細節**：`FileHelper.IsValidJson()`, `FileHelper.IsReadableText()` 驗證機制 |
| v1.5 | 2026-01-25 | **日誌檔案自動加密功能**：<br>- 新增「日誌檔案自動加密」完整章節<br>- **User/BackDoor Mode**：應用程式日誌自動使用 XOR 加密（`app-{timestamp}_encrypted.log`）<br>- **Engineering Mode**：明文輸出日誌（`app-{timestamp}.log`）<br>- **LoggerService 動態切換**：模式變更時即時關閉舊日誌並創建新日誌<br>- **XorEncryptedFileSink 實作**：自訂 Serilog Sink，繞過 StreamWriter 緩衝問題<br>- **關鍵技術決策**：全域位置追蹤（`_totalBytesWritten`）、與 FileHelper.Xor 算法一致<br>- **XOR 加密方法說明更新**：從「僅限手動加密」改為「自動加密 + 手動加密」 |

---

## 參考文件

- `AGENTS.md` - 開發指南
- `README.md` - 專案總覽
- `WPF_DI_DataContext綁定機制.md` - DI 架構說明
- `MainViewModel.cs` - 主 ViewModel 實作
- `MainWindow.xaml` - 主視窗 XAML 定義
- `Helpers/FileHelper.cs` - 加密/解密核心引擎與自動偵測邏輯
- `Services/Infrastructure/LoggerService.cs` - 動態日誌引擎與模式切換邏輯
- `Helpers/XorEncryptedFileSink.cs` - 自訂 Serilog Sink，實作 XOR 加密
- `Helpers/XorEncryptionStream.cs` - XOR 加密 Stream Wrapper（未使用，已被 XorEncryptedFileSink 取代）

---

**最後更新**: 2026-01-25 19:30  
**維護者**: Development Team
