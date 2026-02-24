# Speed Curve — Backend / Code-Behind Guide (M8322CA & M8314AA)

本文件為速度曲線模組的**後端邏輯開發者指南**，涵蓋 M8322CA 和 M8314AA 兩款晶片的暫存器對應、轉換公式、繪圖演算法、起停轉邏輯、RPM 計算、動態綁定、欄位重新命名與 V0 參考實作。

> **前端 UI**（Canvas 佈局、XAML 規則、拖曳、下拉選單規格、座標參考）請參閱 [M8322CA_SPEED_CURVE_GUIDE.md](M8322CA_SPEED_CURVE_GUIDE.md)

**Consolidated from:**
- `M8322CA_SPEED_CURVE_DOCUMENTATION.md`
- `M8322_RPM_Calculation_Logic.md`
- `M8322_Dynamic_Binding_Analysis.md`
- `M8322CA_Speed_Curve_Dynamic_Dropdown Lists.md` (formulas, triggers, init order)
- `M8322_GUI_Speed_Curve_統整.md` (register tables, plotting algorithms, examples, V0 analysis)

---

## Table of Contents

1. [Register & Field Reference](#1-register--field-reference)
2. [Conversion Formulas](#2-conversion-formulas)
3. [Start/Stop & Close/Open Transition Points](#3-startstop--closeopen-transition-points)
4. [Plotting Algorithms](#4-plotting-algorithms)
5. [RPM Calculation](#5-rpm-calculation)
6. [Calculation Examples](#6-calculation-examples)
7. [Dynamic Binding & Runtime Behavior](#7-dynamic-binding--runtime-behavior)
8. [Field Renaming Logic](#8-field-renaming-logic)
9. [Implementation Details & Validation](#9-implementation-details--validation)
10. [Snapshot Save/Load for RPM Settings](#10-snapshot-saveload-for-rpm-settings)
11. [Appendix A: Initialization Order & Triggers](#appendix-a-initialization-order--triggers)
12. [Appendix B: V0 Reference Implementation](#appendix-b-v0-reference-implementation)

---

## 1. Register & Field Reference

### 1.1 M8322CA Register Mapping

| 參數 | 暫存器 | 位元 | ViewModel 欄位 | 原始值範圍 | 說明 |
|:---|:---:|:---:|:---|:---:|:---|
| **FanCurveMode** | 0x05 | [1:0] | `Field0500` | 0-3 | 速度曲線模式選擇 |
| **XP1** | 0x05 | [7:2] | `Field0502` | 0-31 | 輸入端第 1 轉折點 |
| **XP2** | 0x06 | [3:0] | `Field0600` | 0-15 | 輸入端第 2 轉折點 |
| **XP1 Min Mode** | 0x06 | [4] | `Field0604` | 0-1 | 0=Shutdown, 1=Min Mode |
| **YP1** | 0x07 | [5:0] | `Field0700` | 0-63 | 輸出端第 1 轉折點 |
| **YP2** | 0x08 | [5:0] | `Field0800` | 0-63 | 輸出端第 2 轉折點 |
| **XP1 Shutdown Mode (%)** | 0x08 | [7:6] | `Field0806` | 0-3 | Shutdown 模式起轉閾值 |
| **RP1** | 0x09 | [5:0] | `Field0900` | 0-63 | 閉環速度 1 / OOO 模式的 XP3 |
| **RP2** | 0x0A | [5:0] | `Field0A00` | 0-63 | 閉環速度 2 / OOO 模式的 YP3 |
| **SO Type** | 0x04 | [2:0] | `Field0400` | — | 速度輸出類型（影響 RPM 計算） |
| **FG Ratio** | 0x0B | [7:2] | `Field0B02` | 0-63 | FG 比率（RPM 下拉選單的 backing register） |

### 1.2 M8314AA Register Mapping

| 參數 | 暫存器 | 位元 | ViewModel 欄位 | 原始值範圍 | 說明 |
|:---|:---:|:---:|:---|:---:|:---|
| **FanCurveMode** | 0x04 | [1:0] | `Field0400` | 0-3 | 速度曲線模式選擇 |
| **XP1** | 0x03 | [7:3] | `Field0303` | 0-31 | 輸入端第 1 轉折點 |
| **XP2** | 0x04 | [5:2] | `Field0402` | 0-15 | 輸入端第 2 轉折點 |
| **XP1 Min Mode** | 0x04 | [6] | `Field0406` | 0-1 | 0=Shutdown, 1=Min Mode |
| **YP1** | 0x05 | [4:0] | `Field0500` | 0-31 | 輸出端第 1 轉折點 (**5-bit**) |
| **YP2/RP3** | 0x06 | [4:0] | `Field0600` | 0-31 | 輸出端第 2 轉折點 (**5-bit**) |
| **XP1 Shutdown Mode (%)** | 0x08 | [7:6] | `Field0806` | 0-3 | Shutdown 模式起轉閾值 |
| **RP1/XP3** | 0x07 | [5:0] | `Field0700` | 0-63 | 閉環速度 1 / OOO 模式的 XP3 |
| **RP2/YP3** | 0x08 | [5:0] | `Field0800` | 0-62 | 閉環速度 2 / OOO 模式的 YP3 (**63 items**) |
| **SO Type** | 0x03 | [0] | `Field0300` | — | 速度輸出類型 |
| **FG Ratio** | 0x09 | [5:0] | `Field0900` | 0-63 | FG 比率（固定 soValue=4） |

### 1.3 Register Address Comparison

| Parameter | M8322CA Field | M8322CA Reg | M8314AA Field | M8314AA Reg | Difference |
|:---|:---|:---|:---|:---|:---|
| Mode | `Field0500` | 0x05[1:0] | `Field0400` | 0x04[1:0] | Address |
| XP1 | `Field0502` | 0x05[7:2] | `Field0303` | 0x03[7:3] | Address |
| XP2 | `Field0600` | 0x06[3:0] | `Field0402` | 0x04[5:2] | Address |
| Min Mode | `Field0604` | 0x06[4] | `Field0406` | 0x04[6] | Address |
| YP1 | `Field0700` | 0x07[5:0] 6-bit | `Field0500` | 0x05[4:0] **5-bit** | **Address + Width** |
| YP2 | `Field0800` | 0x08[5:0] 6-bit | `Field0600` | 0x06[4:0] **5-bit** | **Address + Width** |
| XP1 Shutdown | `Field0806` | 0x08[7:6] | `Field0806` | 0x08[7:6] | Same |
| RP1 | `Field0900` | 0x09[5:0] | `Field0700` | 0x07[5:0] | Address |
| RP2 | `Field0A00` | 0x0A[5:0] 64 items | `Field0800` | 0x08[5:0] **63 items** | **Address + Count** |
| SO Type | `Field0400` | 0x04[2:0] | `Field0300` | 0x03[0] | Address |
| FG Ratio | `Field0B02` | 0x0B[7:2] | `Field0900` | 0x09[5:0] | Address |

### 1.4 File Reference

| Layer | M8322CA | M8314AA |
|---|---|---|
| Base class | `ViewModels/Base/M8322ViewModelBase.cs` | `ViewModels/Base/M8314ViewModelBase.cs` |
| ViewModel | `ViewModels/M8322caViewModel.cs` | `ViewModels/M8314aaViewModel.cs` |
| Field binding | `Helpers/RegisterLookupHelper.cs` | `Helpers/RegisterLookupHelper.cs` |
| ComboBoxDataModel | `Models/RegisterModel.cs` | `Models/RegisterModel.cs` |
| XAML views | `Views/M8322ca/SpeedCurve*.xaml` | `Views/M8314aa/SpeedCurve*.xaml` |
| Code-behind | `Views/M8322ca/SpeedCurve*.xaml.cs` | `Views/M8314aa/SpeedCurve*.xaml.cs` |

---

## 2. Conversion Formulas

### 2.1 M8322CA Standard Mode Formulas (COO, CCO, COP)

| 參數 | 公式 | 值域 |
|:---|:---|:---|
| **XP1** | `val × 1.564` | 0.000 ~ 48.484 |
| **XP2** | `val × 3.128 + 53.08` | 53.080 ~ 99.992 |
| **YP1** | `val × 0.782` | 0.000 ~ 49.266 |
| **YP2** | `val × 0.782 + 50.734` | 50.734 ~ 99.940 |
| **RP1** | `val × 0.782` | 0.000 ~ 49.266 |
| **RP2** | `val × 0.782 + 50.734` | 50.734 ~ 99.940 |

其中 `val` 為暫存器的原始整數值（`NumericValue`）。

#### XP1 Shutdown Mode (%) — Standard

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 0 |
| 1 | 3.125 |
| 2 | 6.25 |
| 3 | 9.375 |

公式：`val × 3.125`

### 2.2 M8322CA OOO Mode Formulas (Inverted/Remapped)

OOO 模式啟用條件：`Field0500 == 2` **且** 晶片為 M8322C 系列。

| 參數 | 原暫存器 | OOO 公式 | 說明 |
|:---|:---:|:---|:---|
| **XP1** | Field0502 | `val × 1.564` | 與標準模式相同 |
| **XP2** | Field0600 | `75 - (15 - val) × 3.128` | **Base 75，反轉** |
| **XP3** | Field0900 | `100 - (63 - val) × 0.782` | **RP1 重映射為 XP3** |
| **YP1** | Field0700 | `val × 0.782` | 與標準模式相同 |
| **YP2** | Field0800 | `75 - (63 - val) × 0.782` | **Base 75，反轉** |
| **YP3** | Field0A00 | `val × 0.782 + 50.734` | **RP2 重映射為 YP3** |

#### XP1 Shutdown Mode (%) — M8322CA OOO

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 7.82 |
| 1 | 4.695 |
| 2 | 1.57 |
| 3 | 0 |

自訂遞減列表 `{7.82, 4.695, 1.57, 0}`，**非線性**。

### 2.3 M8314AA Formula Differences

M8314AA shares the same XP1, XP2, RP1, RP2 formulas as M8322CA but differs in YP1 and YP2 due to bit width differences:

| Parameter | M8322CA Formula | M8314AA Formula | Difference |
|:---|:---|:---|:---|
| XP1 | val × 1.564 | val × 1.564 | Same |
| XP2 | val × 3.128 + 53.08 | val × 3.128 + 53.08 | Same |
| **YP1** | val × 0.782 (64 items) | **val × 1.564** (32 items) | **Step doubled** |
| **YP2** | val × 0.782 + 50.734 (64 items) | **val × 1.564 + 51.52** (32 items) | **Step and offset differ** |
| RP1 | val × 0.782 | val × 0.782 | Same |
| **RP2** | val × 0.782 + 50.734 (64 items) | **val × 0.782 + offset** (63 items) | **CCC: offset=25.71; COO/CCO: offset=50.73** |
| **Min Duty** | yp1 × 0.782 × 0.5 | **yp1 × 1.564 × 0.5 = yp1 × 0.782** | **Input step differs** |

### 2.4 M8314AA OOO Mode Differences

| Parameter | M8322CA OOO | M8314AA OOO |
|:---|:---|:---|
| **XP2** | 75 - (15 - val) × 3.128 | **val × 3.128 + 28.05** |
| **YP2** | 75 - (63 - val) × 0.782 | **val × 1.564 + 26.49** |
| **XP3** | 100 - (63 - val) × 0.782 | **val × 0.782 + 50.73** |
| **YP3** | val × 0.782 + 50.734 | **val × 0.782 + 50.73** |
| **XP1 Shutdown** | Fixed list {7.82, 4.695, 1.57, 0} | **Same dynamic XP1-based list as standard modes** |

### 2.5 M8314AA ItemList Generation

```
標準模式：
  XP1:  [0..31] → [i × 1.564]           = {0.000, 1.564, ..., 48.484}      (same as M8322CA)
  XP2:  [0..15] → [i × 3.128 + 53.08]   = {53.080, 56.208, ..., 99.992}    (same)
  YP1:  [0..31] → [i × 1.564]           = {0.000, 1.564, ..., 48.484}      ← 32 items (vs 64)
  YP2:  [0..31] → [i × 1.564 + 51.52]   = {51.520, 53.084, ..., 100.000}   ← different step+offset
  RP1:  [0..63] → [i × 0.782]           = {0.000, 0.782, ..., 49.266}      (same)
  RP2 (COO/CCO): [0..62] → [i × 0.782 + 50.73]  = {50.730, 51.512, ..., 99.206}  ← 63 items
  RP2 (CCC):     [0..62] → [i × 0.782 + 25.71]  = {25.710, 26.492, ..., 74.194}  ← CCC 特殊偏移

OOO 模式：
  XP2:  [0..15] → [i × 3.128 + 28.05]        = {28.050, ..., 74.970}        ← 線性（非反轉）
  XP3:  [0..63] → [i × 0.782 + 50.73]        = {50.730, ..., 99.876}        ← 線性（非反轉）
  YP2:  [0..31] → [i × 1.564 + 26.49]        = {26.490, ..., 75.474}        ← 線性（非反轉）
  YP3:  [0..62] → [i × 0.782 + 50.73]        = {50.730, ..., 99.208}        ← 63 items
```

### 2.6 Derived Display Values

```csharp
// M8322CA
Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F1}%");
Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F1}%");
Yp1Setting = FormattableString.Invariant($"{yp1 * 0.782:F1}%");
Yp2Setting = FormattableString.Invariant($"{yp2 * 0.782 + 50.734:F1}%");
MinDutySetting = FormattableString.Invariant($"{yp1 * 0.782 * 0.5:F4}");

// M8314AA
Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F1}%");
Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F1}%");
Yp1Setting = FormattableString.Invariant($"{yp1 * 1.564:F1}%");          // ← step 1.564
Yp2Setting = FormattableString.Invariant($"{yp2 * 1.564 + 51.52:F1}%"); // ← step+offset differ
MinDutySetting = FormattableString.Invariant($"{yp1 * 0.782:F4}");       // ← yp1 × 1.564 × 0.5
```

---

## 3. Start/Stop & Close/Open Transition Points

### 3.1 Transition Point Formulas

| 轉換點 | COO | CCO | COP (M8322CA) | CCC (M8314AA) | OOO |
|:---|:---|:---|:---|:---|:---|
| **起轉點 (Run Start)** | XP1Mode + 1.2 | XP1Mode + 1.2 | XP1Mode + 1.2 | N/A (fixed SD Duty) | XP1Mode + 1.2 |
| **停轉點 (Run Stop)** | XP1Mode | XP1Mode | XP1Mode | N/A | XP1Mode |
| **Close→Open** | XP1 + 1.2 | **XP2 + 1.2** | XP1 + 1.2 | N/A (all closed loop) | N/A |
| **Open→Close** | XP1 | **XP2** | XP1 | N/A | N/A |

> **注意**：起轉點/停轉點僅在 Shutdown 模式且 XP1Mode > 0 時有意義；Min 模式下起轉點為 0。CCC 模式為全閉環，無起停轉及 Close/Open 切換概念。

### 3.2 COO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 ≠ 0 | 0 | hidden | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 = 0 | 0 | hidden | 0 | hidden |

### 3.3 COO — Min 模式

| 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|
| 0 | hidden | XP1 + 1.2 | XP1 |

### 3.4 CCO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | **XP2 + 1.2** | **XP2** |
| XP1Mode = 0 | 0 | hidden | **XP2 + 1.2** | **XP2** |

### 3.5 CCO — Min 模式

| 起轉點 | Close→Open | Open→Close |
|:---|:---|:---|
| 0 | **XP2 + 1.2** | **XP2** |

### 3.6 COP — Same as COO (M8322CA Only)

COP 的起轉點與閉環/開環轉換點公式與 COO 完全一致。

### 3.7 CCC — No Start/Stop or Close/Open Transition (M8314AA Only)

CCC 模式為全閉環，不存在起停轉概念或 Close→Open / Open→Close 轉換點。曲線從固定的 SD Duty (6.3%) 開始。

### 3.8 OOO — No Close/Open Transition

OOO 模式為全開環，不存在 Close→Open / Open→Close 轉換點。

| Mode | XP1 Shutdown mode(%) | 起轉點 | 停轉點 |
|:---|:---|:---|:---|
| **Shutdown** | > 0 | xp1Mode + 1.2 | xp1Mode |
| **Shutdown** | = 0 | 0 | hidden |
| **Minimum** | N/A | 0 | hidden |

### 3.9 Implementation Code

```csharp
// 起轉點/停轉點（共用邏輯，適用 COO/CCO/COP/OOO）
if (!isMinMode)
{
    if (xp1Mode > 0)
    {
        RunStartPoint = (decimal?)Math.Round(xp1Mode + 1.2, 3);
        RunStopPoint = (decimal?)Math.Round(xp1Mode, 3);
    }
    else
    {
        RunStartPoint = 0;
        RunStopPoint = null;
    }
}
// Minimum 模式：起轉點 = 0，停轉點隱藏

// Close/Open 切換點（COO/COP）
case 0: // COO
case 3: // COP (M8322CA) or CCC (M8314AA)
    // M8314AA CCC: Close2OpenPoint = null, Open2ClosePoint = null
    if (!isMinMode && xp1Mode == 0 && xp1 == 0)
    {
        Close2OpenPoint = 0;
        Open2ClosePoint = null; // hidden
    }
    else
    {
        Close2OpenPoint = (decimal?)(xp1 + 1.2);
        Open2ClosePoint = (decimal?)xp1;
    }
    break;
```

---

## 4. Plotting Algorithms

所有模式共用以下座標系：
- **X 軸**：Input Duty Cycle (%)，範圍 0-100
- **Y 軸（左）**：Output Duty Cycle (%)，範圍 0-100
- **Y 軸（右）**：RP (%) — 僅 COO/CCO/COP 啟用（OOO 和 CCC 不啟用）

### 4.1 COO Mode

**檔案**：`Views/M8322ca/SpeedCurveCooControl.xaml.cs` (M8322CA), `Views/M8314aa/SpeedCurveCooControl.xaml.cs` (M8314AA)

```
公式（M8322CA）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

Shutdown 模式（XP1Mode > 0）:
  Close Loop: (0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1)
  Open Loop:  (XP1, YP1) → (XP2, YP2) → (100, 100)

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)

Min 模式:
  (0, RP1) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)
```

> **M8314AA:** Same curve structure, but uses different field bindings and YP1/YP2 formulas:
> - `xp1 = Field0303 × 1.564`, `xp2 = Field0402 × 3.128 + 53.08`
> - `rp1 = Field0700 × 0.782`, `yp1 = Field0500 × 1.564`, `yp2 = Field0600 × 1.564 + 51.52`

**線型**：Close Loop = 綠色實線 (LineWidth=2)，Open Loop = 綠色虛線 (LineWidth=2)
**Reference Lines**：DeepSkyBlue dashed (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100. RP1 horizontal reference spans full width (0→100).

> **Bug Fix (2026-02-17)**: Close Loop 點 `(xp1ModeVal, rp1)` 現在無條件包含在曲線中（不再以 `xp1ModeVal > 0` 為條件），修正了 Shutdown 模式中 `xp1ModeVal == 0` 時缺少該點的問題。

### 4.2 CCO Mode

**檔案**：`Views/M8322ca/SpeedCurveCcoControl.xaml.cs` (M8322CA), `Views/M8314aa/SpeedCurveCcoControl.xaml.cs` (M8314AA)

```
公式（M8322CA）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  rp2 = Field0A00 × 0.782 + 50.734
  yp2 = Field0800 × 0.782 + 50.734

Shutdown 模式（XP1Mode > 0）:
  (0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1) → (XP2, RP2) → (XP2, YP2) → (100, 100)
                                                                         ↑ 垂直跳變

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (XP1, RP1) → (XP2, RP2) → (XP2, YP2) → (100, 100)

Min 模式:
  (0, RP1) → (XP1, RP1) → (XP2, RP2) → (XP2, YP2) → (100, 100)
```

> **M8314AA:** Same curve structure, different field bindings:
> - `xp1 = Field0303 × 1.564`, `xp2 = Field0402 × 3.128 + 53.08`
> - `rp1 = Field0700 × 0.782`, `rp2 = Field0800 × 0.782 + 50.73`
> - `yp2 = Field0600 × 1.564 + 51.52` (step and offset differ)

**關鍵差異**：XP2 處存在 **垂直跳變**（RP2 → YP2），代表從閉環到開環的切換。
**線型**：綠色實線，寬度 2px，標記點 5px

> **Bug Fix (2026-02-17)**: Close Loop 點 `(xp1ModeVal, rp1)` 現在無條件包含在曲線中（同 COO 修正）。

### 4.3 OOO Mode

**檔案**：`Views/M8322ca/SpeedCurveOooControl.xaml.cs` (M8322CA), `Views/M8314aa/SpeedCurveOooControl.xaml.cs` (M8314AA)

```
M8322CA 公式（反轉）：
  xp1 = Field0502 × 1.564
  xp2 = 75 - (15 - Field0600) × 3.128
  xp3 = 100 - (63 - Field0900) × 0.782
  yp1 = Field0700 × 0.782
  yp2 = 75 - (63 - Field0800) × 0.782
  yp3 = Field0A00 × 0.782 + 50.734

M8314AA 公式（線性 + 偏移）：
  xp1 = Field0303 × 1.564
  xp2 = Field0402 × 3.128 + 28.05                ← 線性偏移（非反轉）
  xp3 = Field0700 × 0.782 + 50.73                ← 線性偏移（非反轉）
  yp1 = Field0500 × 1.564                        ← step 1.564 (vs 0.782)
  yp2 = Field0600 × 1.564 + 26.49                ← 線性偏移（非反轉）
  yp3 = Field0800 × 0.782 + 50.73

Shutdown 模式（XP1Mode > 0）:
  (0, 0) → (XP1Mode, 0) → (XP1Mode, YP1) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (0, YP1) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)

Min 模式:
  (0, YP1) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)
```

**關鍵差異**：
- 使用 **YP1**（非 RP1）作為起始 Y 值
- 有 **3 個**曲線轉折點（XP1/YP1、XP2/YP2、XP3/YP3）
- 無右側 Y 軸（RPM）

> **Bug Fix (2026-02-17)**: 曲線點 `(xp1ModeVal, yp1)` 現在無條件包含在曲線中（同 COO/CCO/COP 修正）。

**線型**：**綠色虛線（Dashed）**，寬度 2px，標記點 5px
**Reference Lines**：DeepSkyBlue dashed for XP1-3/YP1-3 and 100/100 (horizontal + vertical to axes)

#### 4.3.1 OOO Point Order Validation

OOO 模式要求曲線控制點必須遵循**嚴格遞增順序**，否則曲線形狀異常：

| 規則 | 條件 |
|:---|:---|
| XP 遞增 | XP3 > XP2 > XP1 |
| YP 遞增 | YP3 > YP2 > YP1 |

在 `DrawSpeedCurve()` 計算 XP/YP 值後立即驗證，違規時設定 `OooSpeedCurveWarning` 屬性：

```csharp
var violations = new List<string>();
if (xp2 <= xp1) violations.Add($"XP2({xp2:F1}) ≤ XP1({xp1:F1})");
if (xp3 <= xp2) violations.Add($"XP3({xp3:F1}) ≤ XP2({xp2:F1})");
if (yp2 <= yp1) violations.Add($"YP2({yp2:F1}) ≤ YP1({yp1:F1})");
if (yp3 <= yp2) violations.Add($"YP3({yp3:F1}) ≤ YP2({yp2:F1})");

if (violations.Count > 0)
    _viewModel.OooSpeedCurveWarning = $"⚠ {rule}\n   {string.Join(", ", violations)}";
else
    _viewModel.OooSpeedCurveWarning = null;
```

警告在非 OOO 模式下由 `UpdateSpeedCurveLists()` 清除。同時適用於 M8322CA 和 M8314AA。

### 4.4 COP Mode (M8322CA Only)

**檔案**：`Views/M8322ca/SpeedCurveCopControl.xaml.cs`

```
公式（與 COO 相同）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  rp2 = Field0A00 × 0.782 + 50.734     ← RPM Limit (Protect Level) 線高度
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

Close Loop（綠色實線）：與 COO 完全一致
  Shutdown（XP1Mode > 0）: (0,0) → (XP1Mode,0) → (XP1Mode,RP1) → (XP1,RP1)
  Shutdown（XP1Mode = 0）: (0,0) → (XP1Mode,RP1) → (XP1,RP1)
  Min 模式:                (0,RP1) → (XP1,RP1)

Open Loop（綠色虛線）：(XP1,YP1) → (XP2,YP2) → (100,100)

RPM Limit（橘色 Scatter）：
  Y = RP2 水平線 (0→100)，繪製為 Scatter {0,100}/{rp2,rp2}
  MarkerSize=0

Reference Lines：DeepSkyBlue dashed (LineWidth=1.5)
  XP1/YP1, XP2/YP2, 100/100 水平+垂直 + RP1 全寬水平

Solid Overlays：見 § 4.6
```

**線型**：Close Loop = 綠色實線 (LineWidth=2)，Open Loop = 綠色虛線 (LineWidth=2)，RPM Limit = 橘色實線 Scatter (LineWidth=2, MarkerSize=0)
**Reference Lines**：DeepSkyBlue dashed (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100. RP1 horizontal reference spans full width (0→100).

### 4.5 CCC Mode (M8314AA Only)

**檔案**：`Views/M8314aa/SpeedCurveCccControl.xaml.cs`

```
公式：
  xp1 = Field0303 × 1.564
  xp2 = Field0402 × 3.128 + 53.08
  rp1 = Field0700 × 0.782
  rp2 = Field0800 × 0.782 + 25.71
  rp3 = Field0600 × 1.564 + 51.52
  sdDuty = 6.3 (constant, hardcoded)

Point array:
  (0,0) → (6.3,0) → (6.3,RP1) → (XP1,RP1) → (XP1,RP2) → (XP2,RP2) → (XP2,RP3) → (100,RP3)

Line: Green solid, LineWidth=2, MarkerSize=5
Reference: DeepSkyBlue dashed for XP1, XP2 vertical + RP1, RP2, RP3 horizontal (full-width 0→100)
Validation: XP2≥XP1, RP3≥RP2≥RP1
```

**關鍵特徵**：
- **全閉環**：無 Close→Open 轉換，無起停轉邏輯
- **階梯函數形狀**：每段為水平或垂直線段
- **固定起始段**：SD Duty = 6.3% 是硬編碼常數
- **Y 軸標籤**：RP(%)（非 YP(%)），因為所有段都是閉環
- **Field0600 重命名**：CCC 模式下顯示為 "RP3(%)"

#### 4.5.1 CCC Point Order Validation

CCC 模式要求 XP/RP 值遵循**遞增順序**：

| 規則 | 條件 |
|:---|:---|
| XP 遞增 | XP2 ≥ XP1 |
| RP 遞增 | RP3 ≥ RP2 ≥ RP1 |

```csharp
var violations = new List<string>();
if (xp2 < xp1) violations.Add($"XP2({xp2:F1}) < XP1({xp1:F1})");
if (rp2 < rp1) violations.Add($"RP2({rp2:F1}) < RP1({rp1:F1})");
if (rp3 < rp2) violations.Add($"RP3({rp3:F1}) < RP2({rp2:F1})");

if (violations.Count > 0)
    _viewModel.CccSpeedCurveWarning = $"⚠ {rule}\n   {string.Join(", ", violations)}";
else
    _viewModel.CccSpeedCurveWarning = null;
```

### 4.6 Solid Overlay Technique

All Close-loop modes (COO, CCO, COP) draw green solid overlay segments **after** reference lines to maintain visual clarity. Without overlays, the DeepSkyBlue dashed reference lines can visually obscure portions of the main Close Loop curve.

**Common overlay segments (COO, CCO, COP):**

1. **Vertical jump**: `(xp1ModeVal, 0)` → `(xp1ModeVal, rp1)` — drawn only in non-Min (Shutdown) mode
2. **Horizontal segment**: `(xp1ModeVal, rp1)` → `(xp1, rp1)` — drawn only in non-Min mode
3. **Open↔Close transition**: `(xp1, rp1)` → `(xp1, yp1)` — drawn when `Math.Abs(rp1 - yp1) > 0.01`

**CCO additional overlays:**

4. **Diagonal**: `(xp1, rp1)` → `(xp2, rp2)` — the CCO close-loop diagonal segment
5. **Transition at xp2**: `(xp2, rp2)` → `(xp2, yp2)` — drawn when `Math.Abs(rp2 - yp2) > 0.01`

**Implementation**: Each overlay is drawn as a separate `Plot.Add.Scatter` with `Color = Colors.Green`, `LineWidth = 2`, `MarkerSize = 0`. They use the same color and width as the main Close Loop curve to seamlessly cover reference line intersections.

> **Note**: CCC mode does not use the solid overlay technique because it has no DeepSkyBlue reference lines that could obscure the curve segments at the same positions. M8314AA COO/CCO use the same overlay logic as M8322CA.

### 4.7 Common Start Segment Logic

所有模式（CCC 除外）共用 `XP1Mode` 值的讀取邏輯：

```
1. 從 Field0806.ItemList 取得對應百分比字串
2. 嘗試 Parse 為 double
3. 若失敗，回退公式：Field0806.NumericValue × 3.125
4. 計算 startPoint = XP1Mode + 1.2
5. 若 startPoint > XP1，則 startPoint = XP1（上限夾鉗）
```

> **M8314AA OOO**: Uses the same dynamic XP1-based list as standard modes (no special fixed list like M8322CA's `{7.82, 4.695, 1.57, 0}`).

### 4.8 Plotting Trigger & Rendering

*   **Library**: ScottPlot 5
*   **Trigger**: `RequestPlotUpdate` action in ViewModel → code-behind `DrawSpeedCurve()`
*   **Common Logic**:
    1.  Clear Plot.
    2.  Calculate X/Y arrays based on current Register Values and Formulas (Mode-aware).
    3.  **Start Segment**: Logic handles `isMinMode` to draw either a flat line at YP1/RP1 or a step from 0.
    4.  **Segments**: Draws line segments connecting calculated points.
    5.  **UI State**: Disables `XP1_Shutdown_mode_Container` (`IsEnabled = false`, greyed out in Min mode), hides `RunStopPointPanel` (hidden when Min mode or Shutdown mode with xp1ModeVal=0).
    6.  `Plot.Refresh()` via `DispatcherPriority.Background`.

---

## 5. RPM Calculation

> **延伸閱讀**：FG Ratio 完整對照表、Online 轉速公式、SO Type 對照表請參閱 [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

### 5.1 Purpose & Display

Rpm1Setting 和 Rpm2Setting **不會繪製在速度曲線圖上**。它們是 UI 側邊面板的**綠色唯讀文字欄位**，用途為：將圖表上 RP(%) 軸的抽象百分比換算成使用者可理解的**實際馬達轉速（RPM）**。僅 COO/CCO/COP 模式使用（OOO 和 CCC 模式無閉環 RPM 概念）。

> [!NOTE]
> 本節的 RPM 計算為 **UI 顯示用途**（將 RP(%) 換算為實際 RPM）。硬體端的 **Online 即時轉速讀取**使用不同公式，詳見 [§ 5.8](#58-online-即時轉速公式硬體讀取)。

### 5.2 Data Flow

```
                     硬體暫存器                     UI 控制項
                   ┌──────────┐
  FG Ratio Reg ──→ │ FgRatio  │──→ CloseLoopRPM（ComboBox 下拉選單）
                   │  Table   │    例如 "3960.0" RPM
                   └──────────┘
                        │
                        ▼
  RP1 raw (0-63) ──→  Rpm1 = RP1_raw × 0.782 × CloseLoopRPM / 100
  RP2 raw (0-63) ──→  Rpm2 = (RP2_raw × 0.782 + 50.734) × CloseLoopRPM / 100
                        │
                        ▼
                   綠色 TextBox（唯讀，不繪製在圖表上）
```

> M8322CA uses fixed offset 50.734 for RP2. M8314AA is mode-aware: CCC mode uses offset 25.71, COO/CCO use 50.73.

### 5.3 Formulas

#### Rpm1Setting

$$\text{Rpm1} = \underbrace{\left( \text{RP1}_{\text{raw}} \times 0.782 \right)}_{\text{RP1(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

#### Rpm2Setting

$$\text{Rpm2} = \underbrace{\left( \text{RP2}_{\text{raw}} \times 0.782 + 50.734 \right)}_{\text{RP2(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

**公式本質**：`Rpm = RP(%) × CloseLoopRPM / 100`

- **第一步** `RP1_raw × 0.782`：將暫存器原始值轉換為 **RP1(%)**，即速度曲線圖右 Y 軸上的值
- **第二步** `× CloseLoopRPM / 100`：將百分比乘以使用者選擇的目標 RPM，得到**實際轉速**

> **注意：** 最終結果使用 `Math.Round(value, 1)` 四捨五入至小數點第一位。

### 5.4 Implementation Code

```csharp
// Inside UpdateRpmSettings() — both M8322CA and M8314AA
uint closeLoopIdx = RpmSettingCloseLoopSelectedIndex ?? 0;
var item = RpmSettingCloseLoop?.FirstOrDefault(x => x.Index == closeLoopIdx);
decimal closeLoopRpm = (item?.Value != null) ? Convert.ToDecimal(item.Value) : 0;

// RPM1 = RP1 register value * step * closeLoopRpm / 100
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);

// RPM2 = (RP2 register value * step + offset) * closeLoopRpm / 100
// M8314AA: CCC mode offset = 25.71, others = 50.73; M8322CA: always 50.734
uint fanCurveMode = Field0400?.Field?.NumericValue ?? 0;
bool isCccMode = (fanCurveMode == 3);
decimal rp2Offset = isCccMode ? 25.71m : 50.73m;
decimal val2 = ((rp2 * 0.782m + rp2Offset) * closeLoopRpm / 100m);
Rpm2Setting = Math.Round(val2, 1).ToString("F1", CultureInfo.InvariantCulture);
```

**Important:** The lookup uses `FirstOrDefault(x => x.Index == closeLoopIdx)` — NOT array indexing — because the list is sorted by RPM value, not by register index.

### 5.5 Variables

| 變數 | M8322CA 來源 | M8314AA 來源 | 說明 |
|:---|:---|:---|:---|
| `RP1_raw` | `Field0900.NumericValue` | `Field0700.NumericValue` | RP1 暫存器原始值 (0-63) |
| `RP2_raw` | `Field0A00.NumericValue` | `Field0800.NumericValue` | RP2 暫存器原始值 (0-63/62) |
| `CloseLoopRPM` | `RpmSettingCloseLoop` 下拉選單 | `RpmSettingCloseLoop` 下拉選單 | 使用者選擇的閉環目標 RPM |

### 5.6 FG Ratio / RPM Table

RPM 下拉選單由 SO Type 欄位觸發更新。FG Ratio 表固定使用 `soValue = 4`：

```
FG Ratio 表（index i = 0..63）：
  當 i < 0x20 (32)：RPM(i) = 30690 × i × 4 / 31 / soValue
  當 i ≥ 0x20 (32)：RPM(i) = 30690 × 4 / (i - 0x20) / soValue
```

結果四捨五入至小數點第 1 位，排序後產生 RPM 下拉選單項目。

### 5.7 FG Ratio Write-back by Mode

使用者選擇 RPM 後，選中項目的 index 會寫入 FG Ratio 暫存器，行為依模式而異：

**M8322CA:**

| 模式 | CloseLoop 選擇 → FG Ratio | OpenLoop 選擇 → FG Ratio |
|:---|:---|:---|
| **COO / COP** | 寫入 | 同步為 CloseLoop 的值 |
| **CCO** | 寫入 | 寫入（獨立） |
| **OOO** | 不寫入 | 寫入 |

**M8314AA:**

| 模式 | CloseLoop 選擇 → FG Ratio | OpenLoop 選擇 → FG Ratio |
|:---|:---|:---|
| **COO / CCC** | 寫入 | 同步為 CloseLoop 的值 |
| **CCO** | 寫入（獨立） | 寫入（獨立） |
| **OOO** | 不寫入 | 寫入 |

#### Offline / PGM 模式的 FG Ratio 寫入規則

上表描述的是 **Online test 時使用者選擇 RPM 下拉選單** 的寫回行為。在 **Offline**（離線）或 **PGM**（Programming）模式下，FG Ratio 暫存器的寫入規則如下：

| 模式 | FG Ratio 寫入來源 |
|:---|:---|
| **COO** | **閉環轉速**設定值 |
| **CCO** | **閉環轉速**設定值 |
| **COP** | **閉環轉速**設定值 |
| **CCC** | **閉環轉速**設定值 |
| **OOO** | **開環轉速**設定值 |

> [!NOTE]
> OOO 模式無閉環概念，因此 Offline / PGM 時 FG Ratio 固定由**開環轉速**決定。其餘模式（COO、CCO、COP、CCC）一律使用**閉環轉速**。

### 5.8 Online 即時轉速公式（硬體讀取）

> **來源**：[M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

Online test 時，硬體透過 `0x89[1:0]` << 8 | `0x88[7:0]` 回傳即時轉速值（10-bit, 0–1023）。顯示轉速公式如下：

| 晶片 | 公式 | 備註 |
|------|------|------|
| M8322CA / M8314AA | 顯示轉速 = Ratio × 轉速 / 1023 | 固定 SoValue = 4，不受 SO Type 影響 |
| M8322BX | 顯示轉速 = Ratio × 轉速 / 1023 × 4 / P | P = `0x04[2:0]` 對應的 SoValue |

> [!WARNING]
> 轉速最低會卡在 Ratio 的 **6%**。

#### Ratio 來源（依模式）

Online test 時寫入的 Ratio 值依模式而異，在 COO / CCO 模式下會根據 `0x89[6]` 的值動態切換：

| | COO | CCO | COP | CCC | OOO |
|--|-----|-----|-----|-----|-----|
| **Ratio 來源** | 由 `0x89[6]` 決定 | 由 `0x89[6]` 決定 | 固定寫入**閉環** | 固定寫入**閉環** | 固定寫入**開環** |
| **`0x89[6]=0` 時** | 寫入開環轉速 | 寫入開環轉速 | — | — | — |
| **`0x89[6]=1` 時** | 寫入閉環轉速 | 寫入閉環轉速 | — | — | — |

#### RP1 / RP2 計算基準

不論 Online test 或 PGM，不論 `0x89[6]` 為何，**RP1 / RP2 一律以閉環轉速乘上百分比計算**。

| 項目 | 公式 |
|------|------|
| RP1 RPM | 閉環轉速 × RP1(%) |
| RP2 RPM | 閉環轉速 × RP2(%) |

> [!IMPORTANT]
> Online test 每次計算轉速前，須先確認目前 Ratio 設定值，再決定公式套用方式。

#### Save File 規則

使用者儲存設定檔時，FG Ratio 暫存器寫入的值依模式而異：

| 晶片 | Ratio 暫存器 | COO / CCO / COP / CCC | OOO |
|------|-------------|----------------------|-----|
| M8322 系列 | `0x0B[7:2]` | 寫入**閉環轉速**設定值 | 寫入**開環轉速**設定值 |
| M8314AA | `0x09[5:0]` | 寫入**閉環轉速**設定值 | 寫入**開環轉速**設定值 |

**閉環轉速**和**開環轉速**需另外紀錄（非暫存器欄位）。OOO 模式無閉環概念，FG Ratio 固定由開環轉速決定。

---

## 6. Calculation Examples

### Example 1: COO Shutdown Mode (M8322CA)

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500 (Mode) | 0 (COO) |
| Field0502 (XP1) | 10 |
| Field0600 (XP2) | 8 |
| Field0604 (Min Mode) | 0 (Shutdown) |
| Field0700 (YP1) | 20 |
| Field0800 (YP2) | 40 |
| Field0806 (XP1 Shutdown) | 1 |
| Field0900 (RP1) | 15 |
| Field0A00 (RP2) | 30 |

**計算結果**：

| 參數 | 公式 | 結果 |
|:---|:---|:---:|
| XP1 | 10 × 1.564 | **15.64%** |
| XP2 | 8 × 3.128 + 53.08 | **78.10%** |
| YP1 | 20 × 0.782 | **15.64%** |
| YP2 | 40 × 0.782 + 50.734 | **82.01%** |
| RP1 | 15 × 0.782 | **11.73%** |
| XP1Mode | 1 × 3.125 | **3.13%** |
| 起轉點 | 3.13 + 1.2 | **4.33%** |
| 停轉點 | 3.13 | **3.13%** |
| Close→Open | 15.64 + 1.2 | **16.84%** |
| Open→Close | 15.64 | **15.64%** |

**繪圖點陣列**：

```
(0, 0) → (3.13, 0) → (3.13, 11.73) → (15.64, 11.73) → (15.64, 15.64) → (78.10, 82.01) → (100, 100)
```

**RPM 計算**（假設 CloseLoopRPM = 6000）：

```
Rpm1 = (15 × 0.782) × 6000 / 100 = 11.73 × 60 = 703.8
Rpm2 = (30 × 0.782 + 50.734) × 6000 / 100 = 74.19 × 60 = 4451.6
```

### Example 2: OOO Min Mode (M8322CA)

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500 (Mode) | 2 (OOO) |
| Field0502 (XP1) | 10 |
| Field0600 (XP2) | 8 |
| Field0604 (Min Mode) | 1 (Min) |
| Field0700 (YP1) | 20 |
| Field0800 (YP2) | 40 |
| Field0900 (XP3/RP1) | 50 |
| Field0A00 (YP3/RP2) | 30 |

**計算結果（OOO 公式）**：

| 參數 | 公式 | 結果 |
|:---|:---|:---:|
| XP1 | 10 × 1.564 | **15.64%** |
| XP2 | 75 - (15 - 8) × 3.128 | **53.10%** |
| XP3 | 100 - (63 - 50) × 0.782 | **89.83%** |
| YP1 | 20 × 0.782 | **15.64%** |
| YP2 | 75 - (63 - 40) × 0.782 | **57.01%** |
| YP3 | 30 × 0.782 + 50.734 | **74.19%** |

**繪圖點陣列**（Min 模式）：

```
(0, 15.64) → (15.64, 15.64) → (53.10, 57.01) → (89.83, 74.19) → (100, 100)
```

### Example 3: CCO Shutdown Mode (M8322CA)

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500 (Mode) | 1 (CCO) |
| Field0502 (XP1) | 10 |
| Field0600 (XP2) | 8 |
| Field0604 (Min Mode) | 0 (Shutdown) |
| Field0806 (XP1 Shutdown) | 2 |
| Field0900 (RP1) | 15 |
| Field0A00 (RP2) | 30 |
| Field0800 (YP2) | 40 |

**計算結果**：

| 參數 | 公式 | 結果 |
|:---|:---|:---:|
| XP1 | 10 × 1.564 | **15.64%** |
| XP2 | 8 × 3.128 + 53.08 | **78.10%** |
| RP1 | 15 × 0.782 | **11.73%** |
| RP2 | 30 × 0.782 + 50.734 | **74.19%** |
| YP2 | 40 × 0.782 + 50.734 | **82.01%** |
| XP1Mode | 2 × 3.125 | **6.25%** |
| 起轉點 | 6.25 + 1.2 | **7.45%** |
| Close→Open | **78.10 + 1.2** | **79.30%** |
| Open→Close | **78.10** | **78.10%** |

**繪圖點陣列**：

```
(0, 0) → (6.25, 0) → (6.25, 11.73) → (15.64, 11.73) → (78.10, 74.19) → (78.10, 82.01) → (100, 100)
                                                                           ↑ XP2 處垂直跳變
```

> **注意 CCO 的 Close→Open 轉換點使用 XP2**（非 XP1），這是 CCO 與 COO/COP 的關鍵差異。

### Example 4: CCC Mode (M8314AA)

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0400 (Mode) | 3 (CCC) |
| Field0303 (XP1) | 10 |
| Field0402 (XP2) | 8 |
| Field0700 (RP1) | 15 |
| Field0800 (RP2) | 30 |
| Field0600 (RP3) | 20 |

**計算結果（CCC 公式）**：

| 參數 | 公式 | 結果 |
|:---|:---|:---:|
| XP1 | 10 × 1.564 | **15.64%** |
| XP2 | 8 × 3.128 + 53.08 | **78.10%** |
| RP1 | 15 × 0.782 | **11.73%** |
| RP2 | 30 × 0.782 + 25.71 | **49.17%** |
| RP3 | 20 × 1.564 + 51.52 | **82.80%** |
| SD Duty | (constant) | **6.30%** |

**繪圖點陣列**：

```
(0, 0) → (6.3, 0) → (6.3, 11.73) → (15.64, 11.73) → (15.64, 49.17) → (78.10, 49.17) → (78.10, 82.80) → (100, 82.80)
```

**驗證**：XP2 (78.10) ≥ XP1 (15.64) ✓, RP3 (82.80) ≥ RP2 (49.17) ≥ RP1 (11.73) ✓

### RPM Calculation Example

```
已知條件：
  RP1 暫存器原始值 = 30
  RP2 暫存器原始值 = 50
  使用者選擇 CloseLoopRPM = 3960.0（從 FG Ratio 下拉選單）

Step 1 — 轉換為百分比（圖表右 Y 軸的值）：
  RP1(%) = 30 × 0.782        = 23.46%
  RP2(%) = 50 × 0.782 + 50.734 = 89.83%   (M8322CA; M8314AA COO/CCO: +50.73, CCC: +25.71)

Step 2 — 換算為實際 RPM（綠色文字欄位的值）：
  Rpm1 = 23.46 × 3960 / 100 = 929.0 RPM
  Rpm2 = 89.83 × 3960 / 100 = 3557.3 RPM
```

---

## 7. Dynamic Binding & Runtime Behavior

### 7.1 Dynamic ItemList Changes

**Analyzed File:** `ViewModels/M8322caViewModel.cs` (M8322CA), `ViewModels/M8314aaViewModel.cs` (M8314AA)

#### Quick Reference (M8322CA)

| Target Item | Change Flow | Type |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists & Names** | `FanCurveModeVar.Value` / `SelectedChip` => `Calculation Loop` => `ItemList` & `Name` | Dynamic List |
| **AlignSpeed.ItemList** | `AlignCycleVar.Value` => `cycle` => `TargetRpmSpeedList` => `AlignSpeed.ItemList` | Dynamic List |
| **IpdSpeedVar.ItemList** | `AlignSpeed.Value` => `baseValue` => `Divisors List` => `IpdSpeedVar.ItemList` | Dynamic List |
| **OutputDutyChangeTime.ItemList** | `OptionSsDouble.BinValue` => `Boolean` => `List Selection` => `ItemList` | Dynamic List |
| **Kp / Logic Bits** | `Kp` (UI) <=> `UpdateTimeOption` + `SteadyZoneOption` | **Bidirectional** |
| **PWM Frequency Bits** | `PwmFrequency` <=> `0x04[6]` & `0x01[7]` | **Bidirectional** |
| **Acceleration Stability Bits**| `AccelerationStability` <=> `0x0F[3]` & `0x05[7]` | **Bidirectional** |
| **Ipd Detection Current Bits** | `IpdDetectionCurrent` <=> `0x0D[3]` & `0x0C[0]` | **Bidirectional** |
| **Floating Phase Bits** | `FloatingPhase` <=> `0x02[5]` & `0x0B[1]` | **Bidirectional** |
| **Ipd CL Level Bits** | `IpdClLevelValue` <=> `0x0F[2]` & `0x0D[3]` | **Bidirectional** |
| **RPM Selection / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | Register Sync |
| **Startup Mutual Exclusivity** | `UI Parameter` => `Logic` => `OneCycleStartup` / `FullDuty` | Mutual Excl. |

#### Quick Reference (M8314AA)

| Target Item | Change Flow | Type |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists & Names** | `FanCurveMode.Value` => `Calculation Loop` => `ItemList` & `Name` | Dynamic List |
| **DriveModeLowDuty** | `DriveModeLowDuty` <=> `0x05[7]` & `0x02[7]` | **Bidirectional** |
| **DriveModeHighDuty** | `DriveModeHighDuty` <=> `0x0B[7]` & `0x0A[7]` | **Bidirectional** |
| **Ultra-High Freq Drive** | `IsUltraHighFreqDrive` => REG00 frequency field ComboBoxLists | Toggle |
| **Ultra-High Freq Output** | `IsUltraHighFreqOutput` => SO Type ComboBoxList | Toggle |
| **Startup Speed** | `Field0605` (cycle count) => `Field0203` ItemList | Dynamic List |
| **RPM Selection / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | Register Sync |

### 7.2 Maintenance Notes

1.  **Infinite Loop Prevention**: Bidirectional properties MUST use guard flags (`_isUpdatingKp`, `_isUpdatingDriveMode`, etc.).
2.  **Dispatcher Priority**: Plot updates should use `DataBind` or `Background` priority for UI responsiveness.
3.  **Null-Restore Pattern**: Used to force ComboBox refreshes when underlying ItemLists change.

---

## 8. Field Renaming Logic

當 Speed Curve Mode 變更時，`UpdateSpeedCurveLists()` 動態修改欄位名稱與下拉選單。

### 8.1 M8322CA Renaming

#### OOO Mode (Mode = 2)

| 原始欄位 | 原始名稱 | OOO 名稱 | 公式變更 |
|:---|:---|:---|:---|
| `Field0900` | RP1(%) | **XP3(%)** | `i × 0.782` → `100 - (63 - i) × 0.782` |
| `Field0A00` | RP2(%) | **YP3(%)** | 不變 |
| `Field0800` | YP2(%) | YP2(%) | `i × 0.782 + 50.734` → `75 - (63 - i) × 0.782` |
| `Field0600` | XP2(%) | XP2(%) | `i × 3.128 + 53.08` → `75 - (15 - i) × 3.128` |
| `Field0806` | XP1 Shutdown | XP1 Shutdown | 標準列表 → `{7.82, 4.695, 1.57, 0}` |
| `Field0700` | Min. Duty(%) | **YP1(%)** | 不變 |

#### Standard Modes (COO / CCO / COP)

| 欄位 | COO / COP 名稱 | CCO 名稱 |
|:---|:---|:---|
| `Field0900` | RP1(%) | RP1(%) |
| `Field0A00` | RP2(%) | RP2(%) |
| `Field0700` | **Min. Duty(%)** | **YP1(%)** |

> **規則**：YP1 在 COO 和 COP 模式顯示為 "Min. Duty(%)"；在 CCO 和 OOO 模式顯示為 "YP1(%)"。

### 8.2 M8314AA Renaming

#### OOO Mode (Mode = 2)

| 原始欄位 | 原始名稱 | OOO 名稱 | 公式變更 |
|:---|:---|:---|:---|
| `Field0700` | RP1(%) | **XP3(%)** | `i × 0.782` → `i × 0.782 + 50.73` |
| `Field0800` | RP2(%) | **YP3(%)** | `i × 0.782 + 50.73` → `i × 0.782 + 50.73`（不變） |
| `Field0600` | YP2(%) | YP2(%) | `i × 1.564 + 51.52` → `i × 1.564 + 26.49` |
| `Field0402` | XP2(%) | XP2(%) | `i × 3.128 + 53.08` → `i × 3.128 + 28.05` |
| `Field0500` | YP1(%) | **YP1(%)** | 不變 (always "YP1(%)") |

#### CCC Mode (Mode = 3)

| 欄位 | CCC 名稱 | 說明 |
|:---|:---|:---|
| `Field0600` | **RP3(%)** | Standard modes: "YP2(%)" |
| `Field0700` | RP1(%) | No change |
| `Field0800` | RP2(%) | No change |
| `Field0500` | YP1(%) | No change (not used in CCC plotting) |

#### Standard Modes (COO / CCO)

| 欄位 | COO 名稱 | CCO 名稱 |
|:---|:---|:---|
| `Field0700` | RP1(%) | RP1(%) |
| `Field0800` | RP2(%) | RP2(%) |
| `Field0600` | YP2(%) | YP2(%) |
| `Field0500` | **YP1(%)** | **YP1(%)** |

> **M8314AA 規則**：YP1 (`Field0500`) **始終**顯示為 "YP1(%)"，不像 M8322CA 在 COO/COP 模式重命名為 "Min. Duty(%)"。MinDuty 在 M8314AA 中是一個獨立的唯讀計算欄位。

---

## 9. Implementation Details & Validation

### 9.1 Validation Status

*   **COO**: Layout verified against reference. RP2 hidden. Split into Close Loop (solid) + Open Loop (dashed). Reference lines and overlays fully implemented. Start/Stop/Close/Open logic per spec. RPM calculation uses ComboBox-selected RPM value.
*   **CCO**: Same architecture as COO with CCO-specific vertical jump at XP2 and diagonal overlay. XP1 Shutdown mode(%) disabled in Min mode.
*   **OOO**: Custom list verified (M8322CA). Start logic verified. Dashed line style applied. Reference lines for all control points. **Point order validation** added for both M8322CA and M8314AA.
*   **COP** (M8322CA): Fully overhauled to match COO/CCO architecture. Split curve, orange RPM Limit, DeepSkyBlue reference lines, solid overlays.
*   **CCC** (M8314AA): Full closed-loop step function. SD Duty = 6.3% hardcoded. Y-axis label "RP(%)". Field0600 renamed to "RP3(%)". XP/RP order validation.
*   **Interaction**: ComboBox selection working in Engineering Mode for both chips.

---

## 10. Snapshot Save/Load for RPM Settings

All M83XX chips save and restore Open Loop / Close Loop RPM selection indices in register snapshots via the `IChipSnapshotExtender` interface. This ensures RPM dropdown selections survive Save Config / Load Config round-trips.

### 10.1 Architecture

RPM snapshot support is implemented in the **base classes** (`M8322ViewModelBase`, `M8314ViewModelBase`), not in the chip-specific ViewModels. Both base classes override three methods from `SpecificChipViewModelBase`:

| Method | Purpose |
|---|---|
| `GetExtendedAttributeDefinitions()` | Declares the two RPM keys and their descriptions |
| `GetExtendedAttributes()` | Saves `RpmSettingOpenLoopSelectedIndex` and `RpmSettingCloseLoopSelectedIndex` to snapshot |
| `ApplyExtendedAttributes()` | Restores both indices from snapshot, triggering property change handlers |

All chips inheriting from these base classes automatically get save/load support. Chips with speed curve UI (`M8322caViewModel`, `M8314aaViewModel`) additionally override `OnPostLoadActionAsync()` to rebuild RPM dropdown lists before the indices are restored.

### 10.2 Chip Coverage

| Chip | Base Class | Save/Load | `OnPostLoadActionAsync()` | RPM Handlers | Notes |
|---|---|---|---|---|---|
| **M8322CA** | `M8322ViewModelBase` | Inherited | Overrides → `InitializeDynamicBindingsAsync()` | Overrides both | Full speed curve UI |
| **M8322BB** | `M8322ViewModelBase` | Inherited | No override (base no-op) | No override (base no-op) | No speed curve UI; indices saved as `null` |
| **M8322BC** | `M8322ViewModelBase` (via BB) | Inherited | No override (base no-op) | No override (base no-op) | Inherits from M8322BB |
| **M8314AA** | `M8314ViewModelBase` | Inherited | Overrides → `InitializeDynamicBindingsAsync()` | Overrides both | Full speed curve UI |

**M8322BB/BC behavior:** These chips have no speed curve UI, so `RpmSettingOpenLoopSelectedIndex` and `RpmSettingCloseLoopSelectedIndex` remain `null`. On save, `GetExtendedAttributes()` writes `null` values. On load, `ApplyExtendedAttributes()` skips `null` values (guarded by null check). The base class `OnPostLoadActionAsync()` is a no-op, and the base virtual handlers `OnCloseLoopRpmSelectionChanged()` / `OnOpenLoopRpmSelectionChanged()` are also no-ops. No errors or side effects occur.

### 10.3 Snapshot JSON Format

The RPM indices are stored in the `extendedAttributes` section of the snapshot JSON:

```json
{
  "chipTag": "M8322CA",
  "registerCrc": "...",
  "extendedAttributes": {
    "RpmSettingOpenLoopSelectedIndex": 31,
    "RpmSettingCloseLoopSelectedIndex": 31
  },
  "registers": [...]
}
```

The index values correspond to `ComboBoxDataModel.Index` (the raw FG Ratio register value), **not** the array position in the sorted RPM list.

For chips without speed curve UI (M8322BB/BC), the `extendedAttributes` section contains `null` values or may be absent entirely.

### 10.4 Load Execution Flow (M8322CA / M8314AA)

```
LoadRegisterConfigAsync()
  → ApplySnapshotData()                    // Registers restored (including FG Ratio)
  → extender.OnPostLoadActionAsync()
      → InitializeDynamicBindingsAsync()
          → UpdateFgRatioList()            // Rebuilds sorted RPM dropdown lists
          → UpdateSpeedCurveLists()        // Rebuilds curve labels + AutoAssignRpmSelections()
          → UpdateSpeedCurvePoints()       // Recalculates XP/YP display values
          → UpdateRpmSettings()            // Recalculates RP1/RP2 RPM values
  → extender.ApplyExtendedAttributes()
      → RpmSettingOpenLoopSelectedIndex = savedValue
          → OnOpenLoopRpmSelectionChanged()
              → Write to FG Ratio register (if OOO mode)
              → Push to MxxxxConfigService.OpenLoopRpm
      → RpmSettingCloseLoopSelectedIndex = savedValue
          → OnCloseLoopRpmSelectionChanged()
              → Write to FG Ratio register (if non-OOO mode)
              → Push to MxxxxConfigService.CloseLoopRpm
```

For M8322BB/BC, `OnPostLoadActionAsync()` is a no-op and `ApplyExtendedAttributes()` skips null values, so the flow completes without side effects.

**Why `OnPostLoadActionAsync()` must run before `ApplyExtendedAttributes()`:**
- `ApplyExtendedAttributes()` sets `RpmSettingOpenLoopSelectedIndex` / `RpmSettingCloseLoopSelectedIndex`
- The property change handlers look up RPM values from `RpmSettingCloseLoop` / `RpmSettingOpenLoop` lists
- These lists are built by `UpdateFgRatioList()` inside `InitializeDynamicBindingsAsync()`
- If the lists don't exist yet, the lookup silently fails and RPM values are not propagated

### 10.5 File Reference

| Layer | M8322 Family | M8314 Family |
|---|---|---|
| Base class (RPM properties + snapshot) | `ViewModels/Base/M8322ViewModelBase.cs` | `ViewModels/Base/M8314ViewModelBase.cs` |
| ViewModel with speed curve (handlers + post-load) | `ViewModels/M8322caViewModel.cs` | `ViewModels/M8314aaViewModel.cs` |
| ViewModel without speed curve | `ViewModels/M8322bbViewModel.cs`, `ViewModels/M8322bcViewModel.cs` | — |
| Snapshot interface | `Interfaces/IChipSnapshotExtender.cs` | `Interfaces/IChipSnapshotExtender.cs` |

---

## Appendix A: Initialization Order & Triggers

### Initialization Order

The initialization order in `InitializeDynamicBindingsAsync()` is critical for both chips:

```
1. UpdateFgRatioList()        // Build sorted RPM list (must be first)
2. UpdateSpeedCurveLists()    // Mode-dependent labels + AutoAssignRpmSelections()
3. await Task.Delay(100)      // Let UI respond
4. UpdateSpeedCurvePoints()   // Calculate XP/YP display values
5. UpdateRpmSettings()        // Calculate RPM1/RPM2 from sorted list (must be last)
```

**Why this order matters:**
- `UpdateRpmSettings()` performs a LINQ lookup on `RpmSettingCloseLoop` — if called before `UpdateFgRatioList()`, the list is empty/null
- `AutoAssignRpmSelections()` inside `UpdateSpeedCurveLists()` needs the sorted list to exist
- **M8314AA applies the same order** — previously had `UpdateSpeedCurveLists()` before `UpdateFgRatioList()`, causing RPM dropdowns to remain empty on initial load (fixed 2026-02-17)

### Runtime Update Triggers

#### M8322CA Trigger Field Mappings

| Trigger Field(s) | Action | Guard Flag |
|---|---|---|
| `Field0500` (mode) or `Field0502` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900` (RP1) or `Field0A00` (RP2) or `Field0B02` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400` (SO Type, REG 0x04) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

#### M8314AA Trigger Field Mappings

| Trigger Field(s) | Action | Guard Flag |
|---|---|---|
| `Field0400` (mode) or `Field0303` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0700` (RP1) or `Field0800` (RP2) or `Field0900` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0303`/`Field0402`/`Field0500`/`Field0600`/`Field0700`/`Field0800`/`Field0406`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0300` (SO Type, REG 0x03) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

All throttled methods use `Dispatcher.BeginInvoke` at `DispatcherPriority.DataBind` to merge multiple changes in the same cycle.

**Circular trigger safety:** FG Ratio field change triggers `ThrottleUpdateRpmSettings()` (recalculates RPM1/RPM2 display), but does NOT trigger `UpdateFgRatioList()` (that only triggers on SO Type change). So no infinite loop.

---

## Appendix B: V0 Reference Implementation

> **來源**：`GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs`（Line 1845-2054）

V0 的繪圖函式 `UpdateM8322SpeedCurvePlot()` 是 V1 四個獨立 SpeedCurve*Control 的前身。V0 將所有模式的繪圖邏輯集中在單一方法中，使用 ScottPlot 4（V1 使用 ScottPlot 5）。

### B.1 Overall Architecture

```
UpdateM8322SpeedCurvePlot()
  │
  ├─ Phase 1: 初始化圖表與座標軸
  ├─ Phase 2: 讀取暫存器值（XP/YP/RP）
  ├─ Phase 3: 依模式與起轉行為建構點陣列（dataX0/Y0, dataX1/Y1, dataX2/Y2）
  ├─ Phase 4: 繪製主曲線（3 段 Scatter，各自顏色與線型）
  ├─ Phase 5: COP 模式繪製 RPM Limit 橘色水平線
  ├─ Phase 6: 繪製座標投影輔助線（黑色虛點線）
  └─ Phase 7: 賦值給 UI 並刷新
```

全函式在 `Dispatcher.Invoke` 內執行（同步 UI 執行緒），每次呼叫重建整個 `WpfPlot` 實例。

### B.2 V0 vs V1 Architecture Comparison

| 特性 | V0 | V1 |
|:---|:---|:---|
| **繪圖庫** | ScottPlot 4 (`plt.AddScatter`) | ScottPlot 5 (`Plot.Add.Scatter`) |
| **程式結構** | 單一方法處理所有 4 模式 | 4-5 個獨立 UserControl 各自繪圖 |
| **曲線分段** | 3 段不同顏色（紅/綠/藍） | 1 段統一綠色 |
| **線型語意** | Solid=閉環, Dash=開環 | OOO=虛線, 其他=實線 |
| **UI 執行緒** | `Dispatcher.Invoke`（同步阻塞） | `Dispatcher.BeginInvoke` + Background（非同步） |
| **圖表實例** | 每次重建 `new WpfPlot()` | 清除後重繪（`Plot.Clear()`） |
| **輔助線** | 黑色 Dot 投影線（5 條/模式） | DeepSkyBlue dashed 參考線 |
| **座標軸** | 左 YP(%) + 右 RP(%)，1:1 刻度 | 左 Output Duty(%) + 右 RP(%)，1:1 刻度 |
| **COP 限制線** | `plt.AddScatter` 橘色線寬 4 | `Plot.Add.Scatter` 橘色線寬 2 |
| **XP1 Shutdown 列表** | 動態依 XP1 計算 | 標準: 動態依 XP1；M8322CA OOO: 固定 `{7.82, 4.695, 1.57, 0}` |
| **晶片支援** | M8322CA only | M8322CA + M8314AA |

---

*Consolidated: 2026-02-16 | Updated: 2026-02-24 (added Section 10: Snapshot Save/Load for RPM Settings — M8314AA now saves/restores RPM indices via IChipSnapshotExtender)*
*See also: [M8322CA_SPEED_CURVE_GUIDE.md](M8322CA_SPEED_CURVE_GUIDE.md) for frontend UI architecture, XAML layout, and dropdown specifications*
*See also: [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md) for FG Ratio tables, SO Type mapping, and Online RPM formulas*
*V0 source: `GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` Line 1845-2054*
*V1 source: `ViewModels/M8322caViewModel.cs`, `ViewModels/M8314aaViewModel.cs`, `Views/M8322ca/SpeedCurve*Control.xaml.cs`, `Views/M8314aa/SpeedCurve*Control.xaml.cs`*
