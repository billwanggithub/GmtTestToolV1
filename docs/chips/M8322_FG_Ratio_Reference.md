# M8322 FG Ratio 參考手冊

> [!NOTE]
> - **Ratio 暫存器**：`0X0B[7:2]`
> - **轉速暫存器**：`0X89[1:0]` & `0X88[7:0]` 組合
> - **PGM** = Programming Mode
> - **M8322BX**: M8322BA,M8322BC, M8322CA, ....

---

## 影響參數總表

| 參數 | 暫存器 / 來源 | 影響 |
|------|-------------|------|
| SO Type | `0x04[2:0]` | CA: 固定 SoValue=4；BX: 隨 SO 倍數影響公式 |
| Speed Profile | `FanCurveModeVar` | 決定 Ratio 由閉環或開環轉速設定 |
| Close-Loop % | UI ComboBox | COO / CCO / COP 各有不同設定 |
| Open-Loop % | UI ComboBox | OOO 模式由開環轉速直接設定 |
| RP1 | `Rp1Var` | 影響 RPM1 計算（不影響 Ratio 暫存器） |
| RP2 | `Rp2Var` | 影響 RPM2 計算（不影響 Ratio 暫存器） |
| Save File | `0X0B[7:2]` | 寫入閉環轉速；閉環 & 開環需另外紀錄 |

---

## SO Type 對照表

`0X04[2:0]` → P（SoValue）：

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

## Online轉速公式

> [!IMPORTANT]
> 1. 轉速 =  0X89[1:0] << 8 | 0X88[7:0]<br>
> 2. Ratio在**COO**或**CCO**會根據0X89[6]的值動態填入開環轉速(0)或閉環轉速(1). 詳見 [Speed Curve 模式行為比較](#speed-curve-模式行為比較)

> [!WARNING]
> 轉速最低會卡在 Ratio 的 **6%**。

| 晶片 | 公式 | 備註 |
|------|------|------|
| M8322CA |$$\text{顯示轉速} = \text{Ratio} \times \frac{\text{轉速}}{1023}$$  | 固定 SoValue = 4，不受 SO Type 影響 |
| M8322BX |$$\text{顯示轉速} = \text{Ratio} \times \frac{\text{轉速}}{1023} \times \frac{4}{P}$$ | P = `0X04[2:0]` 對應的 SoValue |

---

## Speed Curve 模式行為比較

### 快速對照表

| | COO | CCO | COP | OOO |
|--|-----|-----|-----|-----|
| **Ratio 來源** | 由 `0X89[6]` 決定 | 由 `0X89[6]` 決定 | 固定寫入**閉環** | 固定寫入**開環** |
| **`0X89[6]=0` 時** | 寫入開環轉速 | 寫入開環轉速 | — | — |
| **`0X89[6]=1` 時** | 寫入閉環轉速 | 寫入閉環轉速 | — | — |
| **PGM 需計算 Ratio？** | 否 | 否 | 否 | 否 |
| **RP1 計算基準** | 閉環轉速 × RP1% | 閉環轉速 × RP1% | 閉環轉速 × RP1% | — |
| **RP2 計算基準** | — | 閉環轉速 × RP2% | 閉環轉速 × RP2% | — |

### 共通規則

- **RP1 / RP2 計算**（不論 Online test 或 PGM）：不論 `0X89[6]` 為何，一律以 **閉環轉速** 乘上百分比計算
- **Online test**：每次計算轉速前，須先確認目前 Ratio 設定值，再決定公式套用方式

### 各模式細節

#### COO（Close-Open-Open）

- Online test 時由 `0X89[6]` 決定 Ratio 寫入值：
  - `0` → 開環轉速
  - `1` → 閉環轉速
- 顯示轉速：套用Online轉速公式計算
- 支援：RP1

#### CCO（Close-Close-Open）

- 與 COO 相同的 `0X89[6]` 切換邏輯
- 支援：RP1、RP2

#### COP（Close-Open-PWM）

- Ratio **固定**寫入閉環轉速（不受 `0X89[6]` 影響）
- 顯示轉速：由閉環轉速套用Online轉速公式計算
- 支援：RP1、RP2

#### OOO（Open-Open-Open）

- Ratio **固定**寫入開環轉速
- 顯示轉速：由開環轉速套用公式計算

---

## Save File 規則

- **Ratio 暫存器**`0X0B[7:2]` 寫入 **閉環轉速** 設定值
- **閉環轉速** 和 **開環轉速** 需另外紀錄（非暫存器）
