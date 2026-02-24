# 速度曲線 — 後端 / Code-Behind 指南（M8322CA & M8314AA）

本文件為速度曲線模組的**後端邏輯開發者指南**，涵蓋 M8322CA 和 M8314AA 兩款晶片的暫存器對應、轉換公式、繪圖演算法、起停轉邏輯、RPM 計算、動態綁定、欄位重新命名與 V0 參考實作。

> **前端 UI**（Canvas 佈局、XAML 規則、拖曳、下拉選單規格、座標參考）請參閱 [M83XX_SPEED_CURVE_GUIDE_ZH.md](M83XX_SPEED_CURVE_GUIDE_ZH.md)

**整合來源：**
- `M8322CA_SPEED_CURVE_DOCUMENTATION.md`
- `M8322_RPM_Calculation_Logic.md`
- `M8322_Dynamic_Binding_Analysis.md`
- `M8322CA_Speed_Curve_Dynamic_Dropdown Lists.md`（公式、觸發器、初始化順序）
- `M8322_GUI_Speed_Curve_統整.md`（暫存器表、繪圖演算法、範例、V0 分析）

---

## 目錄

1. [暫存器與欄位參考](#1-暫存器與欄位參考)
2. [轉換公式](#2-轉換公式)
3. [起停轉與閉環/開環轉換點](#3-起停轉與閉環開環轉換點)
4. [繪圖演算法](#4-繪圖演算法)
5. [RPM 計算](#5-rpm-計算)
6. [計算範例](#6-計算範例)
7. [動態綁定與執行時行為](#7-動態綁定與執行時行為)
8. [欄位重命名邏輯](#8-欄位重命名邏輯)
9. [實作細節與驗證](#9-實作細節與驗證)
10. [快照儲存/載入 RPM 設定](#10-快照儲存載入-rpm-設定)
11. [附錄 A：初始化順序與觸發器](#附錄-a初始化順序與觸發器)
12. [附錄 B：V0 參考實作](#附錄-bv0-參考實作)

---

## 1. 暫存器與欄位參考

### 1.1 M8322CA 暫存器映射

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

### 1.2 M8314AA 暫存器映射

| 參數 | 暫存器 | 位元 | ViewModel 欄位 | 原始值範圍 | 說明 |
|:---|:---:|:---:|:---|:---:|:---|
| **FanCurveMode** | 0x04 | [1:0] | `Field0400` | 0-3 | 速度曲線模式選擇 |
| **XP1** | 0x03 | [7:3] | `Field0303` | 0-31 | 輸入端第 1 轉折點 |
| **XP2** | 0x04 | [5:2] | `Field0402` | 0-15 | 輸入端第 2 轉折點 |
| **XP1 Min Mode** | 0x04 | [6] | `Field0406` | 0-1 | 0=Shutdown, 1=Min Mode |
| **YP1** | 0x05 | [4:0] | `Field0500` | 0-31 | 輸出端第 1 轉折點（**5 位元**） |
| **YP2/RP3** | 0x06 | [4:0] | `Field0600` | 0-31 | 輸出端第 2 轉折點（**5 位元**） |
| **XP1 Shutdown Mode (%)** | 0x08 | [7:6] | `Field0806` | 0-3 | Shutdown 模式起轉閾值 |
| **RP1/XP3** | 0x07 | [5:0] | `Field0700` | 0-63 | 閉環速度 1 / OOO 模式的 XP3 |
| **RP2/YP3** | 0x08 | [5:0] | `Field0800` | 0-62 | 閉環速度 2 / OOO 模式的 YP3（**63 項**） |
| **SO Type** | 0x03 | [0] | `Field0300` | — | 速度輸出類型 |
| **FG Ratio** | 0x09 | [5:0] | `Field0900` | 0-63 | FG 比率（固定 soValue=4） |

### 1.3 暫存器位址比較

| 參數 | M8322CA 欄位 | M8322CA 暫存器 | M8314AA 欄位 | M8314AA 暫存器 | 差異 |
|:---|:---|:---|:---|:---|:---|
| 模式 | `Field0500` | 0x05[1:0] | `Field0400` | 0x04[1:0] | 位址 |
| XP1 | `Field0502` | 0x05[7:2] | `Field0303` | 0x03[7:3] | 位址 |
| XP2 | `Field0600` | 0x06[3:0] | `Field0402` | 0x04[5:2] | 位址 |
| Min Mode | `Field0604` | 0x06[4] | `Field0406` | 0x04[6] | 位址 |
| YP1 | `Field0700` | 0x07[5:0] 6 位元 | `Field0500` | 0x05[4:0] **5 位元** | **位址 + 寬度** |
| YP2 | `Field0800` | 0x08[5:0] 6 位元 | `Field0600` | 0x06[4:0] **5 位元** | **位址 + 寬度** |
| XP1 Shutdown | `Field0806` | 0x08[7:6] | `Field0806` | 0x08[7:6] | 相同 |
| RP1 | `Field0900` | 0x09[5:0] | `Field0700` | 0x07[5:0] | 位址 |
| RP2 | `Field0A00` | 0x0A[5:0] 64 項 | `Field0800` | 0x08[5:0] **63 項** | **位址 + 數量** |
| SO Type | `Field0400` | 0x04[2:0] | `Field0300` | 0x03[0] | 位址 |
| FG Ratio | `Field0B02` | 0x0B[7:2] | `Field0900` | 0x09[5:0] | 位址 |

### 1.4 檔案參考

| 層級 | M8322CA | M8314AA |
|---|---|---|
| 基底類別 | `ViewModels/Base/M8322ViewModelBase.cs` | `ViewModels/Base/M8314ViewModelBase.cs` |
| ViewModel | `ViewModels/M8322caViewModel.cs` | `ViewModels/M8314aaViewModel.cs` |
| 欄位綁定 | `Helpers/RegisterLookupHelper.cs` | `Helpers/RegisterLookupHelper.cs` |
| ComboBoxDataModel | `Models/RegisterModel.cs` | `Models/RegisterModel.cs` |
| XAML 視圖 | `Views/M8322ca/SpeedCurve*.xaml` | `Views/M8314aa/SpeedCurve*.xaml` |
| Code-behind | `Views/M8322ca/SpeedCurve*.xaml.cs` | `Views/M8314aa/SpeedCurve*.xaml.cs` |

---

## 2. 轉換公式

### 2.1 M8322CA 標準模式公式（COO、CCO、COP）

| 參數 | 公式 | 值域 |
|:---|:---|:---|
| **XP1** | `val × 1.564` | 0.000 ~ 48.484 |
| **XP2** | `val × 3.128 + 53.08` | 53.080 ~ 99.992 |
| **YP1** | `val × 0.782` | 0.000 ~ 49.266 |
| **YP2** | `val × 0.782 + 50.734` | 50.734 ~ 99.940 |
| **RP1** | `val × 0.782` | 0.000 ~ 49.266 |
| **RP2** | `val × 0.782 + 50.734` | 50.734 ~ 99.940 |

其中 `val` 為暫存器的原始整數值（`NumericValue`）。

#### XP1 Shutdown Mode (%) — 標準

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 0 |
| 1 | 3.125 |
| 2 | 6.25 |
| 3 | 9.375 |

公式：`val × 3.125`

### 2.2 M8322CA OOO 模式公式（反轉/重映射）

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

### 2.3 M8314AA 公式差異

M8314AA 與 M8322CA 共用相同的 XP1、XP2、RP1、RP2 公式，但因位元寬度差異導致 YP1 和 YP2 不同：

| 參數 | M8322CA 公式 | M8314AA 公式 | 差異 |
|:---|:---|:---|:---|
| XP1 | val × 1.564 | val × 1.564 | 相同 |
| XP2 | val × 3.128 + 53.08 | val × 3.128 + 53.08 | 相同 |
| **YP1** | val × 0.782（64 項） | **val × 1.564**（32 項） | **步進加倍** |
| **YP2** | val × 0.782 + 50.734（64 項） | **val × 1.564 + 51.52**（32 項） | **步進與偏移不同** |
| RP1 | val × 0.782 | val × 0.782 | 相同 |
| **RP2** | val × 0.782 + 50.734（64 項） | **val × 0.782 + 偏移**（63 項） | **CCC: 偏移=25.71；COO/CCO: 偏移=50.73** |
| **Min Duty** | yp1 × 0.782 × 0.5 | **yp1 × 1.564 × 0.5 = yp1 × 0.782** | **輸入步進不同** |

### 2.4 M8314AA OOO 模式差異

| 參數 | M8322CA OOO | M8314AA OOO |
|:---|:---|:---|
| **XP2** | 75 - (15 - val) × 3.128 | **val × 3.128 + 28.05** |
| **YP2** | 75 - (63 - val) × 0.782 | **val × 1.564 + 26.49** |
| **XP3** | 100 - (63 - val) × 0.782 | **val × 0.782 + 50.73** |
| **YP3** | val × 0.782 + 50.734 | **val × 0.782 + 50.73** |
| **XP1 Shutdown** | 固定列表 {7.82, 4.695, 1.57, 0} | **與標準模式相同的動態 XP1 列表** |

### 2.5 M8314AA ItemList 產生

```
標準模式：
  XP1:  [0..31] → [i × 1.564]           = {0.000, 1.564, ..., 48.484}      （與 M8322CA 相同）
  XP2:  [0..15] → [i × 3.128 + 53.08]   = {53.080, 56.208, ..., 99.992}    （相同）
  YP1:  [0..31] → [i × 1.564]           = {0.000, 1.564, ..., 48.484}      ← 32 項（vs 64）
  YP2:  [0..31] → [i × 1.564 + 51.52]   = {51.520, 53.084, ..., 100.000}   ← 步進+偏移不同
  RP1:  [0..63] → [i × 0.782]           = {0.000, 0.782, ..., 49.266}      （相同）
  RP2 (COO/CCO): [0..62] → [i × 0.782 + 50.73]  = {50.730, 51.512, ..., 99.206}  ← 63 項
  RP2 (CCC):     [0..62] → [i × 0.782 + 25.71]  = {25.710, 26.492, ..., 74.194}  ← CCC 特殊偏移

OOO 模式：
  XP2:  [0..15] → [i × 3.128 + 28.05]        = {28.050, ..., 74.970}        ← 線性（非反轉）
  XP3:  [0..63] → [i × 0.782 + 50.73]        = {50.730, ..., 99.876}        ← 線性（非反轉）
  YP2:  [0..31] → [i × 1.564 + 26.49]        = {26.490, ..., 75.474}        ← 線性（非反轉）
  YP3:  [0..62] → [i × 0.782 + 50.73]        = {50.730, ..., 99.208}        ← 63 項
```

### 2.6 衍生顯示值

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
Yp1Setting = FormattableString.Invariant($"{yp1 * 1.564:F1}%");          // ← 步進 1.564
Yp2Setting = FormattableString.Invariant($"{yp2 * 1.564 + 51.52:F1}%"); // ← 步進+偏移不同
MinDutySetting = FormattableString.Invariant($"{yp1 * 0.782:F4}");       // ← yp1 × 1.564 × 0.5
```

---

## 3. 起停轉與閉環/開環轉換點

### 3.1 轉換點公式

| 轉換點 | COO | CCO | COP（M8322CA） | CCC（M8314AA） | OOO |
|:---|:---|:---|:---|:---|:---|
| **起轉點** | XP1Mode + 1.2 | XP1Mode + 1.2 | XP1Mode + 1.2 | 不適用（固定 SD Duty） | XP1Mode + 1.2 |
| **停轉點** | XP1Mode | XP1Mode | XP1Mode | 不適用 | XP1Mode |
| **Close→Open** | XP1 + 1.2 | **XP2 + 1.2** | XP1 + 1.2 | 不適用（全閉環） | 不適用 |
| **Open→Close** | XP1 | **XP2** | XP1 | 不適用 | 不適用 |

> **注意**：起轉點/停轉點僅在 Shutdown 模式且 XP1Mode > 0 時有意義；Min 模式下起轉點為 0。CCC 模式為全閉環，無起停轉及 Close/Open 切換概念。

### 3.2 COO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 ≠ 0 | 0 | 隱藏 | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 = 0 | 0 | 隱藏 | 0 | 隱藏 |

### 3.3 COO — Min 模式

| 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|
| 0 | 隱藏 | XP1 + 1.2 | XP1 |

### 3.4 CCO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | **XP2 + 1.2** | **XP2** |
| XP1Mode = 0 | 0 | 隱藏 | **XP2 + 1.2** | **XP2** |

### 3.5 CCO — Min 模式

| 起轉點 | Close→Open | Open→Close |
|:---|:---|:---|
| 0 | **XP2 + 1.2** | **XP2** |

### 3.6 COP — 與 COO 相同（僅 M8322CA）

COP 的起轉點與閉環/開環轉換點公式與 COO 完全一致。

### 3.7 CCC — 無起停轉或閉環/開環轉換（僅 M8314AA）

CCC 模式為全閉環，不存在起停轉概念或 Close→Open / Open→Close 轉換點。曲線從固定的 SD Duty (6.3%) 開始。

### 3.8 OOO — 無閉環/開環轉換

OOO 模式為全開環，不存在 Close→Open / Open→Close 轉換點。

| 模式 | XP1 Shutdown mode(%) | 起轉點 | 停轉點 |
|:---|:---|:---|:---|
| **Shutdown** | > 0 | xp1Mode + 1.2 | xp1Mode |
| **Shutdown** | = 0 | 0 | 隱藏 |
| **Minimum** | 不適用 | 0 | 隱藏 |

### 3.9 實作程式碼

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
case 3: // COP (M8322CA) 或 CCC (M8314AA)
    // M8314AA CCC：Close2OpenPoint = null，Open2ClosePoint = null
    if (!isMinMode && xp1Mode == 0 && xp1 == 0)
    {
        Close2OpenPoint = 0;
        Open2ClosePoint = null; // 隱藏
    }
    else
    {
        Close2OpenPoint = (decimal?)(xp1 + 1.2);
        Open2ClosePoint = (decimal?)xp1;
    }
    break;
```

---

## 4. 繪圖演算法

所有模式共用以下座標系：
- **X 軸**：輸入 Duty Cycle (%)，範圍 0-100
- **Y 軸（左）**：輸出 Duty Cycle (%)，範圍 0-100
- **Y 軸（右）**：RP (%) — 僅 COO/CCO/COP 啟用（OOO 和 CCC 不啟用）

### 4.1 COO 模式

**檔案**：`Views/M8322ca/SpeedCurveCooControl.xaml.cs`（M8322CA），`Views/M8314aa/SpeedCurveCooControl.xaml.cs`（M8314AA）

```
公式（M8322CA）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

Shutdown 模式（XP1Mode > 0）:
  閉環: (0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1)
  開環:  (XP1, YP1) → (XP2, YP2) → (100, 100)

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)

Min 模式:
  (0, RP1) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)
```

> **M8314AA：** 相同的曲線結構，但使用不同的欄位綁定和 YP1/YP2 公式：
> - `xp1 = Field0303 × 1.564`，`xp2 = Field0402 × 3.128 + 53.08`
> - `rp1 = Field0700 × 0.782`，`yp1 = Field0500 × 1.564`，`yp2 = Field0600 × 1.564 + 51.52`

**線型**：閉環 = 綠色實線（LineWidth=2），開環 = 綠色虛線（LineWidth=2）
**參考線**：DeepSkyBlue 虛線（LineWidth=1.5），用於 XP1/YP1、XP2/YP2、100/100。RP1 水平參考線橫跨全寬（0→100）。

> **錯誤修正（2026-02-17）**：閉環點 `(xp1ModeVal, rp1)` 現在無條件包含在曲線中（不再以 `xp1ModeVal > 0` 為條件），修正了 Shutdown 模式中 `xp1ModeVal == 0` 時缺少該點的問題。

### 4.2 CCO 模式

**檔案**：`Views/M8322ca/SpeedCurveCcoControl.xaml.cs`（M8322CA），`Views/M8314aa/SpeedCurveCcoControl.xaml.cs`（M8314AA）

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

> **M8314AA：** 相同的曲線結構，不同的欄位綁定：
> - `xp1 = Field0303 × 1.564`，`xp2 = Field0402 × 3.128 + 53.08`
> - `rp1 = Field0700 × 0.782`，`rp2 = Field0800 × 0.782 + 50.73`
> - `yp2 = Field0600 × 1.564 + 51.52`（步進和偏移不同）

**關鍵差異**：XP2 處存在 **垂直跳變**（RP2 → YP2），代表從閉環到開環的切換。
**線型**：綠色實線，寬度 2px，標記點 5px

> **錯誤修正（2026-02-17）**：閉環點 `(xp1ModeVal, rp1)` 現在無條件包含在曲線中（同 COO 修正）。

### 4.3 OOO 模式

**檔案**：`Views/M8322ca/SpeedCurveOooControl.xaml.cs`（M8322CA），`Views/M8314aa/SpeedCurveOooControl.xaml.cs`（M8314AA）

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
  yp1 = Field0500 × 1.564                        ← 步進 1.564（vs 0.782）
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

> **錯誤修正（2026-02-17）**：曲線點 `(xp1ModeVal, yp1)` 現在無條件包含在曲線中（同 COO/CCO/COP 修正）。

**線型**：**綠色虛線（Dashed）**，寬度 2px，標記點 5px
**參考線**：DeepSkyBlue 虛線，用於 XP1-3/YP1-3 和 100/100（水平+垂直到座標軸）

#### 4.3.1 OOO 點順序驗證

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

### 4.4 COP 模式（僅 M8322CA）

**檔案**：`Views/M8322ca/SpeedCurveCopControl.xaml.cs`

```
公式（與 COO 相同）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  rp2 = Field0A00 × 0.782 + 50.734     ← RPM Limit（Protect Level）線高度
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

閉環（綠色實線）：與 COO 完全一致
  Shutdown（XP1Mode > 0）: (0,0) → (XP1Mode,0) → (XP1Mode,RP1) → (XP1,RP1)
  Shutdown（XP1Mode = 0）: (0,0) → (XP1Mode,RP1) → (XP1,RP1)
  Min 模式:                (0,RP1) → (XP1,RP1)

開環（綠色虛線）：(XP1,YP1) → (XP2,YP2) → (100,100)

RPM Limit（橘色 Scatter）：
  Y = RP2 水平線 (0→100)，繪製為 Scatter {0,100}/{rp2,rp2}
  MarkerSize=0

參考線：DeepSkyBlue 虛線（LineWidth=1.5）
  XP1/YP1、XP2/YP2、100/100 水平+垂直 + RP1 全寬水平

實線覆蓋：見 § 4.6
```

**線型**：閉環 = 綠色實線（LineWidth=2），開環 = 綠色虛線（LineWidth=2），RPM Limit = 橘色實線 Scatter（LineWidth=2，MarkerSize=0）
**參考線**：DeepSkyBlue 虛線（LineWidth=1.5），用於 XP1/YP1、XP2/YP2、100/100。RP1 水平參考線橫跨全寬（0→100）。

### 4.5 CCC 模式（僅 M8314AA）

**檔案**：`Views/M8314aa/SpeedCurveCccControl.xaml.cs`

```
公式：
  xp1 = Field0303 × 1.564
  xp2 = Field0402 × 3.128 + 53.08
  rp1 = Field0700 × 0.782
  rp2 = Field0800 × 0.782 + 25.71
  rp3 = Field0600 × 1.564 + 51.52
  sdDuty = 6.3（常數，硬編碼）

點陣列：
  (0,0) → (6.3,0) → (6.3,RP1) → (XP1,RP1) → (XP1,RP2) → (XP2,RP2) → (XP2,RP3) → (100,RP3)

線型：綠色實線，LineWidth=2，MarkerSize=5
參考線：DeepSkyBlue 虛線，用於 XP1、XP2 垂直線 + RP1、RP2、RP3 水平線（全寬 0→100）
驗證：XP2≥XP1，RP3≥RP2≥RP1
```

**關鍵特徵**：
- **全閉環**：無 Close→Open 轉換，無起停轉邏輯
- **階梯函數形狀**：每段為水平或垂直線段
- **固定起始段**：SD Duty = 6.3% 是硬編碼常數
- **Y 軸標籤**：RP(%)（非 YP(%)），因為所有段都是閉環
- **Field0600 重命名**：CCC 模式下顯示為 "RP3(%)"

#### 4.5.1 CCC 點順序驗證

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

### 4.6 實線覆蓋技術

所有閉環模式（COO、CCO、COP）在參考線**之後**繪製綠色實線覆蓋段，以保持視覺清晰。若無覆蓋，DeepSkyBlue 虛線參考線可能在視覺上遮蓋閉環主曲線的部分區域。

**共用覆蓋段（COO、CCO、COP）：**

1. **垂直跳變**：`(xp1ModeVal, 0)` → `(xp1ModeVal, rp1)` — 僅在非 Min（Shutdown）模式下繪製
2. **水平段**：`(xp1ModeVal, rp1)` → `(xp1, rp1)` — 僅在非 Min 模式下繪製
3. **開環↔閉環轉換**：`(xp1, rp1)` → `(xp1, yp1)` — 當 `Math.Abs(rp1 - yp1) > 0.01` 時繪製

**CCO 額外覆蓋：**

4. **對角線**：`(xp1, rp1)` → `(xp2, rp2)` — CCO 閉環對角線段
5. **xp2 處的轉換**：`(xp2, rp2)` → `(xp2, yp2)` — 當 `Math.Abs(rp2 - yp2) > 0.01` 時繪製

**實作**：每個覆蓋繪製為獨立的 `Plot.Add.Scatter`，`Color = Colors.Green`，`LineWidth = 2`，`MarkerSize = 0`。使用與閉環主曲線相同的顏色和寬度，以無縫覆蓋參考線交叉處。

> **注意**：CCC 模式不使用實線覆蓋技術，因為其 DeepSkyBlue 參考線不會在相同位置遮蓋曲線段。M8314AA 的 COO/CCO 使用與 M8322CA 相同的覆蓋邏輯。

### 4.7 共用起始段邏輯

所有模式（CCC 除外）共用 `XP1Mode` 值的讀取邏輯：

```
1. 從 Field0806.ItemList 取得對應百分比字串
2. 嘗試 Parse 為 double
3. 若失敗，回退公式：Field0806.NumericValue × 3.125
4. 計算 startPoint = XP1Mode + 1.2
5. 若 startPoint > XP1，則 startPoint = XP1（上限夾鉗）
```

> **M8314AA OOO**：使用與標準模式相同的動態 XP1 列表（無特殊固定列表，不像 M8322CA 的 `{7.82, 4.695, 1.57, 0}`）。

### 4.8 繪圖觸發與渲染

*   **繪圖庫**：ScottPlot 5
*   **觸發**：ViewModel 中的 `RequestPlotUpdate` 動作 → code-behind 的 `DrawSpeedCurve()`
*   **共用邏輯**：
    1.  清除 Plot。
    2.  根據當前暫存器值和公式計算 X/Y 陣列（模式感知）。
    3.  **起始段**：邏輯處理 `isMinMode` 以繪製 YP1/RP1 處的水平線或從 0 開始的階梯。
    4.  **段落**：繪製連接計算點的線段。
    5.  **UI 狀態**：停用 `XP1_Shutdown_mode_Container`（`IsEnabled = false`，Min 模式下灰顯），隱藏 `RunStopPointPanel`（Min 模式或 Shutdown 模式且 xp1ModeVal=0 時隱藏）。
    6.  `Plot.Refresh()` 透過 `DispatcherPriority.Background`。

---

## 5. RPM 計算

> **延伸閱讀**：FG Ratio 完整對照表、Online 轉速公式、SO Type 對照表請參閱 [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

### 5.1 用途與顯示

Rpm1Setting 和 Rpm2Setting **不會繪製在速度曲線圖上**。它們是 UI 側邊面板的**綠色唯讀文字欄位**，用途為：將圖表上 RP(%) 軸的抽象百分比換算成使用者可理解的**實際馬達轉速（RPM）**。僅 COO/CCO/COP 模式使用（OOO 和 CCC 模式無閉環 RPM 概念）。

> [!NOTE]
> 本節的 RPM 計算為 **UI 顯示用途**（將 RP(%) 換算為實際 RPM）。硬體端的 **Online 即時轉速讀取**使用不同公式，詳見 [§ 5.8](#58-online-即時轉速公式硬體讀取)。

### 5.2 資料流程

```
                     硬體暫存器                     UI 控制項
                   ┌──────────┐
  FG Ratio Reg ──→ │ FgRatio  │──→ 閉環 RPM（ComboBox 下拉選單）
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

> M8322CA 對 RP2 使用固定偏移 50.734。M8314AA 根據模式調整：CCC 模式使用偏移 25.71，COO/CCO 使用 50.73。

### 5.3 公式

#### Rpm1Setting

$$\text{Rpm1} = \underbrace{\left( \text{RP1}_{\text{raw}} \times 0.782 \right)}_{\text{RP1(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

#### Rpm2Setting

$$\text{Rpm2} = \underbrace{\left( \text{RP2}_{\text{raw}} \times 0.782 + 50.734 \right)}_{\text{RP2(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

**公式本質**：`Rpm = RP(%) × CloseLoopRPM / 100`

- **第一步** `RP1_raw × 0.782`：將暫存器原始值轉換為 **RP1(%)**，即速度曲線圖右 Y 軸上的值
- **第二步** `× CloseLoopRPM / 100`：將百分比乘以使用者選擇的目標 RPM，得到**實際轉速**

> **注意：** 最終結果使用 `Math.Round(value, 1)` 四捨五入至小數點第一位。

### 5.4 實作程式碼

```csharp
// 在 UpdateRpmSettings() 內 — M8322CA 和 M8314AA 通用
uint closeLoopIdx = RpmSettingCloseLoopSelectedIndex ?? 0;
var item = RpmSettingCloseLoop?.FirstOrDefault(x => x.Index == closeLoopIdx);
decimal closeLoopRpm = (item?.Value != null) ? Convert.ToDecimal(item.Value) : 0;

// RPM1 = RP1 暫存器值 × 步進 × closeLoopRpm / 100
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);

// RPM2 = (RP2 暫存器值 × 步進 + 偏移) × closeLoopRpm / 100
// M8314AA：CCC 模式偏移 = 25.71，其他 = 50.73；M8322CA：始終 50.734
uint fanCurveMode = Field0400?.Field?.NumericValue ?? 0;
bool isCccMode = (fanCurveMode == 3);
decimal rp2Offset = isCccMode ? 25.71m : 50.73m;
decimal val2 = ((rp2 * 0.782m + rp2Offset) * closeLoopRpm / 100m);
Rpm2Setting = Math.Round(val2, 1).ToString("F1", CultureInfo.InvariantCulture);
```

**重要：** 查找使用 `FirstOrDefault(x => x.Index == closeLoopIdx)` — **非**陣列索引 — 因為列表按 RPM 值排序，非按暫存器索引。

### 5.5 變數

| 變數 | M8322CA 來源 | M8314AA 來源 | 說明 |
|:---|:---|:---|:---|
| `RP1_raw` | `Field0900.NumericValue` | `Field0700.NumericValue` | RP1 暫存器原始值 (0-63) |
| `RP2_raw` | `Field0A00.NumericValue` | `Field0800.NumericValue` | RP2 暫存器原始值 (0-63/62) |
| `CloseLoopRPM` | `RpmSettingCloseLoop` 下拉選單 | `RpmSettingCloseLoop` 下拉選單 | 使用者選擇的閉環目標 RPM |

### 5.6 FG Ratio / RPM 表

RPM 下拉選單由 SO Type 欄位觸發更新。FG Ratio 表固定使用 `soValue = 4`：

```
FG Ratio 表（index i = 0..63）：
  當 i < 0x20 (32)：RPM(i) = 30690 × i × 4 / 31 / soValue
  當 i ≥ 0x20 (32)：RPM(i) = 30690 × 4 / (i - 0x20) / soValue
```

結果四捨五入至小數點第 1 位，排序後產生 RPM 下拉選單項目。

### 5.7 依模式的 FG Ratio 寫回

使用者選擇 RPM 後，選中項目的索引會寫入 FG Ratio 暫存器，行為依模式而異：

**M8322CA：**

| 模式 | CloseLoop 選擇 → FG Ratio | OpenLoop 選擇 → FG Ratio |
|:---|:---|:---|
| **COO / COP** | 寫入 | 同步為 CloseLoop 的值 |
| **CCO** | 寫入 | 寫入（獨立） |
| **OOO** | 不寫入 | 寫入 |

**M8314AA：**

| 模式 | CloseLoop 選擇 → FG Ratio | OpenLoop 選擇 → FG Ratio |
|:---|:---|:---|
| **COO / CCC** | 寫入 | 同步為 CloseLoop 的值 |
| **CCO** | 寫入（獨立） | 寫入（獨立） |
| **OOO** | 不寫入 | 寫入 |

#### Offline / PGM 模式的 FG Ratio 寫入規則

上表描述的是 **Online test 時使用者選擇 RPM 下拉選單**的寫回行為。在 **Offline**（離線）或 **PGM**（Programming）模式下，FG Ratio 暫存器的寫入規則如下：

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

## 6. 計算範例

### 範例 1：COO Shutdown 模式（M8322CA）

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500（模式） | 0（COO） |
| Field0502（XP1） | 10 |
| Field0600（XP2） | 8 |
| Field0604（Min Mode） | 0（Shutdown） |
| Field0700（YP1） | 20 |
| Field0800（YP2） | 40 |
| Field0806（XP1 Shutdown） | 1 |
| Field0900（RP1） | 15 |
| Field0A00（RP2） | 30 |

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

### 範例 2：OOO Min 模式（M8322CA）

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500（模式） | 2（OOO） |
| Field0502（XP1） | 10 |
| Field0600（XP2） | 8 |
| Field0604（Min Mode） | 1（Min） |
| Field0700（YP1） | 20 |
| Field0800（YP2） | 40 |
| Field0900（XP3/RP1） | 50 |
| Field0A00（YP3/RP2） | 30 |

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

### 範例 3：CCO Shutdown 模式（M8322CA）

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0500（模式） | 1（CCO） |
| Field0502（XP1） | 10 |
| Field0600（XP2） | 8 |
| Field0604（Min Mode） | 0（Shutdown） |
| Field0806（XP1 Shutdown） | 2 |
| Field0900（RP1） | 15 |
| Field0A00（RP2） | 30 |
| Field0800（YP2） | 40 |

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

### 範例 4：CCC 模式（M8314AA）

**暫存器設定**：

| 暫存器 | 原始值 |
|:---|:---:|
| Field0400（模式） | 3（CCC） |
| Field0303（XP1） | 10 |
| Field0402（XP2） | 8 |
| Field0700（RP1） | 15 |
| Field0800（RP2） | 30 |
| Field0600（RP3） | 20 |

**計算結果（CCC 公式）**：

| 參數 | 公式 | 結果 |
|:---|:---|:---:|
| XP1 | 10 × 1.564 | **15.64%** |
| XP2 | 8 × 3.128 + 53.08 | **78.10%** |
| RP1 | 15 × 0.782 | **11.73%** |
| RP2 | 30 × 0.782 + 25.71 | **49.17%** |
| RP3 | 20 × 1.564 + 51.52 | **82.80%** |
| SD Duty | （常數） | **6.30%** |

**繪圖點陣列**：

```
(0, 0) → (6.3, 0) → (6.3, 11.73) → (15.64, 11.73) → (15.64, 49.17) → (78.10, 49.17) → (78.10, 82.80) → (100, 82.80)
```

**驗證**：XP2 (78.10) ≥ XP1 (15.64) ✓，RP3 (82.80) ≥ RP2 (49.17) ≥ RP1 (11.73) ✓

### RPM 計算範例

```
已知條件：
  RP1 暫存器原始值 = 30
  RP2 暫存器原始值 = 50
  使用者選擇 CloseLoopRPM = 3960.0（從 FG Ratio 下拉選單）

步驟 1 — 轉換為百分比（圖表右 Y 軸的值）：
  RP1(%) = 30 × 0.782        = 23.46%
  RP2(%) = 50 × 0.782 + 50.734 = 89.83%   （M8322CA；M8314AA COO/CCO: +50.73，CCC: +25.71）

步驟 2 — 換算為實際 RPM（綠色文字欄位的值）：
  Rpm1 = 23.46 × 3960 / 100 = 929.0 RPM
  Rpm2 = 89.83 × 3960 / 100 = 3557.3 RPM
```

---

## 7. 動態綁定與執行時行為

### 7.1 動態 ItemList 變更

**分析檔案：** `ViewModels/M8322caViewModel.cs`（M8322CA），`ViewModels/M8314aaViewModel.cs`（M8314AA）

#### 快速參考（M8322CA）

| 目標項目 | 變更流程 | 類型 |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists 與名稱** | `FanCurveModeVar.Value` / `SelectedChip` => `計算迴圈` => `ItemList` 與 `Name` | 動態列表 |
| **AlignSpeed.ItemList** | `AlignCycleVar.Value` => `cycle` => `TargetRpmSpeedList` => `AlignSpeed.ItemList` | 動態列表 |
| **IpdSpeedVar.ItemList** | `AlignSpeed.Value` => `baseValue` => `除數列表` => `IpdSpeedVar.ItemList` | 動態列表 |
| **OutputDutyChangeTime.ItemList** | `OptionSsDouble.BinValue` => `布林值` => `列表選擇` => `ItemList` | 動態列表 |
| **Kp / Logic Bits** | `Kp`（UI）<=> `UpdateTimeOption` + `SteadyZoneOption` | **雙向** |
| **PWM Frequency Bits** | `PwmFrequency` <=> `0x04[6]` & `0x01[7]` | **雙向** |
| **Acceleration Stability Bits** | `AccelerationStability` <=> `0x0F[3]` & `0x05[7]` | **雙向** |
| **Ipd Detection Current Bits** | `IpdDetectionCurrent` <=> `0x0D[3]` & `0x0C[0]` | **雙向** |
| **Floating Phase Bits** | `FloatingPhase` <=> `0x02[5]` & `0x0B[1]` | **雙向** |
| **Ipd CL Level Bits** | `IpdClLevelValue` <=> `0x0F[2]` & `0x0D[3]` | **雙向** |
| **RPM 選擇 / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | 暫存器同步 |
| **啟動互斥** | `UI 參數` => `邏輯` => `OneCycleStartup` / `FullDuty` | 互斥 |

#### 快速參考（M8314AA）

| 目標項目 | 變更流程 | 類型 |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists 與名稱** | `FanCurveMode.Value` => `計算迴圈` => `ItemList` 與 `Name` | 動態列表 |
| **DriveModeLowDuty** | `DriveModeLowDuty` <=> `0x05[7]` & `0x02[7]` | **雙向** |
| **DriveModeHighDuty** | `DriveModeHighDuty` <=> `0x0B[7]` & `0x0A[7]` | **雙向** |
| **超高頻驅動** | `IsUltraHighFreqDrive` => REG00 頻率欄位 ComboBoxLists | 切換 |
| **超高頻輸出** | `IsUltraHighFreqOutput` => SO Type ComboBoxList | 切換 |
| **啟動速度** | `Field0605`（週期計數）=> `Field0203` ItemList | 動態列表 |
| **RPM 選擇 / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | 暫存器同步 |

### 7.2 維護注意事項

1.  **無窮迴圈防止**：雙向屬性**必須**使用防護旗標（`_isUpdatingKp`、`_isUpdatingDriveMode` 等）。
2.  **Dispatcher 優先級**：繪圖更新應使用 `DataBind` 或 `Background` 優先級以維持 UI 響應性。
3.  **Null 還原模式**：當底層 ItemLists 變更時，用於強制 ComboBox 重新整理。

---

## 8. 欄位重命名邏輯

當速度曲線模式變更時，`UpdateSpeedCurveLists()` 動態修改欄位名稱與下拉選單。

### 8.1 M8322CA 重命名

#### OOO 模式（Mode = 2）

| 原始欄位 | 原始名稱 | OOO 名稱 | 公式變更 |
|:---|:---|:---|:---|
| `Field0900` | RP1(%) | **XP3(%)** | `i × 0.782` → `100 - (63 - i) × 0.782` |
| `Field0A00` | RP2(%) | **YP3(%)** | 不變 |
| `Field0800` | YP2(%) | YP2(%) | `i × 0.782 + 50.734` → `75 - (63 - i) × 0.782` |
| `Field0600` | XP2(%) | XP2(%) | `i × 3.128 + 53.08` → `75 - (15 - i) × 3.128` |
| `Field0806` | XP1 Shutdown | XP1 Shutdown | 標準列表 → `{7.82, 4.695, 1.57, 0}` |
| `Field0700` | Min. Duty(%) | **YP1(%)** | 不變 |

#### 標準模式（COO / CCO / COP）

| 欄位 | COO / COP 名稱 | CCO 名稱 |
|:---|:---|:---|
| `Field0900` | RP1(%) | RP1(%) |
| `Field0A00` | RP2(%) | RP2(%) |
| `Field0700` | **Min. Duty(%)** | **YP1(%)** |

> **規則**：YP1 在 COO 和 COP 模式顯示為 "Min. Duty(%)"；在 CCO 和 OOO 模式顯示為 "YP1(%)"。

### 8.2 M8314AA 重命名

#### OOO 模式（Mode = 2）

| 原始欄位 | 原始名稱 | OOO 名稱 | 公式變更 |
|:---|:---|:---|:---|
| `Field0700` | RP1(%) | **XP3(%)** | `i × 0.782` → `i × 0.782 + 50.73` |
| `Field0800` | RP2(%) | **YP3(%)** | `i × 0.782 + 50.73` → `i × 0.782 + 50.73`（不變） |
| `Field0600` | YP2(%) | YP2(%) | `i × 1.564 + 51.52` → `i × 1.564 + 26.49` |
| `Field0402` | XP2(%) | XP2(%) | `i × 3.128 + 53.08` → `i × 3.128 + 28.05` |
| `Field0500` | YP1(%) | **YP1(%)** | 不變（始終為 "YP1(%)"） |

#### CCC 模式（Mode = 3）

| 欄位 | CCC 名稱 | 說明 |
|:---|:---|:---|
| `Field0600` | **RP3(%)** | 標準模式："YP2(%)" |
| `Field0700` | RP1(%) | 不變 |
| `Field0800` | RP2(%) | 不變 |
| `Field0500` | YP1(%) | 不變（CCC 繪圖中未使用） |

#### 標準模式（COO / CCO）

| 欄位 | COO 名稱 | CCO 名稱 |
|:---|:---|:---|
| `Field0700` | RP1(%) | RP1(%) |
| `Field0800` | RP2(%) | RP2(%) |
| `Field0600` | YP2(%) | YP2(%) |
| `Field0500` | **YP1(%)** | **YP1(%)** |

> **M8314AA 規則**：YP1（`Field0500`）**始終**顯示為 "YP1(%)"，不像 M8322CA 在 COO/COP 模式重命名為 "Min. Duty(%)"。MinDuty 在 M8314AA 中是一個獨立的唯讀計算欄位。

---

## 9. 實作細節與驗證

### 9.1 驗證狀態

*   **COO**：佈局已根據參考設計驗證。RP2 已隱藏。分為閉環（實線）+ 開環（虛線）。參考線和覆蓋層完整實作。起停轉/閉環開環邏輯符合規格。RPM 計算使用 ComboBox 選擇的 RPM 值。
*   **CCO**：與 COO 相同架構，具有 CCO 特有的 XP2 處垂直跳變和對角線覆蓋。XP1 Shutdown mode(%) 在 Min 模式下停用。
*   **OOO**：自訂列表已驗證（M8322CA）。起始邏輯已驗證。虛線線型已套用。所有控制點的參考線。M8322CA 和 M8314AA 均已新增**點順序驗證**。
*   **COP**（M8322CA）：完全改造以符合 COO/CCO 架構。分段曲線、橘色 RPM Limit、DeepSkyBlue 參考線、實線覆蓋。
*   **CCC**（M8314AA）：全閉環階梯函數。SD Duty = 6.3% 硬編碼。Y 軸標籤 "RP(%)"。Field0600 重命名為 "RP3(%)"。XP/RP 順序驗證。
*   **互動**：兩款晶片在 Engineering Mode 下的 ComboBox 選擇正常運作。

---

## 10. 快照儲存/載入 RPM 設定

所有 M83XX 晶片均透過 `IChipSnapshotExtender` 介面，在暫存器快照中儲存和還原開環/閉環 RPM 選擇索引。這確保 RPM 下拉選單的選擇在 Save Config / Load Config 往返過程中不會遺失。

### 10.1 架構

RPM 快照支援實作於**基底類別**（`M8322ViewModelBase`、`M8314ViewModelBase`），而非晶片特定的 ViewModel。兩個基底類別均覆寫 `SpecificChipViewModelBase` 的三個方法：

| 方法 | 用途 |
|---|---|
| `GetExtendedAttributeDefinitions()` | 宣告兩個 RPM 鍵及其描述 |
| `GetExtendedAttributes()` | 將 `RpmSettingOpenLoopSelectedIndex` 和 `RpmSettingCloseLoopSelectedIndex` 儲存至快照 |
| `ApplyExtendedAttributes()` | 從快照還原兩個索引，觸發屬性變更處理器 |

所有繼承自這些基底類別的晶片都自動獲得儲存/載入支援。具有速度曲線 UI 的晶片（`M8322caViewModel`、`M8314aaViewModel`）另外覆寫 `OnPostLoadActionAsync()` 以在索引還原之前重建 RPM 下拉選單。

### 10.2 晶片涵蓋範圍

| 晶片 | 基底類別 | 儲存/載入 | `OnPostLoadActionAsync()` | RPM 處理器 | 備註 |
|---|---|---|---|---|---|
| **M8322CA** | `M8322ViewModelBase` | 繼承 | 覆寫 → `InitializeDynamicBindingsAsync()` | 覆寫兩者 | 完整速度曲線 UI |
| **M8322BB** | `M8322ViewModelBase` | 繼承 | 未覆寫（基底 no-op） | 未覆寫（基底 no-op） | 無速度曲線 UI；索引儲存為 `null` |
| **M8322BC** | `M8322ViewModelBase`（經由 BB） | 繼承 | 未覆寫（基底 no-op） | 未覆寫（基底 no-op） | 繼承自 M8322BB |
| **M8314AA** | `M8314ViewModelBase` | 繼承 | 覆寫 → `InitializeDynamicBindingsAsync()` | 覆寫兩者 | 完整速度曲線 UI |

**M8322BB/BC 行為：** 這些晶片沒有速度曲線 UI，因此 `RpmSettingOpenLoopSelectedIndex` 和 `RpmSettingCloseLoopSelectedIndex` 保持 `null`。儲存時，`GetExtendedAttributes()` 寫入 `null` 值。載入時，`ApplyExtendedAttributes()` 跳過 `null` 值（由 null 檢查保護）。基底類別的 `OnPostLoadActionAsync()` 為 no-op，基底虛擬處理器 `OnCloseLoopRpmSelectionChanged()` / `OnOpenLoopRpmSelectionChanged()` 也是 no-op。不會產生錯誤或副作用。

### 10.3 快照 JSON 格式

RPM 索引儲存在快照 JSON 的 `extendedAttributes` 區段中：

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

索引值對應 `ComboBoxDataModel.Index`（原始 FG Ratio 暫存器值），**而非**排序後 RPM 列表中的陣列位置。

對於沒有速度曲線 UI 的晶片（M8322BB/BC），`extendedAttributes` 區段包含 `null` 值或可能完全不存在。

### 10.4 載入執行流程（M8322CA / M8314AA）

```
LoadRegisterConfigAsync()
  → ApplySnapshotData()                    // 暫存器已還原（包含 FG Ratio）
  → extender.OnPostLoadActionAsync()
      → InitializeDynamicBindingsAsync()
          → UpdateFgRatioList()            // 重建排序後的 RPM 下拉選單
          → UpdateSpeedCurveLists()        // 重建曲線標籤 + AutoAssignRpmSelections()
          → UpdateSpeedCurvePoints()       // 重新計算 XP/YP 顯示值
          → UpdateRpmSettings()            // 重新計算 RP1/RP2 RPM 值
  → extender.ApplyExtendedAttributes()
      → RpmSettingOpenLoopSelectedIndex = 已儲存的值
          → OnOpenLoopRpmSelectionChanged()
              → 寫入 FG Ratio 暫存器（若為 OOO 模式）
              → 推送至 MxxxxConfigService.OpenLoopRpm
      → RpmSettingCloseLoopSelectedIndex = 已儲存的值
          → OnCloseLoopRpmSelectionChanged()
              → 寫入 FG Ratio 暫存器（若為非 OOO 模式）
              → 推送至 MxxxxConfigService.CloseLoopRpm
```

對於 M8322BB/BC，`OnPostLoadActionAsync()` 為 no-op，`ApplyExtendedAttributes()` 跳過 null 值，因此流程完成且無副作用。

**為什麼 `OnPostLoadActionAsync()` 必須在 `ApplyExtendedAttributes()` 之前執行：**
- `ApplyExtendedAttributes()` 設定 `RpmSettingOpenLoopSelectedIndex` / `RpmSettingCloseLoopSelectedIndex`
- 屬性變更處理器從 `RpmSettingCloseLoop` / `RpmSettingOpenLoop` 列表中查找 RPM 值
- 這些列表由 `InitializeDynamicBindingsAsync()` 內的 `UpdateFgRatioList()` 建立
- 若列表尚未建立，查找會靜默失敗，RPM 值不會被傳播

### 10.5 檔案參考

| 層級 | M8322 家族 | M8314 家族 |
|---|---|---|
| 基底類別（RPM 屬性 + 快照） | `ViewModels/Base/M8322ViewModelBase.cs` | `ViewModels/Base/M8314ViewModelBase.cs` |
| 具速度曲線的 ViewModel（處理器 + 載入後動作） | `ViewModels/M8322caViewModel.cs` | `ViewModels/M8314aaViewModel.cs` |
| 無速度曲線的 ViewModel | `ViewModels/M8322bbViewModel.cs`、`ViewModels/M8322bcViewModel.cs` | — |
| 快照介面 | `Interfaces/IChipSnapshotExtender.cs` | `Interfaces/IChipSnapshotExtender.cs` |

---

## 附錄 A：初始化順序與觸發器

### 初始化順序

`InitializeDynamicBindingsAsync()` 中的初始化順序對兩款晶片都至關重要：

```
1. UpdateFgRatioList()        // 建立排序後的 RPM 列表（必須第一個執行）
2. UpdateSpeedCurveLists()    // 模式相關標籤 + AutoAssignRpmSelections()
3. await Task.Delay(100)      // 讓 UI 回應
4. UpdateSpeedCurvePoints()   // 計算 XP/YP 顯示值
5. UpdateRpmSettings()        // 從排序列表計算 RPM1/RPM2（必須最後執行）
```

**為什麼此順序很重要：**
- `UpdateRpmSettings()` 對 `RpmSettingCloseLoop` 執行 LINQ 查找 — 若在 `UpdateFgRatioList()` 之前呼叫，列表為空/null
- `UpdateSpeedCurveLists()` 內的 `AutoAssignRpmSelections()` 需要排序列表已存在
- **M8314AA 採用相同順序** — 之前將 `UpdateSpeedCurveLists()` 放在 `UpdateFgRatioList()` 之前，導致初始載入時 RPM 下拉選單為空（已於 2026-02-17 修正）

### 執行時更新觸發器

#### M8322CA 觸發欄位映射

| 觸發欄位 | 動作 | 防護旗標 |
|---|---|---|
| `Field0500`（模式）或 `Field0502`（XP1） | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900`（RP1）或 `Field0A00`（RP2）或 `Field0B02`（FG Ratio） | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400`（SO Type，REG 0x04） | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

#### M8314AA 觸發欄位映射

| 觸發欄位 | 動作 | 防護旗標 |
|---|---|---|
| `Field0400`（模式）或 `Field0303`（XP1） | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0700`（RP1）或 `Field0800`（RP2）或 `Field0900`（FG Ratio） | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0303`/`Field0402`/`Field0500`/`Field0600`/`Field0700`/`Field0800`/`Field0406`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0300`（SO Type，REG 0x03） | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

所有節流方法使用 `Dispatcher.BeginInvoke`，優先級為 `DispatcherPriority.DataBind`，以合併同一週期內的多個變更。

**循環觸發安全性：** FG Ratio 欄位變更觸發 `ThrottleUpdateRpmSettings()`（重新計算 RPM1/RPM2 顯示），但**不會**觸發 `UpdateFgRatioList()`（僅在 SO Type 變更時觸發）。因此不會產生無窮迴圈。

---

## 附錄 B：V0 參考實作

> **來源**：`GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs`（Line 1845-2054）

V0 的繪圖函式 `UpdateM8322SpeedCurvePlot()` 是 V1 四個獨立 SpeedCurve*Control 的前身。V0 將所有模式的繪圖邏輯集中在單一方法中，使用 ScottPlot 4（V1 使用 ScottPlot 5）。

### B.1 整體架構

```
UpdateM8322SpeedCurvePlot()
  │
  ├─ 階段 1：初始化圖表與座標軸
  ├─ 階段 2：讀取暫存器值（XP/YP/RP）
  ├─ 階段 3：依模式與起轉行為建構點陣列（dataX0/Y0, dataX1/Y1, dataX2/Y2）
  ├─ 階段 4：繪製主曲線（3 段 Scatter，各自顏色與線型）
  ├─ 階段 5：COP 模式繪製 RPM Limit 橘色水平線
  ├─ 階段 6：繪製座標投影輔助線（黑色虛點線）
  └─ 階段 7：賦值給 UI 並刷新
```

全函式在 `Dispatcher.Invoke` 內執行（同步 UI 執行緒），每次呼叫重建整個 `WpfPlot` 實例。

### B.2 V0 vs V1 架構比較

| 特性 | V0 | V1 |
|:---|:---|:---|
| **繪圖庫** | ScottPlot 4（`plt.AddScatter`） | ScottPlot 5（`Plot.Add.Scatter`） |
| **程式結構** | 單一方法處理所有 4 模式 | 4-5 個獨立 UserControl 各自繪圖 |
| **曲線分段** | 3 段不同顏色（紅/綠/藍） | 1 段統一綠色 |
| **線型語意** | 實線=閉環，虛線=開環 | OOO=虛線，其他=實線 |
| **UI 執行緒** | `Dispatcher.Invoke`（同步阻塞） | `Dispatcher.BeginInvoke` + Background（非同步） |
| **圖表實例** | 每次重建 `new WpfPlot()` | 清除後重繪（`Plot.Clear()`） |
| **輔助線** | 黑色 Dot 投影線（5 條/模式） | DeepSkyBlue 虛線參考線 |
| **座標軸** | 左 YP(%) + 右 RP(%)，1:1 刻度 | 左輸出 Duty(%) + 右 RP(%)，1:1 刻度 |
| **COP 限制線** | `plt.AddScatter` 橘色線寬 4 | `Plot.Add.Scatter` 橘色線寬 2 |
| **XP1 Shutdown 列表** | 動態依 XP1 計算 | 標準：動態依 XP1；M8322CA OOO：固定 `{7.82, 4.695, 1.57, 0}` |
| **晶片支援** | 僅 M8322CA | M8322CA + M8314AA |

---

*整合日期：2026-02-16 | 更新日期：2026-02-24（新增第 10 節：快照儲存/載入 RPM 設定 — M8314AA 現透過 IChipSnapshotExtender 儲存/還原 RPM 索引）*
*另請參閱：[M83XX_SPEED_CURVE_GUIDE_ZH.md](M83XX_SPEED_CURVE_GUIDE_ZH.md) 瞭解前端 UI 架構、XAML 佈局與下拉選單規格*
*另請參閱：[M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md) 瞭解 FG Ratio 表、SO Type 映射與 Online RPM 公式*
*V0 原始碼：`GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` Line 1845-2054*
*V1 原始碼：`ViewModels/M8322caViewModel.cs`、`ViewModels/M8314aaViewModel.cs`、`Views/M8322ca/SpeedCurve*Control.xaml.cs`、`Views/M8314aa/SpeedCurve*Control.xaml.cs`*
