# M8322CA 介面完全重建完成

## ✅ 已完成的修改

### 1. HTML 文件完全重建
**文件：** `m8322ca_interface.html`

**主要變更：**
- 將所有 XP 和 YP 欄位從 `<input type="text">` 改為 `<select>` 下拉選單
- 保持所有欄位的位置和佈局與 WPF 版本一致
- 移除了所有下拉選單的硬編碼選項，改為由 JavaScript 動態填充

**改為下拉選單的欄位（共 24 個）：**

#### COO 配置（6 個）：
- YP2 (%) - `coo-yp2`
- RP1 (%) - `coo-rp1-field`
- XP1 (%) - `coo-xp1`
- XP2 (%) - `coo-xp2`
- 閉環轉速 - `coo-close-loop-speed`
- Min. Duty(%) - `coo-min-duty`

#### CCO 配置（8 個）：
- YP2 (%) - `cco-yp2`
- RP2 (%) - `cco-rp2-field`
- RP1 (%) - `cco-rp1-field`
- XP1 (%) - `cco-xp1`
- XP2 (%) - `cco-xp2`
- 閉環轉速 - `cco-close-loop-speed`
- Min. Duty(%) - `cco-min-duty`

#### OOO 配置（10 個）：
- YP3 (%) - `ooo-yp3`
- YP2 (%) - `ooo-yp2`
- YP1 (%) - `ooo-yp1`
- RP1 (%) - `ooo-rp1-field`
- XP1 (%) - `ooo-xp1`
- XP2 (%) - `ooo-xp2`
- XP3 (%) - `ooo-xp3`
- 閉環轉速 - `ooo-close-loop-speed`
- Min. Duty(%) - `ooo-min-duty`

#### COP 配置（8 個）：
- YP2 (%) - `cop-yp2`
- RP2 (%) - `cop-rp2-field`
- RP1 (%) - `cop-rp1-field`
- XP1 (%) - `cop-xp1`
- XP2 (%) - `cop-xp2`
- 閉環轉速 - `cop-close-loop-speed`
- Min. Duty(%) - `cop-min-duty`

### 2. JavaScript 下拉選單填充邏輯
**文件：** `m8322ca_interface.js`

**新增的下拉選單填充邏輯：**

```javascript
// YP2 (%) - Field0800 → 所有配置
Field0800List → coo-yp2, cco-yp2, ooo-yp2, cop-yp2

// XP1 (%) - Field0502 → 所有配置
Field0502List → coo-xp1, cco-xp1, ooo-xp1, cop-xp1

// XP2 (%) - Field0600 → 所有配置
Field0600List → coo-xp2, cco-xp2, ooo-xp2, cop-xp2

// RP1 (%) - Field0900 → 所有配置 + OOO 的 XP3
Field0900List → coo-rp1-field, cco-rp1-field, ooo-rp1-field, cop-rp1-field, ooo-xp3

// RP2 (%) - Field0A00 → CCO, COP 配置 + OOO 的 YP3
Field0A00List → cco-rp2-field, cop-rp2-field, ooo-yp3

// YP1 (%) - Field0700 → OOO 配置 + 所有配置的 Min. Duty
Field0700List → ooo-yp1, coo-min-duty, cco-min-duty, ooo-min-duty, cop-min-duty

// 閉環轉速 - RpmSettingCloseLoopList → 所有配置
RpmSettingCloseLoopList → coo-close-loop-speed, cco-close-loop-speed, ooo-close-loop-speed, cop-close-loop-speed

// XP1 Shutdown/M - Field0604 → 所有配置
Field0604List → coo-xp1-shutdown, cco-xp1-shutdown, ooo-xp1-shutdown, cop-xp1-shutdown
```

## 🧪 測試步驟

### 1. 重新啟動應用程式
```bash
# 如果應用程式正在運行，先停止它
# 然後重新啟動
dotnet run
```

### 2. 打開 Web 介面
1. 在 WPF 應用程式中點擊「啟動 Web」
2. 瀏覽器應該打開 `http://localhost:5050/m8322ca_interface.html`

### 3. 驗證 SignalR 連接
- 檢查「讀取所有欄位」按鈕是否可用（表示已連接）
- 打開瀏覽器控制台（F12），應該看到：
  ```
  [SignalR] Status: connected
  [SignalR] Full state received: {...}
  ```

### 4. 驗證下拉選單填充
檢查以下下拉選單是否有選項：
- [ ] COO 配置的 YP2 (%)
- [ ] COO 配置的 XP1 (%)
- [ ] COO 配置的 XP2 (%)
- [ ] OOO 配置的 YP3 (%)
- [ ] OOO 配置的 YP2 (%)
- [ ] OOO 配置的 YP1 (%)
- [ ] OOO 配置的 XP1 (%)
- [ ] OOO 配置的 XP2 (%)
- [ ] OOO 配置的 XP3 (%)

### 5. 驗證雙向同步
1. **WPF → HTML**：
   - 在 WPF 中修改任何 YP 或 XP 欄位
   - 檢查 HTML 中對應的下拉選單是否更新

2. **HTML → WPF**：
   - 在 HTML 中選擇不同的下拉選單選項
   - 檢查 WPF 中對應的欄位是否更新

### 6. 驗證配置切換
1. 在 HTML 中切換 Config Mode（COO → CCO → OOO → COP）
2. 檢查每個配置是否顯示正確的欄位
3. 檢查所有下拉選單是否正確填充

## 📊 欄位映射表

| WPF Field | HTML ID (COO) | HTML ID (CCO) | HTML ID (OOO) | HTML ID (COP) | 用途 |
|-----------|---------------|---------------|---------------|---------------|------|
| Field0800 | coo-yp2 | cco-yp2 | ooo-yp2 | cop-yp2 | YP2 (%) |
| Field0502 | coo-xp1 | cco-xp1 | ooo-xp1 | cop-xp1 | XP1 (%) |
| Field0600 | coo-xp2 | cco-xp2 | ooo-xp2 | cop-xp2 | XP2 (%) |
| Field0900 | coo-rp1-field | cco-rp1-field | ooo-rp1-field, ooo-xp3 | cop-rp1-field | RP1 (%), XP3 (%) |
| Field0A00 | - | cco-rp2-field | ooo-yp3 | cop-rp2-field | RP2 (%), YP3 (%) |
| Field0700 | coo-min-duty | cco-min-duty | ooo-yp1, ooo-min-duty | cop-min-duty | YP1 (%), Min. Duty |

## ⚠️ 注意事項

1. **所有下拉選單初始為空**：選項會在 SignalR 連接成功並接收到 `FullStateUpdated` 後填充
2. **欄位映射已更新**：JavaScript 中的 `fieldMappings` 已經正確映射所有欄位
3. **只讀欄位保持不變**：RP1, RP2 等計算欄位仍然是只讀的文字框
4. **狀態框保持不變**：起轉點、停轉點等狀態顯示仍然是只讀的文字框

## 🎯 預期結果

完成測試後，您應該看到：
- ✅ 所有 XP 和 YP 欄位都是下拉選單
- ✅ 下拉選單有正確的選項（從 WPF 同步）
- ✅ 選擇下拉選單選項會同步到 WPF
- ✅ WPF 的變更會同步到 HTML 下拉選單
- ✅ 配置切換正常工作
- ✅ 所有欄位的數值正確顯示

## 🐛 故障排除

### 問題：下拉選單沒有選項
**原因：** SignalR 未連接或 WPF 未發送 List 數據

**解決方案：**
1. 檢查瀏覽器控制台是否有 SignalR 錯誤
2. 在瀏覽器控制台執行：`M8322CA.requestFullState()`
3. 檢查 WPF 是否正確發送 `Field0800List`, `Field0502List` 等數據

### 問題：下拉選單有選項但無法選擇
**原因：** 欄位可能是只讀的

**解決方案：**
1. 檢查 WPF 中對應的欄位是否為只讀
2. 確認 `AllowEditReadOnly` 設置

### 問題：選擇下拉選單後 WPF 沒有更新
**原因：** SignalR 發送失敗或欄位映射錯誤

**解決方案：**
1. 檢查瀏覽器控制台的 SignalR 發送訊息
2. 確認 `fieldMappings` 中的映射正確
3. 檢查 WPF 是否正確接收 `UpdateField` 訊息
