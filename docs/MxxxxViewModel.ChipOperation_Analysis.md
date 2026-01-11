# MxxxxViewModel.ChipOperation.cs 技術分析文檔

## 文檔資訊
- **文件路徑**: `MXXXX/ViewModels/MxxxxViewModel.ChipOperation.cs`
- **文件大小**: 3140 行，約 40,676 tokens
- **建立日期**: 2026-01-10
- **最後更新**: 2026-01-10
- **分析目的**: 深度解析芯片燒錄引擎的架構、方法和業務邏輯

---

## 目錄
1. [文件總覽](#文件總覽)
2. [核心職責](#核心職責)
3. [公開方法清單](#公開方法清單)
4. [私有方法清單](#私有方法清單)
5. [關鍵業務邏輯流程](#關鍵業務邏輯流程)
6. [常數定義區](#常數定義區)
7. [依賴關係分析](#依賴關係分析)
8. [重要技術細節](#重要技術細節)
9. [錯誤處理機制](#錯誤處理機制)
10. [最佳實踐](#最佳實踐)

---

## 文件總覽

### 基本資訊

| 項目 | 詳細資訊 |
|------|---------|
| **類別名稱** | `MxxxxViewModel` (部分類別) |
| **命名空間** | `MXXXX` |
| **繼承/介面** | `ObservableObject`, `IPageViewModel` |
| **主要職責** | 芯片燒錄引擎 - M8xxx 系列 OTP (一次性編程) 流程控制 |
| **檔案行數** | 3140 行 |
| **程式碼複雜度** | 高 (包含多層次燒錄流程控制) |
| **UART 命令使用** | A0-A9, AB 系列 (11 種命令前綴) |
| **HID 命令使用** | GPIO, PWM, UART 控制 |

### 在架構中的角色

```
ApplicationViewModel (主應用程式)
    ↓
MxxxxViewModel (部分類別集合)
    ├── MxxxxViewModel.cs (核心初始化)
    ├── MxxxxViewModel.Commands.cs (RelayCommand 定義)
    ├── MxxxxViewModel.Properties.cs (可觀察屬性)
    ├── MxxxxViewModel.Burn.cs (燒錄流程 V1)
    ├── MxxxxViewModel.Burn.V1.Optimized.cs (優化版燒錄)
    ├── 👉 MxxxxViewModel.ChipOperation.cs (本文件 - 芯片操作核心)
    ├── MxxxxViewModel.ChipStatus.cs (芯片狀態識別)
    ├── MxxxxViewModel.File.cs (檔案載入/儲存)
    └── M8322/MxxxxViewModel.M8322.cs (M8322 特定功能)
```

**ChipOperation.cs 在燒錄流程中的定位**:
- **Burn.cs** 負責 UI 交互和高階流程控制
- **ChipOperation.cs** 負責底層芯片操作和 UART 通訊
- **ChipStatus.cs** 負責芯片識別和狀態檢測

---

## 核心職責

### 1. OTP 燒錄引擎 ⚡

**功能範圍**:
- 完整 13 步驟燒錄流程控制
- 支援單 Bank 和雙 Bank 芯片
- 燒錄前/後驗證機制
- Trim 校正值保護

**支援芯片型號**:
- M8322 系列: M8322BA, M8322BB, M8322CA, M8322A
- M8421 系列: M8421BA, M8421BB, M8421CA
- M8323 系列: M8323 (Building Block 模式)

### 2. UART 極性自動檢測 🔄

**挑戰**:
不同 PCBA 板設計可能導致 TX/RX 極性反轉，必須在通訊前自動檢測正確極性。

**解決方案**:
支援 4 種極性組合自動嘗試：
1. (TX=false, RX=false) - 正常極性
2. (TX=true, RX=true) - 全反向極性
3. (TX=true, RX=false) - 僅 TX 反向
4. (TX=false, RX=true) - 僅 RX 反向

**實作方法**: `TryEnterPgm()`

### 3. Trim 校正值處理 🔧

**重要性**: ⚠️ **關鍵功能** - 芯片出廠時已燒錄校正值，燒錄自訂檔案時必須保留這些值。

**處理流程**:
```
1. 從芯片讀取暫存器 → 提取 Trim 值 (ExtractTrimBytes)
2. 從檔案讀取設定值 → 檔案數值
3. 合併: 保留 Trim 位元 + 使用檔案其他位元 (MergeTrimBytes)
4. 寫入合併後數值 → 芯片
```

**Trim Mask**:
- M8322: `0x0F` (Bit 3-0 為 Trim 值)
- M8421: `0x07` (Bit 2-0 為 Trim 值)

### 4. Bank 管理系統 🏦

**Bank 概念**:
部分芯片支援雙 Bank 設計，可儲存兩組獨立配置。

**支援功能**:
- Bank 狀態讀取 (已燒錄/未燒錄)
- Bank 切換 (SwitchBankAsync)
- Bank 資料重載 (Reload)
- Bank 燒錄狀態追蹤

**Bank 數量判斷**:
- 單 Bank: M8322A, M8421A, M8323
- 雙 Bank: M8322BA/BB/CA, M8421BA/BB/CA

### 5. 芯片識別系統 🔍

**識別流程**:
```
1. 讀取芯片 ID (地址 0x8002) → 2 bytes
2. 解碼 ID → 芯片型號字串 (例如: "M8322BA")
3. 驗證與選擇的芯片是否匹配
4. 設定對應的 TrimMask, BankCount 等屬性
```

**ID 解碼邏輯**: `DecodeChipId()` 靜態方法

---

## 公開方法清單

### 1. ReadMxxxxBankRegisters

```csharp
public async Task<bool> ReadMxxxxBankRegisters(ChipContext context, int bankIndex)
```

**功能**: 讀取指定 Bank 的暫存器數值

**參數**:
- `context`: ChipContext - 芯片上下文資料
- `bankIndex`: int - Bank 索引 (0 或 1)

**UART 命令使用**:
- `A3{ChipIdRegisterAddress:X4}` - 讀取芯片 ID
- `A30010` - 讀取 16 個暫存器 (0x00-0x0F)
- `A28E` - 讀取 Bank 狀態暫存器

**返回值**: `bool` - 成功返回 true，失敗返回 false

**關鍵邏輯**:
1. 驗證 Bank 索引範圍 (0-1)
2. 讀取芯片 ID 並識別型號
3. 對於雙 Bank 芯片，先切換 Bank
4. 讀取所有暫存器數值
5. 更新 ChipContext 和 GUI

**使用場景**:
- 燒錄前讀取芯片狀態
- 驗證燒錄結果
- 比對功能 (Compare)

---

### 2. ExitPgmAndInitialPwm

```csharp
public async Task ExitPgmAndInitialPwm()
```

**功能**: 退出編程模式並初始化 PWM 為 0% duty cycle

**為什麼需要此方法?**
⚠️ **安全考量**: 燒錄完成後，芯片處於活動狀態，如果直接退出 PGM 模式可能導致馬達意外轉動。必須先將 PWM 設為 0% 才安全。

**UART/HID 命令組合**:
```
UART:setb:1
A5
PWM:init:0:0:0:{App.pwmViewModel.Pwm0.Frequency}
```

**執行流程**:
1. 設定 UART byte 模式
2. 發送 `A5` 退出 PGM 命令
3. 初始化 PWM 為 0% duty cycle (防止馬達轉動)

**調用時機**:
- 燒錄完成後
- 取消燒錄操作後
- 任何需要安全退出 PGM 模式的場景

---

### 3. DecodeChipId (靜態方法)

```csharp
public static string DecodeChipId(uint? id)
```

**功能**: 解碼芯片 ID 為人類可讀的芯片名稱

**參數**:
- `id`: uint? - 芯片 ID (從暫存器 0x8002 讀取的 2 bytes)

**返回值**: `string` - 芯片名稱 (例如: "M8322BA", "M8421BB")

**ID 編碼格式**:
```
Byte 1 (高位): 芯片系列標識
Byte 2 (低位): 芯片版本資訊 (Bit 7-2 為版本碼)
```

**解碼範例**:
```csharp
uint? chipId = 0x8322;  // 假設讀取的 ID
string chipName = DecodeChipId(chipId);  // 返回 "M8322BA"
```

**特殊處理**:
- BackDoor 模式: 顯示完整芯片名稱 (例如: "M8322BA")
- 正常模式: 顯示前 5 個字元 (例如: "M8322")

---

### 4. ReadChipIdentification (靜態方法)

```csharp
public static async Task<bool> ReadChipIdentification(ChipContext context)
```

**功能**: 讀取芯片 ID 並識別芯片型號，更新 ChipContext

**參數**:
- `context`: ChipContext - 芯片上下文 (會被更新)

**UART 命令**:
- `A3{ChipIdRegisterAddress:X4}` (通常是 `A38002`)

**執行流程**:
1. 發送 UART 命令讀取芯片 ID (2 bytes)
2. 解析回應字串並提取 ID 數值
3. 呼叫 `DecodeChipId()` 解碼芯片名稱
4. 更新 `context.ChipId` 和 `context.ChipVersion`
5. 記錄到日誌

**返回值**: `bool` - 成功返回 true，失敗返回 false

**錯誤處理**:
- UART 通訊失敗 → 記錄錯誤並返回 false
- ID 解析失敗 → 記錄錯誤並返回 false

---

### 5. SaveUartPolaritySetting (RelayCommand)

```csharp
[RelayCommand]
private void SaveUartPolaritySetting()
```

**功能**: 儲存 UART 極性設定並停用自動檢測

**UI 觸發**: 使用者在設定介面點擊「儲存極性」按鈕

**執行邏輯**:
1. 讀取當前 UART TX/RX 極性設定
2. 寫入 Windows Registry (`RegistryHelper.Settings`)
3. 設定 `IsPcbaUartPolarityAuto = false` (停用自動檢測)
4. 顯示成功訊息

**Registry 儲存位置**:
- 路徑: `HKEY_CURRENT_USER\Software\GmtTestTool`
- 鍵值: `IsPcbaTxInverted`, `IsPcbaRxInverted`

**使用場景**:
- 使用者確定正確的 UART 極性後儲存，避免每次都自動檢測

---

## 私有方法清單

### 核心燒錄流程方法 (6 個)

#### 1. BurnSelectedBankFromFileAsync

```csharp
private async Task BurnSelectedBankFromFileAsync(int bankIndex)
```

**角色**: 🎯 **主入口方法** - 燒錄流程的最高層控制器

**功能**:
- 循環處理多顆芯片燒錄
- 調用 `HandleBurnProcessAsync()` 執行實際燒錄
- 處理使用者取消操作
- 更新燒錄計數和狀態

**流程**:
```
1. 載入並解析燒錄檔案 (LoadAndProcessBurnFileAsync)
2. 初始化燒錄計數器
3. 進入循環:
   a. 執行燒錄流程 (HandleBurnProcessAsync)
   b. 等待使用者更換芯片 (顯示「請更換芯片」訊息)
   c. 檢查是否取消
   d. 燒錄計數 +1
4. 顯示完成統計
```

**參數**:
- `bankIndex`: int - 要燒錄的 Bank 索引 (0 或 1)

**使用的子方法**:
- `LoadAndProcessBurnFileAsync()`
- `HandleBurnProcessAsync()`

---

#### 2. HandleBurnProcessAsync ⭐

```csharp
private async Task<bool> HandleBurnProcessAsync(ChipContext context, int bankIndex)
```

**角色**: 🔥 **核心燒錄引擎** - 執行完整的 13 步驟燒錄流程

**參數**:
- `context`: ChipContext - 芯片上下文資料
- `bankIndex`: int - Bank 索引

**返回值**: `bool` - 成功返回 true，失敗返回 false

**完整 13 步驟流程**:

| 步驟 | 方法/操作 | 功能說明 | 失敗處理 |
|-----|----------|---------|---------|
| 1 | `PowerControl(true)` | 開啟芯片電源 (EN_PWR) | 返回 false |
| 2 | `TryEnterPgm()` | 進入編程模式 (自動檢測 UART 極性) | 返回 false |
| 3 | `ReadChipIdentification()` | 讀取芯片 ID | 返回 false |
| 4 | `ValidateChipNameMatch()` | 驗證芯片型號是否匹配檔案 | 顯示錯誤，返回 false |
| 5 | `ReadBurnStatusFromBankStatusRegister()` | 讀取燒錄狀態 (0x8E) | 返回 false |
| 6 | `ValidateBurnStatus()` | 驗證燒錄狀態 (檢查是否已燒錄) | 根據設定決定是否繼續 |
| 7 | `VerifyPcbaUartPolarity()` | 驗證 PCBA UART 極性 | 記錄警告，繼續 |
| 8 | `ExtractTrimBytes()` + `MergeTrimBytes()` | 提取並合併 Trim 校正值 | - |
| 9 | `CheckBurnVoltageAsync()` | 檢查燒錄前電壓 (0x8E[7:6]) | 返回 false |
| 10 | `WriteAndVerifyBurnData()` | 批次寫入並驗證暫存器 | 返回 false |
| 11 | `ExecuteOtpBurnCommand()` | 執行 OTP 燒錄命令 | 返回 false |
| 12 | `CheckBurnVoltageAsync()` | 檢查燒錄後電壓 | 返回 false |
| 13 | `ValidateBurnedData()` | 驗證燒錄結果並計算 CRC | 顯示結果 |
| 14 | 更新 GUI | 更新 Bank 狀態和按鈕啟用狀態 | - |

**關鍵設計模式**:
- **Pipeline 模式**: 每個步驟依序執行，前一步失敗則中止
- **Early Return**: 使用 `return false` 立即退出流程
- **日誌追蹤**: 每個步驟都有詳細日誌記錄

**錯誤恢復**:
- 任何步驟失敗都會記錄錯誤日誌
- 顯示本地化錯誤訊息 (MessageBoxHelper)
- 更新 LED 指示燈 (紅燈表示失敗)

---

#### 3. LoadAndProcessBurnFileAsync

```csharp
private async Task<ChipContext?> LoadAndProcessBurnFileAsync()
```

**功能**: 載入、解密、解析燒錄檔案

**返回值**: `ChipContext?` - 成功返回包含檔案資料的 ChipContext，失敗返回 null

**執行流程**:
```
1. 開啟檔案對話框 (支援 .txt, .json, .csv)
2. 呼叫 LoadAndDecryptFile() 讀取並解密檔案
3. 解析檔案內容:
   - 提取暫存器數值 (ExtractRegisterValuesFromFile)
   - 識別芯片型號 (IdentifyChipFromFile)
4. 建立並返回 ChipContext 物件
```

**支援檔案格式**:
- 加密 .txt 檔案 (使用 FileHelper 解密)
- JSON 格式
- CSV 格式

**錯誤處理**:
- 檔案不存在 → 顯示錯誤訊息
- 解密失敗 → 顯示錯誤訊息
- 格式錯誤 → 顯示錯誤訊息

---

#### 4. WriteAndVerifyBurnData

```csharp
private async Task<bool> WriteAndVerifyBurnData(ChipContext context, int bankIndex)
```

**功能**: 批次寫入暫存器並驗證數據正確性

**參數**:
- `context`: ChipContext - 包含要寫入的數值
- `bankIndex`: int - Bank 索引

**UART 命令使用**:
```
A10009{data}       # 批次寫入 0x00-0x08 (9 bytes)
A0{addr}{value}    # 單獨寫入 0x09 (UART 極性)
A10A06{data}       # 批次寫入 0x0A-0x0F (6 bytes)
A30010             # 讀取驗證 (16 bytes)
```

**為什麼 0x09 要單獨寫入?**
⚠️ **關鍵設計**: 暫存器 0x09 控制 UART 極性，寫入時必須同步設定 GPIO 引腳 (TXINV_Pin, RXINV_Pin)，否則通訊會立即失敗。

**驗證邏輯**:
1. 寫入所有暫存器
2. 讀取回所有暫存器
3. 逐一比對 (忽略 Trim 位元)
4. 所有暫存器都匹配才返回 true

**返回值**: `bool` - 驗證成功返回 true，失敗返回 false

---

#### 5. ExecuteOtpBurnCommand

```csharp
private async Task<bool> ExecuteOtpBurnCommand(int bankIndex)
```

**功能**: 執行 OTP (一次性編程) 燒錄命令

**⚠️ 警告**: 此操作不可逆！一旦執行，芯片數據無法修改。

**參數**:
- `bankIndex`: int - Bank 索引 (0 或 1)

**UART 命令序列**:
```
1. A08501         # 啟用燒錄模式 (Write Enable)
2. A4             # 看門狗重置 (防止芯片重置)
3. A8{offset}10   # 執行燒錄 (offset: 0x00 for Bank0, 0x10 for Bank1)
```

**Bank Offset 計算**:
```csharp
int bankOffset = bankIndex * 0x10;  // Bank0: 0x00, Bank1: 0x10
string burnCommand = $"A8{bankOffset:X2}10";
```

**執行邏輯**:
1. 記錄燒錄開始日誌
2. 啟用燒錄模式 (`A08501`)
3. 發送看門狗重置 (`A4`)
4. 執行燒錄命令 (`A8{offset}10`)
5. 延遲 100ms 等待燒錄完成
6. 記錄完成日誌

**返回值**: `bool` - 成功返回 true，失敗返回 false

**時序要求**:
- 燒錄命令發送後需等待至少 100ms
- 期間持續發送看門狗重置防止芯片自動退出 PGM 模式

---

#### 6. ValidateBurnedData

```csharp
private async Task<bool> ValidateBurnedData(ChipContext context, int bankIndex)
```

**功能**: 驗證燒錄後資料正確性並計算 CRC

**參數**:
- `context`: ChipContext - 芯片上下文
- `bankIndex`: int - Bank 索引

**驗證流程**:
```
1. 讀取芯片所有暫存器 (A30010)
2. 逐一比對與預期數值 (忽略 Trim 位元)
3. 計算三重 CRC:
   - RegisterCrc: 芯片實際 CRC
   - FileCrc: 檔案 CRC
   - GuiCrc: GUI 顯示 CRC
4. 比對 CRC 是否一致
5. 顯示驗證結果 (PASS/FAIL)
```

**CRC 計算**:
使用 `IRegisterService.CalculateRegisterCrcAsync()` (依賴注入服務)

**PASS 條件**:
- 所有暫存器數值匹配 (忽略 Trim 位元)
- RegisterCrc == FileCrc == GuiCrc

**FAIL 條件**:
- 任一暫存器數值不匹配
- CRC 不一致

**日誌輸出範例**:
```
[PASS] 燒錄驗證成功 - Bank0
RegisterCrc: 0xA5B3, FileCrc: 0xA5B3, GuiCrc: 0xA5B3
```

**返回值**: `bool` - 驗證通過返回 true，失敗返回 false

---

### 芯片識別與設定方法 (8 個)

#### 7. CheckChip

```csharp
private async Task<bool> CheckChip(ChipContext context, int bankIndex)
```

**功能**: 檢查芯片狀態、讀取燒錄狀態、驗證 UART 極性

**參數**:
- `context`: ChipContext
- `bankIndex`: int

**UART 命令**:
- `A3{ChipIdRegisterAddress:X4}` - 讀取芯片 ID
- `A28E` - 讀取 Bank 狀態
- `A30010` - 讀取所有暫存器

**執行流程**:
1. 讀取芯片 ID 並識別型號
2. 設定芯片屬性 (TrimMask, BankCount)
3. 讀取 Bank 燒錄狀態
4. 驗證 UART 極性設定
5. 記錄芯片資訊到日誌

**返回值**: 成功返回 true

---

#### 8. SetChipProperties

```csharp
private void SetChipProperties(ChipContext context)
```

**功能**: 根據芯片型號設定屬性

**設定項目**:
- `BurnBit`: 燒錄位元索引
- `TrimMask`: Trim 校正值遮罩
- `BankCount`: Bank 數量
- `IsSingleBankChip`: 是否為單 Bank 芯片

**範例**:
```csharp
// M8322BA (雙 Bank 芯片)
context.BankCount = 2;
context.TrimMask = 0x0F;
context.IsSingleBankChip = false;

// M8322A (單 Bank 芯片)
context.BankCount = 1;
context.TrimMask = 0x0F;
context.IsSingleBankChip = true;
```

---

#### 9-14. 芯片配置相關方法

| 方法名稱 | 功能 |
|---------|------|
| `ConfigureTrimMask()` | 設定 Trim 校正值遮罩 (M8322: 0x0F, M8421: 0x07) |
| `ConfigureBankCount()` | 設定 Bank 數量 (1 或 2) |
| `ValidateChipNameMatch()` | 驗證芯片型號與檔案是否匹配 |
| `ConfigureSingleBankChip()` | 設定單 Bank 芯片屬性 |
| `ConfigureDualBankChip()` | 設定雙 Bank 芯片屬性 |
| `IsSingleBankChip()` (靜態) | 判斷是否為單 Bank 芯片 |

---

### Trim 校正值處理方法 (2 個)

#### 15. ExtractTrimBytes

```csharp
private void ExtractTrimBytes(ChipContext context, uint trimMask)
```

**功能**: 從芯片暫存器提取 Trim 校正值

**提取公式**:
```csharp
TrimValue = RegisterValue & TrimMask
```

**範例**:
```
RegisterValue = 0xA7 (1010 0111)
TrimMask      = 0x0F (0000 1111)
TrimValue     = 0x07 (0000 0111)  ← 提取低 4 位元
```

**執行邏輯**:
```csharp
for (int i = 0; i < 16; i++)  // 遍歷 0x00-0x0F
{
    context.TrimValues[i] = context.RegisterValues[i] & trimMask;
}
```

**重要性**: ⚠️ **必須執行** - Trim 值是芯片出廠校正值，丟失會導致性能降低。

---

#### 16. MergeTrimBytes

```csharp
private void MergeTrimBytes(ChipContext context, uint trimMask)
```

**功能**: 將 Trim 值合併到檔案數值

**合併公式**:
```csharp
NewValue = (FileValue & ~TrimMask) | TrimValue
```

**步驟詳解**:
```
步驟 1: 清除檔案數值的 Trim 位元
        FileValue & ~TrimMask

        範例: 0xA5 & 0xF0 = 0xA0 (保留高 4 位元)

步驟 2: 合併芯片 Trim 值
        0xA0 | 0x07 = 0xA7 (填入低 4 位元)

結果: NewValue = 0xA7
```

**完整範例**:
```csharp
// 輸入
FileValue = 0xA5 (1010 0101)  ← 來自燒錄檔案
TrimValue = 0x07 (0000 0111)  ← 來自芯片 (ExtractTrimBytes)
TrimMask  = 0x0F (0000 1111)

// 計算
Step1: FileValue & ~TrimMask = 0xA5 & 0xF0 = 0xA0 (1010 0000)
Step2: 0xA0 | 0x07 = 0xA7 (1010 0111)

// 輸出
NewValue = 0xA7  ← 保留檔案高 4 位元 + 芯片低 4 位元
```

**執行邏輯**:
```csharp
for (int i = 0; i < 16; i++)
{
    uint fileValue = context.FileValues[i];
    uint trimValue = context.TrimValues[i];
    context.FileValues[i] = (fileValue & ~trimMask) | trimValue;
}
```

---

### Bank 管理方法 (8 個)

#### 17. ReadBurnStatusFromBankStatusRegister

```csharp
private async Task<bool> ReadBurnStatusFromBankStatusRegister(ChipContext context)
```

**功能**: 從暫存器 0x8E 讀取燒錄狀態

**UART 命令**: `A28E`

**暫存器 0x8E 位元定義**:
```
Bit 7-6: 燒錄電壓狀態 (必須為 0x00)
Bit 5:   Bank1 燒錄狀態 (1=已燒錄, 0=未燒錄)
Bit 4:   Bank0 燒錄狀態 (1=已燒錄, 0=未燒錄)
Bit 3-0: 保留
```

**解析邏輯**:
```csharp
uint statusValue = /* 從 UART 讀取 */;
bool bank0Burned = ((statusValue >> 4) & 1) == 1;  // Bit 4
bool bank1Burned = ((statusValue >> 5) & 1) == 1;  // Bit 5

context.IsBankBurned[0] = bank0Burned;
context.IsBankBurned[1] = bank1Burned;
```

**範例**:
```
暫存器值: 0x30 (0011 0000)
  → Bit 5 = 1 → Bank1 已燒錄
  → Bit 4 = 1 → Bank0 已燒錄
```

---

#### 18. ReadBurnStatusFromBankRegisters

```csharp
private async Task<bool> ReadBurnStatusFromBankRegisters(ChipContext context)
```

**功能**: 從 Bank 暫存器讀取燒錄狀態 (舊芯片使用)

**適用芯片**: 不支援 0x8E 暫存器的舊版芯片

**執行流程**:
1. 切換到 Bank0，讀取暫存器
2. 檢查所有值是否為 0xFF (未燒錄標誌)
3. 切換到 Bank1 (雙 Bank 芯片)，重複步驟 2
4. 更新 `context.IsBankBurned[]`

**判斷邏輯**:
```csharp
// 所有暫存器都是 0xFF → 未燒錄
bool isBurned = !context.RegisterValues.All(v => v == 0xFF);
```

---

#### 19-24. Bank 相關方法

| 方法名稱 | 功能 | UART 命令 |
|---------|------|----------|
| `ValidateBurnStatus()` | 驗證燒錄狀態並更新 UI 旗標 | 無 |
| `SwitchBankAsync()` | 切換 Bank (雙 Bank 芯片) | `A08A01`, `A08E0{bankIndex+1}A6` |
| `ReadBankRegistersAsync()` | 讀取指定 Bank 的暫存器 | (呼叫 SwitchBankAsync + ReadRegisters) |
| `UpdateGuiFromBankRegisters()` | 將 Bank 暫存器值更新到 GUI | 無 |
| `ReadBankStatusRegisterAsync()` | 讀取 Bank 狀態暫存器 (0x8E) | `A28E` |
| `ReadRegisters()` | 讀取芯片所有暫存器 (0x00-0x0F) | `A30010` |

**SwitchBankAsync 詳解**:

```csharp
private async Task SwitchBankAsync(int bankIndex)
{
    // 步驟 1: 關閉自動重載
    await UartViewModel.UartQueryWithSemaphoreAsync("A08A01");

    // 步驟 2: 選擇 Bank + 重載
    string command = $"A08E0{bankIndex + 1}A6";  // Bank0: 01, Bank1: 02
    await UartViewModel.UartQueryWithSemaphoreAsync(command);
}
```

**為什麼需要兩個命令?**
1. `A08A01`: 關閉自動重載，避免 Bank 切換時自動載入舊資料
2. `A08E0{n}A6`: 選擇 Bank 並手動觸發重載

---

### UART 通訊與極性方法 (7 個)

#### 25. TryEnterPgm ⭐

```csharp
private async Task<bool> TryEnterPgm(ChipContext context)
```

**功能**: 嘗試進入編程模式，支援 4 種 UART 極性自動檢測

**為什麼需要自動檢測?**
不同 PCBA 板設計可能導致 TX/RX 極性反轉，必須嘗試所有組合找到正確配置。

**4 種極性組合**:

| 組合 | TX 極性 | RX 極性 | 說明 |
|-----|---------|---------|------|
| 1 | false | false | 正常極性 (最常見) |
| 2 | true | true | 全反向極性 |
| 3 | true | false | 僅 TX 反向 |
| 4 | false | true | 僅 RX 反向 |

**自動檢測流程**:
```
FOR EACH 極性組合 IN [1, 2, 3, 4]:
    1. 設定 GPIO 引腳 (TXINV_Pin, RXINV_Pin)
    2. 發送 PGM 脈衝 (GPIO: PGM 引腳)
    3. 等待 100ms
    4. 發送看門狗命令 (A4)
    5. 檢查回應:
       - 成功 → 記錄極性並返回 true
       - 失敗 → 嘗試下一組合

IF 所有組合都失敗:
    顯示錯誤訊息
    返回 false
```

**PGM 脈衝序列**:
```csharp
private async Task SendPgmPulseAsync()
{
    await GpioViewModel.PGM_Pin.WriteAsync(true);   // PGM 引腳拉高
    await Task.Delay(10);                            // 等待 10ms
    await GpioViewModel.PGM_Pin.WriteAsync(false);  // PGM 引腳拉低
}
```

**成功標準**:
- 看門狗命令 (`A4`) 收到正確回應
- 配置命令 (`A084FFA4`) 執行成功

**Registry 儲存**:
成功後自動儲存極性設定到 Windows Registry (如果啟用自動儲存)。

---

#### 26. VerifyPcbaUartPolarity

```csharp
private async Task<bool> VerifyPcbaUartPolarity()
```

**功能**: 驗證 PCBA UART 極性設定是否正確

**驗證邏輯**:
```
讀取芯片暫存器 0x09 (UART 極性設定)
提取 TX/RX 極性位元:
  - Bit X: TX 極性 (0=正常, 1=反轉)
  - Bit Y: RX 極性 (0=正常, 1=反轉)

比對 PCBA 設定 (從 Registry 或 McuSetting):
  - PCBA TX 極性 XOR 芯片 TX 極性 = 0 → 正確
  - PCBA RX 極性 XOR 芯片 RX 極性 = 0 → 正確

IF 極性不匹配:
    記錄警告日誌
    (仍可繼續燒錄，因為已在 TryEnterPgm 中找到正確極性)
```

**為什麼使用 XOR?**
```
情境 1: PCBA 正常, 芯片正常
  → 0 XOR 0 = 0 ✓

情境 2: PCBA 反轉, 芯片反轉 (互相抵消)
  → 1 XOR 1 = 0 ✓

情境 3: PCBA 正常, 芯片反轉 (不匹配)
  → 0 XOR 1 = 1 ✗
```

---

#### 27. WriteUartPolarityRegister

```csharp
private async Task WriteUartPolarityRegister(byte regAddress, byte regValue)
```

**功能**: 寫入 UART 極性暫存器 (0x09) 並同步設定 GPIO 引腳

**參數**:
- `regAddress`: byte - 暫存器地址 (通常是 0x09)
- `regValue`: byte - 寫入值 (包含 TX/RX 極性位元)

**⚠️ 關鍵設計**: 必須同時執行 UART 寫入和 GPIO 設定，否則通訊會中斷。

**執行流程**:
```
1. 從 regValue 提取 TX/RX 極性位元
2. 構建組合命令:
   UART:setb:{length}
   A0{regAddress:X2}{regValue:X2}
   GPIO:set:{TXINV_Pin.Port}:{TXINV_Pin.Pin}:{txBit}
   GPIO:set:{RXINV_Pin.Port}:{RXINV_Pin.Pin}:{rxBit}
3. 一次性發送組合命令 (原子操作)
```

**組合命令範例**:
```
UART:setb:3
A00905
GPIO:set:C:10:1
GPIO:set:C:11:0
```

**為什麼不能分開發送?**
如果先發送 `A00905` 改變極性，但還沒更新 GPIO，下一個命令就無法正確接收。

---

#### 28-31. UART 相關方法

| 方法名稱 | 功能 | UART 命令 |
|---------|------|----------|
| `ReadBankStatusRegisterAsync()` | 讀取 Bank 狀態暫存器 (0x8E) | `A28E` |
| `ReadRegisters()` | 讀取芯片所有暫存器 (0x00-0x0F) | `A30010` |
| `BurnByte()` | 燒錄單一 Byte (測試用) | `A08501`, `A7{addr:X2}`, `A08500` |
| `CheckBurnVoltageAsync()` | 檢查燒錄電壓 (0x8E[7:6]) | `A28E` |

**CheckBurnVoltageAsync 詳解**:

```csharp
private async Task<bool> CheckBurnVoltageAsync(string stage)
{
    // 讀取 0x8E 暫存器
    string response = await UartViewModel.UartQueryWithSemaphoreAsync("A28E");

    // 提取 Bit 7-6 (燒錄電壓狀態)
    uint voltageStatus = (statusValue & BurnVoltageMask) >> 6;

    // 檢查是否為預期狀態 (0x00)
    if (voltageStatus != ExpectedBurnVoltageStatus)
    {
        LogHelper.Error($"燒錄電壓異常 ({stage}): 0x{voltageStatus:X2}");
        return false;
    }

    return true;
}
```

**電壓狀態對照表**:
| 狀態值 | 說明 |
|-------|------|
| 0x00 | 正常 (預期值) |
| 0x01 | 電壓過低 |
| 0x02 | 電壓過高 |
| 0x03 | 電壓異常 |

---

### 檔案處理方法 (6 個)

#### 32-37. 檔案相關方法

| 方法名稱 | 功能 |
|---------|------|
| `LoadAndDecryptFile()` | 開啟檔案對話框並解密檔案 |
| `ExtractRegisterValuesFromFile()` | 從檔案提取暫存器數值 |
| `IdentifyChipFromFile()` | 從檔案識別芯片型號 |
| `NormalizeFileChipName()` | 正規化芯片名稱 (M8322BC → M8322BB) |
| `NormalizeChipName()` | 正規化芯片名稱 (通用) |
| `GetDisplayChipName()` | 取得顯示用芯片名稱 (BackDoor 模式顯示完整名稱) |

**NormalizeFileChipName 特殊邏輯**:
```csharp
// M8322BC 在檔案中可能出現，但實際芯片型號是 M8322BB
if (chipName.Equals("m8322bc", StringComparison.OrdinalIgnoreCase))
{
    return "m8322bb";
}
```

**GetDisplayChipName 邏輯**:
```csharp
public static string GetDisplayChipName(string? chipName)
{
    if (string.IsNullOrEmpty(chipName))
        return string.Empty;

    // BackDoor 模式顯示完整名稱
    if (StaticProperty.IsBackDoorMode)
        return chipName;

    // 正常模式只顯示前 5 個字元
    return chipName.Length > ChipNameDisplayLength
        ? chipName.Substring(0, ChipNameDisplayLength)
        : chipName;
}
```

**範例**:
- BackDoor 模式: "M8322BA" → "M8322BA"
- 正常模式: "M8322BA" → "M8322"

---

### 驗證與輔助方法 (7 個)

#### 38. CompareValues

```csharp
private async Task<(bool isMatch, ushort registerCrc, ushort fileCrc, ushort guiCrc)>
    CompareValues(uint[] chipValues, uint[] fileValues)
```

**功能**: 比對兩組暫存器值並計算三重 CRC

**參數**:
- `chipValues`: uint[] - 芯片讀取的值
- `fileValues`: uint[] - 檔案或 GUI 的值

**返回值**: Tuple 包含:
- `isMatch`: bool - 是否所有值都匹配
- `registerCrc`: ushort - 芯片 CRC16
- `fileCrc`: ushort - 檔案 CRC16
- `guiCrc`: ushort - GUI CRC16

**執行流程**:
```
1. 逐一比對 16 個暫存器值:
   - 忽略 Trim 位元 (使用 TrimMask)
   - 記錄不匹配的暫存器

2. 計算三重 CRC (使用 IRegisterService):
   - RegisterCrc: 芯片實際 CRC
   - FileCrc: 檔案 CRC
   - GuiCrc: GUI 顯示 CRC

3. 返回比對結果和 CRC 值
```

**比對邏輯 (忽略 Trim 位元)**:
```csharp
uint mask = ~StaticProperty.TrimMask;  // 反轉 TrimMask
uint chipMasked = chipValues[i] & mask;
uint fileMasked = fileValues[i] & mask;

if (chipMasked != fileMasked)
{
    isMatch = false;
    LogHelper.Warning($"暫存器 0x{i:X2} 不匹配: Chip=0x{chipValues[i]:X2}, File=0x{fileValues[i]:X2}");
}
```

**為什麼忽略 Trim 位元?**
Trim 值是出廠校正值，每顆芯片不同，比對時應只檢查使用者設定的位元。

---

#### 39-44. 輔助方法

| 方法名稱 | 功能 | 返回值 |
|---------|------|--------|
| `GetChipFamily()` (靜態) | 取得芯片家族 (M8322/M8421) | string ("m83"/"m84") |
| `DumpTrimMask()` (靜態) | 輸出 Trim Mask 資訊到日誌 (BackDoor 模式) | void |
| `IsSingleBankChip()` (靜態) | 判斷是否為單 Bank 芯片 | bool |
| `ConfigureSingleBankChip()` | 設定單 Bank 芯片屬性 | void |
| `ConfigureDualBankChip()` | 設定雙 Bank 芯片屬性 | void |
| `TryParseBankIndex()` | 解析 Bank 索引並驗證範圍 | bool |

**GetChipFamily 邏輯**:
```csharp
public static string GetChipFamily(string? chipName)
{
    if (string.IsNullOrEmpty(chipName))
        return string.Empty;

    string lowerChipName = chipName.ToLower();

    if (lowerChipName.StartsWith(ChipFamily_M8322))  // "m83"
        return ChipFamily_M8322;

    if (lowerChipName.StartsWith(ChipFamily_M8421))  // "m84"
        return ChipFamily_M8421;

    return string.Empty;
}
```

**DumpTrimMask 範例輸出** (BackDoor 模式):
```
[DEBUG] Trim Mask 資訊:
  - TrimMask: 0x0F (0000 1111)
  - 保護位元: Bit 3-0
  - 芯片家族: M8322
```

---

## 關鍵業務邏輯流程

### 1. 完整燒錄流程圖 (13 步驟)

```mermaid
graph TD
    A[開始燒錄] --> B[載入燒錄檔案]
    B --> C[開啟芯片電源]
    C --> D[進入編程模式 - 自動檢測極性]
    D --> E{進入成功?}
    E -->|否| Z[顯示錯誤並退出]
    E -->|是| F[讀取芯片 ID]
    F --> G{型號匹配?}
    G -->|否| Z
    G -->|是| H[讀取燒錄狀態]
    H --> I{已燒錄?}
    I -->|是| J{允許覆寫?}
    J -->|否| Z
    J -->|是| K[驗證 UART 極性]
    I -->|否| K
    K --> L[提取 Trim 校正值]
    L --> M[合併 Trim 到檔案數值]
    M --> N[檢查燒錄前電壓]
    N --> O{電壓正常?}
    O -->|否| Z
    O -->|是| P[批次寫入暫存器]
    P --> Q{寫入驗證通過?}
    Q -->|否| Z
    Q -->|是| R[執行 OTP 燒錄命令]
    R --> S[檢查燒錄後電壓]
    S --> T{電壓正常?}
    T -->|否| Z
    T -->|是| U[驗證燒錄結果]
    U --> V{CRC 匹配?}
    V -->|是| W[顯示成功 - 綠燈]
    V -->|否| X[顯示失敗 - 紅燈]
    W --> Y[更新 Bank 狀態]
    X --> Y
    Y --> AA[退出 PGM 並初始化 PWM]
    AA --> AB[結束]
    Z --> AA
```

---

### 2. UART 極性自動檢測流程

```
┌─────────────────────────────────────────┐
│  開始進入 PGM 模式 (TryEnterPgm)         │
└────────────────┬────────────────────────┘
                 ▼
    ┌────────────────────────────┐
    │ 檢查是否啟用自動檢測?      │
    │ (IsPcbaUartPolarityAuto)   │
    └─────┬──────────────────┬───┘
          │ 是               │ 否
          ▼                  ▼
    ┌─────────────┐    ┌──────────────┐
    │ 嘗試 4 種    │    │ 使用儲存的   │
    │ 極性組合     │    │ Registry 設定│
    └──────┬──────┘    └──────┬───────┘
           │                   │
           ▼                   ▼
    ┌──────────────────────────────────┐
    │ FOR EACH 極性 IN [1,2,3,4]:      │
    │   1. 設定 GPIO (TXINV, RXINV)    │
    │   2. 發送 PGM 脈衝               │
    │   3. 等待 100ms                  │
    │   4. 發送看門狗命令 (A4)         │
    │   5. 檢查回應                    │
    │      ├─ 成功 → 記錄極性並返回    │
    │      └─ 失敗 → 下一組合          │
    └──────────────┬───────────────────┘
                   ▼
            ┌──────────────┐
            │ 所有組合成功?│
            └───┬──────┬───┘
                │ 是   │ 否
                ▼      ▼
           ┌────┴─┐ ┌─────────┐
           │成功  │ │顯示錯誤 │
           │返回  │ │返回false│
           └──────┘ └─────────┘
```

**4 種極性組合詳解**:

| 組合 | TXINV_Pin | RXINV_Pin | 適用場景 |
|-----|-----------|-----------|---------|
| 1 | LOW (0) | LOW (0) | 標準 PCBA 設計 (最常見) |
| 2 | HIGH (1) | HIGH (1) | TX/RX 都經過反相器 |
| 3 | HIGH (1) | LOW (0) | 僅 TX 經過反相器 |
| 4 | LOW (0) | HIGH (1) | 僅 RX 經過反相器 |

---

### 3. Trim 校正值處理流程圖

```
┌───────────────────────────────────────────────┐
│  Trim 校正值處理流程                          │
└─────────────────┬─────────────────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 1: 讀取芯片暫存器 (0x00-0x0F)│
    │   UART: A30010                   │
    └─────────────┬───────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 2: 提取 Trim 值             │
    │   ExtractTrimBytes()             │
    │                                  │
    │   FOR i = 0 TO 15:               │
    │     TrimValue[i] =               │
    │       RegisterValue[i] & TrimMask│
    │                                  │
    │   範例:                          │
    │     Reg[0] = 0xA7 (1010 0111)    │
    │     TrimMask = 0x0F (0000 1111)  │
    │     Trim[0] = 0x07 (0000 0111)   │
    └─────────────┬───────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 3: 載入檔案數值             │
    │   從燒錄檔案讀取 16 bytes        │
    └─────────────┬───────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 4: 合併 Trim 值             │
    │   MergeTrimBytes()               │
    │                                  │
    │   FOR i = 0 TO 15:               │
    │     NewValue[i] =                │
    │       (FileValue[i] & ~TrimMask) │
    │       | TrimValue[i]             │
    │                                  │
    │   範例:                          │
    │     File[0] = 0xA5 (1010 0101)   │
    │     Trim[0] = 0x07 (0000 0111)   │
    │     TrimMask = 0x0F              │
    │                                  │
    │     Step1: 0xA5 & 0xF0 = 0xA0    │
    │     Step2: 0xA0 | 0x07 = 0xA7    │
    │     New[0] = 0xA7 (1010 0111)    │
    └─────────────┬───────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 5: 寫入合併後數值           │
    │   UART: A10009{data}  (0x00-0x08)│
    │   UART: A0{addr}{value} (0x09)   │
    │   UART: A10A06{data}  (0x0A-0x0F)│
    └─────────────┬───────────────────┘
                  ▼
    ┌─────────────────────────────────┐
    │ 步驟 6: 執行 OTP 燒錄            │
    │   UART: A8{bankOffset}10         │
    └─────────────┬───────────────────┘
                  ▼
            ┌──────────┐
            │ 完成     │
            └──────────┘
```

**為什麼需要 Trim 處理?**

```
問題: 芯片出廠時已燒錄校正值 (Trim)，用於補償製程偏差
      如果直接燒錄檔案數值，會覆蓋這些校正值，導致性能下降

解決方案:
  1. 從芯片提取 Trim 值 (ExtractTrimBytes)
  2. 從檔案讀取使用者設定
  3. 合併: 保留 Trim 位元 + 使用檔案其他位元 (MergeTrimBytes)
  4. 燒錄合併後數值

結果: 既應用了使用者設定，又保留了芯片校正值
```

---

### 4. Bank 切換流程

```
┌──────────────────────────────────────┐
│  Bank 切換流程 (SwitchBankAsync)     │
└────────────────┬─────────────────────┘
                 ▼
    ┌─────────────────────────────┐
    │ 檢查芯片是否支援雙 Bank?     │
    └──────┬──────────────────┬───┘
           │ 是               │ 否
           ▼                  ▼
    ┌──────────────┐    ┌─────────────┐
    │ 繼續流程     │    │ 跳過 (單Bank)│
    └──────┬───────┘    └─────────────┘
           ▼
    ┌──────────────────────────────┐
    │ 步驟 1: 關閉自動重載          │
    │   UART: A08A01                │
    │   (防止 Bank 切換時自動載入)  │
    └──────┬───────────────────────┘
           ▼
    ┌──────────────────────────────┐
    │ 步驟 2: 選擇 Bank + 重載      │
    │   UART: A08E0{bankIndex+1}A6  │
    │                               │
    │   Bank0 → A08E01A6            │
    │   Bank1 → A08E02A6            │
    │                               │
    │   說明:                       │
    │   - A08E0{n}: 寫入 0x8E 選擇  │
    │     Bank (01=Bank0, 02=Bank1) │
    │   - A6: 重載 Bank 資料到工作區│
    └──────┬───────────────────────┘
           ▼
    ┌──────────────────────────────┐
    │ 步驟 3: 等待重載完成          │
    │   Delay: 50ms                 │
    └──────┬───────────────────────┘
           ▼
    ┌──────────────────────────────┐
    │ 步驟 4: 讀取 Bank 暫存器      │
    │   UART: A30010                │
    │   (讀取 0x00-0x0F)            │
    └──────┬───────────────────────┘
           ▼
      ┌─────────┐
      │ 完成    │
      └─────────┘
```

**為什麼需要兩個命令?**

```
問題: 芯片有自動重載機制，在某些條件下會自動載入 Bank 資料
      如果不關閉自動重載，切換 Bank 時可能載入錯誤的資料

解決方案:
  命令 1 (A08A01): 關閉自動重載
    → 確保 Bank 切換過程可控

  命令 2 (A08E0{n}A6): 選擇 Bank + 手動重載
    → 明確指定要載入哪個 Bank
    → A6 觸發手動重載，將 OTP 資料載入工作暫存器
```

---

## 常數定義區

### 芯片系列識別常數 (4 個)

```csharp
// 芯片家族識別符串
private const string ChipFamily_M8322 = "m83";    // M8322 系列
private const string ChipFamily_M8421 = "m84";    // M8421 系列

// 芯片名稱轉換
private const string ChipName_M8322BC = "m8322bc";  // 檔案可能出現的名稱
private const string ChipName_M8322BB = "m8322bb";  // 實際芯片型號 (BC → BB)
```

**用途**:
- `GetChipFamily()`: 識別芯片屬於哪個系列
- `NormalizeFileChipName()`: 轉換檔案中的芯片名稱

---

### 暫存器地址與遮罩常數 (6 個)

```csharp
// Bank 相關暫存器
private const byte BankRegisterAddress = 0x8E;           // Bank 狀態暫存器地址
private const uint BurnVoltageMask = 0xC0;               // 燒錄電壓遮罩 (Bit 7-6)
private const uint ExpectedBurnVoltageStatus = 0x00;     // 預期電壓狀態 (正常)

// 芯片 ID 相關
private const uint ChipIdVersionMask = 0xFC;             // 芯片 ID 版本遮罩 (Bit 7-2)
private const ushort ChipIdRegisterAddress = 0x8002;     // 芯片 ID 暫存器地址

// Bank 狀態位元
private const int BankStatusBitIndex = 4;                // Bank 狀態位索引 (Bit 4)
```

**使用範例**:

```csharp
// 讀取 Bank 狀態
string response = await UartViewModel.UartQueryWithSemaphoreAsync($"A2{BankRegisterAddress:X2}");
uint statusValue = ParseUartResponse(response);

// 提取燒錄電壓狀態 (Bit 7-6)
uint voltageStatus = (statusValue & BurnVoltageMask) >> 6;

// 檢查是否正常
if (voltageStatus != ExpectedBurnVoltageStatus)
{
    LogHelper.Error($"燒錄電壓異常: 0x{voltageStatus:X2}");
}

// 提取 Bank0 燒錄狀態 (Bit 4)
bool bank0Burned = ((statusValue >> BankStatusBitIndex) & 1) == 1;

// 提取 Bank1 燒錄狀態 (Bit 5)
bool bank1Burned = ((statusValue >> (BankStatusBitIndex + 1)) & 1) == 1;
```

---

### 位操作與計算常數 (3 個)

```csharp
// 芯片 ID 解碼
private const int ChipIdByteShift = 24;      // 第一字節左移量 (Byte 1 << 24)
private const int ChipVersionShift = 16;     // 版本左移量 (Version << 16)

// 暫存器讀取
private const int RegisterReadCount = 16;    // 暫存器數量 (0x00-0x0F)
```

**ChipIdByteShift 和 ChipVersionShift 用途**:

```csharp
// 芯片 ID 編碼格式 (4 bytes):
//   Byte 0: 系列標識高位
//   Byte 1: 系列標識低位
//   Byte 2: 版本碼
//   Byte 3: 保留

// 解碼範例:
uint chipIdRaw = 0x83220000;  // 從 UART 讀取

// 提取系列標識 (Byte 1)
byte chipFamily = (byte)((chipIdRaw >> ChipIdByteShift) & 0xFF);  // 0x83

// 提取版本碼 (Byte 2)
byte chipVersion = (byte)((chipIdRaw >> ChipVersionShift) & ChipIdVersionMask);  // 0x22

// 組合成芯片 ID
uint chipId = (chipFamily << 8) | chipVersion;  // 0x8322
```

---

### 命令字符串常數 (2 個)

```csharp
// UART 看門狗命令
private const string WatchdogResetCommand = "A4";          // 看門狗重置
private const string WatchdogConfigCommand = "A084FFA4";   // 看門狗配置
```

**使用場景**:

```csharp
// 進入 PGM 模式後，持續發送看門狗重置防止芯片自動退出
await UartViewModel.UartQueryWithSemaphoreAsync(WatchdogResetCommand);

// 配置看門狗定時器
await UartViewModel.UartQueryWithSemaphoreAsync(WatchdogConfigCommand);
```

**為什麼需要看門狗?**
- 芯片在 PGM 模式下如果長時間沒有通訊會自動重置
- 燒錄過程中需要持續發送看門狗命令保持連接
- `A084FFA4` 配置看門狗為最大超時時間 (0xFF)

---

### 顯示控制常數 (1 個)

```csharp
// 芯片名稱顯示長度
private const int ChipNameDisplayLength = 5;  // 正常模式只顯示前 5 字元
```

**用途**:

```csharp
public static string GetDisplayChipName(string? chipName)
{
    if (StaticProperty.IsBackDoorMode)
        return chipName;  // BackDoor 模式: "M8322BA"

    return chipName.Substring(0, ChipNameDisplayLength);  // 正常模式: "M8322"
}
```

**為什麼需要截斷?**
- BackDoor 模式: 工程師需要完整型號 (例如: M8322BA, M8421BB)
- 正常模式: 一般使用者只需要知道系列 (例如: M8322, M8421)

---

## 依賴關係分析

### 直接依賴類別

```
MxxxxViewModel.ChipOperation.cs
    │
    ├─ ChipContext (核心資料結構)
    │    └─ 儲存整個燒錄流程的狀態
    │
    ├─ UartViewModel (UART 通訊)
    │    ├─ UartQueryWithSemaphoreAsync() - 發送 UART 命令
    │    └─ 管理 TX/RX 極性設定
    │
    ├─ GpioViewModel (GPIO 控制)
    │    ├─ EN_PWR_Pin - 芯片電源控制
    │    ├─ PGM_Pin - 編程模式控制
    │    ├─ RST_Pin - 芯片重置
    │    ├─ TXINV_Pin - TX 極性控制
    │    ├─ RXINV_Pin - RX 極性控制
    │    ├─ LEDG_Pin / LEDR_Pin - LED 指示燈
    │    └─ 其他 GPIO 引腳
    │
    ├─ PwmViewModel (PWM 控制)
    │    └─ InitPwmAsync() - 初始化 PWM 為 0% duty
    │
    ├─ IRegisterService (DI 注入服務)
    │    └─ CalculateRegisterCrcAsync() - CRC16 計算
    │
    ├─ MCU (HID 通訊)
    │    └─ WriteCommandAsync() - 發送 USB HID 命令
    │
    ├─ StaticProperty (全域狀態)
    │    ├─ IsBackDoorMode - BackDoor 模式旗標
    │    ├─ TrimMask - Trim 校正值遮罩
    │    ├─ IsPcbaTxInverted - PCBA TX 極性
    │    ├─ IsPcbaRxInverted - PCBA RX 極性
    │    └─ 其他全域屬性
    │
    ├─ LogHelper (日誌系統)
    │    ├─ Information() - 資訊日誌
    │    ├─ Warning() - 警告日誌
    │    └─ Error() - 錯誤日誌
    │
    ├─ MessageBoxHelper (訊息框)
    │    ├─ ShowCustomMessageBox() - 顯示訊息框
    │    └─ GetLocalizedString() - 取得多國語言字串
    │
    ├─ MxxxxConfiguration (McuSetting)
    │    ├─ IsPcbaUartPolarityAuto - 自動檢測旗標
    │    ├─ IsPcbaTxInverted - PCBA TX 極性設定
    │    └─ IsPcbaRxInverted - PCBA RX 極性設定
    │
    └─ MxxxxPgmParameterModel (PgmParam)
         └─ IsLegacyMode - Legacy 模式設定
```

---

### 依賴關係圖

```mermaid
graph TB
    subgraph "ChipOperation.cs"
        CO[MxxxxViewModel.ChipOperation]
    end

    subgraph "核心資料"
        CC[ChipContext]
    end

    subgraph "通訊層"
        UART[UartViewModel]
        GPIO[GpioViewModel]
        PWM[PwmViewModel]
        MCU[MCU - HID]
    end

    subgraph "服務層"
        RS[IRegisterService]
        LH[LogHelper]
        MH[MessageBoxHelper]
    end

    subgraph "全域狀態"
        SP[StaticProperty]
        MC[MxxxConfiguration]
        PP[PgmParam]
    end

    CO -->|使用| CC
    CO -->|UART 通訊| UART
    CO -->|GPIO 控制| GPIO
    CO -->|PWM 控制| PWM
    CO -->|HID 命令| MCU
    CO -->|CRC 計算| RS
    CO -->|日誌| LH
    CO -->|訊息框| MH
    CO -->|全域狀態| SP
    CO -->|MCU 設定| MC
    CO -->|編程參數| PP

    UART -->|底層通訊| MCU
    GPIO -->|底層通訊| MCU
    PWM -->|底層通訊| MCU
```

---

### 方法調用關係 (主要流程)

```
BurnSelectedBankFromFileAsync()  (主入口)
    │
    ├─ LoadAndProcessBurnFileAsync()
    │    ├─ LoadAndDecryptFile()
    │    │    └─ FileHelper.DecryptFile()
    │    ├─ ExtractRegisterValuesFromFile()
    │    └─ IdentifyChipFromFile()
    │
    └─ HandleBurnProcessAsync()  (核心流程)
         │
         ├─ PowerControl(true)
         │    └─ GpioViewModel.EN_PWR_Pin.WriteAsync(true)
         │
         ├─ TryEnterPgm()
         │    ├─ GpioViewModel.TXINV_Pin.WriteAsync()
         │    ├─ GpioViewModel.RXINV_Pin.WriteAsync()
         │    ├─ SendPgmPulseAsync()
         │    │    └─ GpioViewModel.PGM_Pin.WriteAsync()
         │    └─ UartViewModel.UartQueryWithSemaphoreAsync("A4")
         │
         ├─ ReadChipIdentification()
         │    ├─ UartViewModel.UartQueryWithSemaphoreAsync("A38002")
         │    └─ DecodeChipId()
         │
         ├─ ValidateChipNameMatch()
         │    └─ MessageBoxHelper.ShowCustomMessageBox()
         │
         ├─ ReadBurnStatusFromBankStatusRegister()
         │    └─ UartViewModel.UartQueryWithSemaphoreAsync("A28E")
         │
         ├─ ValidateBurnStatus()
         │
         ├─ VerifyPcbaUartPolarity()
         │    └─ LogHelper.Warning()
         │
         ├─ ExtractTrimBytes()
         │
         ├─ MergeTrimBytes()
         │
         ├─ CheckBurnVoltageAsync("燒錄前")
         │    └─ UartViewModel.UartQueryWithSemaphoreAsync("A28E")
         │
         ├─ WriteAndVerifyBurnData()
         │    ├─ UartViewModel.UartQueryWithSemaphoreAsync("A10009...")
         │    ├─ WriteUartPolarityRegister()
         │    │    └─ MCU.WriteCommandAsync()
         │    ├─ UartViewModel.UartQueryWithSemaphoreAsync("A10A06...")
         │    └─ UartViewModel.UartQueryWithSemaphoreAsync("A30010")
         │
         ├─ ExecuteOtpBurnCommand()
         │    ├─ UartViewModel.UartQueryWithSemaphoreAsync("A08501")
         │    ├─ UartViewModel.UartQueryWithSemaphoreAsync("A4")
         │    └─ UartViewModel.UartQueryWithSemaphoreAsync("A8{offset}10")
         │
         ├─ CheckBurnVoltageAsync("燒錄後")
         │
         └─ ValidateBurnedData()
              ├─ UartViewModel.UartQueryWithSemaphoreAsync("A30010")
              ├─ CompareValues()
              │    └─ IRegisterService.CalculateRegisterCrcAsync()
              └─ LogHelper.Information()
```

---

## 重要技術細節

### 1. 為什麼暫存器 0x09 要單獨處理?

**問題背景**:
暫存器 0x09 控制 UART TX/RX 極性，如果直接批次寫入可能導致通訊中斷。

**技術原因**:

```
情境 1: 批次寫入 (錯誤做法)
  1. 發送 A10009{...} 批次寫入 0x00-0x09
  2. 芯片收到命令，開始寫入暫存器
  3. 寫入到 0x09 時，UART 極性改變
  4. 後續命令因極性不匹配而失敗 ✗

情境 2: 單獨寫入 + GPIO 同步 (正確做法)
  1. 批次寫入 0x00-0x08 (不含 0x09)
  2. 構建組合命令:
     UART:setb:3
     A00905              ← 寫入 0x09
     GPIO:set:C:10:1     ← 同步設定 TXINV_Pin
     GPIO:set:C:11:0     ← 同步設定 RXINV_Pin
  3. 一次性發送組合命令 (原子操作)
  4. 芯片和 MCU 的極性同步更新 ✓
  5. 批次寫入 0x0A-0x0F (極性已匹配)
```

**程式碼實作**:

```csharp
// 步驟 1: 批次寫入 0x00-0x08 (9 bytes)
string data0008 = string.Join("", context.FileValues.Take(9).Select(v => $"{v:X2}"));
await UartViewModel.UartQueryWithSemaphoreAsync($"A10009{data0008}");

// 步驟 2: 單獨寫入 0x09 並同步 GPIO
byte regValue = (byte)context.FileValues[9];
await WriteUartPolarityRegister(0x09, regValue);

// 步驟 3: 批次寫入 0x0A-0x0F (6 bytes)
string data0A0F = string.Join("", context.FileValues.Skip(10).Take(6).Select(v => $"{v:X2}"));
await UartViewModel.UartQueryWithSemaphoreAsync($"A10A06{data0A0F}");
```

---

### 2. Trim Mask 的位元運算詳解

**Trim Mask 定義**:
- M8322: `0x0F` (0000 1111) - 保護低 4 位元 (Bit 3-0)
- M8421: `0x07` (0000 0111) - 保護低 3 位元 (Bit 2-0)

**提取 Trim 值 (ExtractTrimBytes)**:

```csharp
// 範例: M8322 (TrimMask = 0x0F)
uint registerValue = 0xA7;  // 1010 0111

// 提取 Trim 值 (低 4 位元)
uint trimValue = registerValue & 0x0F;  // 0000 0111 = 0x07

// 位元運算過程:
//   1010 0111  (registerValue)
// & 0000 1111  (TrimMask)
// ────────────
//   0000 0111  (trimValue = 0x07)
```

**合併 Trim 值 (MergeTrimBytes)**:

```csharp
// 輸入
uint fileValue = 0xA5;    // 1010 0101 (來自檔案)
uint trimValue = 0x07;    // 0000 0111 (來自芯片)
uint trimMask = 0x0F;     // 0000 1111

// 步驟 1: 清除檔案的 Trim 位元
uint clearedValue = fileValue & ~trimMask;

// 位元運算:
//   1010 0101  (fileValue)
// & 1111 0000  (~trimMask, 反轉遮罩)
// ────────────
//   1010 0000  (clearedValue = 0xA0, 保留高 4 位元)

// 步驟 2: 合併芯片 Trim 值
uint newValue = clearedValue | trimValue;

// 位元運算:
//   1010 0000  (clearedValue)
// | 0000 0111  (trimValue)
// ────────────
//   1010 0111  (newValue = 0xA7)

// 結果: 高 4 位元來自檔案 (1010), 低 4 位元來自芯片 Trim (0111)
```

**完整範例 (16 個暫存器)**:

| 暫存器 | 芯片值 (Reg) | Trim (& 0x0F) | 檔案值 (File) | 合併值 (New) | 說明 |
|-------|-------------|--------------|--------------|-------------|------|
| 0x00 | 0xA7 | 0x07 | 0xB5 | 0xB7 | 保留 Trim 0x07 |
| 0x01 | 0x3F | 0x0F | 0x20 | 0x2F | 保留 Trim 0x0F |
| 0x02 | 0x81 | 0x01 | 0x90 | 0x91 | 保留 Trim 0x01 |
| ... | ... | ... | ... | ... | ... |

---

### 3. Bank 切換的時序要求

**時序圖**:

```
MCU                  芯片
 │                    │
 ├─ A08A01 ────────→ │  1. 關閉自動重載
 │  (關閉自動重載)    │     (防止切換時自動載入)
 │                    │
 │  ◄─ OK ───────────┤
 │                    │
 ├─ A08E01A6 ──────→ │  2. 選擇 Bank0 + 重載
 │  (選擇 Bank0)      │     - 寫入 0x8E = 0x01
 │  (觸發重載)        │     - A6 觸發重載
 │                    │
 │                    │  3. 芯片從 OTP 載入 Bank0
 │                    │     資料到工作暫存器
 │                    │     (需要約 50ms)
 │                    │
 │  ◄─ OK ───────────┤
 │                    │
 ├─ Delay 50ms       │
 │                    │
 ├─ A30010 ────────→ │  4. 讀取工作暫存器
 │  (讀取暫存器)      │     (已切換到 Bank0)
 │                    │
 │  ◄─ Data ─────────┤
 │  (Bank0 資料)      │
```

**關鍵延遲時間**:
- 發送 `A08E0{n}A6` 後需等待至少 **50ms**
- 這段時間芯片正在從 OTP 載入 Bank 資料到工作暫存器
- 過早讀取會得到舊的 Bank 資料

**程式碼實作**:

```csharp
private async Task SwitchBankAsync(int bankIndex)
{
    // 1. 關閉自動重載
    await UartViewModel.UartQueryWithSemaphoreAsync("A08A01");

    // 2. 選擇 Bank + 重載
    string command = $"A08E0{bankIndex + 1}A6";
    await UartViewModel.UartQueryWithSemaphoreAsync(command);

    // 3. 等待重載完成
    await Task.Delay(50);  // ⚠️ 關鍵延遲

    // 4. 讀取 Bank 資料
    await ReadRegisters();
}
```

---

### 4. CRC16 計算與驗證

**三重 CRC 檢查機制**:

```
RegisterCrc  ← 芯片實際燒錄的資料 CRC
FileCrc      ← 燒錄檔案的資料 CRC
GuiCrc       ← GUI 顯示的資料 CRC

驗證條件: RegisterCrc == FileCrc == GuiCrc
```

**為什麼需要三重 CRC?**

```
問題: 燒錄過程涉及多個資料來源，可能產生不一致

資料流:
  檔案 → 載入到 FileValues → 合併 Trim → 寫入芯片 → 讀取驗證

潛在問題點:
  1. 檔案損壞或解密錯誤
  2. UART 通訊錯誤
  3. Trim 合併計算錯誤
  4. GUI 顯示與實際資料不同步

解決方案:
  - FileCrc: 確保檔案資料正確載入
  - GuiCrc: 確保 GUI 顯示與檔案一致
  - RegisterCrc: 確保芯片實際燒錄資料正確
  - 三者比對: 確保整個流程無誤
```

**CRC 計算範例**:

```csharp
private async Task<(bool isMatch, ushort registerCrc, ushort fileCrc, ushort guiCrc)>
    CompareValues(uint[] chipValues, uint[] fileValues)
{
    // 1. 比對數值 (忽略 Trim 位元)
    bool isMatch = true;
    uint mask = ~StaticProperty.TrimMask;

    for (int i = 0; i < 16; i++)
    {
        uint chipMasked = chipValues[i] & mask;
        uint fileMasked = fileValues[i] & mask;

        if (chipMasked != fileMasked)
        {
            isMatch = false;
            LogHelper.Warning($"暫存器 0x{i:X2} 不匹配");
        }
    }

    // 2. 計算三重 CRC
    ushort registerCrc = await _registerService.CalculateRegisterCrcAsync();
    ushort fileCrc = CalculateCrc16(fileValues);
    ushort guiCrc = await _registerService.CalculateGuiCrcAsync();

    // 3. 記錄 CRC 值
    LogHelper.Information($"RegisterCrc: 0x{registerCrc:X4}, FileCrc: 0x{fileCrc:X4}, GuiCrc: 0x{guiCrc:X4}");

    return (isMatch, registerCrc, fileCrc, guiCrc);
}
```

---

## 錯誤處理機制

### 1. 錯誤分類

| 錯誤類型 | 處理方式 | 範例 |
|---------|---------|------|
| **通訊錯誤** | 記錄日誌 + 顯示錯誤訊息 + 返回 false | UART 命令超時、回應格式錯誤 |
| **驗證失敗** | 記錄日誌 + 顯示錯誤訊息 + 繼續/中止 | 芯片型號不匹配、CRC 不一致 |
| **硬體錯誤** | 記錄日誌 + 顯示錯誤訊息 + 中止 | 燒錄電壓異常、芯片無回應 |
| **使用者取消** | 記錄資訊 + 正常退出 | 使用者點擊取消按鈕 |

---

### 2. 錯誤處理模式

**模式 1: Early Return (提前返回)**

```csharp
private async Task<bool> HandleBurnProcessAsync(ChipContext context, int bankIndex)
{
    // 步驟 1: 開啟電源
    if (!await PowerControl(true))
    {
        LogHelper.Error("開啟電源失敗");
        return false;  // 立即返回，不繼續後續步驟
    }

    // 步驟 2: 進入 PGM 模式
    if (!await TryEnterPgm(context))
    {
        LogHelper.Error("進入 PGM 模式失敗");
        return false;
    }

    // 步驟 3: 讀取芯片 ID
    if (!await ReadChipIdentification(context))
    {
        LogHelper.Error("讀取芯片 ID 失敗");
        return false;
    }

    // ... 其他步驟 ...

    return true;  // 所有步驟成功
}
```

**優點**:
- 程式碼清晰易讀
- 錯誤發生時立即中止，避免浪費時間
- 每個步驟獨立處理錯誤

---

**模式 2: Try-Catch 異常處理**

```csharp
private async Task<bool> SomeMethodAsync()
{
    try
    {
        // 可能拋出異常的操作
        uint chipId = await ReadChipId();
        string chipName = DecodeChipId(chipId);

        return true;
    }
    catch (UartCommunicationException ex)
    {
        LogHelper.Error($"UART 通訊錯誤: {ex.Message}");
        MessageBoxHelper.ShowCustomMessageBox(
            MessageBoxHelper.GetLocalizedString("MsgBox_UartError"),
            MessageBoxHelper.GetLocalizedString("MsgBox_Error"),
            MessageBoxButton.OK,
            MessageBoxImage.Error
        );
        return false;
    }
    catch (Exception ex)
    {
        LogHelper.Error($"未預期的錯誤: {ex.Message}\n{ex.StackTrace}");
        MessageBoxHelper.ShowCustomMessageBox(
            MessageBoxHelper.GetLocalizedString("MsgBox_UnexpectedError"),
            MessageBoxHelper.GetLocalizedString("MsgBox_Error"),
            MessageBoxButton.OK,
            MessageBoxImage.Error
        );
        return false;
    }
}
```

---

**模式 3: 條件繼續 (使用者確認)**

```csharp
private async Task<bool> ValidateBurnStatus(ChipContext context, int bankIndex)
{
    bool isBankBurned = context.IsBankBurned[bankIndex];

    if (isBankBurned)
    {
        LogHelper.Warning($"Bank{bankIndex} 已經燒錄");

        // 詢問使用者是否覆寫
        var result = MessageBoxHelper.ShowCustomMessageBox(
            MessageBoxHelper.GetLocalizedString("MsgBox_BankAlreadyBurned"),
            MessageBoxHelper.GetLocalizedString("MsgBox_Warning"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning
        );

        if (result == MessageBoxResult.No)
        {
            LogHelper.Information("使用者取消燒錄");
            return false;  // 使用者選擇不覆寫
        }

        LogHelper.Information("使用者確認覆寫");
        // 繼續燒錄流程
    }

    return true;
}
```

---

### 3. 錯誤訊息本地化

所有錯誤訊息使用 `MessageBoxHelper.GetLocalizedString()` 取得多國語言字串。

**資源鍵命名規則**:

| 前綴 | 用途 | 範例 |
|------|------|------|
| `MsgBox_Chip_` | 芯片相關 | `MsgBox_Chip_IdReadError` |
| `MsgBox_Uart_` | UART 通訊 | `MsgBox_Uart_TimeoutError` |
| `MsgBox_Burn_` | 燒錄操作 | `MsgBox_Burn_VoltageError` |
| `MsgBox_File_` | 檔案操作 | `MsgBox_File_LoadError` |

**使用範例**:

```csharp
// 中文 (zh-TW.xaml)
<system:String x:Key="MsgBox_Chip_IdReadError">讀取芯片 ID 失敗，請檢查連接。</system:String>

// 英文 (en-US.xaml)
<system:String x:Key="MsgBox_Chip_IdReadError">Failed to read chip ID. Please check the connection.</system:String>

// 程式碼使用
MessageBoxHelper.ShowCustomMessageBox(
    MessageBoxHelper.GetLocalizedString("MsgBox_Chip_IdReadError"),
    MessageBoxHelper.GetLocalizedString("MsgBox_Error"),
    MessageBoxButton.OK,
    MessageBoxImage.Error
);
```

---

### 4. 日誌記錄策略

**日誌級別使用原則**:

| 級別 | 使用時機 | 範例 |
|------|---------|------|
| **Debug** | BackDoor 模式的詳細資訊 | Trim Mask 詳情、位元運算過程 |
| **Information** | 正常流程步驟 | "開始燒錄 Bank0"、"燒錄成功" |
| **Warning** | 可繼續的異常狀況 | UART 極性不匹配、已燒錄但允許覆寫 |
| **Error** | 導致流程失敗的錯誤 | UART 通訊失敗、電壓異常 |

**日誌範例**:

```csharp
// Information: 正常流程
LogHelper.Information("開始燒錄 Bank{BankIndex}", bankIndex);
LogHelper.Information("芯片 ID: {ChipId}, 型號: {ChipName}", context.ChipId, context.ChipName);

// Warning: 可繼續的警告
LogHelper.Warning("PCBA UART 極性與芯片設定不匹配，但已在 TryEnterPgm 中找到正確極性");

// Error: 錯誤
LogHelper.Error("進入 PGM 模式失敗，所有極性組合都無法連接");
LogHelper.Error("燒錄電壓異常: 0x{VoltageStatus:X2}", voltageStatus);

// Debug: 詳細資訊 (BackDoor 模式)
if (StaticProperty.IsBackDoorMode)
{
    LogHelper.Debug("Trim Mask: 0x{TrimMask:X2}", StaticProperty.TrimMask);
    LogHelper.Debug("Trim 值: [{TrimValues}]", string.Join(", ", context.TrimValues.Select(v => $"0x{v:X2}")));
}
```

---

## 最佳實踐

### 1. 程式碼組織

**✅ 推薦做法**:
- 使用部分類別 (Partial Class) 分離功能
- 每個方法專注單一職責 (Single Responsibility)
- 使用常數避免魔術數字
- 相關方法分組 (用註解區隔)

**❌ 避免做法**:
- 單一方法超過 100 行
- 硬編碼數值 (應使用常數)
- 嵌套超過 3 層的 if-else

---

### 2. UART 通訊

**✅ 推薦做法**:
- 所有 UART 命令使用 `UartQueryWithSemaphoreAsync()` (帶信號量保護)
- 批次操作優先 (`A1` 命令比多次 `A0` 更高效)
- 敏感暫存器單獨處理 (例如 0x09)
- 持續發送看門狗防止芯片重置

**❌ 避免做法**:
- 直接調用 `WriteAsync()` 而不使用信號量
- 忘記同步更新 GPIO 引腳 (特別是 TXINV/RXINV)
- 批次寫入包含 0x09 暫存器

---

### 3. Trim 值處理

**✅ 推薦做法**:
- **必須**先提取 Trim 值再合併
- 使用位元運算確保正確性
- BackDoor 模式記錄詳細 Trim 資訊
- 驗證時忽略 Trim 位元

**❌ 避免做法**:
- 直接燒錄檔案數值而不合併 Trim
- 忘記設定正確的 TrimMask
- 驗證時比對 Trim 位元 (應忽略)

---

### 4. 錯誤處理

**✅ 推薦做法**:
- 使用 Early Return 模式
- 所有錯誤都記錄日誌
- 使用本地化錯誤訊息
- 提供使用者友善的錯誤提示

**❌ 避免做法**:
- 吞掉異常不處理
- 使用硬編碼錯誤訊息
- 錯誤訊息不明確 (例如: "Error occurred")

---

### 5. 並發控制

**✅ 推薦做法**:
- 使用 `SemaphoreSlim` 保護共享資源
- UART 通訊必須序列化 (一次只有一個命令)
- 使用 `try-finally` 確保信號量釋放
- 避免死鎖 (不嵌套獲取信號量)

**❌ 避免做法**:
- 多執行緒同時發送 UART 命令
- 忘記釋放信號量
- 在持有信號量時等待其他信號量

---

### 6. 可維護性

**✅ 推薦做法**:
- 方法名稱清楚描述功能
- 複雜邏輯添加註解
- 使用有意義的變數名稱
- 抽取重複程式碼為方法

**❌ 避免做法**:
- 使用不明確的縮寫 (例如: `var x = ...`)
- 大段程式碼沒有註解
- 複製貼上相同邏輯

---

## 總結

**MxxxxViewModel.ChipOperation.cs 核心特點**:

1. **規模龐大**: 3140 行，整個項目中最複雜的單一 ViewModel 文件
2. **職責明確**: 專注於芯片燒錄流程，不處理 UI 邏輯
3. **設計精良**: 使用 Pipeline 模式、Early Return、常數集中管理
4. **安全機制完善**: 電壓檢查、CRC 驗證、Trim 保護
5. **國際化支持**: 所有訊息使用本地化資源
6. **可維護性高**: 方法職責單一、註解詳細、錯誤處理完善

**適用場景**:
- M8322/M8421/M8323 系列芯片 OTP 燒錄
- 支援單/雙 Bank 芯片
- 工廠產線大量燒錄
- 工程除錯和驗證

**未來改進方向**:
- 考慮將部分方法抽取為獨立服務 (例如: `ITrimService`, `IBankService`)
- 增加單元測試覆蓋率
- 優化 UART 通訊效率 (批次命令組合)

---

**文檔維護**: 建議在修改燒錄流程或新增功能時同步更新此文檔。

**最後更新**: 2026-01-10
**分析工具**: Plan Subagent (Very Thorough 分析模式)
