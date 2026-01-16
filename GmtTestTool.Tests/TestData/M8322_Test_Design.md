# M8322caViewModel 測試設計說明

## 📋 測試範圍 (Based on M8322_Dynamic_Binding_Analysis.md)

本測試專案針對 `M8322caViewModel` 的核心動態綁定機制進行驗證，涵蓋以下五大類別：

### 1. 動態 ItemList 更新 (Dynamic ItemList Updates)
**目標**: 驗證當使用者變更某些欄位時，其他依賴欄位的下拉選單 (ItemList) 會正確重新計算。

| 測試方法 | 觸發欄位 | 更新目標 | 驗證重點 |
|---------|---------|---------|---------|
| `UpdateSpeedCurveLists` | `Field0500` (FanCurveMode) | `Xp1/Xp2/Yp1/Yp2` Name & ItemList | 根據模式切換不同坐標系統 |
| `UpdateAlignSpeedList` | `Field0301` (AlignCycle) | `TargetRpmSpeedList` | 驗證 `cycle * 6 * [4,8,12...]` 計算 |
| `UpdateIpdSpeedList` | `Field0303` (AlignSpeed) | `IpdSpeedVar.ItemList` | 驗證除數列表生成 |
| `UpdateOutputDutyChangeTimeList` | `Field0606` (OptionSsDouble) | `OutputDutyChangeTime.ItemList` | 驗證布林值選擇不同列表 |

### 2. 雙向位元映射 (Bidirectional Bit Mapping)
**目標**: 驗證 UI 複合屬性 (例如 `PwmFrequency` 0-3) 與多個暫存器位元之間的雙向同步。

| 測試方法 | UI 屬性 | 對應位元 | 映射邏輯 |
|---------|---------|---------|---------|
| `PwmFrequency` UI→Bits | `PwmFrequency` (0-3) | `0x04[6]`, `0x01[7]` | `(val & 0x02) >> 1`, `(val & 0x01)` |
| `PwmFrequency` Bits→UI | `Field0406`, `Field0107` | `PwmFrequency` | `(bit1 ? 2 : 0) \| (bit0 ? 1 : 0)` |
| `Kp` | `Kp` (0-3) | `0x04[7]`, `0x0A[7]` | UpdateTimeOption + SteadyZoneOption |
| `FloatingPhase` | `FloatingPhase` (0-3) | `0x02[5]`, `0x0B[1]` | 雙位元組合 |
| `AccelerationStability` | `AccelerationStability` | `0x0F[3]`, `0x05[7]` | 加速穩定性參數 |
| `IpdDetectionCurrent` | `IpdDetectionCurrent` | `0x0D[3]`, `0x0C[0]` | IPD 電流檢測 |
| `IpdClLevelValue` | `IpdClLevelValue` | `0x0F[2]`, `0x0D[3]` | IPD 閉迴路位準 |

**關鍵驗證點**:
- ✅ UI 變更後，對應位元正確更新
- ✅ 位元變更後，UI 值正確合成
- ✅ Round-trip 測試 (UI → Bits → UI 保持一致)

### 3. UI 屬性依賴 (Calculated Properties)
**目標**: 驗證計算型屬性 (例如顯示用的百分比字串) 根據來源欄位正確更新。

| 測試方法 | 來源欄位 | 計算屬性 | 公式範例 |
|---------|---------|---------|---------|
| `UpdateRpmSettings` | `Field0900`, `Field0A00`, `CloseLoopRpm` | `Rpm1Setting`, `Rpm2Setting` | `(rp1 * 0.782 * rpm / 100).ToString("F1")` |
| `UpdateSpeedCurvePoints` | `Xp1`, `Xp2`, `Yp1`, `Yp2` | `Xp1Setting`, ... | `$"{xp1 * 1.564:F1}%"` |
| `UpdateSpeedCurveStartStopInfo` | `FanCurveMode`, `Xp1` | `RunStartPoint`, `RunStopPoint` | MinMode → null, 否則 `Xp1 + 1.2` |

### 4. 無限迴圈防護 (Guard Flag Tests)
**目標**: 驗證雙向綁定使用防護旗標 (例如 `_isUpdatingKp`) 避免無限遞迴。

| 測試方法 | 防護旗標 | 測試方式 |
|---------|---------|---------|
| `PwmFrequency_GuardFlag` | `_isUpdatingPwmFreq` (假設) | 連續設定相同值，驗證 PropertyChanged 不重複觸發 |
| `Kp_GuardFlag` | `_isUpdatingKp` | UI→Bits→UI Round-trip，確保不進入無限迴圈 |

### 5. WPF-HTML 同步廣播 (Web Sync Broadcast)
**目標**: 驗證 ViewModel 變更時，正確觸發 `ThrottleBroadcastFullStateToWeb()` 以同步到 HTML 介面。

| 測試方法 | 觸發點 | 廣播時機 |
|---------|---------|---------|
| `SetupOutputDriverFieldWatchers` | Field0205, Field0D06, ... | `PropertyChanged` 事件訂閱 |
| `UpdateSpeedCurveLists` | 任何列表更新方法 | `finally` 區塊 |
| `PwmFrequency_OnChanged` | 複合屬性 Setter | `partial void On*Changed()` |

**HTML 映射注意事項** (參考 `WPF_HTML_SYNC_DESIGN_GUIDE.md` Rule #5):
- ✅ `PwmFrequency` (0-3) → HTML 使用 `selectedIndex` (不是 `value`)
- ✅ `FloatingPhase` (0-3) → 同上

---

## 🚧 已知限制與 TODO 項目

### 限制 1: M8322caViewModel 強依賴 RegisterTree
**問題**: `M8322caViewModel` 建構時需要完整的 `ChipInfo` 與 `RegisterTree`，包含父子關係的 ViewModel 樹。

**解決方案**:
1. ✅ **已實作**: `M8322TestDataBuilder` - 建立簡化版 ChipInfo
2. ⏳ **待實作**: 建立完整的 ViewModel 樹狀結構（需要模擬 `PeripheralViewModel` 與 `RegisterViewModel`）
3. ⏳ **待實作**: 或使用 **Integration Test** 載入實際的 `M8322CA.json`

### 限制 2: 雙向綁定測試需要事件追蹤
**問題**: 驗證 `PropertyChanged` 觸發次數與順序，需要細緻的事件監控。

**解決方案**:
- ✅ 使用 `List<string>` 收集 PropertyChanged 事件名稱
- ⏳ 驗證 Guard Flag 是否有效防止重複觸發

### 限制 3: Web Sync 測試需要 Mock IWebSyncService
**問題**: 目前 `M8322caViewModel` 直接呼叫內部的 `ThrottleBroadcastFullStateToWeb()`，無法直接注入 Mock。

**解決方案**:
1. ⏳ **重構建議**: 將 Web Sync 邏輯抽取為 `IWebSyncService` 介面
2. ⏳ **暫時方案**: 監控日誌輸出，驗證廣播方法被呼叫
3. ⏳ **Integration Test**: 使用真實的 SignalR Hub 測試端對端同步

### 限制 4: 測試資料建置複雜度
**問題**: 完整測試需要建立包含 20+ 暫存器的 ChipInfo。

**解決方案**:
- ✅ **已實作**: `M8322TestDataBuilder.CreateMinimalM8322ChipInfo()` - 僅包含測試關鍵暫存器
- ⏳ **待擴展**: `CreateFullSpeedCurveChipInfo()` - 包含完整速度曲線配置

---

## 🔨 測試執行計畫

### 階段 1: 基礎測試 (目前階段)
**目標**: 驗證測試框架與基本測試案例可運行

- [x] 建立 `M8322caViewModelTests.cs`
- [x] 建立 `M8322TestDataBuilder.cs`
- [ ] 實作 `CreateMinimalM8322ChipInfo()` 完整初始化邏輯
- [ ] 執行第一個測試案例 (例如 `UpdateAlignSpeedList`)

### 階段 2: 雙向位元映射測試
**目標**: 完整驗證所有 Bit-Mapping 邏輯

- [ ] 實作 `PwmFrequency` 雙向測試
- [ ] 實作 `Kp` 雙向測試
- [ ] 實作 `FloatingPhase`, `AccelerationStability`, `IpdDetectionCurrent`, `IpdClLevelValue` 測試
- [ ] 驗證 Round-trip 一致性

### 階段 3: 動態列表與計算屬性測試
**目標**: 驗證依賴關係與自動更新邏輯

- [ ] 實作 `UpdateSpeedCurveLists` 測試
- [ ] 實作 `UpdateAlignSpeedList` 測試
- [ ] 實作 `UpdateIpdSpeedList` 測試
- [ ] 實作 `UpdateRpmSettings` 測試
- [ ] 實作 `UpdateSpeedCurveStartStopInfo` 測試

### 階段 4: 無限迴圈防護測試
**目標**: 確保雙向綁定安全性

- [ ] 實作 PropertyChanged 事件計數器
- [ ] 驗證 Guard Flag 機制
- [ ] 壓力測試 (連續快速變更值)

### 階段 5: Web Sync 整合測試
**目標**: 驗證 WPF-HTML 同步機制

- [ ] Mock 或監控 `ThrottleBroadcastFullStateToWeb()`
- [ ] 驗證關鍵欄位觸發廣播
- [ ] 驗證 Payload 格式 (`selectedIndex` vs `value`)

---

## 📖 參考文件

- **主要分析**: `M8322_Dynamic_Binding_Analysis.md`
- **同步設計指南**: `WPF_HTML_SYNC_DESIGN_GUIDE.md`
- **專案架構**: `GEMINI.md`

---

## 🎯 成功標準

測試專案成功指標:
1. ✅ 所有 Bit-Mapping 邏輯通過 Round-trip 測試 (UI → Bits → UI 一致)
2. ✅ 所有動態列表更新邏輯正確計算 (至少抽樣驗證 3 組數值)
3. ✅ 計算型屬性的公式驗證 (小數精度 ±0.1 內)
4. ✅ PropertyChanged 觸發次數與順序符合預期
5. ✅ 無 Guard Flag 失效導致的無限迴圈 (測試環境下 < 5 秒完成)

---

## 📝 維護注意事項

1. **同步更新**: 若 `M8322caViewModel.cs` 新增雙向綁定屬性，需同步更新測試案例。
2. **公式驗證**: 若暫存器計算公式變更 (例如 `xp1 * 1.564`),需同步更新測試預期值。
3. **測試資料**: 若 `M8322CA.json` 結構變更，需更新 `M8322TestDataBuilder`。

---

**建立時間**: 2026-01-16  
**基於版本**: GmtTestTool v1.0.9511.5  
**分析來源**: M8322_Dynamic_Binding_Analysis.md
