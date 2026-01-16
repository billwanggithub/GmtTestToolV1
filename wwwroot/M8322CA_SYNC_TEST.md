# M8322CA 介面同步測試指南

## 已完成的修改

### 1. SignalR 連接 (✅ 已添加)
- 在 `m8322ca_interface.html` 中添加了 SignalR CDN 庫
- 在 `m8322ca_interface.js` 中實現了完整的 SignalR 雙向同步

### 2. 欄位映射 (✅ 已完成)
已為所有速度曲線配置（COO, CCO, OOO, COP）和輸出驅動頁面創建了完整的欄位映射：

**速度曲線欄位：**
- YP2, YP3 (Duty %)
- RP1, RP2 (RPM %)
- XP1, XP2, XP3 (Input %)
- 閉環轉速、Min. Duty
- Shutdown 模式
- 狀態顯示（起轉點、停轉點等）

**輸出驅動欄位：**
- 開窗角度/相位
- 調變方式 (PWM/PFM)
- 旋轉方向 (CW/CCW)
- 驅動頻率
- 互補模式
- 六步浮動

### 3. 下拉選單同步 (✅ 已實現)
JavaScript 會自動從 WPF 接收並填充以下下拉選單：
- Config Mode (COO/CCO/OOO/COP)
- SO Type
- Open Loop Setting
- 閉環轉速
- Min. Duty
- 所有 Field 的 ComboBox 選項

## 測試步驟

### 步驟 1: 重新編譯並啟動應用程式
```bash
dotnet build
dotnet run
```

### 步驟 2: 在 WPF 中打開 M8322CA 頁面
1. 啟動應用程式
2. 選擇 M8322CA 晶片
3. 點擊「啟動 Web」按鈕

### 步驟 3: 驗證連接
瀏覽器應該打開 `http://localhost:5050/m8322ca_interface.html`

**檢查點：**
- [ ] 頁面正常載入
- [ ] 「讀取所有欄位」按鈕可用（表示已連接）
- [ ] 瀏覽器控制台顯示 `[SignalR] Status: connected`

### 步驟 4: 驗證數據同步（WPF → HTML）
1. 在 WPF 中修改任何欄位值
2. 檢查 HTML 介面是否自動更新

**測試欄位：**
- [ ] YP2 (%) 值
- [ ] Config Mode 選擇
- [ ] 閉環轉速下拉選單
- [ ] 狀態框數值（起轉點、停轉點）

### 步驟 5: 驗證數據同步（HTML → WPF）
1. 在 HTML 介面中修改欄位
2. 檢查 WPF 介面是否自動更新

**測試欄位：**
- [ ] 修改 YP2 輸入框
- [ ] 切換 Config Mode
- [ ] 修改 XP1, XP2 值

### 步驟 6: 驗證下拉選單
檢查所有下拉選單是否正確填充：

**應該看到：**
- [ ] Config Mode: COO, CCO, OOO, COP
- [ ] SO Type: 正確的選項列表
- [ ] 閉環轉速: 0, 1, 2 等選項
- [ ] Min. Duty: 正確的百分比選項

### 步驟 7: 驗證速度曲線切換
1. 在 HTML 中切換 Config Mode
2. 檢查是否顯示正確的速度曲線佈局

**檢查點：**
- [ ] COO: 顯示 YP2, RP1, XP1, XP2
- [ ] CCO: 顯示 YP2, RP2, RP1, XP1, XP2
- [ ] OOO: 顯示 YP3, YP2, RP2, XP1, XP2, XP3
- [ ] COP: 顯示 YP2, RPM Limit, RP2, RP1, XP1, XP2

### 步驟 8: 驗證輸出驅動標籤頁
1. 點擊「輸出驅動 (Output)」標籤
2. 檢查所有控制項是否正確顯示

**檢查點：**
- [ ] 開窗角度/相位控制項
- [ ] 調變方式下拉選單
- [ ] 旋轉方向選擇
- [ ] 驅動頻率選項

## 故障排除

### 問題 1: 無法連接到 SignalR
**症狀：** 「讀取所有欄位」按鈕顯示「未連接」

**解決方案：**
1. 檢查 WPF 應用程式是否已啟動 Web 服務
2. 檢查瀏覽器控制台是否有錯誤訊息
3. 確認 URL 是 `http://localhost:5050/m8322ca_interface.html`

### 問題 2: 下拉選單為空
**症狀：** 所有下拉選單沒有選項

**解決方案：**
1. 檢查 SignalR 連接狀態
2. 在瀏覽器控制台執行：`M8322CA.requestFullState()`
3. 檢查 WPF 是否正確發送 `FullStateUpdated` 訊息

### 問題 3: 數值不同步
**症狀：** 修改 WPF 或 HTML 中的值，另一邊沒有更新

**解決方案：**
1. 檢查瀏覽器控制台的 SignalR 訊息
2. 確認欄位 ID 在 `fieldMappings` 中有正確映射
3. 重新載入頁面並重新連接

## 已知限制

1. **圖表數據：** 目前圖表顯示的是模擬數據，需要 WPF 發送實際的曲線點數據
2. **圖像資源：** 輸出驅動頁面的圖表目前是佔位符
3. **驗證邏輯：** 輸入欄位尚未實現客戶端驗證

## 下一步改進

1. 實現實時圖表數據更新
2. 添加輸入欄位驗證
3. 添加錯誤處理和用戶提示
4. 優化連接重試邏輯
5. 添加離線模式支援
