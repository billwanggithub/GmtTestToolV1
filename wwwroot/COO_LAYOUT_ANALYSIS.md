# COO 配置佈局說明

## 問題分析

用戶報告 COO 配置顯示不匹配。從截圖中看到 WPF 顯示的 COO 配置包含 RP2，但根據 XAML 定義，COO 不應該有 RP2。

## XAML 定義的 COO 配置

根據 `SpeedCurveCooControl.xaml`，COO 的左側控制項應該是：

| 位置 | Canvas.Top | 欄位名稱 | Field | 類型 |
|------|-----------|---------|-------|------|
| 1 | 25 | YP2 (%) | Field0800 | ComboBox |
| 2 | 259.4 | 閉環轉速 | RpmSettingCloseLoopSelectedIndex | ComboBox |
| 3 | 340 | Min. Duty(%) | Field0700 | ComboBox |
| 4 | 380 | RP1 (%) | Field0900 | ComboBox |
| 5 | 420 | RP1 | Rpm1Setting | TextBox (Readonly) |
| 6 | 482 | XP1 Shutdown/M | Field0604 | ComboBox |
| 7 | 525 | XP1 Shutdown mode(%) | Field0806 | TextBox |

**底部控制項：**
- XP1 (%) - Field0502 - Canvas.Left="250", Canvas.Top="482"
- XP2 (%) - Field0600 - Canvas.Left="485", Canvas.Top="482"

## 截圖中顯示的 COO 配置

從用戶提供的截圖中，左側顯示：
1. YP2(%) - 100.000 (綠色)
2. **RP2 - 0.0 (紫色，只讀)** ← 這個不應該存在！
3. 閉環轉速 - 0
4. Min. Duty(%) - 7.820
5. RP1(%) - 0.000
6. XP1 Shutdown/M - ShutDown
7. XP1 Shutdown mode(%) - 7.820

## 可能的原因

### 原因 1：WPF 顯示錯誤
可能 WPF 應用程式中的 COO 配置實際上錯誤地包含了 RP2。

### 原因 2：截圖顯示的不是 COO
雖然頂部標籤顯示 "COO"，但實際顯示的可能是 CCO 配置。

### 原因 3：XAML 與實際運行不同步
可能 XAML 文件已經更新，但截圖是舊版本的。

## HTML 實現

我已經根據 XAML 定義創建了 COO 配置，**不包含 RP2**。

如果用戶確認 WPF 中的 COO 確實應該有 RP2，那麼需要：
1. 更新 XAML 文件以包含 RP2
2. 或者更新 HTML 以添加 RP2

## 需要用戶確認

請用戶確認以下問題：
1. WPF 中的 COO 配置是否確實應該包含 RP2？
2. 如果是，RP2 應該在什麼位置？（目前截圖顯示在 YP2 之後）
3. RP2 使用哪個 Field？（可能是 Field0A00）

## 臨時解決方案

如果需要在 COO 中添加 RP2，可以在 YP2 之後添加：

```html
<!-- RP2 (%) - Canvas.Top="65" (假設位置) -->
<div class="field-control" style="position: absolute; left: 10px; top: 65px; width: 220px; height: 40px;">
    <label class="label-purple">RP2 (%)</label>
    <select class="select-field" id="coo-rp2-field"></select>
</div>

<!-- RP2 (RPM) - Canvas.Top="105" - Readonly -->
<div class="field-control" style="position: absolute; left: 10px; top: 105px; width: 220px; height: 40px;">
    <label class="label-purple">RP2</label>
    <input type="text" class="input-readonly" id="coo-rp2-rpm" value="0.0" readonly>
</div>
```

然後需要調整後續所有控制項的位置。
