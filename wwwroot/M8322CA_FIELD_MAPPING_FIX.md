# M8322CA 欄位映射修正

## 問題描述
HTML 介面中的 XP 和 YP 欄位大部分消失或標籤不正確。

## 已修正的問題

### 1. OOO 配置修正 ✅

**HTML 修改：**
- 將左側第 7 個欄位從 `XP1` 改為 `YP1 (%)`
- ID 從 `ooo-xp1-display` 改為 `ooo-yp1`
- 類型從 readonly 改為可編輯的 input-field

**JavaScript 修改：**
- 更新欄位映射：`'ooo-yp1': 'Field0700'`

### OOO 配置完整欄位列表

**左側控制項（從上到下）：**
1. YP3 (%) - `ooo-yp3` → `Field0A00`
2. YP2 (%) - `ooo-yp2` → `Field0800`
3. RP2 - `ooo-rp2` → `Rpm2Setting` (readonly)
4. 閉環轉速 - `ooo-close-loop-speed` → `RpmSettingCloseLoopSelectedIndex`
5. Min. Duty(%) - `ooo-min-duty` → `Field0700`
6. RP1(%) - `ooo-rp1-field` → `Field0900`
7. YP1 (%) - `ooo-yp1` → `Field0700` ✅ **已修正**
8. XP1 Shutdown/M - `ooo-xp1-shutdown` → `Field0604`
9. XP1 Shutdown mode(%) - `ooo-xp1-mode` → `Field0806`

**底部控制項（從左到右）：**
1. XP1 (%) - `ooo-xp1` → `Field0502`
2. XP2 (%) - `ooo-xp2` → `Field0600`
3. XP3 (%) - `ooo-xp3` → `Field0900`

**狀態框：**
- 起轉點(%) - `ooo-start-point` → `RunStartPoint`
- 停轉點(%) - `ooo-stop-point` → `RunStopPoint`
- Close→Open(%) - `ooo-close-to-open` → `Close2OpenPoint`
- Open→Close(%) - `ooo-open-to-close` → `Open2ClosePoint`

## 其他配置狀態

### COO 配置 ✅
**左側控制項：**
1. YP2 (%) - `coo-yp2` → `Field0800`
2. 閉環轉速 - `coo-close-loop-speed` → `RpmSettingCloseLoopSelectedIndex`
3. Min. Duty(%) - `coo-min-duty` → `Field0700`
4. RP1 (%) - `coo-rp1-field` → `Field0900`
5. RP1 - `coo-rp1-rpm` → `Rpm1Setting`
6. XP1 Shutdown/M - `coo-xp1-shutdown` → `Field0604`
7. XP1 Shutdown mode(%) - `coo-xp1-mode` → `Field0806`

**底部控制項：**
1. XP1 (%) - `coo-xp1` → `Field0502`
2. XP2 (%) - `coo-xp2` → `Field0600`

### CCO 配置 ✅
**左側控制項：**
1. YP2 (%) - `cco-yp2` → `Field0800`
2. RP2 (%) - `cco-rp2-field` → `Field0A00`
3. RP2 - `cco-rp2-rpm` → `Rpm2Setting`
4. 閉環轉速 - `cco-close-loop-speed` → `RpmSettingCloseLoopSelectedIndex`
5. Min. Duty(%) - `cco-min-duty` → `Field0700`
6. RP1 (%) - `cco-rp1-field` → `Field0900`
7. RP1 - `cco-rp1-rpm` → `Rpm1Setting`
8. XP1 Shutdown/M - `cco-xp1-shutdown` → `Field0604`
9. XP1 Shutdown mode(%) - `cco-xp1-mode` → `Field0806`

**底部控制項：**
1. XP1 (%) - `cco-xp1` → `Field0502`
2. XP2 (%) - `cco-xp2` → `Field0600`

### COP 配置 ✅
**左側控制項：**
1. YP2 (%) - `cop-yp2` → `Field0800`
2. RPM Limit - `cop-rpm-limit` → `Field0B00`
3. RPM Limit Latch - `cop-rpm-limit-latch` → `Field0104`
4. RP2 (%) - `cop-rp2-field` → `Field0A00`
5. RP2 - `cop-rp2-rpm` → `Rpm2Setting`
6. 閉環轉速 - `cop-close-loop-speed` → `RpmSettingCloseLoopSelectedIndex`
7. Min. Duty(%) - `cop-min-duty` → `Field0700`
8. RP1 (%) - `cop-rp1-field` → `Field0900`
9. RP1 - `cop-rp1-rpm` → `Rpm1Setting`
10. XP1 Shutdown/M - `cop-xp1-shutdown` → `Field0604`
11. XP1 Shutdown mode(%) - `cop-xp1-mode` → `Field0806`

**底部控制項：**
1. XP1 (%) - `cop-xp1` → `Field0502`
2. XP2 (%) - `cop-xp2` → `Field0600`

## 測試步驟

1. **重新載入頁面**：在瀏覽器中按 F5 或 Ctrl+R
2. **切換到 OOO 配置**：在 Config Mode 下拉選單選擇 "OOO"
3. **驗證欄位**：
   - 左側應該顯示 YP3, YP2, RP2, 閉環轉速, Min. Duty, RP1, YP1
   - 底部應該顯示 XP1, XP2, XP3
4. **測試同步**：
   - 在 WPF 中修改 YP1 值
   - 檢查 HTML 中的 YP1 欄位是否更新
   - 在 HTML 中修改 YP1 值
   - 檢查 WPF 中的對應欄位是否更新

## 注意事項

- 所有 XP 和 YP 欄位現在都應該正確顯示
- 欄位映射已更新以匹配 HTML ID
- 確保 SignalR 連接正常以進行雙向同步
