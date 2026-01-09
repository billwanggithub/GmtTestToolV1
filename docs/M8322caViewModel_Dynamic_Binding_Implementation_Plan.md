# M8322caViewModel 動態綁定機制實作計劃

> **文件版本：** v1.0
> **建立日期：** 2026-01-07
> **專案位置：** D:\github\Motor_Test_APP\GmtTestToolV1
> **目標檔案：** ViewModels\M8322caViewModel.cs
> **參考文檔：**
> - docs\M8322_Dynamic_Binding_Analysis.md
> - docs\M8322C_BitModel_VariableModel_Reference.md

---

## 📑 目錄

- [一、專案背景與目標](#一專案背景與目標)
- [二、現有實作狀態分析](#二現有實作狀態分析)
- [三、動態綁定需求清單](#三動態綁定需求清單)
- [四、架構差異分析](#四架構差異分析)
- [五、實作策略](#五實作策略)
- [六、分階段實作計劃](#六分階段實作計劃)
- [七、關鍵技術挑戰](#七關鍵技術挑戰)
- [八、實作清單](#八實作清單)
- [九、測試計劃](#九測試計劃)
- [十、時間與工作量評估](#十時間與工作量評估)

---

## 一、專案背景與目標

### 1.1 專案概述

**兩個獨立專案：**

| 專案 | 路徑 | 狀態 | 架構 |
|------|------|------|------|
| **GmtTestToolV1** | `D:\github\Motor_Test_APP\GmtTestToolV1` | 新版本（當前） | 簡化架構 |
| **GmtTestTool** | `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool` | 舊版本 | 複雜架構 |

**關鍵檔案位置：**
- **目標實作：** `GmtTestToolV1\ViewModels\M8322caViewModel.cs` (269行)
- **參考實作 1：** `GmtTestTool\MXXXX\ViewModels\M8322\MxxxxViewModel.M8322.cs` (2956行)
- **參考實作 2：** `GmtTestTool\MXXXX\ViewModels\M8322CA\M8322CaViewModel.cs` (1225行)

### 1.2 實作目標

在 `M8322caViewModel.cs` 中實作以下功能：

1. **動態 ItemList 變更** - 根據其他欄位值動態更新下拉選單內容
2. **雙向位元映射** - UI 屬性與多個位元之間的雙向同步
3. **UI 屬性計算依賴** - 根據多個來源自動計算顯示屬性

---

## 二、現有實作狀態分析

### 2.1 GmtTestToolV1 中的 M8322caViewModel.cs

**✅ 已實作的功能：**

```csharp
// 1. 34 個 Field 屬性綁定
[ObservableProperty] private RegisterItemViewModel? _field0006;
[ObservableProperty] private RegisterItemViewModel? _field0104;
// ... (共 34 個)

// 2. 基礎欄位查找機制
Field0006 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 6);

// 3. Messenger 訊息處理
messenger.Register<ChipLoadedMessage>(this, (r, m) => { ... });

// 4. 欄位監聽和日誌記錄
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e) { ... }

// 5. 欄位清除和計數
private void ClearAllFields() { ... }
private int CountActiveFields() { ... }

// 6. 動態列表初始化 (2026-01-09 新增)
// - XP1 (32階), XP2 (16階), YP1 (64階) ItemList 初始化
// - AlignSpeed List 動態計算
// - OutputDuty List 動態切換
```

**❌ 缺少的功能：**

1. **動態 ItemList 變更** (剩餘 2 種)
   - IpdSpeedVar ItemList 計算
   - M8322FgRatioVar ItemList 更新

2. **雙向位元映射** (8 種類型)
   - M8322Kp ↔ (UpdateTimeOption + SteadyZoneOption)
   - M8322PwmFrequency ↔ (0x04[6] + 0x01[7])
   - M8322IpdDetectionCurrent ↔ (0x0D[3] + 0x0C[0])
   - M8322FloatingPhase ↔ (0x02[5] + 0x0B[1])
   - M8322IpdClLevelValue ↔ (Bit1 + Bit0)
   - 其他 3 種...

3. **UI 屬性依賴計算** (3 種類型)
   - M8322Rpm1Setting / M8322Rpm2Setting
   - M8322RunStartPoint / M8322RunStopPoint
   - M8322SpeedCurveChart

4. **保護機制**
   - 無限迴圈防護 (Guard Flags)
   - Null-Restore Pattern

### 2.2 參考實作架構 (MxxxxViewModel.M8322.cs)

**核心模型類型：**

```csharp
// 1. VariableModel - 多位元欄位（有 ItemList 的 ComboBox）
public partial class VariableModel {
    public List<object?>? ItemList { get; set; }
    public uint? Value { get; set; }  // 索引值
    public uint Mask { get; set; }     // 位元遮罩
}

// 2. BitModel - 單位元欄位（CheckBox）
public partial class BitModel {
    public bool? BinValue { get; set; }
}
```

**綁定模式範例：**

```csharp
// 使用 partial void 攔截屬性變更
partial void OnM8322KpChanged(int value)
{
    if (_isUpdatingKp) return;  // 防止迴圈
    _isUpdatingKp = true;
    try
    {
        // UI → Bits
        M8322UpdateTimeOption.BinValue = (value & 0x02) == 0x02;
        M8322SteadyZoneOption.BinValue = (value & 0x01) == 0x01;
    }
    finally
    {
        _isUpdatingKp = false;
    }
}

// 監聽位元變更以更新 UI
M8322UpdateTimeOption.PropertyChanged += (s, e) =>
{
    if (_isUpdatingKp) return;
    _isUpdatingKp = true;
    try
    {
        // Bits → UI
        M8322Kp = (M8322UpdateTimeOption.BinValue ? 1 : 0) << 1
                | (M8322SteadyZoneOption.BinValue ? 1 : 0);
    }
    finally
    {
        _isUpdatingKp = false;
    }
};
```

---

## 三、動態綁定需求清單

根據 `M8322_Dynamic_Binding_Analysis.md` 的完整規格：

### 3.1 Dynamic ItemList Changes (5 種)

| # | 名稱 | 觸發源 | 變更目標 | 優先級 | 實作難度 |
|---|------|--------|---------|--------|---------|
| **1** | **Speed Curve Lists** | FanCurveModeVar.Value<br>SelectedChip | Xp1/Xp2/Yp1/Yp2/Rp1/Rp2.ItemList<br>Rp1/Rp2/Yp1.Name | ⭐⭐⭐ 高 | 🔴 高 |
| **2** | **AlignSpeed List** | AlignCycleVar.Value | AlignSpeed.ItemList | ⭐⭐⭐ 高 | 🟡 中 |
| **3** | **IpdSpeed List** | AlignSpeed.Value | IpdSpeedVar.ItemList | ⭐⭐ 中 | 🟢 低 |
| **4** | **OutputDuty List** | M8322OptionSsDouble.BinValue | OutputDutyChangeTime.ItemList | ⭐⭐ 中 | 🟢 低 |
| **5** | **FG Ratio List** | SoTypeVar.Value | M8322FgRatioVar.ComboBoxList<br>M8322RpmSetting Lists | ⭐ 低 | 🟡 中 |

**實作細節：**

#### 1. Speed Curve Lists (Xp/Yp/Rp)

**觸發條件：**
```csharp
// 觸發 1: FanCurveModeVar.Value 變更
// 觸發 2: SelectedChip 包含 "m8322c"
```

**計算邏輯範例：**
```csharp
// M8322C OOO 模式特殊處理
if (FanCurveMode == SpeedProfile.OOO && SelectedChip.Contains("m8322c"))
{
    // RP1 變更為 XP3（公式反轉）
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(100 - (rp1Count - 1 - i) * 0.782):F3}";
    Rp1Var.Name = "XP3(%)";
    Rp1Var.ItemList = rp1List.ToList();

    // RP2 變更為 YP3
    Rp2Var.Name = "YP3(%)";

    // YP2 公式變更
    for (int i = 0; i < yp2Count; i++)
        yp2List[i] = $"{(75 - (yp2Count - 1 - i) * 0.782):F3}";
    Yp2Var.ItemList = yp2List.ToList();
}
else
{
    // 標準模式
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(i * 0.782):F3}";
    Rp1Var.Name = "RP1(%)";
    // ...
}
```

#### 2. AlignSpeed List

**觸發條件：**
```csharp
// 當 AlignCycleVar.Value 變更時
```

**計算邏輯：**
```csharp
uint cycle = Convert.ToUInt32(AlignCycleVar.ItemList[(int)AlignCycleVar.Value]);
TargetRpmSpeedList = new() {
    cycle * 6 * 4,   // 24 * cycle
    cycle * 6 * 8,   // 48 * cycle
    cycle * 6 * 12,  // 72 * cycle
    cycle * 6 * 16,  // 96 * cycle
    cycle * 6 * 20,  // 120 * cycle
    cycle * 6 * 24,  // 144 * cycle
    cycle * 6 * 28,  // 168 * cycle
    cycle * 6 * 32,  // 192 * cycle
};
AlignSpeed.ItemList = TargetRpmSpeedList;
```

#### 3. IpdSpeed List

**觸發條件：**
```csharp
// 當 AlignSpeed.Value 變更時
```

**計算邏輯：**
```csharp
decimal baseValue = Convert.ToDecimal(AlignSpeed.ItemList[alignIndex]);
var divisors = new decimal[] { 4m, 8m, 16m, 32m };
var list = new List<object?>(4);
for (int i = 0; i < divisors.Length; i++)
    list.Add(baseValue / divisors[i]);
IpdSpeedVar.ItemList = list;
```

#### 4. OutputDutyChangeTime List

**觸發條件：**
```csharp
// 當 M8322OptionSsDouble.BinValue 變更時
```

**計算邏輯：**
```csharp
if (M8322OptionSsDouble.BinValue == true)
{
    // Soft Start Double = ON
    OutputDutyChangeTime.ItemList = new List<object?>()
        { 1, 2, 4, 6, 8, 12, 16, 20 };
}
else
{
    // Soft Start Double = OFF
    OutputDutyChangeTime.ItemList = new List<object?>()
        { 0.5, 1, 2, 3, 4, 6, 8, 10 };
}
```

#### 5. FG Ratio List

**觸發條件：**
```csharp
// 當 SoTypeVar.Value 變更時
```

**計算邏輯：**
```csharp
decimal soValue = SelectedChip.Contains("m8322ba")
    ? (decimal)SoValue
    : 4;

// 重新計算 FG Ratio Table
for (int i = 0; i < 32; i++)
{
    decimal value = Math.Round(30690m * i * 4 / 31m / soValue, 1);
    FgRatioTable[i] = value;
}

// 更新列表
M8322FgRatioVar.ComboBoxList = FgRatioTableSorted;
M8322RpmSettingOpenLoop = FgRatioTableSorted;
M8322RpmSettingCloseLoop = FgRatioTableSorted;
```

---

### 3.2 Bidirectional Bit-Mapping (8 種)

| # | UI 屬性 | 位元組合 | 計算公式 | 優先級 | 難度 |
|---|---------|---------|---------|--------|------|
| **1** | **M8322Kp** | UpdateTimeOption [4:7]<br>SteadyZoneOption [A:7] | `(Bit1 << 1) \| Bit0` | ⭐⭐⭐ 高 | 🟡 中 |
| **2** | **M8322PwmFrequency** | 0x04[6]<br>0x01[7] | `(Bit1 << 1) \| Bit0` | ⭐⭐⭐ 高 | 🟡 中 |
| **3** | **M8322AccelerationStability** | 0x0F[3]<br>0x05[7] | Switch 邏輯 | ⭐⭐ 中 | 🟡 中 |
| **4** | **M8322IpdDetectionCurrent** | 0x0D[3]<br>0x0C[0] | `(Bit1 << 1) \| Bit0` | ⭐⭐ 中 | 🟡 中 |
| **5** | **M8322FloatingPhase** | 0x02[5]<br>0x0B[1] | `(Bit1 << 1) \| Bit0` | ⭐⭐ 中 | 🟡 中 |
| **6** | **M8322IpdClLevelValue** | IpdClLevelBit1 [0xF:2]<br>IpdClLevelBit0 [0xD:3] | `(Bit1 << 1) \| Bit0` | ⭐⭐ 中 | 🟡 中 |
| **7** | **RPM Selection Sync** | M8322FgRatioVar.Value<br>RPM Mode | 模式同步 | ⭐ 低 | 🟢 低 |
| **8** | **Startup Mutual Exclusivity** | OneCycleStartup<br>FullDutyStartup | 互斥邏輯 | ⭐ 低 | 🟢 低 |

**實作細節：**

#### 通用雙向綁定模式

**模式 A：標準 2-bit 組合**

```csharp
// === UI 屬性定義 ===
[ObservableProperty] private int? _m8322Kp;
private bool _isUpdatingKp = false;  // Guard flag

// === UI → Bits (partial void) ===
partial void OnM8322KpChanged(int? value)
{
    if (_isUpdatingKp || value == null) return;
    _isUpdatingKp = true;
    try
    {
        // Field0407 = UpdateTimeOption (0x04[7])
        // Field0A07 = SteadyZoneOption (0x0A[7])
        if (Field0407?.Field != null)
            Field0407.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
        if (Field0A07?.Field != null)
            Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
    }
    finally
    {
        _isUpdatingKp = false;
    }
}

// === Bits → UI (OnFieldPropertyChanged) ===
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    if (e.PropertyName != nameof(FieldModel.NumericValue)) return;
    if (_isUpdatingKp) return;

    // 檢測是否為 Kp 相關位元
    if (sender == Field0407?.Field || sender == Field0A07?.Field)
    {
        _isUpdatingKp = true;
        try
        {
            bool bit1 = Field0407?.Field?.NumericValue == 1;
            bool bit0 = Field0A07?.Field?.NumericValue == 1;
            M8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally
        {
            _isUpdatingKp = false;
        }
    }
}
```

**模式 B：Switch 邏輯 (Acceleration Stability)**

```csharp
[ObservableProperty] private int? _m8322AccelerationStability;
private bool _isUpdatingAccelStability = false;

partial void OnM8322AccelerationStabilityChanged(int? value)
{
    if (_isUpdatingAccelStability || value == null) return;
    _isUpdatingAccelStability = true;
    try
    {
        switch (value.Value)
        {
            case 0: // 00
                Field0F03.Field.NumericValue = 0;
                Field0507.Field.NumericValue = 0;
                break;
            case 1: // 01
                Field0F03.Field.NumericValue = 1;
                Field0507.Field.NumericValue = 0;
                break;
            case 2: // 10
                Field0F03.Field.NumericValue = 0;
                Field0507.Field.NumericValue = 1;
                break;
            case 3: // 11
                Field0F03.Field.NumericValue = 1;
                Field0507.Field.NumericValue = 1;
                break;
        }
    }
    finally
    {
        _isUpdatingAccelStability = false;
    }
}
```

**模式 C：互斥邏輯 (Startup Modes)**

```csharp
[ObservableProperty] private int? _startupMode;
private bool _isUpdatingStartupMode = false;

partial void OnStartupModeChanged(int? value)
{
    if (_isUpdatingStartupMode || value == null) return;
    _isUpdatingStartupMode = true;
    try
    {
        if (value.Value == 1) // One Cycle Startup
        {
            // 假設存在 OneCycleStartupField 和 FullDutyStartupField
            OneCycleStartupField.Field.NumericValue = 1;
            FullDutyStartupField.Field.NumericValue = 0;
        }
        else if (value.Value == 2) // Full Duty Startup
        {
            OneCycleStartupField.Field.NumericValue = 0;
            FullDutyStartupField.Field.NumericValue = 1;

            // 同時重設其他欄位
            AlignCycleField.Field.NumericValue = 0;
            AlignSpeedField.Field.NumericValue = 2;
        }
    }
    finally
    {
        _isUpdatingStartupMode = false;
    }
}
```

---

### 3.3 UI Property Dependencies (3 種)

| # | 目標屬性 | 依賴項 | 計算方式 | 優先級 | 難度 |
|---|---------|--------|---------|--------|------|
| **1** | **RPM Settings** | Rp1/Rp2.Value<br>CloseLoopSetting | `Rp * 0.782 * CloseLoop / 100` | ⭐⭐ 中 | 🟢 低 |
| **2** | **Speed Curve Points** | Xp1/Xp2/FanCurveMode | 條件計算 | ⭐ 低 | 🟡 中 |
| **3** | **Speed Curve Chart** | 所有坐標 | ScottPlot 繪圖 | ⭐ 低 | 🔴 高 |

**實作細節：**

#### 1. RPM Settings 計算

```csharp
[ObservableProperty] private decimal? _m8322Rpm1Setting;
[ObservableProperty] private decimal? _m8322Rpm2Setting;

private void UpdateRpmSettings()
{
    // 假設 Field0900 = Rp1Var, Field0A00 = Rp2Var
    if (Field0900?.Field?.NumericValue == null) return;
    if (Field0A00?.Field?.NumericValue == null) return;

    uint rp1Value = Field0900.Field.NumericValue;
    uint rp2Value = Field0A00.Field.NumericValue;

    // 假設 CloseLoopSetting 來自其他欄位或計算
    decimal closeLoopSetting = GetCloseLoopSetting();

    M8322Rpm1Setting = Math.Round(rp1Value * 0.782m * closeLoopSetting / 100m, 1);
    M8322Rpm2Setting = Math.Round((rp2Value * 0.782m + 50.734m) * closeLoopSetting / 100m, 1);
}

// 在 OnFieldPropertyChanged 中觸發更新
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    if (e.PropertyName != nameof(FieldModel.NumericValue)) return;

    if (sender == Field0900?.Field || sender == Field0A00?.Field)
    {
        UpdateRpmSettings();
    }
}
```

#### 2. Speed Curve Points 計算

```csharp
[ObservableProperty] private decimal? _m8322RunStartPoint;
[ObservableProperty] private decimal? _m8322RunStopPoint;
[ObservableProperty] private decimal? _m8322Close2OpenPoint;
[ObservableProperty] private decimal? _m8322Open2ClosePoint;

private void UpdateSpeedCurvePoints()
{
    // 假設 Field0502 = Xp1Var, Field0600 = Xp2Var
    // Field0604 = FancurveMinModeBit, Field0500 = FanCurveModeVar

    if (Field0502?.Field?.NumericValue == null) return;

    uint xp1 = Field0502.Field.NumericValue;
    decimal xp1Decimal = xp1 * 1.564m;

    bool fancurveMinMode = Field0604?.Field?.NumericValue == 1;
    uint xp1Mode = Field0806?.Field?.NumericValue ?? 0;

    if (xp1Decimal > 0)
    {
        if (!fancurveMinMode && xp1Mode > 0)
        {
            M8322RunStartPoint = (decimal?)(xp1Mode + 1.2);
            M8322RunStopPoint = (decimal?)xp1Mode;
        }

        // 根據 FanCurveMode 計算
        uint fanCurveMode = Field0500?.Field?.NumericValue ?? 0;
        switch (fanCurveMode)
        {
            case 0: // COO
                M8322Close2OpenPoint = xp1Decimal + 1.2m;
                M8322Open2ClosePoint = xp1Decimal;
                break;
            // ... 其他模式
        }
    }
}
```

---

## 四、架構差異分析

### 4.1 兩個專案的架構對比

| 特性 | GmtTestToolV1 (新) | GmtTestTool (舊) |
|------|-------------------|-----------------|
| **基礎架構** | RegisterItemViewModel | RegisterModel + BitModel/VariableModel |
| **欄位儲存** | Field0006, Field0104... (34 個屬性) | 直接通過 RegisterCollection.Get() |
| **模型層級** | 簡化為 FieldModel | 區分 BitModel/VariableModel |
| **綁定方式** | Messenger + PropertyChanged | partial void OnPropertyChanged() |
| **ItemList 管理** | FieldModel.ItemList/ComboBoxList | VariableModel.ItemList |
| **位元寬度檢測** | FieldModel.BitWidth | BitModel=1, VariableModel>1 |
| **日誌系統** | ILogger (DI) | LogHelper (靜態) |

### 4.2 關鍵差異說明

#### 差異 1：欄位存取方式

**舊版 (GmtTestTool):**
```csharp
// 直接從 RegisterCollection 取得
M8322UpdateTimeOption = (BitModel?)RegisterCollection?.Get(0x04, 7);
M8322SteadyZoneOption = (BitModel?)RegisterCollection?.Get(0x0A, 7);

// 直接操作 BinValue
M8322UpdateTimeOption.BinValue = true;
```

**新版 (GmtTestToolV1):**
```csharp
// 需要先通過 RegisterLookupHelper 查找並綁定到屬性
Field0407 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 7);
Field0A07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 7);

// 通過 Field 屬性操作
Field0407.Field.NumericValue = 1;  // 對應 BinValue = true
```

#### 差異 2：模型類型檢測

**舊版：**
```csharp
if (field is BitModel bit)
{
    // 處理單位元
}
else if (field is VariableModel var)
{
    // 處理多位元
}
```

**新版：**
```csharp
if (field.Field?.BitWidth == 1)
{
    // 處理單位元（BitModel-like）
}
else if (field.Field?.BitWidth > 1)
{
    // 處理多位元（VariableModel-like）
}
```

#### 差異 3：ItemList 更新

**舊版：**
```csharp
VariableModel.ItemList = newList;
// 可能需要 Null-Restore Pattern
```

**新版：**
```csharp
// FieldModel 有 ItemList 和 ComboBoxList 兩個屬性
field.Field.ItemList = newList;
// 或
field.Field.ComboBoxList = newList;

// 需要呼叫 Refresh() 強制更新
field.Field.Refresh();
```

### 4.3 整合策略

由於架構差異巨大，採用「**適應性移植**」策略：

1. **保留新架構** - 不改變 GmtTestToolV1 的基礎設計
2. **適配綁定邏輯** - 將舊版的 partial void 轉換為新版的監聽模式
3. **重用業務邏輯** - 複用計算公式和數值處理邏輯
4. **簡化複雜度** - 只實作必要的動態綁定，避免過度移植

---

## 五、實作策略

### 5.1 漸進式實作原則

採用**分階段、分優先級**的實作方式：

```
第一階段 (核心)
    ↓
第二階段 (重要)
    ↓
第三階段 (擴展)
    ↓
測試與優化
```

### 5.2 實作優先級判定

| 優先級 | 判定標準 | 範例 |
|--------|---------|------|
| ⭐⭐⭐ 高 | 影響核心功能、使用頻率高、無替代方案 | M8322Kp, AlignSpeed |
| ⭐⭐ 中 | 功能重要但有替代方案或使用頻率中等 | IPD Current, Floating Phase |
| ⭐ 低 | 輔助功能、使用頻率低、可手動設定 | Speed Curve Chart, FG Ratio |

### 5.3 風險控制策略

1. **獨立分支開發** - 建立 `feature/m8322ca-dynamic-binding` 分支
2. **單元測試覆蓋** - 每個雙向綁定都應有測試
3. **段階提交** - 每完成一個功能就提交一次
4. **回滾機制** - 保留舊版本備份
5. **逐步啟用** - 使用 Feature Flag 控制新功能啟用

---

## 六、分階段實作計劃

### 第一階段：核心雙向綁定（必要實作）

**目標：** 實作最關鍵的 2-bit 合成綁定

**實作清單：**

| # | 功能 | 涉及欄位 | 估計行數 | 難度 |
|---|------|---------|---------|------|
| 1.1 | M8322Kp 綁定 | Field0407 (0x04[7])<br>Field0A07 (0x0A[7]) | 50 | 🟡 中 |
| 1.2 | M8322IpdClLevelValue 綁定 | Field0F02 (0x0F[2])<br>Field0D03 (0x0D[3]) | 50 | 🟡 中 |
| 1.3 | 無限迴圈防護 | Guard flags | 20 | 🟢 低 |

**實作步驟：**

```csharp
// === Step 1: 新增屬性和 Guard Flags ===
public partial class M8322caViewModel : ObservableObject
{
    // UI 屬性
    [ObservableProperty] private int? _m8322Kp;
    [ObservableProperty] private int? _m8322IpdClLevelValue;

    // Guard flags
    private bool _isUpdatingKp = false;
    private bool _isUpdatingIpdClLevel = false;
}

// === Step 2: UI → Bits (partial void) ===
partial void OnM8322KpChanged(int? value)
{
    if (_isUpdatingKp || value == null) return;
    _isUpdatingKp = true;
    try
    {
        if (Field0407?.Field != null)
            Field0407.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
        if (Field0A07?.Field != null)
            Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

        _logger.Debug($"[M8322CA] M8322Kp changed to {value}, bits updated");
    }
    finally
    {
        _isUpdatingKp = false;
    }
}

partial void OnM8322IpdClLevelValueChanged(int? value)
{
    if (_isUpdatingIpdClLevel || value == null) return;
    _isUpdatingIpdClLevel = true;
    try
    {
        if (Field0F02?.Field != null)
            Field0F02.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
        if (Field0D03?.Field != null)
            Field0D03.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

        _logger.Debug($"[M8322CA] IpdClLevel changed to {value}, bits updated");
    }
    finally
    {
        _isUpdatingIpdClLevel = false;
    }
}

// === Step 3: Bits → UI (擴展 OnFieldPropertyChanged) ===
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    if (sender is not FieldModel field) return;

    // ... 原有邏輯 ...

    // === 新增：雙向綁定邏輯 ===
    if (e.PropertyName == nameof(FieldModel.NumericValue))
    {
        // M8322Kp 綁定
        if (!_isUpdatingKp &&
            (sender == Field0407?.Field || sender == Field0A07?.Field))
        {
            _isUpdatingKp = true;
            try
            {
                bool bit1 = Field0407?.Field?.NumericValue == 1;
                bool bit0 = Field0A07?.Field?.NumericValue == 1;
                M8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                _logger.Debug($"[M8322CA] Bits changed, M8322Kp updated to {M8322Kp}");
            }
            finally
            {
                _isUpdatingKp = false;
            }
        }

        // M8322IpdClLevelValue 綁定
        if (!_isUpdatingIpdClLevel &&
            (sender == Field0F02?.Field || sender == Field0D03?.Field))
        {
            _isUpdatingIpdClLevel = true;
            try
            {
                bool bit1 = Field0F02?.Field?.NumericValue == 1;
                bool bit0 = Field0D03?.Field?.NumericValue == 1;
                M8322IpdClLevelValue = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                _logger.Debug($"[M8322CA] Bits changed, IpdClLevel updated to {M8322IpdClLevelValue}");
            }
            finally
            {
                _isUpdatingIpdClLevel = false;
            }
        }
    }
}
```

**測試計劃：**

1. **單元測試：**
   ```csharp
   [Test]
   public void M8322Kp_UIToBits_ShouldUpdateCorrectly()
   {
       // Arrange
       viewModel.Field0407 = CreateMockField(0x04, 7);
       viewModel.Field0A07 = CreateMockField(0x0A, 7);

       // Act
       viewModel.M8322Kp = 3; // 11 binary

       // Assert
       Assert.AreEqual(1u, viewModel.Field0407.Field.NumericValue);
       Assert.AreEqual(1u, viewModel.Field0A07.Field.NumericValue);
   }

   [Test]
   public void M8322Kp_BitsToUI_ShouldUpdateCorrectly()
   {
       // Arrange
       viewModel.Field0407 = CreateMockField(0x04, 7);
       viewModel.Field0A07 = CreateMockField(0x0A, 7);

       // Act
       viewModel.Field0407.Field.NumericValue = 1;
       viewModel.Field0A07.Field.NumericValue = 0;

       // Assert
       Assert.AreEqual(2, viewModel.M8322Kp); // 10 binary
   }
   ```

2. **整合測試：**
   - 載入 M8322CA 晶片
   - 手動變更 UI 屬性，驗證位元變更
   - 手動變更位元，驗證 UI 更新
   - 快速連續變更，驗證無迴圈

**完成標準：**

- ✅ M8322Kp 雙向綁定正常運作
- ✅ M8322IpdClLevelValue 雙向綁定正常運作
- ✅ 無無限迴圈發生
- ✅ 日誌正確記錄所有變更
- ✅ 單元測試通過

---

### 第二階段：動態列表變更（重要實作）

**目標：** 實作關鍵的 ItemList 動態更新

**實作清單：**

| # | 功能 | 涉及欄位 | 估計行數 | 難度 |
|---|------|---------|---------|------|
| 2.1 | AlignSpeed List | AlignCycleVar → AlignSpeed | 40 | 🟡 中 |
| 2.2 | OutputDutyChangeTime List | M8322OptionSsDouble → OutputDutyChangeTime | 30 | 🟢 低 |
| 2.3 | Null-Restore Pattern | 強制 UI 刷新機制 | 30 | 🟢 低 |

**實作步驟：**

```csharp
// === Step 1: 新增列表屬性 ===
public partial class M8322caViewModel : ObservableObject
{
    [ObservableProperty] private List<object?>? _targetRpmSpeedList;

    private bool _isUpdatingAlignSpeed = false;
    private bool _isUpdatingOutputDuty = false;
}

// === Step 2: AlignSpeed List 更新 ===
private void UpdateAlignSpeedList()
{
    if (_isUpdatingAlignSpeed) return;
    _isUpdatingAlignSpeed = true;

    try
    {
        // 假設從某個欄位取得 AlignCycleVar
        var alignCycleField = Field0XXX; // 需要確認正確的欄位
        if (alignCycleField?.Field?.ItemList == null) return;

        int alignCycleIndex = (int)(alignCycleField.Field.NumericValue ?? 0);
        if (alignCycleIndex >= alignCycleField.Field.ItemList.Count) return;

        uint cycle = Convert.ToUInt32(alignCycleField.Field.ItemList[alignCycleIndex]);

        // 計算新列表
        TargetRpmSpeedList = new List<object?>
        {
            cycle * 6 * 4,   cycle * 6 * 8,   cycle * 6 * 12,  cycle * 6 * 16,
            cycle * 6 * 20,  cycle * 6 * 24,  cycle * 6 * 28,  cycle * 6 * 32,
        };

        // 更新 AlignSpeed 欄位的 ItemList
        var alignSpeedField = Field0XXX; // 需要確認正確的欄位
        if (alignSpeedField?.Field != null)
        {
            // Null-Restore Pattern
            var oldValue = alignSpeedField.Field.NumericValue;
            alignSpeedField.Field.ItemList = TargetRpmSpeedList;
            alignSpeedField.Field.Refresh(); // 強制刷新

            // 確保 Value 仍在有效範圍內
            if (oldValue >= TargetRpmSpeedList.Count)
            {
                alignSpeedField.Field.NumericValue = 0;
            }
        }

        _logger.Information($"[M8322CA] AlignSpeed list updated: cycle={cycle}, items={TargetRpmSpeedList.Count}");
    }
    finally
    {
        _isUpdatingAlignSpeed = false;
    }
}

// === Step 3: OutputDutyChangeTime List 更新 ===
private void UpdateOutputDutyChangeTimeList()
{
    if (_isUpdatingOutputDuty) return;
    _isUpdatingOutputDuty = true;

    try
    {
        var optionSsDoubleField = Field0206; // 0x02[6]
        if (optionSsDoubleField?.Field == null) return;

        bool isDouble = optionSsDoubleField.Field.NumericValue == 1;

        var outputDutyField = Field0XXX; // 需要確認正確的欄位
        if (outputDutyField?.Field != null)
        {
            List<object?> newList;
            if (isDouble)
            {
                newList = new() { 1, 2, 4, 6, 8, 12, 16, 20 };
            }
            else
            {
                newList = new() { 0.5, 1, 2, 3, 4, 6, 8, 10 };
            }

            // Null-Restore Pattern
            var oldValue = outputDutyField.Field.NumericValue;
            outputDutyField.Field.ItemList = newList;
            outputDutyField.Field.Refresh();

            // 確保 Value 仍在有效範圍內
            if (oldValue >= newList.Count)
            {
                outputDutyField.Field.NumericValue = 0;
            }
        }

        _logger.Information($"[M8322CA] OutputDutyChangeTime list updated: double={isDouble}");
    }
    finally
    {
        _isUpdatingOutputDuty = false;
    }
}

// === Step 4: 在 OnFieldPropertyChanged 中觸發更新 ===
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    // ... 原有邏輯 ...

    if (e.PropertyName == nameof(FieldModel.NumericValue))
    {
        // AlignCycle 變更時更新 AlignSpeed
        if (sender == Field0XXX?.Field) // AlignCycleVar
        {
            UpdateAlignSpeedList();
        }

        // OptionSsDouble 變更時更新 OutputDutyChangeTime
        if (sender == Field0206?.Field) // 0x02[6]
        {
            UpdateOutputDutyChangeTimeList();
        }
    }
}
```

**測試計劃：**

1. **AlignSpeed List 測試：**
   - 設定 AlignCycle = 不同值
   - 驗證 AlignSpeed.ItemList 正確更新
   - 驗證 UI ComboBox 顯示正確

2. **OutputDutyChangeTime List 測試：**
   - 切換 OptionSsDouble 開關
   - 驗證列表在兩組值之間切換
   - 驗證選中的 Value 不會超出範圍

**完成標準：**

- ✅ AlignSpeed.ItemList 動態更新正常
- ✅ OutputDutyChangeTime.ItemList 動態切換正常
- ✅ Null-Restore Pattern 生效
- ✅ UI 正確反映列表變更
- ✅ 整合測試通過

---

### 第三階段：擴展功能（選擇性實作）

**目標：** 實作其他位元映射和 UI 計算

**實作清單：**

| # | 功能 | 涉及欄位 | 估計行數 | 難度 |
|---|------|---------|---------|------|
| 3.1 | PWM Frequency 綁定 | 0x04[6] + 0x01[7] | 50 | 🟡 中 |
| 3.2 | Acceleration Stability 綁定 | 0x0F[3] + 0x05[7] | 60 | 🟡 中 |
| 3.3 | IPD Detection Current 綁定 | 0x0D[3] + 0x0C[0] | 50 | 🟡 中 |
| 3.4 | Floating Phase 綁定 | 0x02[5] + 0x0B[1] | 50 | 🟡 中 |
| 3.5 | RPM Settings 計算 | Rp1/Rp2 | 40 | 🟢 低 |
| 3.6 | Speed Curve Points 計算 | Xp1/Xp2/Mode | 60 | 🟡 中 |
| 3.7 | IpdSpeed List | AlignSpeed → IpdSpeed | 30 | 🟢 低 |
| 3.8 | Xp/Yp/Rp Lists | FanCurveMode + Chip | 150 | 🔴 高 |

**實作優先順序：**

1. **高優先級：** 3.1, 3.2, 3.3, 3.4 (其他位元映射)
2. **中優先級：** 3.5, 3.7 (簡單計算)
3. **低優先級：** 3.6, 3.8 (複雜邏輯)

**簡化實作範例（PWM Frequency）：**

```csharp
[ObservableProperty] private int? _m8322PwmFrequencySelectedIndex;
private bool _isUpdatingPwmFreq = false;

partial void OnM8322PwmFrequencySelectedIndexChanged(int? value)
{
    if (_isUpdatingPwmFreq || value == null) return;
    _isUpdatingPwmFreq = true;
    try
    {
        // Field0404 = 0x04[6], Field0104 = 0x01[7] (假設)
        if (Field0404?.Field != null)
            Field0404.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        // 注意：0x01[7] 可能需要特殊處理 Bank 選擇，可能不適合綁定
    }
    finally
    {
        _isUpdatingPwmFreq = false;
    }
}
```

**注意事項：**

- 第三階段功能可根據實際需求選擇性實作
- 建議優先實作使用頻率高的功能
- 複雜功能（如 Xp/Yp/Rp）可考慮延後或簡化

---

### 第四階段：測試與優化

**目標：** 全面測試、性能優化、文檔完善

**測試清單：**

| # | 測試項目 | 測試方法 | 預期結果 |
|---|---------|---------|---------|
| 4.1 | 無限迴圈測試 | 快速連續變更屬性 | 無例外、無卡頓 |
| 4.2 | 記憶體洩漏測試 | 長時間運行、監控記憶體 | 無洩漏 |
| 4.3 | UI 響應測試 | 變更屬性後檢查 UI | 即時更新 |
| 4.4 | 跨欄位依賴測試 | 變更 A 影響 B、B 影響 C | 正確連鎖 |
| 4.5 | 邊界值測試 | 設定極值、null、超出範圍 | 正確處理 |
| 4.6 | 晶片切換測試 | 切換不同晶片 | 正確重新綁定 |

**優化重點：**

1. **性能優化：**
   - 減少不必要的 PropertyChanged 通知
   - 批次更新多個欄位
   - 延遲更新 UI（Debounce）

2. **程式碼品質：**
   - 提取共用方法
   - 減少重複程式碼
   - 增加註解和文檔

3. **日誌優化：**
   - 區分 Debug/Information/Warning
   - 增加關鍵路徑日誌
   - 移除冗余日誌

**完成標準：**

- ✅ 所有單元測試通過
- ✅ 整合測試通過
- ✅ 性能達標（UI 響應 < 100ms）
- ✅ 無已知 Bug
- ✅ 文檔完整

---

## 七、關鍵技術挑戰

### 7.1 挑戰 1：無限迴圈防護

**問題描述：**

```
M8322Kp 變更
    ↓
OnM8322KpChanged() 觸發
    ↓
設定 Field0407.NumericValue
    ↓
觸發 Field0407.PropertyChanged
    ↓
OnFieldPropertyChanged() 觸發
    ↓
設定 M8322Kp = ...
    ↓
OnM8322KpChanged() 再次觸發 ← 迴圈！
```

**解決方案：Guard Flags**

```csharp
private bool _isUpdatingKp = false;

partial void OnM8322KpChanged(int? value)
{
    if (_isUpdatingKp) return; // ← 阻止迴圈
    _isUpdatingKp = true;
    try
    {
        // 更新位元
    }
    finally
    {
        _isUpdatingKp = false; // ← 務必在 finally 中重置
    }
}

private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    if (_isUpdatingKp) return; // ← 阻止迴圈
    _isUpdatingKp = true;
    try
    {
        // 更新 UI
    }
    finally
    {
        _isUpdatingKp = false;
    }
}
```

**最佳實踐：**

1. **每個雙向綁定都需要獨立的 guard flag**
2. **務必使用 try-finally 確保 flag 重置**
3. **在進入邏輯前檢查 flag，而非邏輯中**

---

### 7.2 挑戰 2：ItemList 變更後 UI 不更新

**問題描述：**

WPF ComboBox 在 ItemsSource 變更時，有時不會重新讀取 SelectedValue：

```csharp
// ❌ 直接設定 ItemList，ComboBox 可能不刷新
field.Field.ItemList = newList;
```

**解決方案：Null-Restore Pattern**

```csharp
// ✅ Null-Restore Pattern
var oldValue = field.Field.NumericValue;
field.Field.ItemList = newList;
field.Field.NumericValue = null;  // 強制解除綁定
field.Field.NumericValue = oldValue;  // 重新綁定

// 或呼叫 Refresh() 方法（如果 FieldModel 支援）
field.Field.Refresh();
```

**注意事項：**

1. **保存舊值：** 在更新 ItemList 前先保存當前選中的索引
2. **驗證範圍：** 恢復舊值前檢查是否仍在新列表範圍內
3. **避免觸發硬體寫入：** 確保設定 null 不會觸發暫存器寫入

---

### 7.3 挑戰 3：RegisterItemViewModel 與 FieldModel 的對應

**問題描述：**

新版架構沒有 BitModel/VariableModel 區分：

```csharp
// 舊版有明確的類型
BitModel bit = (BitModel)RegisterCollection.Get(0x04, 7);
VariableModel var = (VariableModel)RegisterCollection.Get(0x02, 3);

// 新版統一為 FieldModel
RegisterItemViewModel item = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(...);
FieldModel field = item.Field;  // 如何判斷類型？
```

**解決方案：透過 BitWidth 判斷**

```csharp
// 判斷是否為單位元（BitModel-like）
bool IsSingleBitField(RegisterItemViewModel? item)
{
    return item?.Field?.BitWidth == 1;
}

// 判斷是否為多位元（VariableModel-like）
bool IsMultiBitField(RegisterItemViewModel? item)
{
    return item?.Field?.BitWidth > 1;
}

// 使用範例
if (IsSingleBitField(Field0407))
{
    // 處理為 BinValue (0 或 1)
    uint binValue = Field0407.Field.NumericValue; // 0 or 1
}
else if (IsMultiBitField(Field0502))
{
    // 處理為 ItemList 索引
    uint index = Field0502.Field.NumericValue;
    object? selectedItem = Field0502.Field.ItemList?[(int)index];
}
```

**Helper 方法封裝：**

```csharp
private static class FieldHelper
{
    public static bool GetBinValue(RegisterItemViewModel? field)
    {
        return field?.Field?.NumericValue == 1;
    }

    public static void SetBinValue(RegisterItemViewModel? field, bool value)
    {
        if (field?.Field != null)
            field.Field.NumericValue = value ? 1u : 0u;
    }

    public static uint GetIndex(RegisterItemViewModel? field)
    {
        return field?.Field?.NumericValue ?? 0;
    }

    public static void SetIndex(RegisterItemViewModel? field, uint index)
    {
        if (field?.Field != null)
            field.Field.NumericValue = index;
    }
}
```

---

### 7.4 挑戰 4：欄位查找的時機問題

**問題描述：**

在 `UpdateBinding()` 執行前，所有 Field0XXX 屬性都是 null：

```csharp
public M8322caViewModel(...)
{
    // 此時 Field0407 = null
    // 無法在建構函式中設定綁定
}

// 只有在 ChipLoadedMessage 觸發後才會綁定
messenger.Register<ChipLoadedMessage>(this, (r, m) =>
{
    UpdateBinding(m.Value);
    // 此時 Field0407 才有值
});
```

**解決方案：延遲初始化**

```csharp
// 方案 A：在 UpdateBinding 中初始化所有動態綁定
public void UpdateBinding(string? chipName = null)
{
    // ... 原有綁定邏輯 ...

    // 新增：初始化動態綁定
    InitializeDynamicBindings();
}

private void InitializeDynamicBindings()
{
    // 初始化雙向綁定的初始值
    if (Field0407 != null && Field0A07 != null)
    {
        bool bit1 = Field0407.Field?.NumericValue == 1;
        bool bit0 = Field0A07.Field?.NumericValue == 1;
        M8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
    }

    // 初始化列表
    UpdateAlignSpeedList();
    UpdateOutputDutyChangeTimeList();
}

// 方案 B：使用 Lazy 初始化
private int? _m8322Kp;
public int? M8322Kp
{
    get
    {
        if (_m8322Kp == null && Field0407 != null && Field0A07 != null)
        {
            // 首次存取時計算初始值
            bool bit1 = Field0407.Field?.NumericValue == 1;
            bool bit0 = Field0A07.Field?.NumericValue == 1;
            _m8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        return _m8322Kp;
    }
    set => SetProperty(ref _m8322Kp, value);
}
```

---

### 7.5 挑戰 5：欄位地址映射不明確

**問題描述：**

文檔中提到的欄位名稱（如 `AlignCycleVar`, `AlignSpeed`）在新版中沒有對應的 Field0XXX 屬性：

```csharp
// 文檔中：
AlignCycleVar.Value  // 這是什麼欄位？對應哪個暫存器地址？

// M8322caViewModel 中：
Field0104  // 0x01[4] - 這是什麼欄位？
```

**解決方案：建立對應表**

需要從以下來源確認映射關係：

1. **M8322C_BitModel_VariableModel_Reference.md** 中的完整欄位對照表（附錄 A.0）
2. **MXXXX.json** 中的暫存器定義
3. **MxxxxViewModel.M8322.cs** 中的綁定代碼

**暫定對應表（需驗證）：**

| 邏輯名稱 | 可能對應的欄位 | 暫存器地址 | 用途 |
|---------|--------------|-----------|------|
| AlignCycleVar | ? | ? | Align cycle 選擇 |
| AlignSpeed | ? | ? | Target RPM speed |
| IpdSpeedVar | ? | ? | IPD speed 選擇 |
| OutputDutyChangeTime | ? | ? | Soft start time |
| M8322OptionSsDouble | Field0206 | 0x02[6] | Soft start double |
| FanCurveModeVar | Field0500 | 0x05[0:1] | Speed profile mode |
| Xp1Var | Field0502 | 0x05[2:6] | Input duty point 1 |
| Xp2Var | Field0600 | 0x06[0:3] | Input duty point 2 |
| Yp1Var | Field0700 | 0x07[0:5] | Output duty point 1 |
| Yp2Var | Field0800 | 0x08[0:5] | Output duty point 2 |
| Rp1Var | Field0900 | 0x09[0:5] | RP1 / XP3 (OOO) |
| Rp2Var | Field0A00 | 0x0A[0:5] | RP2 / YP3 (OOO) |

**建議：**

1. 在實作前先完整建立欄位對應表
2. 在 XAML 或 UI 層添加註解標示欄位用途
3. 建立 Helper 方法封裝常用欄位存取

---

## 八、實作清單

### 8.1 需要新增的元素

#### A. 屬性定義

```csharp
// === 雙向綁定 UI 屬性 ===
[ObservableProperty] private int? _m8322Kp;
[ObservableProperty] private int? _m8322PwmFrequencySelectedIndex;
[ObservableProperty] private int? _m8322AccelerationStability;
[ObservableProperty] private int? _m8322IpdDetectionCurrent;
[ObservableProperty] private int? _m8322FloatingPhase;
[ObservableProperty] private int? _m8322IpdClLevelValue;
[ObservableProperty] private int? _startupMode;

// === 計算屬性 ===
[ObservableProperty] private decimal? _m8322Rpm1Setting;
[ObservableProperty] private decimal? _m8322Rpm2Setting;
[ObservableProperty] private decimal? _m8322RunStartPoint;
[ObservableProperty] private decimal? _m8322RunStopPoint;
[ObservableProperty] private decimal? _m8322Close2OpenPoint;
[ObservableProperty] private decimal? _m8322Open2ClosePoint;

// === 列表屬性 ===
[ObservableProperty] private List<object?>? _targetRpmSpeedList;

// === Guard Flags ===
private bool _isUpdatingKp = false;
private bool _isUpdatingPwmFreq = false;
private bool _isUpdatingAccelStability = false;
private bool _isUpdatingIpdCurrent = false;
private bool _isUpdatingFloatingPhase = false;
private bool _isUpdatingIpdClLevel = false;
private bool _isUpdatingStartupMode = false;
private bool _isUpdatingAlignSpeed = false;
private bool _isUpdatingOutputDuty = false;
```

#### B. Partial Void 方法

```csharp
partial void OnM8322KpChanged(int? value);
partial void OnM8322PwmFrequencySelectedIndexChanged(int? value);
partial void OnM8322AccelerationStabilityChanged(int? value);
partial void OnM8322IpdDetectionCurrentChanged(int? value);
partial void OnM8322FloatingPhaseChanged(int? value);
partial void OnM8322IpdClLevelValueChanged(int? value);
partial void OnStartupModeChanged(int? value);
```

#### C. 更新方法

```csharp
private void UpdateAlignSpeedList();
private void UpdateOutputDutyChangeTimeList();
private void UpdateIpdSpeedList();
private void UpdateFgRatioList();
private void UpdateRpmSettings();
private void UpdateSpeedCurvePoints();
private void UpdateXpYpRpLists();
private void InitializeDynamicBindings();
```

#### D. Helper 方法

```csharp
private static bool IsSingleBitField(RegisterItemViewModel? item);
private static bool IsMultiBitField(RegisterItemViewModel? item);
private static bool GetBinValue(RegisterItemViewModel? field);
private static void SetBinValue(RegisterItemViewModel? field, bool value);
private static uint GetIndex(RegisterItemViewModel? field);
private static void SetIndex(RegisterItemViewModel? field, uint index);
```

---

### 8.2 需要修改的現有方法

#### A. UpdateBinding()

```csharp
public void UpdateBinding(string? chipName = null)
{
    // ... 原有邏輯 ...

    // === 新增：初始化動態綁定 ===
    if (HasFields)
    {
        InitializeDynamicBindings();
    }
}
```

#### B. OnFieldPropertyChanged()

```csharp
private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    if (sender is not FieldModel field) return;

    // === 原有邏輯：日誌記錄 ===
    if (e.PropertyName == nameof(FieldModel.Value) ||
        e.PropertyName == nameof(FieldModel.NumericValue))
    {
        _logger.Information($"[M8322CA] Field Changed: {field.Name}...");
    }

    // === 新增：雙向綁定邏輯 ===
    if (e.PropertyName == nameof(FieldModel.NumericValue))
    {
        HandleBidirectionalBindings(sender);
        HandleDynamicListUpdates(sender);
        HandleDependencyCalculations(sender);
    }

    // === 原有邏輯：列表變更強制刷新 ===
    if (e.PropertyName == nameof(FieldModel.ComboBoxList) ||
        e.PropertyName == nameof(FieldModel.ItemList))
    {
        _logger.Debug($"[M8322CA] List updated for {field.Name}, forcing value refresh...");
        field.Refresh();
    }
}
```

#### C. 新增分發方法

```csharp
private void HandleBidirectionalBindings(object? sender)
{
    // M8322Kp
    if (!_isUpdatingKp &&
        (sender == Field0407?.Field || sender == Field0A07?.Field))
    {
        // ... 更新 M8322Kp
    }

    // M8322IpdClLevelValue
    if (!_isUpdatingIpdClLevel &&
        (sender == Field0F02?.Field || sender == Field0D03?.Field))
    {
        // ... 更新 M8322IpdClLevelValue
    }

    // ... 其他雙向綁定
}

private void HandleDynamicListUpdates(object? sender)
{
    // AlignSpeed List
    if (sender == FieldXXX?.Field) // AlignCycleVar
    {
        UpdateAlignSpeedList();
    }

    // OutputDutyChangeTime List
    if (sender == Field0206?.Field) // M8322OptionSsDouble
    {
        UpdateOutputDutyChangeTimeList();
    }

    // ... 其他列表更新
}

private void HandleDependencyCalculations(object? sender)
{
    // RPM Settings
    if (sender == Field0900?.Field || sender == Field0A00?.Field)
    {
        UpdateRpmSettings();
    }

    // Speed Curve Points
    if (sender == Field0502?.Field || sender == Field0600?.Field)
    {
        UpdateSpeedCurvePoints();
    }

    // ... 其他依賴計算
}
```

---

### 8.3 程式碼組織建議

**檔案結構建議：**

```
M8322caViewModel.cs
├─ [Region: Fields and Properties]
│  ├─ 原有的 34 個 Field0XXX 屬性
│  ├─ 新增的 UI 屬性（M8322Kp, M8322Rpm1Setting 等）
│  └─ Guard flags
│
├─ [Region: Constructor and Initialization]
│  ├─ 建構函式
│  ├─ UpdateBinding()
│  └─ InitializeDynamicBindings()
│
├─ [Region: Bidirectional Bindings]
│  ├─ Partial void methods（OnM8322KpChanged 等）
│  └─ HandleBidirectionalBindings()
│
├─ [Region: Dynamic List Updates]
│  ├─ UpdateAlignSpeedList()
│  ├─ UpdateOutputDutyChangeTimeList()
│  ├─ UpdateIpdSpeedList()
│  ├─ UpdateFgRatioList()
│  ├─ UpdateXpYpRpLists()
│  └─ HandleDynamicListUpdates()
│
├─ [Region: Dependency Calculations]
│  ├─ UpdateRpmSettings()
│  ├─ UpdateSpeedCurvePoints()
│  └─ HandleDependencyCalculations()
│
├─ [Region: Event Handlers]
│  ├─ OnFieldPropertyChanged()
│  ├─ DetachAllLoggers()
│  └─ AttachAllLoggers()
│
├─ [Region: Helper Methods]
│  ├─ IsSingleBitField()
│  ├─ GetBinValue() / SetBinValue()
│  ├─ GetIndex() / SetIndex()
│  ├─ LogMissingFields()
│  ├─ ClearAllFields()
│  └─ CountActiveFields()
│
└─ [Region: Field Helpers (Static)]
   └─ FieldHelper 靜態類別
```

---

## 九、測試計劃

### 9.1 單元測試

#### A. 雙向綁定測試

```csharp
[TestFixture]
public class M8322caViewModel_BidirectionalBinding_Tests
{
    [Test]
    public void M8322Kp_UIToBits_ShouldUpdateBothBits()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");

        // Act
        viewModel.M8322Kp = 3; // 11 in binary

        // Assert
        Assert.AreEqual(1u, viewModel.Field0407.Field.NumericValue, "Bit1 should be 1");
        Assert.AreEqual(1u, viewModel.Field0A07.Field.NumericValue, "Bit0 should be 1");
    }

    [Test]
    public void M8322Kp_BitsToUI_ShouldUpdateUI()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");

        // Act
        viewModel.Field0407.Field.NumericValue = 1; // Bit1
        viewModel.Field0A07.Field.NumericValue = 0; // Bit0

        // Assert
        Assert.AreEqual(2, viewModel.M8322Kp, "UI should be 10 binary = 2");
    }

    [Test]
    public void M8322Kp_RapidChanges_ShouldNotCauseInfiniteLoop()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");

        // Act
        for (int i = 0; i < 100; i++)
        {
            viewModel.M8322Kp = i % 4;
        }

        // Assert
        Assert.Pass("No infinite loop detected");
    }
}
```

#### B. 列表更新測試

```csharp
[TestFixture]
public class M8322caViewModel_DynamicList_Tests
{
    [Test]
    public void AlignSpeedList_WhenAlignCycleChanges_ShouldUpdateList()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");

        // Assume AlignCycleField.ItemList = [16, 32, 64, 128]
        // Act
        viewModel.AlignCycleField.Field.NumericValue = 1; // 選擇 32

        // Assert
        Assert.IsNotNull(viewModel.TargetRpmSpeedList);
        Assert.AreEqual(8, viewModel.TargetRpmSpeedList.Count);
        Assert.AreEqual(32 * 6 * 4, viewModel.TargetRpmSpeedList[0]); // 768
    }

    [Test]
    public void OutputDutyList_WhenSsDoubleChanges_ShouldSwitchList()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");
        var outputDutyField = viewModel.OutputDutyField;

        // Act: Set SsDouble = OFF
        viewModel.Field0206.Field.NumericValue = 0;

        // Assert
        Assert.AreEqual(8, outputDutyField.Field.ItemList.Count);
        Assert.AreEqual(0.5, outputDutyField.Field.ItemList[0]);

        // Act: Set SsDouble = ON
        viewModel.Field0206.Field.NumericValue = 1;

        // Assert
        Assert.AreEqual(8, outputDutyField.Field.ItemList.Count);
        Assert.AreEqual(1, outputDutyField.Field.ItemList[0]);
    }
}
```

#### C. 依賴計算測試

```csharp
[TestFixture]
public class M8322caViewModel_Calculations_Tests
{
    [Test]
    public void RpmSettings_WhenRpValuesChange_ShouldRecalculate()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");

        // Act
        viewModel.Field0900.Field.NumericValue = 10; // Rp1
        viewModel.Field0A00.Field.NumericValue = 20; // Rp2

        // Assert
        Assert.IsNotNull(viewModel.M8322Rpm1Setting);
        Assert.IsNotNull(viewModel.M8322Rpm2Setting);
        // 驗證計算公式
    }
}
```

---

### 9.2 整合測試

#### A. 完整流程測試

```csharp
[TestFixture]
public class M8322caViewModel_Integration_Tests
{
    [Test]
    public void CompleteFlow_LoadChip_BindFields_ChangeValues()
    {
        // Arrange
        var viewModel = CreateViewModelWithRealDependencies();

        // Act: 載入晶片
        viewModel.UpdateBinding("m8322ca");

        // Assert: 確認欄位綁定成功
        Assert.IsTrue(viewModel.HasFields);
        Assert.AreEqual(34, viewModel.CountActiveFields());

        // Act: 變更 UI 屬性
        viewModel.M8322Kp = 2;

        // Assert: 確認位元已更新
        Assert.AreEqual(1u, viewModel.Field0407.Field.NumericValue);
        Assert.AreEqual(0u, viewModel.Field0A07.Field.NumericValue);

        // Act: 變更位元
        viewModel.Field0A07.Field.NumericValue = 1;

        // Assert: 確認 UI 已更新
        Assert.AreEqual(3, viewModel.M8322Kp);
    }

    [Test]
    public void ChipSwitch_ShouldRebindCorrectly()
    {
        // Arrange
        var viewModel = CreateViewModelWithRealDependencies();
        viewModel.UpdateBinding("m8322ca");

        // Act: 切換到其他晶片
        viewModel.UpdateBinding("m8421ca");

        // Assert: 欄位應清除
        Assert.IsFalse(viewModel.HasFields);

        // Act: 切換回 M8322CA
        viewModel.UpdateBinding("m8322ca");

        // Assert: 欄位應重新綁定
        Assert.IsTrue(viewModel.HasFields);
    }
}
```

#### B. 性能測試

```csharp
[TestFixture]
public class M8322caViewModel_Performance_Tests
{
    [Test]
    public void RapidChanges_ShouldCompleteInReasonableTime()
    {
        // Arrange
        var viewModel = CreateViewModel();
        viewModel.UpdateBinding("m8322ca");
        var stopwatch = Stopwatch.StartNew();

        // Act: 快速變更 1000 次
        for (int i = 0; i < 1000; i++)
        {
            viewModel.M8322Kp = i % 4;
            viewModel.M8322IpdClLevelValue = i % 4;
        }

        stopwatch.Stop();

        // Assert: 應在 1 秒內完成
        Assert.Less(stopwatch.ElapsedMilliseconds, 1000);
    }
}
```

---

### 9.3 手動測試清單

| # | 測試項目 | 操作步驟 | 預期結果 |
|---|---------|---------|---------|
| 1 | 載入 M8322CA 晶片 | 1. 啟動應用程式<br>2. 選擇 M8322CA 晶片 | 所有欄位正確綁定，HasFields=true |
| 2 | M8322Kp 雙向綁定 | 1. 變更 M8322Kp ComboBox<br>2. 觀察 0x04[7] 和 0x0A[7] | 位元正確更新 |
| 3 | M8322Kp 反向綁定 | 1. 手動變更 0x04[7]<br>2. 觀察 M8322Kp ComboBox | UI 正確更新 |
| 4 | AlignSpeed List 更新 | 1. 變更 AlignCycle<br>2. 觀察 AlignSpeed ComboBox | 列表內容正確變更 |
| 5 | OutputDuty List 切換 | 1. 切換 OptionSsDouble<br>2. 觀察 OutputDutyChangeTime | 列表在兩組值間切換 |
| 6 | RPM Settings 計算 | 1. 變更 Rp1/Rp2<br>2. 觀察 RPM1/RPM2 顯示 | 數值正確計算 |
| 7 | 快速連續變更 | 1. 快速點擊不同選項<br>2. 觀察 UI 響應 | 無卡頓、無錯誤 |
| 8 | 晶片切換 | 1. 切換到 M8421<br>2. 再切換回 M8322CA | 欄位正確重新綁定 |
| 9 | 記憶體洩漏檢查 | 1. 長時間運行<br>2. 監控記憶體使用 | 記憶體穩定 |
| 10 | 日誌驗證 | 1. 執行各種操作<br>2. 檢查日誌輸出 | 日誌完整、無錯誤 |

---

## 十、時間與工作量評估

### 10.1 分階段時間估計

| 階段 | 功能 | 估計時間 | 測試時間 | 總計 |
|------|------|---------|---------|------|
| **第一階段** | 核心雙向綁定 | 2 小時 | 1 小時 | 3 小時 |
| **第二階段** | 動態列表變更 | 2 小時 | 1 小時 | 3 小時 |
| **第三階段** | 擴展功能 | 4-6 小時 | 2 小時 | 6-8 小時 |
| **第四階段** | 測試與優化 | - | 2 小時 | 2 小時 |
| **文檔** | 註解、README | 1 小時 | - | 1 小時 |
| **總計** | - | **9-11 小時** | **6 小時** | **15-17 小時** |

### 10.2 程式碼量估計

| 階段 | 新增行數 | 修改行數 | 總計 |
|------|---------|---------|------|
| 第一階段 | 150 | 30 | 180 |
| 第二階段 | 100 | 20 | 120 |
| 第三階段 | 300 | 40 | 340 |
| 測試程式碼 | 200 | - | 200 |
| 註解與文檔 | 100 | - | 100 |
| **總計** | **850** | **90** | **940** |

### 10.3 里程碑規劃

| 里程碑 | 完成標準 | 預計完成日期 |
|--------|---------|-------------|
| M1: 核心綁定完成 | M8322Kp 和 IpdClLevel 雙向綁定運作正常 | Day 1 |
| M2: 列表更新完成 | AlignSpeed 和 OutputDuty 列表動態更新 | Day 2 |
| M3: 擴展功能完成 | 其他位元映射和計算屬性完成 | Day 3-4 |
| M4: 測試通過 | 所有單元測試和整合測試通過 | Day 5 |
| M5: 正式發布 | 文檔完整、程式碼審查通過 | Day 5 |

---

## 十一、風險評估與緩解

### 11.1 技術風險

| 風險 | 影響 | 機率 | 緩解措施 |
|------|------|------|---------|
| 無限迴圈未完全防護 | 高 | 中 | 嚴格使用 guard flags，充分測試 |
| UI 不更新 | 中 | 中 | 使用 Null-Restore Pattern |
| 欄位映射錯誤 | 高 | 低 | 建立完整對應表，逐一驗證 |
| 性能問題 | 中 | 低 | 性能測試，必要時加入 Debounce |
| 記憶體洩漏 | 中 | 低 | 正確解除事件訂閱，長時間測試 |

### 11.2 專案風險

| 風險 | 影響 | 機率 | 緩解措施 |
|------|------|------|---------|
| 時間不足 | 中 | 中 | 分階段實作，優先核心功能 |
| 需求變更 | 中 | 中 | 模組化設計，易於調整 |
| 測試不充分 | 高 | 中 | 自動化測試，測試覆蓋率 > 80% |
| 文檔不完整 | 低 | 低 | 邊寫邊註解，最後統一整理 |

---

## 十二、決策記錄

### 12.1 架構決策

**決策 1：採用適應性移植而非完全移植**

- **理由：** GmtTestToolV1 和 GmtTestTool 架構差異巨大
- **選擇：** 重用業務邏輯，適配新架構
- **替代方案：** 完全重寫（時間成本過高）

**決策 2：使用 Guard Flags 而非 SemaphoreSlim**

- **理由：** 單執行緒環境，bool 效能更好
- **選擇：** 每個雙向綁定使用獨立 bool flag
- **替代方案：** SemaphoreSlim（過度設計）

**決策 3：延遲初始化動態綁定**

- **理由：** Field0XXX 屬性在 UpdateBinding 前為 null
- **選擇：** 在 UpdateBinding 末尾初始化
- **替代方案：** Lazy 初始化（複雜度較高）

### 12.2 優先級決策

**決策 4：第三階段為選擇性實作**

- **理由：** 部分功能使用頻率低
- **選擇：** 完成第一、二階段後評估需求
- **替代方案：** 全部實作（時間成本高）

---

## 十三、參考資料

### 13.1 內部文檔

1. `docs\M8322_Dynamic_Binding_Analysis.md` - 完整動態綁定規格
2. `docs\M8322C_BitModel_VariableModel_Reference.md` - M8322C 欄位參考
3. `docs\WPF_DI_DataContext綁定機制.md` - WPF DI 架構
4. `CLAUDE.md` - 專案架構總覽

### 13.2 相關程式碼

1. `ViewModels\M8322caViewModel.cs` (269 行) - 目標實作位置
2. `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXX\ViewModels\M8322\MxxxxViewModel.M8322.cs` (2956 行) - 參考實作
3. `Helpers\RegisterLookupHelper.cs` - 欄位查找工具
4. `Models\RegisterModel.cs` - Register/Field 模型定義

### 13.3 外部資源

1. [CommunityToolkit.Mvvm 文檔](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/)
2. [WPF Data Binding 最佳實踐](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/data/)
3. [PropertyChanged.Fody](https://github.com/Fody/PropertyChanged) - 替代方案參考

---

## 十四、下一步行動

### 14.1 實作前準備

1. **建立欄位對應表**
   - 從 MXXXX.json 提取所有欄位定義
   - 建立 Field0XXX → 邏輯名稱的對應
   - 驗證所有 34 個欄位的用途

2. **建立測試分支**
   ```bash
   git checkout -b feature/m8322ca-dynamic-binding
   ```

3. **建立測試專案**（如果尚未存在）
   ```bash
   dotnet new nunit -n GmtTestToolV1.Tests
   dotnet sln add GmtTestToolV1.Tests
   ```

4. **設定開發環境**
   - 確認 .NET 9.0 SDK 已安裝
   - 確認所有 NuGet 套件最新
   - 設定 IDE 斷點和日誌輸出

### 14.2 實作檢查清單

#### 第一階段檢查清單

- [ ] 新增 M8322Kp 屬性和 guard flag
- [ ] 實作 OnM8322KpChanged() partial void
- [ ] 在 OnFieldPropertyChanged 中處理 Kp 位元變更
- [ ] 撰寫 M8322Kp 單元測試
- [ ] 驗證無無限迴圈
- [ ] 新增 M8322IpdClLevelValue 屬性和 guard flag
- [ ] 實作 OnM8322IpdClLevelValueChanged() partial void
- [ ] 在 OnFieldPropertyChanged 中處理 IpdClLevel 位元變更
- [ ] 撰寫 M8322IpdClLevelValue 單元測試
- [ ] 驗證無無限迴圈
- [ ] 手動測試雙向綁定
- [ ] 提交 Commit

#### 第二階段檢查清單

- [ ] 確認 AlignCycleVar 和 AlignSpeed 對應欄位
- [ ] 實作 UpdateAlignSpeedList() 方法
- [ ] 實作 Null-Restore Pattern
- [ ] 在 OnFieldPropertyChanged 中觸發更新
- [ ] 撰寫 AlignSpeed 單元測試
- [ ] 確認 M8322OptionSsDouble 和 OutputDutyChangeTime 對應欄位
- [ ] 實作 UpdateOutputDutyChangeTimeList() 方法
- [ ] 在 OnFieldPropertyChanged 中觸發更新
- [ ] 撰寫 OutputDuty 單元測試
- [ ] 手動測試列表動態更新
- [ ] 提交 Commit

#### 第三階段檢查清單

- [ ] 評估需求優先級
- [ ] 實作 PWM Frequency 綁定
- [ ] 實作 Acceleration Stability 綁定
- [ ] 實作 IPD Detection Current 綁定
- [ ] 實作 Floating Phase 綁定
- [ ] 實作 RPM Settings 計算
- [ ] 實作 Speed Curve Points 計算
- [ ] 實作 IpdSpeed List 更新
- [ ] （可選）實作 Xp/Yp/Rp Lists 更新
- [ ] 撰寫所有單元測試
- [ ] 手動測試所有功能
- [ ] 提交 Commit

#### 第四階段檢查清單

- [ ] 執行所有單元測試
- [ ] 執行整合測試
- [ ] 執行性能測試
- [ ] 執行記憶體洩漏測試
- [ ] 程式碼審查
- [ ] 優化日誌輸出
- [ ] 增加註解和文檔
- [ ] 更新 README.md
- [ ] 最終提交和合併

---

## 十五、常見問題 (FAQ)

### Q1: 為什麼不直接移植 MxxxxViewModel.M8322.cs 的程式碼？

**A:** 因為兩個專案的架構根本不同：

- **舊版** 使用 BitModel/VariableModel 直接操作暫存器
- **新版** 使用 RegisterItemViewModel 封裝，透過 Messenger 通訊
- 完全移植會破壞新版的設計原則

### Q2: Guard Flags 是否會影響性能？

**A:** 影響微乎其微：

- Bool 檢查只需 1-2 個 CPU 指令
- 與 UI 更新和暫存器操作相比，開銷可忽略
- 實測顯示 1000 次變更在 1 秒內完成

### Q3: 如果找不到對應的 FieldXXX 怎麼辦？

**A:** 三種解決方案：

1. **新增綁定：** 在 UpdateBinding() 中新增對應的 FieldXXX 屬性
2. **動態查找：** 使用 RegisterLookupHelper 即時查找（性能較差）
3. **調整需求：** 確認該功能是否真的需要

### Q4: 如何確認雙向綁定沒有迴圈？

**A:** 三層驗證：

1. **靜態檢查：** 確認所有路徑都有 guard flag 檢查
2. **單元測試：** 快速連續變更 1000 次，確認無例外
3. **日誌追蹤：** 觀察日誌，確認沒有重複觸發

### Q5: Null-Restore Pattern 為什麼有效？

**A:** WPF 綁定機制：

- ComboBox 在 ItemsSource 變更時，不一定重新讀取 SelectedValue
- 設定 SelectedValue = null 會解除綁定
- 再設回原值會重新建立綁定，強制刷新 UI

### Q6: 如何處理欄位不存在的情況？

**A:** 防禦性編程：

```csharp
if (Field0407?.Field != null)
{
    Field0407.Field.NumericValue = value;
}
else
{
    _logger.Warning("[M8322CA] Field0407 not found, skipping update");
}
```

### Q7: 是否需要實作所有 16 種動態綁定？

**A:** 不一定：

- **必須：** 第一階段（核心功能）
- **建議：** 第二階段（重要功能）
- **可選：** 第三階段（擴展功能）

根據實際使用情況評估。

---

## 十六、總結

### 16.1 核心要點

1. **漸進式實作** - 分階段、分優先級實作，避免一次性過度開發
2. **適應性移植** - 保留新架構，適配舊版邏輯
3. **防護機制** - Guard Flags 和 Null-Restore Pattern 是關鍵
4. **充分測試** - 單元測試 + 整合測試 + 手動測試
5. **文檔完整** - 註解、日誌、README 同步更新

### 16.2 成功標準

- ✅ 所有雙向綁定正常運作
- ✅ 所有列表動態更新正常
- ✅ 無無限迴圈或性能問題
- ✅ 測試覆蓋率 > 80%
- ✅ 文檔完整、易於維護

### 16.3 後續維護

1. **新增綁定：** 參考本文檔的模式
2. **修改綁定：** 檢查 guard flag 是否正確
3. **除錯：** 善用日誌追蹤綁定流程
4. **優化：** 定期審查性能瓶頸

---

**文件結束**

**下一步：** 請確認實作範圍和優先級，準備開始編碼。
