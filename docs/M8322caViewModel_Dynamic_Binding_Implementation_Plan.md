# M8322caViewModel 動態綁定機制實作計劃

> **文件版本：** v1.1
> **建立日期：** 2026-01-07
> **最後更新：** 2026-01-14 (重構命名)
> **目標檔案：** ViewModels\M8322caViewModel.cs

---

## 一、實作目標 (重構後)

在 `M8322caViewModel.cs` 中實作以下功能，並遵循**簡潔命名規範**（移除 `M8322` 前綴）：

1. **動態 ItemList 變更** - 根據其他欄位值動態更新下拉選單內容。
2. **雙向位元映射** - UI 屬性與多個位元之間的雙向同步。
3. **UI 屬性計算依賴** - 根據多個來源自動計算顯示屬性。

---

## 二、需求清單 (更新後命名)

### 2.1 雙向位元映射 (Synthetic Properties)

| UI 屬性 | 位元組合 | 用途說明 |
|---------|---------|---------|
| **Kp** | Field0407 + Field0A07 | 閉迴路比例增益組合 (0-3) |
| **PwmFrequency** | Field0406 + Field0107 | PWM 驅動頻率組合 (0-3) |
| **IpdDetectionCurrent** | Field0D03 + Field0C00 | IPD 檢測電流組合 (0-3) |
| **FloatingPhase** | Field0205 + Field0B01 | 浮動相位組合 (0-3) |
| **AccelerationStability** | Field0F03 + Field0507 | 加速穩定性組合 (0-3) |
| **IpdClLevelValue** | Field0F02 + Field0D03 | IPD 閉迴路電流等級 (0-3) |
| **StartupMode** | Field0C06 + Field0D07 | 啟動模式切換 (Normal/OneCycle/FullDuty) |

### 2.2 UI 屬性依賴計算 (Calculated Properties)

| 目標屬性 | 依賴項 | 說明 |
|---------|--------|-----|
| **Rpm1Setting** | Field0900 + closeLoopRpm | RP1 對應的轉速顯示 |
| **Rpm2Setting** | Field0A00 + closeLoopRpm | RP2 對應的轉速顯示 |
| **RunStartPoint** | Field0502 + Field0806 | 曲線起轉點百分比 |
| **RunStopPoint** | Field0502 + Field0806 | 曲線停轉點百分比 |

---

## 三、實作細節與防護機制

### 3.1 無限迴圈防護 (Guard Flags)
每個合成屬性必須配備獨立的 `bool` 旗標（如 `_isUpdatingKp`），並使用 `try-finally` 確保旗標重置。

### 3.2 延遲初始化 (Deferred Initialization)
由於 `Field0XXX` 在 ViewModel 建構時尚未綁定，必須在 `UpdateBinding()` 成功後呼叫 `InitializeDynamicBindings()`。

### 3.3 列表強制刷新 (Null-Restore Pattern)
當 `ItemList` 變更時，需呼叫 `field.Refresh()` 以強制 WPF ComboBox 重新同步選取項。

---

## 四、維護建議 (2026-01-14)
1.  **命名一致性**：嚴禁在新功能中使用 `M8322` 前綴，保持屬性名稱簡潔。
2.  **日誌記錄**：所有動態連動皆應包含 `_logger.Debug` 紀錄，方便追蹤連鎖反應。
3.  **XAML 同步**：修改 ViewModel 屬性名稱後，必須同步更新 `Views/M8322ca/` 下的所有控制項。