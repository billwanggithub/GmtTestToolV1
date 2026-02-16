> **ARCHIVED** (2026-02-16): This document's content has been consolidated into
> [`docs/M8322CA_SPEED_CURVE_GUIDE.md`](../M8322CA_SPEED_CURVE_GUIDE.md) (frontend UI)
> and [`docs/M8322CA_SPEED_CURVE_BACKEND.md`](../M8322CA_SPEED_CURVE_BACKEND.md) (backend logic).

# M8322 GUI Speed Curve 統整規格書

本文件為 M8322CA 馬達驅動 IC 速度曲線（Speed Curve）的完整規格，涵蓋四種模式（OOO、COO、CCO、COP）的暫存器對應、轉換公式、起轉行為、閉環/開環轉換點、繪圖演算法、欄位重新命名邏輯與 RPM 計算公式。

> **來源**：`M8322_GUI_Speed_Curve_統整.xlsx`（4 個工作表：OOO、COO、CCO、COP）
> **對應實作**：`ViewModels/M8322caViewModel.cs`、`Views/M8322ca/SpeedCurve*Control.xaml.cs`

---

## 目錄

1. [四種模式總覽](#1-四種模式總覽)
2. [暫存器對應表](#2-暫存器對應表)
3. [轉換公式（標準模式 vs OOO 模式）](#3-轉換公式)
4. [起轉行為（Shutdown vs Min Mode）](#4-起轉行為)
5. [閉環/開環轉換點定義](#5-閉環開環轉換點定義)
6. [各模式繪圖演算法](#6-各模式繪圖演算法)
7. [欄位重新命名邏輯](#7-欄位重新命名邏輯)
8. [RPM 計算公式](#8-rpm-計算公式)
9. [計算範例](#9-計算範例)

---

## 1. 四種模式總覽

Speed Curve Mode 由暫存器 `0x05[0:1]`（`Field0500`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為 Min Duty | 實線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **COP** | Close-Open-Protection | 同 COO 但增加橘色 RPM Limit 水平線 | 實線 + 橘線 |

### 模式差異快速比較

| 特性 | COO | CCO | OOO | COP |
|:---|:---:|:---:|:---:|:---:|
| 曲線控制點數 | 2 (XP1, XP2) | 2 (XP1, XP2) | 3 (XP1, XP2, XP3) | 2 (XP1, XP2) |
| RP1 用途 | Min Duty | Start Level | → XP3（重映射） | Min Duty |
| RP2 用途 | RPM 計算 | 中間 Level | → YP3（重映射） | RPM Limit 線 |
| YP1 標籤 | Min. Duty(%) | YP1(%) | YP1(%) | Min. Duty(%) |
| 右側 Y 軸（RPM） | 有 | 有 | 無 | 有 |
| XP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 |
| YP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 |
| XP1 Shutdown 列表 | 標準 | 標準 | **自訂遞減** | 標準 |

---

## 2. 暫存器對應表

### 速度曲線核心暫存器

| 參數 | 暫存器 | 位元 | ViewModel 欄位 | 原始值範圍 | 說明 |
|:---|:---:|:---:|:---|:---:|:---|
| **FanCurveMode** | 0x05 | [0:1] | `Field0500` | 0-3 | 速度曲線模式選擇 |
| **XP1** | 0x05 | [2:6] | `Field0502` | 0-31 | 輸入端第 1 轉折點 |
| **XP2** | 0x06 | [0:3] | `Field0600` | 0-15 | 輸入端第 2 轉折點 |
| **XP1 Min Mode** | 0x06 | [4] | `Field0604` | 0-1 | 0=Shutdown, 1=Min Mode |
| **YP1** | 0x07 | [0:5] | `Field0700` | 0-63 | 輸出端第 1 轉折點 |
| **YP2** | 0x08 | [0:5] | `Field0800` | 0-63 | 輸出端第 2 轉折點 |
| **XP1 Shutdown Mode (%)** | 0x08 | [6:7] | `Field0806` | 0-3 | Shutdown 模式起轉閾值 |
| **RP1** | 0x09 | [0:5] | `Field0900` | 0-63 | 閉環速度 1 / OOO 模式的 XP3 |
| **RP2** | 0x0A | [0:5] | `Field0A00` | 0-63 | 閉環速度 2 / OOO 模式的 YP3 |
| **SO Type** | 0x04 | [0:2] | `Field0400` | - | 速度輸出類型（影響 RPM 計算） |

---

## 3. 轉換公式

### 3.1 標準模式公式（COO、CCO、COP）

| 參數 | 公式 | 單位 | 值域 |
|:---|:---|:---:|:---|
| **XP1** | `val × 1.564` | % | 0.000 ~ 48.484 |
| **XP2** | `val × 3.128 + 53.08` | % | 53.080 ~ 99.992 |
| **YP1** | `val × 0.782` | % | 0.000 ~ 49.266 |
| **YP2** | `val × 0.782 + 50.734` | % | 50.734 ~ 99.940 |
| **RP1** | `val × 0.782` | % | 0.000 ~ 49.266 |
| **RP2** | `val × 0.782 + 50.734` | % | 50.734 ~ 99.940 |

其中 `val` 為暫存器的原始整數值（`NumericValue`）。

#### XP1 Shutdown Mode (%) — 標準模式

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 0 |
| 1 | 3.125 |
| 2 | 6.25 |
| 3 | 9.375 |

公式：`val × 3.125`

### 3.2 OOO 模式公式（反轉/重映射）

OOO 模式啟用條件：`Field0500 == 2` **且** 晶片為 M8322C 系列。

| 參數 | 原暫存器 | OOO 公式 | 說明 |
|:---|:---:|:---|:---|
| **XP1** | Field0502 | `val × 1.564` | 與標準模式相同 |
| **XP2** | Field0600 | `75 - (15 - val) × 3.128` | **Base 75，反轉** |
| **XP3** | Field0900 | `100 - (63 - val) × 0.782` | **RP1 重映射為 XP3** |
| **YP1** | Field0700 | `val × 0.782` | 與標準模式相同 |
| **YP2** | Field0800 | `75 - (63 - val) × 0.782` | **Base 75，反轉** |
| **YP3** | Field0A00 | `val × 0.782 + 50.734` | **RP2 重映射為 YP3** |

#### XP1 Shutdown Mode (%) — OOO 模式專用

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 7.82 |
| 1 | 4.695 |
| 2 | 1.57 |
| 3 | 0 |

自訂遞減列表 `{7.82, 4.695, 1.57, 0}`，**非線性**。

### 3.3 ItemList 產生方式

ViewModel `UpdateSpeedCurveLists()` 動態產生各欄位的下拉選單列表：

```
標準模式：
  XP1:  [0, 1, ..., 31] → [i × 1.564]          = {0.000, 1.564, 3.128, ..., 48.484}
  XP2:  [0, 1, ..., 15] → [i × 3.128 + 53.08]  = {53.080, 56.208, ..., 99.992}
  YP1:  [0, 1, ..., 63] → [i × 0.782]           = {0.000, 0.782, ..., 49.266}
  YP2:  [0, 1, ..., 63] → [i × 0.782 + 50.734] = {50.734, 51.516, ..., 99.940}
  RP1:  [0, 1, ..., 63] → [i × 0.782]           = {0.000, 0.782, ..., 49.266}
  RP2:  [0, 1, ..., 63] → [i × 0.782 + 50.734] = {50.734, 51.516, ..., 99.940}

OOO 模式：
  XP2:  [0, 1, ..., 15] → [75 - (15 - i) × 3.128]  = {28.080, 31.208, ..., 75.000}
  XP3:  [0, 1, ..., 63] → [100 - (63 - i) × 0.782]  = {50.734, 51.516, ..., 100.000}
  YP2:  [0, 1, ..., 63] → [75 - (63 - i) × 0.782]   = {25.734, 26.516, ..., 75.000}
  YP3:  [0, 1, ..., 63] → [i × 0.782 + 50.734]       = {50.734, 51.516, ..., 99.940}
```

---

## 4. 起轉行為

起轉行為由 `Field0604`（XP1 Min Mode，0x06[4]）控制。

### 4.1 Shutdown 模式（Field0604 = 0）

輸出 Duty 從 0% 開始，達到閾值後跳變。

#### ① XP1 Shutdown Mode (%) ≠ 0

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │       │
          │       │ ← 垂直跳變
     0% ──┼───────•────────────────── Input Duty (%)
          0    XP1Mode
```

- **起轉點** = XP1 Shutdown Mode (%) + 1.2
- **停轉點** = XP1 Shutdown Mode (%)

#### ② XP1 Shutdown Mode (%) = 0，XP1 ≠ 0（僅 COO/COP）

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │
     0% ──•────────────────────────── Input Duty (%)
          0
```

- **起轉點** = 0
- 從原點直接線性上升至 (XP1, RP1)

#### ③ XP1 Shutdown Mode (%) = 0，XP1 = 0（僅 COO/COP）

- **起轉點** = 0
- **Close loop → Open loop** = 0

### 4.2 Min 模式（Field0604 = 1）

輸出 Duty 從最低轉速（RP1 或 YP1）開始，保持水平至 XP1。

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 •════════•
          │
          │
     0% ──┼────────────────────────── Input Duty (%)
          0       XP1
```

- **起轉點** = 0（馬達從 0% 輸入即以最低轉速運轉）

---

## 5. 閉環/開環轉換點定義

### 5.1 轉換點公式

| 轉換點 | COO | CCO | COP | OOO |
|:---|:---|:---|:---|:---|
| **起轉點 (Run Start)** | XP1Mode + 1.2 | XP1Mode + 1.2 | XP1Mode + 1.2 | XP1Mode + 1.2 |
| **停轉點 (Run Stop)** | XP1Mode | XP1Mode | XP1Mode | XP1Mode |
| **Close→Open** | XP1 + 1.2 | **XP2 + 1.2** | XP1 + 1.2 | N/A |
| **Open→Close** | XP1 | **XP2** | XP1 | N/A |

> **注意**：起轉點/停轉點僅在 Shutdown 模式（`Field0604 = 0`）且 XP1Mode ≥ 0 時有意義；Min 模式下起轉點為 0。

### 5.2 各模式詳細定義

#### COO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 ≠ 0 | 0 | — | XP1 + 1.2 | XP1 |
| XP1Mode = 0, XP1 = 0 | 0 | — | 0 | — |

#### COO — Min 模式

| 起轉點 | Close→Open | Open→Close |
|:---|:---|:---|
| 0 | XP1 + 1.2 | XP1 |

#### CCO — Shutdown 模式

| 條件 | 起轉點 | 停轉點 | Close→Open | Open→Close |
|:---|:---|:---|:---|:---|
| XP1Mode ≠ 0 | XP1Mode + 1.2 | XP1Mode | **XP2 + 1.2** | **XP2** |
| XP1Mode = 0 | 0 | — | **XP2 + 1.2** | **XP2** |

#### CCO — Min 模式

| 起轉點 | Close→Open | Open→Close |
|:---|:---|:---|
| 0 | **XP2 + 1.2** | **XP2** |

#### COP — 與 COO 相同

COP 的起轉點與閉環/開環轉換點公式與 COO 完全一致。

#### OOO — 無閉環/開環轉換

OOO 模式為全開環（Open-Open-Open），不存在 Close→Open / Open→Close 轉換點。

---

## 6. 各模式繪圖演算法

所有模式共用以下座標系：
- **X 軸**：Input Duty Cycle (%)，範圍 0-105
- **Y 軸（左）**：Output Duty Cycle (%)，範圍 0-105
- **Y 軸（右）**：RP (%) — 僅 COO/CCO/COP 啟用

### 6.1 COO 模式

**檔案**：`Views/M8322ca/SpeedCurveCooControl.xaml.cs`

```
公式：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

Shutdown 模式（XP1Mode > 0）:
  (0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)

Min 模式:
  (0, RP1) → (XP1, RP1) → (XP1, YP1) → (XP2, YP2) → (100, 100)
```

**線型**：綠色實線，寬度 2px，標記點 5px

### 6.2 CCO 模式

**檔案**：`Views/M8322ca/SpeedCurveCcoControl.xaml.cs`

```
公式：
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

**關鍵差異**：XP2 處存在 **垂直跳變**（RP2 → YP2），代表從閉環到開環的切換。

**線型**：綠色實線，寬度 2px，標記點 5px

### 6.3 OOO 模式

**檔案**：`Views/M8322ca/SpeedCurveOooControl.xaml.cs`

```
公式（反轉）：
  xp1 = Field0502 × 1.564
  xp2 = 75 - (15 - Field0600) × 3.128
  xp3 = 100 - (63 - Field0900) × 0.782
  yp1 = Field0700 × 0.782
  yp2 = 75 - (63 - Field0800) × 0.782
  yp3 = Field0A00 × 0.782 + 50.734

Shutdown 模式（XP1Mode > 0）:
  (0, 0) → (XP1Mode, 0) → (XP1Mode, YP1) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)

Shutdown 模式（XP1Mode = 0）:
  (0, 0) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)

Min 模式:
  (0, YP1) → (XP1, YP1) → (XP2, YP2) → (XP3, YP3) → (100, 100)
```

**關鍵差異**：
- 使用 **YP1**（非 RP1）作為起始 Y 值
- 有 **3 個**曲線轉折點（XP1/YP1、XP2/YP2、XP3/YP3）
- 無右側 Y 軸（RPM）

**線型**：**綠色虛線（Dashed）**，寬度 2px，標記點 5px

### 6.4 COP 模式

**檔案**：`Views/M8322ca/SpeedCurveCopControl.xaml.cs`

```
公式（與 COO 相同）：
  xp1 = Field0502 × 1.564
  xp2 = Field0600 × 3.128 + 53.08
  rp1 = Field0900 × 0.782
  rp2 = Field0A00 × 0.782 + 50.734     ← RPM Limit 線高度
  yp1 = Field0700 × 0.782
  yp2 = Field0800 × 0.782 + 50.734

曲線點陣列：與 COO 完全一致

RPM Limit 線：
  在 Y = RP2 處繪製橘色水平線（全寬）
```

**關鍵差異**：在曲線之外增加一條 **橘色水平限制線**（RP2 高度），代表 RPM 保護上限。

**線型**：
- 主曲線：綠色實線，寬度 2px，標記點 5px
- RPM Limit：**橘色實線**，寬度 2px

### 6.5 共用起始段邏輯

所有模式共用 `XP1Mode` 值的讀取邏輯：

```
1. 從 Field0806.ItemList 取得對應百分比字串
2. 嘗試 Parse 為 double
3. 若失敗，回退公式：Field0806.NumericValue × 3.125
4. 計算 startPoint = XP1Mode + 1.2
5. 若 startPoint > XP1，則 startPoint = XP1（上限夾鉗）
```

---

## 7. 欄位重新命名邏輯

當 Speed Curve Mode（`Field0500`）變更時，`UpdateSpeedCurveLists()` 動態修改欄位名稱與下拉選單：

### 7.1 OOO 模式（Mode = 2）

| 原始欄位 | 原始名稱 | OOO 名稱 | 公式變更 |
|:---|:---|:---|:---|
| `Field0900` | RP1(%) | **XP3(%)** | `i × 0.782` → `100 - (63 - i) × 0.782` |
| `Field0A00` | RP2(%) | **YP3(%)** | `i × 0.782 + 50.734` → `i × 0.782 + 50.734`（不變） |
| `Field0800` | YP2(%) | YP2(%) | `i × 0.782 + 50.734` → `75 - (63 - i) × 0.782` |
| `Field0600` | XP2(%) | XP2(%) | `i × 3.128 + 53.08` → `75 - (15 - i) × 3.128` |
| `Field0806` | XP1 Shutdown | XP1 Shutdown | 標準列表 → `{7.82, 4.695, 1.57, 0}` |
| `Field0700` | Min. Duty(%) | **YP1(%)** | 不變 |

### 7.2 標準模式（COO / CCO / COP）

| 欄位 | COO / COP 名稱 | CCO 名稱 |
|:---|:---|:---|
| `Field0900` | RP1(%) | RP1(%) |
| `Field0A00` | RP2(%) | RP2(%) |
| `Field0700` | **Min. Duty(%)** | **YP1(%)** |

> **規則**：YP1 在 COO 和 COP 模式顯示為 "Min. Duty(%)"；在 CCO 和 OOO 模式顯示為 "YP1(%)"。

---

## 8. RPM 計算公式

### 8.1 用途與顯示位置

Rpm1Setting 和 Rpm2Setting **不會繪製在速度曲線圖上**。它們是 UI 側邊面板的**綠色唯讀文字欄位**，用途為：將圖表上 RP(%) 軸的抽象百分比換算成使用者可理解的**實際馬達轉速（RPM）**。僅 COO/CCO/COP 模式使用（OOO 模式無閉環 RPM 概念）。

### 8.2 資料流程

```
                     硬體暫存器                     UI 控制項
                   ┌──────────┐
  FG Ratio Reg ──→ │ FgRatio  │──→ CloseLoopRPM（ComboBox 下拉選單）
  (0x0B[2:7])      │  Table   │    例如 "3960.0" RPM
                   └──────────┘
                        │
                        ▼
  RP1 raw (0-63) ──→  Rpm1 = RP1_raw × 0.782 × CloseLoopRPM / 100
  RP2 raw (0-63) ──→  Rpm2 = (RP2_raw × 0.782 + 50.734) × CloseLoopRPM / 100
                        │
                        ▼
                   綠色 TextBox（唯讀，不繪製在圖表上）
```

### 8.3 公式拆解

#### Rpm1Setting

$$\text{Rpm1} = \underbrace{\left( \text{RP1}_{\text{raw}} \times 0.782 \right)}_{\text{RP1(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

#### Rpm2Setting

$$\text{Rpm2} = \underbrace{\left( \text{RP2}_{\text{raw}} \times 0.782 + 50.734 \right)}_{\text{RP2(\%) — 右 Y 軸的值}} \times \frac{\text{CloseLoopRPM}}{100}$$

**公式本質**：`Rpm = RP(%) × CloseLoopRPM / 100`

- **第一步** `RP1_raw × 0.782`：將暫存器原始值轉換為 **RP1(%)**，即速度曲線圖右 Y 軸上的值
- **第二步** `× CloseLoopRPM / 100`：將百分比乘以使用者選擇的目標 RPM，得到**實際轉速**

### 8.4 與速度曲線圖的對應關係

```
        左 Y 軸                  右 Y 軸              側邊面板
        YP(%) 輸出 Duty          RP(%)                （綠色 TextBox）
   100 ┤─────────────────── 100 ┤
       │              ╱         │
  YP2  │─ ─ ─ ─ ─ •           │
       │          ╱             │
       │        ╱          RP2  │─ ─ ─ ─ ─ ─ ─ ─ ─   Rpm2 = RP2% × RPM / 100
       │      ╱                 │
  YP1  │─ ─ •                  │
       │     │                  │
       │     │             RP1  │─ ─ ─ ─ ─ ─ ─ ─ ─   Rpm1 = RP1% × RPM / 100
       │     │                  │
     0 ┤─────┤──────────────  0 ┤
       0   XP1Mode  XP1   XP2  100
              XP(%) →
```

- **RP1(%)** 和 **RP2(%)** 直接作為曲線 Y 座標繪製在圖表上（起始水平段、CCO 中間段等）
- **Rpm1Setting** 和 **Rpm2Setting** 是從同一 RP 百分比**計算而得**的文字標籤，告知使用者「RP1 在 23.46% 對應您馬達的 929 RPM」

### 8.5 變數定義

| 變數 | 來源 | 說明 |
|:---|:---|:---|
| `RP1_raw` | `Field0900.NumericValue` | RP1 暫存器原始值 (0-63) |
| `RP2_raw` | `Field0A00.NumericValue` | RP2 暫存器原始值 (0-63) |
| `CloseLoopRPM` | `RpmSettingCloseLoop` 下拉選單 | 使用者選擇的閉環目標 RPM（來自 FG Ratio 表） |

### 8.6 關鍵常數

- **0.782**：暫存器值→百分比的比例係數（`1 / 64 × 50.048 ≈ 0.782`）
- **50.734**：RP2/YP2 系列的偏移量（確保 RP2 範圍從 ~50% 起始）

### 8.7 FG Ratio / RPM 列表

RPM 下拉選單由 `Field0400`（SO Type）觸發更新。FG Ratio 表由 SO Type 的脈衝數（`soValue`）決定：

```
SO Type 對應表：soMap = {4, 6, 8, 10, 12, 14, 16, 4}

FG Ratio 表（index i = 0..63）：
  當 i < 0x20 (32)：RPM(i) = 30690 × i × 4 / 31 / soValue
  當 i ≥ 0x20 (32)：RPM(i) = 30690 × 4 / (i - 0x20) / soValue
```

結果四捨五入至小數點第 1 位，排序後產生 `RpmSettingOpenLoop` 和 `RpmSettingCloseLoop` 的下拉選單項目。使用者從中選擇一個 RPM 值作為 `CloseLoopRPM`。

### 8.8 計算範例

```
已知條件：
  RP1 暫存器原始值 = 30
  RP2 暫存器原始值 = 50
  使用者選擇 CloseLoopRPM = 3960.0（從 FG Ratio 下拉選單）

Step 1 — 轉換為百分比（圖表右 Y 軸的值）：
  RP1(%) = 30 × 0.782        = 23.46%
  RP2(%) = 50 × 0.782 + 50.734 = 89.83%

Step 2 — 換算為實際 RPM（綠色文字欄位的值）：
  Rpm1 = 23.46 × 3960 / 100 = 929.0 RPM
  Rpm2 = 89.83 × 3960 / 100 = 3557.3 RPM
```

### 8.9 各模式的 FG Ratio 寫入行為

使用者選擇 RPM 後，選中項目的 index 會寫入 FG Ratio 暫存器（`0x0B[2:7]`），行為依模式而異：

| 模式 | CloseLoop 選擇 → FG Ratio | OpenLoop 選擇 → FG Ratio |
|:---|:---|:---|
| **COO / COP** | 寫入 | 同步為 CloseLoop 的值 |
| **CCO** | 寫入 | 寫入（獨立） |
| **OOO** | 不寫入 | 寫入 |

---

## 9. 計算範例

### 範例 1：COO Shutdown 模式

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

### 範例 2：OOO Min 模式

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

### 範例 3：CCO Shutdown 模式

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

---

## 10. V0 參考實作：UpdateM8322SpeedCurvePlot() 逐段分析

> **來源**：`GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs`（Line 1845-2054）

V0 的繪圖函式 `UpdateM8322SpeedCurvePlot()` 是 V1 四個獨立 SpeedCurve*Control 的前身。V0 將所有模式的繪圖邏輯集中在單一方法中，使用 ScottPlot 4（V1 使用 ScottPlot 5）。以下為逐段分析。

### 10.1 整體架構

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

### 10.2 Phase 1：座標軸初始化

```csharp
var newFanCurveChart = new WpfPlot();
var plt = newFanCurveChart.Plot;
plt.XAxis.Label("XP(%)");          // X 軸：輸入 Duty
plt.YAxis.Label("YP(%)");          // 左 Y 軸：輸出 Duty
plt.SetAxisLimits(0, 100, 0, 100); // 左軸 0-100

if (FanCurveMode != SpeedProfile.OOO)
{
    var yAxis2 = plt.YAxis2;
    yAxis2.Label("RP(%)");              // 右 Y 軸：閉環 RPM%
    yAxis2.Ticks(true);
    plt.SetAxisLimits(0, 100, 0, 100, yAxisIndex: 1);  // 右軸也是 0-100
}
```

**右 Y 軸 RP(%) 與左 Y 軸 YP(%) 的對應關係**：

- 兩軸共用相同刻度 **0-100%**，1:1 像素對齊
- **無轉換公式** — 它們是不同資料系列在相同數值空間上的疊加
- RP 值（閉環 RPM 百分比）和 YP 值（開環輸出 Duty 百分比）直接繪製在同一座標平面
- 右軸僅作為**視覺讀取參考**，讓使用者能從圖表右側直接讀取 RP1/RP2 的位置
- **OOO 模式不顯示右軸**（全開環，無 RP 概念）

### 10.3 Phase 2：讀取暫存器值

```csharp
var xp1Value  = Xp1 ?? 0;      // Convert.ToDouble(Xp1Var.SelectedItem) → 已轉換為 %
var xp2Value  = Xp2 ?? 0;
var yp1Value  = Yp1 ?? 0;
var yp2Value  = Yp2 ?? 0;
var rp1Value  = Rp1 ?? 0;      // RP1 已轉換為 %（從 ItemList 取得字串後轉 double）
var rp2Value  = Rp2 ?? 0;
var xp1ModeValue = Xp1Mode ?? 0;
```

所有值均為**已轉換的百分比**（非暫存器原始值），來源是 `VariableModel.SelectedItem`（即 ItemList 中對應 index 的字串值）。

### 10.4 Phase 3：點陣列建構

V0 將曲線拆為 **3 段** Scatter：`data0`（紅色起始段）、`data1`（深綠色主段）、`data2`（藍色延伸段）。

#### Min 模式（FancurveMinMode = true）

| 模式 | data0 (紅色) | data1 (深綠色) | data2 (藍色) |
|:---|:---|:---|:---|
| **OOO** | `(0, YP1) → (XP1, YP1)` | `(XP1, YP1) → (XP1, YP1) → (XP2, YP2)` | `(XP2, YP2) → (100, 100)` |
| **CCO** | `(0, RP1) → (XP1, RP1)` | `(XP1, RP1) → (XP2, RP2)` | `(XP2, RP2) → (XP2, YP2) → (100, 100)` |
| **COO/COP** | `(0, RP1) → (XP1, RP1)` | `(XP1, RP1) → (XP1, YP1) → (XP2, YP2)` | `(XP2, YP2) → (100, 100)` |

#### Shutdown 模式（FancurveMinMode = false）

| 模式 | data0 (紅色) | data1 (深綠色) | data2 (藍色) |
|:---|:---|:---|:---|
| **OOO** | `(0, 0) → (XP1Mode, 0) → (XP1Mode, YP1) → (XP1, YP1)` | `(XP1, YP1) → (XP1, YP1) → (XP2, YP2)` | `(XP2, YP2) → (100, 100)` |
| **CCO** | `(0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1)` | `(XP1, RP1) → (XP2, RP2)` | `(XP2, RP2) → (XP2, YP2) → (100, 100)` |
| **COP** | `(0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1)` | `(XP1, RP1) → (XP1, YP1) → (XP2, YP2)` | `(XP2, YP2) → (100, 100)` |
| **COO** | `(0, 0) → (XP1Mode, 0) → (XP1Mode, RP1) → (XP1, RP1)` | `(XP1, RP1) → (XP1, YP1) → (XP2, YP2)` | `(XP2, YP2) → (100, 100)` |

> **注意 COP 的差異**：COP 的 data1 為 `(XP1, RP1) → (XP1, YP1) → (XP2, YP2)`，其中 XP1 出現兩次——即 `(XP1, RP1) → (XP1, YP1)` 為**垂直跳變**（RP→YP 在同一 X 座標）。而 COO 的 data1 為 `(XP1, RP1) → (XP1, YP1) → (XP2, YP2)`，結構相同。

#### M8322C + OOO 特殊覆寫

```csharp
if (SelectedChip.Contains("m8322c") && FanCurveMode == SpeedProfile.OOO)
{
    dataX2 = new[] { dataX1.Last(), rp1Value, 100 };   // RP1 作為 XP3
    dataY2 = new[] { dataY1.Last(), rp2Value, 100 };   // RP2 作為 YP3
}
```

M8322C 的 OOO 模式將 data2 覆寫為三點曲線，使用 RP1/RP2 作為第三組轉折點（XP3/YP3）。

### 10.5 Phase 4：曲線線型配置

| Scatter | 顏色 | 線型規則 |
|:---|:---|:---|
| **scatterPlot0** (data0) | 紅色 Red | OOO → Dash；其他 → Solid |
| **scatterPlot1** (data1) | 深綠色 DarkGreen | COO/OOO/COP → Dash；CCO → Solid |
| **scatterPlot2** (data2) | 藍色 Blue | 固定 Dash（僅在 `xp2 < 100 \|\| xp1Mode ≠ xp1` 時繪製） |
| **scatterPlot3** (COP 限制線) | 橘色 Orange | 固定 Solid，線寬 4 |

**線型含義**：
- **Solid（實線）**：閉環控制區段
- **Dash（虛線）**：開環控制區段
- **Dot（點線）**：座標投影輔助線

### 10.6 Phase 5：COP RPM Limit 線

```csharp
if (FanCurveMode == SpeedProfile.COP)
{
    plt.AddScatter(
        new double[] { 0, 100 },
        new[] { rp2Value, rp2Value },   // Y = RP2(%) 水平線
        System.Drawing.Color.Orange, 4  // 橘色，線寬 4
    );
}
```

### 10.7 Phase 6：座標投影輔助線

黑色點線 (Dot style) 標示各轉折點在 X/Y 軸上的投影位置：

#### COO / COP 模式

```
YP1 水平線：(0, YP1) ──── (XP1, YP1)          ← 左側到 XP1
RP1 水平線：(XP1, RP1) ──── (100, RP1)         ← XP1 到右側
RP1 垂直線：(XP1, 0) │ (XP1, RP1)              ← XP1 投影
YP2 水平線：(0, YP2) ──── (XP2, YP2)           ← 左側到 XP2
YP2 垂直線：(XP2, 0) │ (XP2, YP2)              ← XP2 投影
```

#### CCO 模式

```
RP1 水平線：(XP1, RP1) ──── (100, RP1)         ← XP1 到右側
RP1 垂直線：(XP1, 0) │ (XP1, RP1)              ← XP1 投影
RP2 水平線：(XP2, RP2) ──── (100, RP2)         ← XP2 到右側（RP2 而非 YP2）
YP2 水平線：(0, YP2) ──── (XP2, YP2)           ← 左側到 XP2
YP2 垂直線：(XP2, 0) │ (XP2, YP2)              ← XP2 投影
```

#### OOO 模式

```
YP1 水平線：(0, YP1) ──── (XP1, YP1)           ← 左側到 XP1
YP2 水平線：(0, YP2) ──── (XP2, YP2)           ← 左側到 XP2（重複兩次）
YP1 垂直線：(XP1, 0) │ (XP1, YP1)              ← XP1 投影
YP2 垂直線：(XP2, 0) │ (XP2, YP2)              ← XP2 投影
```

> OOO 模式的輔助線僅使用 YP（不使用 RP），與其無右 Y 軸一致。

### 10.8 V0 vs V1 架構差異對照

| 特性 | V0 | V1 |
|:---|:---|:---|
| **繪圖庫** | ScottPlot 4 (`plt.AddScatter`) | ScottPlot 5 (`Plot.Add.Scatter`) |
| **程式結構** | 單一方法處理所有 4 模式 | 4 個獨立 UserControl 各自繪圖 |
| **曲線分段** | 3 段不同顏色（紅/綠/藍） | 1 段統一綠色 |
| **線型語意** | Solid=閉環, Dash=開環 | OOO=虛線, 其他=實線 |
| **UI 執行緒** | `Dispatcher.Invoke`（同步阻塞） | `Dispatcher.BeginInvoke` + Background（非同步） |
| **圖表實例** | 每次重建 `new WpfPlot()` | 清除後重繪（`Plot.Clear()`） |
| **輔助線** | 黑色 Dot 投影線（5 條/模式） | 無（V1 使用游標互動取代） |
| **座標軸** | 左 YP(%) + 右 RP(%)，1:1 刻度 | 左 Output Duty(%) + 右 RP(%)，1:1 刻度 |
| **COP 限制線** | `plt.AddScatter` 橘色線寬 4 | `Plot.Add.HorizontalLine` 橘色線寬 2 |
| **XP1 Shutdown 列表** | 動態依 XP1 計算：`{XP1, XP1-3.125, XP1-6.25, XP1-9.375}` | 固定列表：`{0, 3.125, 6.25, 9.375}`（OOO: `{7.82, 4.695, 1.57, 0}`） |

### 10.9 V0 RP(%) 與 YP(%) 共存原理

V0 的核心設計是 **RP 和 YP 值混合繪製在同一 Y 座標平面**：

```
Y 座標空間 (0-100%)
│
│  100 ─────────────────────────── (100, 100)
│    │                          ╱
│   YP2 ─ ─ ─ ─ ─ ─ ─ ─ ─ ─•     ← 左軸讀取 YP2
│    │                      ╱
│   RP2 ─ ─ ─ ─ ─ ─ ─ ─ •        ← 右軸讀取 RP2（CCO 中間點）
│    │                  ╱
│   YP1 ─ ─ ─ ─ ─ ─ •            ← 左軸讀取 YP1
│    │              │
│   RP1 ─ ─ ─ ─ ─ •──────         ← 右軸讀取 RP1（起始水平段）
│    │            │
│    0 ───────────•
│    0         XP1Mode  XP1    XP2        100
│                    XP(%) →
```

在 XP1 處發生的**垂直跳變**（RP1 → YP1）即為閉環→開環的轉換可視化：
- 跳變下方（RP1）對應右軸 RP(%)
- 跳變上方（YP1）對應左軸 YP(%)
- 兩軸同為 0-100%，所以跳變的 Y 座標差就是 RP1 與 YP1 的百分比差距

---

*文件產生日期：2026-02-14*
*對應 Excel：`docs/chips/M8322_GUI_Speed_Curve_統整.xlsx`*
*對應程式碼（V1）：`ViewModels/M8322caViewModel.cs`、`Views/M8322ca/SpeedCurve*Control.xaml.cs`*
*對應程式碼（V0）：`GmtTestToolV0/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` Line 1845-2054*
