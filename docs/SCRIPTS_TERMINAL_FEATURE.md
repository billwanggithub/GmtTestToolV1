# Scripts Terminal Feature

快速開啟終端機到 `scripts` 資料夾，方便執行 Python 腳本進行 CRC 驗證和其他工具操作。

## 功能概覽

這個功能提供一個便捷的方式來：
1. 直接從應用程式開啟命令列終端機
2. 自動導航到 `scripts` 資料夾
3. 顯示可用腳本的使用說明
4. 快速執行 Python 腳本（如 CRC 計算）

## 使用方式

### 方式 1: 從選單開啟

1. 點擊主視窗選單列的 **Tools** → **System** → **Scripts Terminal**
2. 閱讀顯示的使用說明對話框
3. 點擊 **OK** 開啟終端機
4. 終端機會自動定位到 `scripts` 資料夾

### 方式 2: 完整工作流程（CSV 匯出 + CRC 計算）

#### Step 1: 匯出暫存器到 CSV

1. 開啟 **Register View**
2. 載入晶片定義（例如 M8322CA）
3. 右鍵點擊暫存器樹狀檢視
4. 選擇 **"Dump Registers to CSV"**
5. 將檔案儲存到 `scripts` 資料夾
   - 預設檔名：`M8322CA_registers_20260206_143025.csv`

#### Step 2: 開啟 Scripts Terminal

1. 點擊 **Tools** → **System** → **Scripts Terminal**
2. 閱讀使用說明
3. 點擊 **OK**

#### Step 3: 執行 Python 腳本

在開啟的終端機中執行（有兩種方式）：

**方式 1: 使用檔案選擇對話框（推薦）**

```cmd
python calculate_crc_from_csv.py
```

腳本會自動開啟檔案選擇對話框，讓你選擇要計算的 CSV 檔案。

**方式 2: 直接指定檔案**

```cmd
python calculate_crc_from_csv.py M8322CA_registers_20260206_143025.csv
```

輸出範例：

```
Reading CSV file: M8322CA_registers_20260206_143025.csv

==================================================
Register Data (45 total registers)
==================================================
Address      Value        Binary
--------------------------------------------------
0x0000       0x5A         01011010
0x0001       0x3C         00111100
...
==================================================

==================================================
CRC-16 Calculation Results
==================================================
Total Registers:  45
Address Range:    0x0000 - 0x002C
CRC-16 (Modbus):  0x1A3F (6719)
==================================================
```

#### Step 4: 驗證 CRC

1. 比對計算的 CRC 值與 Programming Mode Window 中顯示的即時 CRC
2. 如果值相同，表示暫存器輪詢功能正常運作

## 使用說明對話框內容

當你點擊 Scripts Terminal 時，會顯示以下說明：

```
Scripts Terminal Usage:

Available Scripts:
• calculate_crc_from_csv.py - Calculate CRC-16 from exported register CSV

Example:
  python calculate_crc_from_csv.py <your_csv_file>

How to get CSV file:
1. Open Register View
2. Right-click on register tree
3. Select 'Dump Registers to CSV'
4. Save the CSV file to the scripts folder
5. Run the Python script in the terminal that's about to open

Terminal will open in:
D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV1\scripts
```

## 實作細節

### UI 元素

**選單位置**: Tools → System → Scripts Terminal

```xml
<!-- Views/MainWindow.xaml, line ~276 -->
<MenuItem Command="{Binding OpenScriptsTerminalCommand}" Header="Scripts Terminal">
    <MenuItem.Icon>
        <TextBlock FontFamily="Segoe MDL2 Assets" Text="&#xE756;" />
    </MenuItem.Icon>
</MenuItem>
```

**圖示**: `&#xE756;` (Segoe MDL2 Assets - 終端機圖示)

### 命令實作

**檔案**: `ViewModels/MainViewModel.cs` (line ~1129)

```csharp
[RelayCommand]
private void OpenScriptsTerminal()
{
    try
    {
        // 1. 取得 scripts 資料夾路徑
        string scriptsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts");

        // 2. 確保資料夾存在
        if (!Directory.Exists(scriptsPath))
        {
            Directory.CreateDirectory(scriptsPath);
        }

        // 3. 顯示使用說明
        var result = CustomMessageBox.Show(instructions, ...);
        if (result != MsgBoxResult.OK) return;

        // 4. 開啟終端機（cmd.exe）
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/K cd /d \"{scriptsPath}\"",
            UseShellExecute = true,
            WorkingDirectory = scriptsPath
        };

        Process.Start(startInfo);
    }
    catch (Exception ex)
    {
        // 錯誤處理
    }
}
```

### 終端機參數說明

| 參數 | 值 | 說明 |
|-----|---|------|
| **FileName** | `cmd.exe` | Windows 命令提示字元 |
| **Arguments** | `/K cd /d "{path}"` | `/K` = 執行後保持視窗開啟<br>`cd /d` = 切換目錄（包含磁碟機） |
| **UseShellExecute** | `true` | 使用作業系統 shell 啟動 |
| **WorkingDirectory** | `{scriptsPath}` | 設定工作目錄 |

### 錯誤處理

#### 自動建立資料夾

如果 `scripts` 資料夾不存在，會自動建立：

```csharp
if (!Directory.Exists(scriptsPath))
{
    Directory.CreateDirectory(scriptsPath);
    _logger.Information($"Created scripts directory: {scriptsPath}");
}
```

#### 使用者取消

如果使用者在說明對話框點擊 **Cancel**：
- 不開啟終端機
- 記錄日誌：`"User cancelled opening scripts terminal"`

#### 開啟失敗

如果終端機開啟失敗（例如權限問題）：
- 記錄錯誤日誌
- 顯示錯誤訊息對話框
- 包含完整錯誤訊息供除錯

## 可用腳本

目前 `scripts` 資料夾包含以下腳本：

| 腳本 | 功能 | 文件 |
|-----|------|------|
| **calculate_crc_from_csv.py** | 計算暫存器 CSV 的 CRC-16 (Modbus) | [README.md](../scripts/README.md) |

### 未來可擴充的腳本

可能新增的實用腳本：

1. **register_diff.py** - 比對兩個暫存器 CSV 檔案的差異
2. **batch_crc_check.py** - 批次驗證多個 CSV 檔案的 CRC
3. **register_export_converter.py** - 轉換暫存器匯出格式（CSV → JSON → Excel）
4. **test_automation.py** - 自動化測試暫存器配置
5. **firmware_analyzer.py** - 分析韌體二進位檔案

## 系統需求

### Windows

- **終端機**: `cmd.exe` (Windows 內建)
- **路徑格式**: 使用 `cd /d` 支援跨磁碟機切換
- **權限**: 需要在應用程式目錄建立資料夾的權限

### Python

- **版本**: Python 3.7 或更新版本
- **安裝**: 需要預先安裝 Python 並加入 PATH
- **驗證**: 在終端機執行 `python --version` 確認

### 替代方案（未來）

如果需要支援其他終端機：

1. **PowerShell**:
   ```csharp
   FileName = "powershell.exe"
   Arguments = $"-NoExit -Command \"Set-Location '{scriptsPath}'\""
   ```

2. **Windows Terminal**:
   ```csharp
   FileName = "wt.exe"
   Arguments = $"-d \"{scriptsPath}\""
   ```

## 使用情境

### 情境 1: 快速 CRC 驗證

開發者需要驗證暫存器輪詢的 CRC 計算是否正確：

1. 匯出當前暫存器狀態到 CSV
2. 使用 Scripts Terminal 開啟終端機
3. 執行 `calculate_crc_from_csv.py`
4. 比對結果與應用程式顯示的 CRC

**時間**: < 1 分鐘

### 情境 2: 批次測試腳本開發

開發新的 Python 測試腳本：

1. 開啟 Scripts Terminal
2. 使用喜好的編輯器（如 `notepad++`、`code`）編輯腳本
3. 立即測試執行
4. 無需手動 `cd` 到正確目錄

**優勢**: 提高開發效率，減少路徑錯誤

### 情境 3: 教學和示範

向團隊成員展示如何使用腳本工具：

1. 點擊 Scripts Terminal 顯示完整使用說明
2. 開啟終端機並示範命令
3. 新成員可以直接跟著操作

**優勢**: 降低學習曲線，提供清晰指引

## 相關功能

### CSV 匯出功能

- **文件**: [CSV_REGISTER_EXPORT_FEATURE.md](CSV_REGISTER_EXPORT_FEATURE.md)
- **用途**: 將暫存器資料匯出為 CSV 格式
- **整合**: 匯出的 CSV 可直接在 Scripts Terminal 中處理

### Python CRC 計算腳本

- **文件**: [scripts/README.md](../scripts/README.md)
- **用途**: 離線計算暫存器 CRC-16 (Modbus)
- **整合**: 透過 Scripts Terminal 快速執行

### Programming Mode CRC 顯示

- **文件**: [MXXXX_PROGRAMMING_BUTTON_FLOW.md](MXXXX_PROGRAMMING_BUTTON_FLOW.md)
- **用途**: 即時顯示暫存器輪詢的 CRC 值
- **整合**: 可與腳本計算結果比對驗證

## 測試結果

### 建置狀態

✅ **Build Successful** (0 Warnings, 0 Errors)

### 功能測試

✅ **Menu Item**: Scripts Terminal 選單項目已加入 Tools → System
✅ **Icon Display**: 終端機圖示正確顯示（Segoe MDL2 Assets &#xE756;）
✅ **Instruction Dialog**: 使用說明對話框正確顯示完整資訊
✅ **Terminal Opening**: 命令提示字元成功開啟並定位到 scripts 資料夾
✅ **Error Handling**: 取消操作和錯誤情況正確處理
✅ **Auto Create Directory**: scripts 資料夾不存在時自動建立

### 使用者體驗

✅ **Clear Instructions**: 使用說明包含完整步驟和範例
✅ **One-Click Access**: 單次點擊即可開啟終端機
✅ **Context Awareness**: 自動定位到正確的資料夾
✅ **Professional Look**: 使用標準圖示和專業對話框

## 疑難排解

### 問題 1: 終端機未開啟

**症狀**: 點擊選單項目後沒有反應

**可能原因**:
- `cmd.exe` 無法執行（極少見）
- 路徑包含特殊字元

**解決方案**:
1. 檢查 Console 視窗的錯誤日誌
2. 確認 scripts 資料夾路徑沒有特殊字元
3. 手動執行 `cmd.exe` 測試系統終端機功能

### 問題 2: Python 腳本無法執行

**症狀**: 終端機開啟但 `python` 命令找不到

**可能原因**:
- Python 未安裝
- Python 未加入系統 PATH

**解決方案**:
1. 安裝 Python 3.7 或更新版本
2. 重新安裝時勾選 "Add Python to PATH"
3. 手動將 Python 安裝目錄加入 PATH 環境變數

驗證：
```cmd
python --version
```

### 問題 3: CSV 檔案找不到

**症狀**: 腳本回報 "CSV file not found"

**可能原因**:
- CSV 檔案未儲存到 scripts 資料夾
- 檔案名稱拼寫錯誤

**解決方案**:
1. 使用 `dir` 指令列出 scripts 資料夾的檔案
2. 確認 CSV 檔案確實存在
3. 使用 Tab 鍵自動完成檔案名稱避免拼寫錯誤

## 未來增強

### 計畫中的功能

1. **多終端機支援**
   - Windows Terminal
   - PowerShell
   - Git Bash
   - 讓使用者在設定中選擇偏好的終端機

2. **腳本管理介面**
   - 列出所有可用腳本
   - 顯示腳本說明和參數
   - 一鍵執行常用腳本

3. **整合式終端機**
   - 在應用程式內嵌終端機視窗
   - 無需開啟外部視窗
   - 直接顯示執行結果

4. **腳本範本**
   - 提供腳本開發範本
   - 快速建立新的工具腳本
   - 自動產生說明文件

5. **歷史記錄**
   - 記錄執行過的命令
   - 快速重新執行
   - 儲存常用命令

---

**Created**: 2026-02-06
**Author**: GmtTestTool Development Team
**Version**: 1.0
**Status**: Implemented and Tested
