# M8322 RPM 設定計算邏輯說明 (RPM Setting Calculation Logic)

本文件說明 `M8322Rpm1Setting` 與 `M8322Rpm2Setting` 在 `MxxxxViewModel.M8322.cs` 中的計算公式與相關變數。

## 1. 重點摘要
這些屬性用於在 UI 上顯示根據暫存器數值與閉環設定 (Close Loop Setting) 換算後的預期 RPM 值。

## 2. 計算公式

### M8322Rpm1Setting
$$Rpm1Setting = (RP1_{raw} \times 0.782) \times \frac{CloseLoopSetting\%}{100}$$

### M8322Rpm2Setting
$$Rpm2Setting = (RP2_{raw} \times 0.782 + 50.734) \times \frac{CloseLoopSetting\%}{100}$$

> **注意：** 最終結果會使用 `Math.Round(value, 1)` 四捨五入至小數點第一位。

## 3. 變數說明

| 變數名稱 | 來源 | 說明 |
| :--- | :--- | :--- |
| `RP1_raw` | `Rp1Var.Value` | RP1 暫存器的原始數值 (Integer)。 |
| `RP2_raw` | `Rp2Var.Value` | RP2 暫存器的原始數值 (Integer)。 |
| `CloseLoopSetting%` | `closeLoopSetting` | 來自 `M8322RpmSettingCloseLoop` 下拉選單所選擇的百分比數值 (例如 100 代表 100%)。 |

## 4. 關鍵常數
*   **0.782**: 暫存器數值轉換為 RPM 的比例係數。
*   **50.734**: `Rpm2` 特有的偏移量 (Offset)。

## 5. 程式碼參考
對應實作位於 `MXXXX\ViewModels\M8322\MxxxxViewModel.M8322.cs` 中的 `UpdateM8322SpeedCurve` 方法：

```csharp
// M8322Rpm1Setting 計算
M8322Rpm1Setting = (Rp1Var?.Value != null)
    ? Math.Round((decimal)(Rp1Var.Value * 0.782m * closeLoopSetting / 100m), 1)
    : null;

// M8322Rpm2Setting 計算
M8322Rpm2Setting = (Rp2Var?.Value != null)
    ? Math.Round((decimal)((Rp2Var.Value * 0.782m + 50.734m) * closeLoopSetting / 100m), 1)
    : null;
```

---
*文件建立日期：2026年1月9日*
