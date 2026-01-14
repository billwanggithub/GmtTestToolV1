# M8322 RPM 設定計算邏輯說明 (RPM Setting Calculation Logic)

本文件說明 `Rpm1Setting` 與 `Rpm2Setting` 在 `M8322caViewModel.cs` 中的計算公式與相關變數。

## 1. 重點摘要
這些屬性用於在 UI 上顯示根據暫存器數值與閉環設定 (Close Loop Setting) 換算後的預期 RPM 值。

## 2. 計算公式

### Rpm1Setting
$$Rpm1Setting = (RP1_{raw} \times 0.782) \times \frac{CloseLoopSetting\%}{100}$$

### Rpm2Setting
$$Rpm2Setting = (RP2_{raw} \times 0.782 + 50.734) \times \frac{CloseLoopSetting\%}{100}$$

> **注意：** 最終結果會使用 `Math.Round(value, 1)` 四捨五入至小數點第一位。

## 3. 變數說明

| 變數名稱 | 來源 | 說明 |
| :--- | :--- | :--- |
| `RP1_raw` | `Field0900.Field.NumericValue` | RP1 暫存器的原始數值 (Integer)。 |
| `RP2_raw` | `Field0A00.Field.NumericValue` | RP2 暫存器的原始數值 (Integer)。 |
| `CloseLoopSetting%` | `closeLoopRpm` | 來自 `RpmSettingCloseLoop` 下拉選單所選擇的數值。 |

## 4. 關鍵常數
*   **0.782**: 暫存器數值轉換為 RPM 的比例係數。
*   **50.734**: `Rpm2` 特有的偏移量 (Offset)。

## 5. 程式碼參考
對應實作位於 `ViewModels\M8322caViewModel.cs` 中的 `UpdateRpmSettings` 方法：

```csharp
// Rpm1Setting 計算
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);

// Rpm2Setting 計算
decimal val2 = ((rp2 * 0.782m + 50.734m) * closeLoopRpm / 100m);
Rpm2Setting = Math.Round(val2, 1).ToString("F1", CultureInfo.InvariantCulture);
```

---
*文件更新日期：2026年1月14日*