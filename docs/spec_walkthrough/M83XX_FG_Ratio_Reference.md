# M83XX FG Ratio 參考手冊

> [!NOTE]
> - **PGM** = Programming Mode
> - **M8322BX**: M8322BA, M8322BB,M8322BC, ...
> - **M8322CX**: M8322CA, ...
> - **M8322XX**: M8322BX, M8322CX, ...
> - **M8314XX**: M8314AA, ...

---

## 晶片暫存器對照

| 項目 | M8322XX | M8314XX |
|------|-----------|---------|
| **Ratio 暫存器** | `0x0B[7:2]` | `0x09[5:0]` |
| **轉速暫存器** | `0x89[1:0]` & `0x88[7:0]` | `0x89[1:0]` & `0x88[7:0]` |
| **SO Type 暫存器** | `0x04[2:0]` | `0x03[2:0]` |
| **Mode 暫存器** | `0x05[1:0]` | `0x04[1:0]` |
| **SoValue** | CX: 固定 4；BX: 隨 SO 倍數 | 固定 4 |

---

## 影響參數總表

| 參數 | M8322XX 暫存器 / 來源 | M8314XX 暫存器 / 來源 | 影響 |
|------|--------------------|-----------------------|------|
| SO Type | `0x04[2:0]` | `0x03[2:0]` | M8322CX/M8314XX: 固定 SoValue=4；M8322BX: 隨 SO 倍數影響公式 |
| Speed Profile | `FanCurveModeVar` | `FanCurveModeVar` | 決定 Ratio 由閉環或開環轉速設定 |
| Close-Loop % | UI ComboBox | UI ComboBox | COO / CCO / COP / CCC 各有不同設定 |
| Open-Loop % | UI ComboBox | UI ComboBox | OOO 模式由開環轉速直接設定 |
| RP1 | `Rp1Var` | `Rp1Var` | 影響 RPM1 計算（不影響 Ratio 暫存器） |
| RP2 | `Rp2Var` | `Rp2Var` | 影響 RPM2 計算（不影響 Ratio 暫存器） |
| Save File | `0x0B[7:2]` | `0x09[5:0]` | COO/CCO/COP/CCC 寫入閉環轉速；OOO 寫入開環轉速 |

---

## SO Type 對照表

### M8322XX 系列（`0x04[2:0]`）

| 值 | SoValue | 含義 |
|----|---------|------|
| 0  | 4       | FG |
| 1  | 6       | 4/6 FG |
| 2  | 8       | 4/8 FG |
| 3  | 10      | 4/10 FG |
| 4  | 12      | 4/12 FG |
| 5  | 14      | 4/14 FG |
| 6  | 16      | 4/16 FG |
| 7  | 4       | RD |

### M8314XX（`0x03[2:0]`）

固定 SoValue = 4，不受 SO Type 選擇影響。SO Type 為 3-bit 欄位（值 0–7），但 FG Ratio 計算一律使用 SoValue=4。

---

## Online 轉速公式

> [!IMPORTANT]
> - 轉速 = `0x89[1:0]` << 8 | `0x88[7:0]`
> - Ratio 在 **COO** 或 **CCO** 會根據 `0x89[6]`的值動態填入開環轉速(0)或閉環轉速(1)。 詳見 [Speed Curve 模式行為比較](#speed-curve-模式行為比較)

> [!WARNING]
> 轉速最低會卡在 Ratio 的 **6%**。

| 晶片 | 公式 | 備註 |
|------|------|------|
| M8322CX / M8314XX |$$\text{顯示轉速} = \text{Ratio} \times \frac{\text{轉速}}{1023}$$  | 固定 SoValue = 4，不受 SO Type 影響 |
| M8322BX |$$\text{顯示轉速} = \text{Ratio} \times \frac{\text{轉速}}{1023} \times \frac{4}{P}$$ | P = `0x04[2:0]` 對應的 SoValue |

---

## Speed Curve 模式行為比較

### 快速對照表

| | COO | CCO | COP | CCC | OOO |
|--|-----|-----|-----|-----|-----|
| **支援晶片** | 全部 | 全部 | M8322XX | M8314XX | 全部 |
| **Ratio 來源** | 由 `0x89[6]` 決定 | 由 `0x89[6]` 決定 | 固定寫入**閉環** | 固定寫入**閉環** | 固定寫入**開環** |
| **`0x89[6]=0` 時** | 寫入開環轉速 | 寫入開環轉速 | — | — | — |
| **`0x89[6]=1` 時** | 寫入閉環轉速 | 寫入閉環轉速 | — | — | — |
| **PGM 需計算 Ratio？** | 否 | 否 | 否 | 否 | 否 |
| **RP1 計算基準** | 閉環轉速 × RP1% | 閉環轉速 × RP1% | 閉環轉速 × RP1% | 閉環轉速 × RP1% | — |
| **RP2 計算基準** | — | 閉環轉速 × RP2% | 閉環轉速 × RP2% | 閉環轉速 × RP2% | — |
| **Offline / PGM FG Ratio** | 閉環轉速 | 閉環轉速 | 閉環轉速 | 閉環轉速 | **開環轉速** |

### 共通規則

- **RP1 / RP2 計算**（不論 Online test 或 PGM）：不論 `0x89[6]` 為何，一律以 **閉環轉速** 乘上百分比計算
- **Online test**：每次計算轉速前，須先確認目前 Ratio 設定值，再決定公式套用方式

### 各模式細節

#### COO（Close-Open-Open）

- Online test 時由 `0x89[6]` 決定 Ratio 寫入值：
  - `0` → 開環轉速
  - `1` → 閉環轉速
- **Offline / PGM**：FG Ratio 寫入**閉環轉速**設定值
- 顯示轉速：套用 Online 轉速公式計算
- 支援：RP1

#### CCO（Close-Close-Open）

- 與 COO 相同的 `0x89[6]` 切換邏輯
- **Offline / PGM**：FG Ratio 寫入**閉環轉速**設定值
- 支援：RP1、RP2

#### COP（Close-Open-Protection）— M8322XX

- Ratio **固定**寫入閉環轉速（不受 `0x89[6]` 影響）
- **Offline / PGM**：FG Ratio 寫入**閉環轉速**設定值
- 顯示轉速：由閉環轉速套用 Online 轉速公式計算
- 支援：RP1、RP2

#### CCC（Close-Close-Close）— M8314XX

- Ratio **固定**寫入閉環轉速（不受 `0x89[6]` 影響）
- **Offline / PGM**：FG Ratio 寫入**閉環轉速**設定值
- 行為與 COP 相同：由閉環轉速套用 Online 轉速公式計算
- 支援：RP1、RP2

#### OOO（Open-Open-Open）

- Ratio **固定**寫入開環轉速
- **Offline / PGM**：FG Ratio 寫入**開環轉速**設定值
- 顯示轉速：由開環轉速套用公式計算

---

## Save File 規則

| 晶片 | Ratio 暫存器 | COO / CCO / COP / CCC | OOO |
|------|-------------|----------------------|-----|
| M8322XX | `0x0B[7:2]` | 寫入**閉環轉速**設定值 | 寫入**開環轉速**設定值 |
| M8314XX | `0x09[5:0]` | 寫入**閉環轉速**設定值 | 寫入**開環轉速**設定值 |

- **閉環轉速** 和 **開環轉速** 為 UI 下拉選單的選擇索引（非暫存器值），透過 `IChipSnapshotExtender.GetExtendedAttributes()` 儲存至快照 JSON 的 `extendedAttributes` 區段
- 載入快照時，`OnPostLoadActionAsync()` 先重建 RPM 下拉選單，再由 `ApplyExtendedAttributes()` 還原選擇索引
- OOO 模式無閉環概念，FG Ratio 固定由開環轉速決定
- 詳見 [M83XX_SPEED_CURVE_BACKEND_ZH.md § 10](M83XX_SPEED_CURVE_BACKEND_ZH.md#10-快照儲存載入-rpm-設定)
