# M8322ca 輸出驅動頁面綁定分析文檔

## 文檔資訊
- **主要 ViewModel**: `ViewModels/M8322caViewModel.cs`
- **更新日期**: 2026-01-14
- **分析目的**: 記錄 M8322CA 輸出驅動頁面所有綁定對象的實作細節與動態綁定機制

---

## 綁定對象總覽 (重構後)

| # | 綁定屬性名稱 | 資料型別 | 用途說明 |
|---|-------------|---------|---------|
| 1 | FloatingPhase | int | 開窗相位選擇 (7.5/10/15/22.5度) - 合成屬性 |
| 2 | PwmFrequency | int | PWM 驅動頻率選擇 - 合成屬性 |
| 3 | Field0D06 | RegisterItemViewModel | 調變模式控制 (Modulation) |
| 4 | Field0405 | RegisterItemViewModel | 旋轉方向控制 (Direction) |
| 5 | Field0403 | RegisterItemViewModel | 互補輸出控制 (Complementary) |
| 6 | Field0207 | RegisterItemViewModel | 減速時通道關閉選項 (Channel Off) |
| 7 | Field0201 | RegisterItemViewModel | 六段開窗占空比模式 (Six Floating) |

---

## 綁定屬性詳細說明

### 1. FloatingPhase (合成屬性)
**特性**:
- **型別**: `int` (0-3)
- **位元映射**:
  - 由 `Field0205` (MSB) 與 `Field0B01` (LSB) 組合而成。
  - 計算公式: `FloatingPhase = (Field0205 << 1) | Field0B01`
- **動態更新**: 當 UI 變更 `FloatingPhase` 時，自動更新對應的兩個暫存器位元。

### 2. PwmFrequency (合成屬性)
**特性**:
- **型別**: `int` (0-3)
- **位元映射**:
  - 由 `Field0406` (MSB) 與 `Field0107` (LSB) 組合而成。
  - 計算公式: `PwmFrequency = (Field0406 << 1) | Field0107`
- **同步機制**: 使用 `_isUpdatingPwmFreq` 旗標防止雙向綁定造成的無窮迴圈。

### 3. 動態連動邏輯 (Visibility)
在 `OutputDriverControl.xaml` 中，某些欄位的可見性取決於其他欄位的狀態：
- **Channel Off (Field0207)**: 只有當 `Complementary (Field0403)` 為 **False** 時才顯示。
  - **XAML 實現**: `Visibility="{Binding Field0403.Field.NumericValue, Converter={StaticResource InverseBoolToVisibilityConverter}}"`

---

## 總結
2026-01-14 的重構移除了所有 `M8322` 前綴，使命名更加簡潔。合成屬性現在直接由 `[ObservableProperty]` 生成，並透過 `On[Property]Changed` 部分方法實作位元同步邏輯。