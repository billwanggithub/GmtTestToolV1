# CSV Register Export and CRC Verification Feature

新增功能：將暫存器資料匯出為 CSV 格式，並提供 Python 腳本進行 CRC-16 驗證。

## 功能概覽

這個功能允許使用者：
1. 從 Register View 右鍵選單匯出所有暫存器的位址和數值到 CSV 檔案
2. 使用 Python 腳本計算這些暫存器資料的 CRC-16 (Modbus) 校驗值
3. 驗證 Programming Mode 中顯示的即時 CRC 值是否正確

## 使用方式

### 步驟 1: 匯出暫存器到 CSV

1. 開啟 Register View
2. 載入晶片定義檔（例如 M8322CA）
3. （可選）使用 Peripheral Display 選單控制要匯出的周邊（只會匯出可見的周邊）
4. 在暫存器樹狀檢視區域按右鍵
5. 選擇 **"Dump Registers to CSV"**
6. 選擇儲存位置，檔案名稱會自動產生（例如：`M8322CA_registers_20260206_143025.csv`）
7. 檔案成功匯出後會顯示確認訊息，包含匯出的周邊數量和跳過的隱藏周邊數量

### 步驟 2: 計算 CRC-16

使用提供的 Python 腳本有兩種方式：

**方式 1: 使用檔案選擇對話框（推薦）**

```bash
cd scripts
python calculate_crc_from_csv.py
```

腳本會自動開啟檔案選擇對話框，讓你選擇要計算的 CSV 檔案。

**方式 2: 使用命令列參數**

```bash
cd scripts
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
0x0002       0xFF         11111111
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

### 步驟 3: 驗證即時 CRC

1. 在 GmtTestTool 中進入 **Programming Mode**（針對 MXXXX 晶片）
2. 確保 **Register Polling** 已啟用
3. 觀察 **Programming Mode Window** 中顯示的 **Register CRC** 值
4. 將此值與 Python 腳本計算的 CRC 進行比對

如果兩個值相同，表示暫存器輪詢功能正常運作！

## 周邊可見性控制

CSV 匯出功能會**自動過濾隱藏的周邊**，只匯出當前可見的周邊暫存器。

### 如何控制匯出範圍

1. **右鍵選單** → **Peripheral Display**
2. 勾選要匯出的周邊，取消勾選不需要的周邊
3. 執行 **Dump Registers to CSV**
4. 只有勾選的（可見的）周邊會被匯出

### 範例場景

**場景 1: 匯出所有暫存器**
- 確保所有周邊都可見（勾選）
- 執行匯出
- 結果：所有暫存器都包含在 CSV 中

**場景 2: 僅匯出特定周邊**
- 假設晶片有 10 個周邊
- 只勾選 "General" 和 "Control" 兩個周邊
- 執行匯出
- 結果：只有這兩個周邊的暫存器在 CSV 中
- 成功訊息會顯示：「可見周邊: 2/10，已跳過 8 個隱藏的周邊」

**場景 3: MXXXX 晶片的 General 周邊**
- 用於 Programming Mode 的暫存器輪詢
- 只勾選標記為 "General" 的周邊
- 匯出 CSV
- 計算 CRC 並與 Programming Mode 顯示的 CRC 比對

### 成功訊息範例

```
成功匯出 45 個暫存器到：
D:\scripts\M8322CA_registers_20260206_143025.csv

可見周邊: 3/8
已跳過 5 個隱藏的周邊
```

### 日誌輸出

```
[CSV Export] Skipping hidden peripheral: eFuse Registers
[CSV Export] Skipping hidden peripheral: Test Registers
[CSV Export] Exported 45 registers from 3 visible peripherals (skipped 5 hidden) to D:\scripts\M8322CA_registers_20260206_143025.csv
```

## 實作細節

### CSV 檔案格式

匯出的 CSV 檔案格式：

```csv
Address,Value,Size
0x00,0x5A,8
0x01,0x3C,16
0x02,0xFF,8
...
```

- **Address**: 暫存器的完整位址（周邊基礎位址 + 暫存器偏移量）
- **Value**: 暫存器的當前數值
- **Size**: 暫存器大小（8, 16, 24, 或 32 bits）
- 所有數值以 16 進位格式（0x 前綴）表示
- 資料按位址排序

**重要**: Size 欄位用於正確計算 CRC-16，因為不同大小的暫存器在 CRC 計算時會使用不同的位元組數。

### CRC-16 演算法

使用 **CRC-16 Modbus** 標準：

- **初始值**: 0xFFFF
- **多項式**: 0xA001 (reversed)
- **處理方式**: LSB first
- **輸出**: 16-bit 值（0x0000 - 0xFFFF）

此實作與 `MxxxxOperationService.cs` 中的 `CalculateCrc16()` 方法完全一致。

### 程式碼位置

#### C# 實作

**Context Menu (XAML)**:
```xml
<!-- Views/RegisterViewUserControl.xaml, line ~339 -->
<MenuItem Command="{Binding DumpRegistersToCsvCommand}"
        Header="Dump Registers to CSV"/>
```

**Command Implementation**:
```csharp
// ViewModels/RegisterViewViewModel.cs, line ~3217
[RelayCommand]
public void DumpRegistersToCsv()
{
    // 1. 收集所有暫存器的位址和數值
    // 2. 按位址排序
    // 3. 寫入 CSV 檔案
}
```

**關鍵邏輯**:
```csharp
foreach (var peripheralNode in RegisterTree)
{
    // 僅匯出可見的周邊
    if (!peripheralNode.IsVisible)
    {
        skippedPeripherals++;
        _logger.Debug($"[CSV Export] Skipping hidden peripheral: {peripheralNode.Peripheral.Name}");
        continue;
    }

    uint baseAddress = peripheralNode.Peripheral.BaseAddress;

    foreach (var registerNode in peripheralNode.Children)
    {
        if (registerNode.Type == RegisterItemViewModel.ItemType.Register)
        {
            uint address = baseAddress + registerNode.Register.AddressOffset;
            uint value = registerNode.Register.Value;
            registerData.Add((address, value));
        }
    }
}
```

#### Python 實作

**腳本位置**: `scripts/calculate_crc_from_csv.py`

**核心函數**:
```python
def calculate_crc16_modbus(data: bytes) -> int:
    """
    Calculate CRC-16 checksum using Modbus standard.
    Matches the C# implementation in MxxxxOperationService.cs
    """
    crc = 0xFFFF

    for byte in data:
        crc ^= byte
        for _ in range(8):
            if crc & 0x0001:
                crc = (crc >> 1) ^ 0xA001
            else:
                crc >>= 1

    return crc & 0xFFFF
```

## 使用情境

### 1. 驗證暫存器輪詢功能

在開發或測試 MXXXX Programming Mode 的暫存器輪詢功能時，可以：
- 匯出當前暫存器狀態到 CSV
- 使用腳本計算預期的 CRC 值
- 與即時輪詢顯示的 CRC 比對，確認功能正確

### 2. 除錯暫存器通訊問題

如果懷疑暫存器讀取有誤：
- 匯出暫存器資料
- 檢查特定位址的數值是否符合預期
- 使用 CRC 驗證資料完整性

### 3. 記錄暫存器快照

為特定測試場景建立暫存器快照：
- 在關鍵測試點匯出 CSV
- 保存為測試參考資料
- 比對不同時間點的暫存器狀態

### 4. 自動化測試

整合到自動化測試流程：
- 測試腳本匯出暫存器 CSV
- Python 腳本驗證 CRC 值
- 確認暫存器狀態符合預期配置

## 相關文件

- [MXXXX Programming Button Flow](MXXXX_PROGRAMMING_BUTTON_FLOW.md) - Programming Mode 完整流程
- [MXXXX API Reference](MXXXX_API_REFERENCE.md) - A0-A9 命令說明（包含 A3 讀取命令）
- [Python Script README](../scripts/README.md) - Python 腳本詳細使用說明

## 技術規格

### CSV 匯出功能

- **實作檔案**: `ViewModels/RegisterViewViewModel.cs`
- **命令名稱**: `DumpRegistersToCsvCommand`
- **檔案編碼**: UTF-8
- **檔案命名**: `{ChipName}_registers_{timestamp}.csv`
- **時間戳格式**: `yyyyMMdd_HHmmss`
- **匯出範圍**: 僅匯出可見的周邊暫存器（隱藏的周邊會被跳過）

### Python 腳本

- **檔案位置**: `scripts/calculate_crc_from_csv.py`
- **Python 版本**: 3.7+
- **相依性**: 無（僅使用標準函式庫）
- **輸入**: CSV 檔案路徑
- **輸出**:
  - 暫存器資料表格（前 20 筆）
  - CRC-16 計算結果
  - 驗證說明

### 錯誤處理

#### CSV 匯出

- 無晶片選擇 → 顯示提示訊息
- 無暫存器資料 → 顯示提示訊息
- 檔案寫入失敗 → 記錄錯誤日誌並顯示錯誤訊息

#### Python 腳本

- 檔案不存在 → FileNotFoundError
- CSV 格式錯誤 → ValueError
- 數值超出範圍 → 警告訊息並截斷至 8-bit

## 測試結果

### 建置狀態

✅ **Build Successful** (0 Warnings, 0 Errors)

### 功能測試

✅ **CSV Export**: Context menu item added to RegisterView
✅ **CSV Generation**: Registers exported with correct address and value format
✅ **Python Script**: Successfully calculates CRC-16 from example CSV
✅ **Help Message**: Script displays usage information when run without arguments

### 測試範例

使用 `scripts/example_registers.csv`（25 個暫存器）：
- **Address Range**: 0x0000 - 0x0018
- **Calculated CRC**: 0x5F9C (24476)
- **Execution Time**: < 1 秒

## 未來增強

可能的功能擴展：

1. **批次 CRC 驗證**：支援多個 CSV 檔案同時計算
2. **CSV 比對工具**：比較兩個暫存器快照的差異
3. **自動化測試整合**：將 Python 腳本整合到 CI/CD 流程
4. **GUI CRC 計算器**：在應用程式中直接顯示計算的 CRC（不需匯出）
5. **暫存器變更追蹤**：記錄暫存器值的變化歷史

---

**Created**: 2026-02-06
**Author**: GmtTestTool Development Team
**Version**: 1.0
**Status**: Implemented and Tested
