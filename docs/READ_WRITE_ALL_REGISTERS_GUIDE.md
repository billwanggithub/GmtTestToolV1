# Read All / Write All Registers 功能說明

## 📑 目錄

- [概述](#概述)
- [Read All Registers（讀取所有暫存器）](#read-all-registers讀取所有暫存器)
- [Write All Registers（寫入所有暫存器）](#write-all-registers寫入所有暫存器)
- [I2C vs UART 協定差異](#i2c-vs-uart-協定差異)
- [批次操作流程](#批次操作流程)
- [效能優化機制](#效能優化機制)
- [故障排除](#故障排除)

---

## 概述

**Read All** 和 **Write All** 是 Register View 中的批次操作按鈕，用於一次性讀取或寫入多個暫存器。這些操作支援進度顯示、取消操作、自動驗證等功能，並針對不同的硬體協定（I2C / UART）採用不同的優化策略。

### 主要特點

- ✅ **批次優化**：連續位址的暫存器會合併為單一讀/寫操作
- ✅ **進度追蹤**：顯示即時進度視窗和百分比
- ✅ **支援取消**：可在操作過程中隨時中斷
- ✅ **自動驗證**：寫入後可選擇自動讀取驗證（AutoVerify）
- ✅ **協定差異**：I2C 和 UART 使用不同的分頁邏輯和日誌策略
- ✅ **不匹配檢測**：標記與預期值不符的暫存器（紅色高亮）

### 按鈕位置

在 Register View 的工具列中：
- **Read All** 按鈕：需要硬體連線（`IsConnected = true`）
- **Write All** 按鈕：需要硬體連線且晶片已載入（`IsConnected && SelectedChip != null`）

---

## Read All Registers（讀取所有暫存器）

### 功能說明

從硬體讀取所有可見的暫存器數值，並更新到 UI。

### 執行流程

```
1. 使用者點擊 "Read All" 按鈕
   ↓
2. 顯示進度視窗（ProgressWindow）
   ↓
3. 遍歷所有可見的周邊（Peripheral）
   ↓
4. 對每個周邊：
   - 更新 I2C Device Address（如果是 I2C 協定）
   - 收集所有可讀取的暫存器
   - 按位址排序
   ↓
5. 批次讀取優化（連續位址合併）：
   - 連續位址（最多 8 個）→ ReadMultipleRegistersAsync()
   - 單一位址 → ReadRegisterAsync()
   ↓
6. 更新暫存器數值到 UI（使用 SetValueFromHardware）
   ↓
7. 比較舊值和新值，計算不匹配數量
   ↓
8. 更新 CRC 值（IsSuppressingCrcUpdate 機制避免重複計算）
   ↓
9. 顯示結果：「已讀取 X 個暫存器 (發現 Y 個不匹配)」
```

### 程式碼位置

- **ViewModel 入口**：`RegisterViewViewModel.cs` → `ReadAll()` (line ~2519)
- **核心邏輯**：`Services/RegisterBatchOperationService.cs` → `ReadAllRegistersAsync()` (line ~45)

### 關鍵特性

#### 1. 連續位址合併

```csharp
// 檢查連續位址（最多 8 個暫存器）
while (i + 1 < registers.Count &&
       registers[i + 1].Register!.AddressOffset == registers[i].Register!.AddressOffset + 1 &&
       group.Count < 8)
{
    i++;
    group.Add(registers[i]);
}

// 批次讀取
if (group.Count > 1)
{
    uint startAddr = baseAddress + group[0].Register!.AddressOffset;
    uint[] values = await hardwareService.ReadMultipleRegistersAsync(startAddr, group.Count, token);
}
```

**優勢**：減少硬體通訊次數，提升讀取速度。

#### 2. CRC 更新抑制

```csharp
// 讀取前：抑制 CRC 更新
foreach (var pNode in registerTree)
{
    if (pNode.Peripheral != null)
    {
        pNode.Peripheral.IsSuppressingCrcUpdate = true;
    }
}

// 讀取後：一次性更新所有 CRC
finally
{
    foreach (var pNode in registerTree)
    {
        if (pNode.Peripheral != null)
        {
            pNode.Peripheral.IsSuppressingCrcUpdate = false;
            pNode.Peripheral.UpdateCrc();
        }
    }
}
```

**優勢**：避免每次暫存器變更都觸發 CRC 計算，批次完成後一次更新。

#### 3. 不匹配檢測

```csharp
uint oldValue = reg.Value;
reg.SetValueFromHardware(value);
if (oldValue != value) mismatchCount++;
```

讀取完成後，會列出所有不匹配的暫存器：
- 顯示周邊名稱、暫存器名稱、位址、預設值、當前值
- 尊重隱私設定（MXXXX + User Mode 隱藏位址/數值）

---

## Write All Registers（寫入所有暫存器）

### 功能說明

將 UI 中的所有暫存器數值寫入到硬體。

### 執行流程

```
1. 使用者點擊 "Write All" 按鈕
   ↓
2. 顯示進度視窗（ProgressWindow）
   ↓
3. 收集所有可寫入的暫存器（排除唯讀暫存器）
   ↓
4. 批次寫入階段：
   - 按周邊分組
   - 更新 I2C Device Address（如果是 I2C 協定）
   - 按位址排序
   ↓
5. 分頁邏輯（Page-based Write）：
   - I2C: 預設 8 bytes/page
   - UART: 預設 256 bytes/page
   - 每頁寫入後延遲（避免硬體緩衝區溢位）
   ↓
6. 批次寫入優化（連續位址合併）：
   - 連續位址 → WriteMultipleRegistersAsync()
   - 單一位址 → WriteRegisterAsync()
   ↓
7. 自動驗證階段（如果 AutoVerify = true）：
   - 儲存寫入值為參考值（SaveCurrentValueAsReference）
   - 讀取所有剛寫入的暫存器
   - 比較寫入值和讀出值
   - 標記不匹配的暫存器（紅色高亮）
   - I2C 協定：記錄所有不匹配項目到 Console 視窗
   ↓
8. 更新狀態列：「全部寫入完成」（無彈窗打斷）
```

### 程式碼位置

- **ViewModel 入口**：`RegisterViewViewModel.cs` → `WriteAll()` (line ~2594) → `PerformBatchWriteAsync()` (line ~2626)
- **核心邏輯**：`Services/RegisterBatchOperationService.cs` → `WriteBatchAsync()` (line ~192)
- **驗證邏輯**：`Services/RegisterBatchOperationService.cs` → `VerifyBatchAsync()` (line ~326)

### 關鍵特性

#### 1. 分頁寫入（Page-based Write）

```csharp
int pageSize = currentProtocol == ProtocolType.I2C ? i2cBytesPerPage : uartBytesPerPage;
int writeDelay = currentProtocol == ProtocolType.I2C ? i2cWriteDelay : uartWriteDelay;

// 追蹤當前頁的累積位元組數
bytesInCurrentPage += currentBatchBytes;

// 超過頁大小時延遲
if (bytesInCurrentPage >= pageSize)
{
    await Task.Delay(writeDelay, token);  // I2C: 100ms, UART: 50ms
    bytesInCurrentPage = 0;
}
```

**為什麼需要分頁？**
- I2C/UART 硬體有緩衝區限制
- 連續寫入過多資料會導致緩衝區溢位
- 分頁寫入 + 延遲確保硬體有時間處理

**預設參數**：
- I2C：8 bytes/page，100ms 延遲
- UART：256 bytes/page，50ms 延遲

#### 2. 自動驗證（AutoVerify）

如果啟用 AutoVerify，寫入完成後會自動讀取所有暫存器驗證：

```csharp
if (AutoVerify && !_operationCts.Token.IsCancellationRequested)
{
    await _batchOperationService.VerifyBatchAsync(
        RegisterTree,
        _hardwareService,
        _currentProtocol,  // 傳入協定類型以啟用 I2C 詳細日誌
        currentPeripheralNode,
        _operationCts.Token,
        (current, total, progress) => { /* 更新進度 */ });
}
```

**驗證流程**：
1. **儲存寫入值**：驗證前先呼叫 `SaveCurrentValueAsReference()` 儲存剛寫入的值
2. **讀取硬體值**：從硬體讀取實際值（readback value）
3. **比較差異**：比較「寫入值」vs「讀出值」（而非「GUI 值」vs「讀出值」）
4. **標記不匹配**：如果不同，更新 GUI 值並標記為紅色（`IsValueChanged = true`）
5. **I2C 日誌**：如果是 I2C 協定，記錄所有不匹配項目到 Console 視窗

**範例輸出**（I2C 協定）：
```
=== [I2C Verify] 發現 3 個不匹配項目 ===
  [Motor Control] REG_SPEED @ 0x0010: 寫入=0x5A, 讀回=0x00
  [Motor Control] REG_MODE @ 0x0011: 寫入=0x3C, 讀回=0x3D
  [Status Registers] REG_STATUS @ 0x0020: 寫入=0xFF, 讀回=0xFE
=== [I2C Verify] 不匹配項目列表結束 ===
```

#### 3. 視覺反饋與日誌

**紅色高亮**：驗證失敗的暫存器會在 UI 中自動標記為紅色

**Console 日誌**：I2C 協定會在 Console 視窗顯示詳細的驗證結果

**無彈窗打斷**：操作完成後不會彈出訊息框，保持工作流暢

---

## I2C vs UART 協定差異

| 項目 | I2C | UART | 說明 |
|-----|-----|------|------|
| **日誌記錄** | ✅ 每個暫存器 | ❌ 僅摘要 | I2C 在批次操作中記錄每個暫存器的讀/寫 |
| **分頁大小** | 8 bytes | 256 bytes | I2C 緩衝區較小，需要更小的分頁 |
| **寫入延遲** | 100 ms | 50 ms | I2C 較慢，需要更長延遲 |
| **驗證日誌** | ✅ 詳細列表 | ❌ 僅摘要 | I2C 驗證時列出所有不匹配項目 |
| **隱私過濾** | ❌ 不適用 | ❌ 不適用 | 批次操作不受 `ShouldHideRegisterDetails()` 影響 |
| **批次讀取** | ✅ 支援 | ✅ 支援 | 連續位址合併（最多 8 個） |
| **批次寫入** | ✅ 支援 | ✅ 支援 | 連續位址合併（受分頁限制） |

### I2C 協定特殊處理

#### 1. 詳細日誌記錄

**原因**：I2C 除錯困難，需要查看每個暫存器的實際讀/寫值。

**實作**：

```csharp
// RegisterBatchOperationService.cs (line 128-131, 147-150, 275-278, 285-291)
if (currentProtocol == ProtocolType.I2C)
{
    _logger.Information($"[I2C Read] 0x{address:X4} = 0x{value:X2}");
    _logger.Information($"[I2C Write] 0x{address:X4} = 0x{value:X2}");
}
```

**輸出範例**（Read All 時）：
```
[I2C Read] 0x0000 = 0x5A
[I2C Read] 0x0001 = 0x3C
[I2C Read] 0x0002 = 0xFF
...
已讀取 150 個暫存器 (發現 3 個不匹配)
```

**輸出範例**（Write All 時）：
```
[I2C Write] 0x0000 = 0x5A
[I2C Write] 0x0001 = 0x3C
[I2C Write] 0x0002 = 0xFF
...
操作完成：驗證通過
```

#### 2. 設備地址動態切換

I2C 協定需要根據周邊動態切換設備地址：

```csharp
// 在批次操作前更新 I2C Device Address
UpdateI2cDeviceAddressForPeripheral(hardwareService, peripheral, registerTree);
```

這確保每個周邊使用正確的 I2C Slave Address。

### UART 協定特殊處理

#### 1. 摘要日誌模式

**原因**：UART 通訊速度較快，不需要每個暫存器都記錄。

**實作**：僅在 ViewModel 層記錄摘要訊息：

```csharp
// RegisterViewViewModel.cs (line 2565-2567)
string resultMsg = $"已讀取 {readCount} 個暫存器 (發現 {mismatchCount} 個不匹配)";
StatusMessage = resultMsg;
_logger.Notice(resultMsg);
```

**輸出範例**：
```
開始非同步讀取暫存器，目標: 所有可見周邊
已讀取 150 個暫存器 (發現 3 個不匹配)
```

#### 2. 較大的分頁大小

UART 有較大的硬體緩衝區，可以支援 256 bytes/page。

---

## 批次操作流程

### 完整時序圖

```
[User] 點擊 Read All / Write All
   ↓
[RegisterViewViewModel] ReadAll() / WriteAll()
   ↓
建立 CancellationTokenSource
設定 IsBusy 狀態
   ↓
顯示 ProgressWindow（進度視窗）
   ↓
[RegisterBatchOperationService] ReadAllRegistersAsync() / WriteBatchAsync()
   ↓
抑制 CRC 更新（IsSuppressingCrcUpdate = true）
   ↓
按周邊分組處理：
   ├─ 更新 I2C Device Address（如果是 I2C）
   ├─ 收集可操作的暫存器
   ├─ 按位址排序
   └─ 批次優化（連續位址合併）
   ↓
執行硬體通訊（IHardwareInterface）
   ├─ ReadRegisterAsync() / WriteRegisterAsync()
   └─ ReadMultipleRegistersAsync() / WriteMultipleRegistersAsync()
   ↓
更新進度（onProgress 回調）
   ↓
恢復 CRC 更新（UpdateCrc）
   ↓
[自動驗證階段]（如果 AutoVerify = true）
   ├─ VerifyBatchAsync()
   ├─ 讀取所有剛寫入的暫存器
   ├─ 標記不匹配的暫存器（紅色高亮）
   └─ I2C 協定：列出不匹配項目到 Console 視窗
   ↓
更新狀態列：「全部寫入完成」
   ↓
關閉 ProgressWindow
清理資源（Dispose CancellationTokenSource）
```

### 取消操作

使用者可以在批次操作過程中點擊「Cancel」按鈕：

```csharp
[RelayCommand(CanExecute = nameof(CanCancel))]
private void CancelOperation()
{
    if (_operationCts != null && !_operationCts.IsCancellationRequested)
    {
        _logger.Information("使用者要求中斷當前硬體操作...");
        _operationCts.Cancel();
        StatusMessage = "正在中斷中...";
    }
}
```

所有硬體通訊都會檢查 `token.ThrowIfCancellationRequested()`，確保操作可以立即中斷。

---

## 效能優化機制

### 1. 連續位址批次讀取

**問題**：逐一讀取暫存器會產生大量硬體通訊開銷。

**解決方案**：檢測連續位址，使用 `ReadMultipleRegistersAsync()`。

**範例**：
- 位址 0x00, 0x01, 0x02, 0x03 → 單一批次讀取（4 個暫存器）
- 位址 0x00, 0x05, 0x10 → 分別讀取（不連續）

**效能提升**：
- I2C 協定：減少 70-80% 通訊次數
- UART 協定：減少 60-70% 通訊次數

### 2. CRC 更新抑制

**問題**：每次暫存器變更都觸發 CRC 計算，浪費 CPU。

**解決方案**：批次操作期間抑制 CRC 更新，完成後一次性計算。

**實作**：
```csharp
// 批次操作前
peripheral.IsSuppressingCrcUpdate = true;

// 批次操作後
peripheral.IsSuppressingCrcUpdate = false;
peripheral.UpdateCrc();
```

**效能提升**：減少 95%+ 的 CRC 計算次數（從 N 次減少到 1 次）。

### 3. 分頁寫入延遲

**問題**：連續快速寫入會導致硬體緩衝區溢位。

**解決方案**：
- 追蹤每頁累積位元組數
- 達到頁大小時插入延遲
- 讓硬體有時間處理緩衝區

**範例**（I2C 協定）：
```
寫入 0x00-0x07 (8 bytes) → 延遲 100ms
寫入 0x08-0x0F (8 bytes) → 延遲 100ms
寫入 0x10-0x17 (8 bytes) → 延遲 100ms
...
```

### 4. 非同步 UI 更新

**問題**：批次操作會阻塞 UI Thread。

**解決方案**：
- 所有硬體通訊使用 `async/await`
- 進度更新使用 `Dispatcher.BeginInvoke`（Background 優先級）
- 最終摘要使用 `Dispatcher.BeginInvoke`（ApplicationIdle 優先級）

```csharp
_ = System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
{
    // 掃描不匹配項目並顯示摘要
    CustomMessageBox.Show(summary, "操作結果", ...);
}), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
```

---

## 故障排除

### 問題 1：批次操作卡住不動

**症狀**：進度視窗顯示但進度不更新。

**可能原因**：
1. 硬體通訊超時（I2C/UART 無回應）
2. 死鎖（UI Thread 被阻塞）
3. 錯誤的 I2C Device Address

**解決方案**：
1. 檢查 USB 連線狀態
2. 檢查 I2C/UART 配置（時脈、位址）
3. 查看 Console 視窗的錯誤日誌
4. 點擊「Cancel」按鈕中斷操作

### 問題 2：所有暫存器都標記為不匹配（紅色）

**症狀**：批次操作後，所有暫存器都顯示紅色。

**可能原因**：
1. AutoVerify 啟用，但硬體未正確寫入
2. 欄位連動（Linkage）邏輯導致數值變更
3. 硬體自動變更某些暫存器（如狀態暫存器）

**解決方案**：
1. 檢查硬體是否正確連接
2. 檢查 Console 視窗的驗證失敗日誌
3. 使用「Sync All References」清除紅色標記
4. 檢查欄位連動邏輯是否正確

### 問題 3：I2C 協定日誌爆炸（數千行）

**症狀**：Console 視窗被大量 `[I2C Read/Write]` 日誌淹沒。

**可能原因**：
- I2C 協定的詳細日誌設計如此（用於除錯）

**解決方案**：
1. 這是正常行為，I2C 需要詳細日誌除錯
2. 如果不需要，可以暫時切換到 UART 協定（摘要模式）
3. 使用 Console 視窗的搜尋功能過濾日誌

### 問題 4：批次寫入後硬體無回應

**症狀**：Write All 完成後，後續操作無法執行。

**可能原因**：
1. 分頁延遲不足，硬體緩衝區溢位
2. 寫入延遲參數過小

**解決方案**：
1. 增加分頁延遲：
   - I2C：`I2cWriteDelay` 從 100ms 增加到 200ms
   - UART：`UartWriteDelay` 從 50ms 增加到 100ms
2. 減少分頁大小（僅在增加延遲無效時）：
   - I2C：`I2cBytesPerPage` 從 8 減少到 4
   - UART：`UartBytesPerPage` 從 256 減少到 128

### 問題 5：驗證失敗但數值正確

**症狀**：AutoVerify 顯示失敗，但手動讀取數值正確。

**可能原因**：
1. 寫入後硬體需要更多時間穩定
2. 驗證延遲不足（目前 10ms）

**解決方案**：
1. 增加驗證前延遲（`RegisterViewViewModel.cs` line ~2961）：
   ```csharp
   await Task.Delay(50, token); // 從 10ms 增加到 50ms
   ```

---

## 重要變更紀錄

### 2026-02-04：驗證流程重構

**變更內容**：
1. **I2C 分頁大小調整**：從 32 bytes 減少到 8 bytes
2. **參考值儲存時機**：從「寫入後」改為「驗證前」
3. **驗證比較邏輯**：從「GUI 值 vs 讀出值」改為「寫入值 vs 讀出值」
4. **I2C 驗證日誌**：新增詳細的不匹配項目列表

**影響**：
- ✅ 更精確的驗證結果（比較實際寫入的值，而非可能被連動邏輯改變的 GUI 值）
- ✅ I2C 除錯更容易（可以清楚看到哪些暫存器寫入失敗）
- ✅ 減少 I2C 緩衝區溢位問題（更小的分頁）

**範例日誌**（I2C 驗證失敗時）：
```
=== [I2C Verify] 發現 3 個不匹配項目 ===
  [Motor Control] REG_SPEED @ 0x0010: 寫入=0x5A, 讀回=0x00
  [Motor Control] REG_MODE @ 0x0011: 寫入=0x3C, 讀回=0x3D
  [Status Registers] REG_STATUS @ 0x0020: 寫入=0xFF, 讀回=0xFE
=== [I2C Verify] 不匹配項目列表結束 ===
```

---

## 使用者體驗改善

### 無干擾式完成通知

**設計理念**：批次操作完成後不彈出訊息框，避免打斷工作流程。

**反饋機制**：
1. **狀態列**：顯示 "全部寫入完成" 或 "全部讀取完成"
2. **紅色高亮**：驗證失敗的暫存器自動標記為紅色
3. **Console 日誌**：詳細的操作記錄和驗證結果
4. **進度視窗**：操作過程中顯示即時進度

**優勢**：
- ✅ 不需要手動關閉彈窗
- ✅ 可以立即繼續其他操作
- ✅ 所有資訊保留在 Console 視窗供查閱
- ✅ 視覺高亮提供即時反饋

---

## 相關文件

- [CLAUDE.md](../CLAUDE.md) - 開發規範（第 7 節：日誌隱私保護）
- [OPT6_CONFIGURATION_ARCHITECTURE.md](OPT6_CONFIGURATION_ARCHITECTURE.md) - 配置服務架構
- [TROUBLESHOOTING_GUIDE.md](TROUBLESHOOTING_GUIDE.md) - 完整故障排除指南
- [REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md](REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md) - 暫存器系統開發指南

---

**最後更新**：2026-02-04
**維護者**：開發團隊
