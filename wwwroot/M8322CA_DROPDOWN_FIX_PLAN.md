# M8322CA 欄位類型修正計劃

## 問題分析

從 WPF 的 `SimpleFieldNodeTemplate` 可以看出：
- 所有 Field 都使用 `ComboBoxList` 或 `ItemList` 來顯示下拉選單
- 只有當這些列表不存在時才顯示 TextBox
- 所有 XP 和 YP 欄位在 WPF 中都是 ComboBox

## 需要修改的欄位

### 所有速度曲線配置中的欄位應該改為 `<select>`：

**COO:**
- YP2 (%) - Field0800
- RP1 (%) - Field0900
- XP1 (%) - Field0502
- XP2 (%) - Field0600

**CCO:**
- YP2 (%) - Field0800
- RP2 (%) - Field0A00
- RP1 (%) - Field0900
- XP1 (%) - Field0502
- XP2 (%) - Field0600

**OOO:**
- YP3 (%) - Field0A00
- YP2 (%) - Field0800
- RP1 (%) - Field0900
- YP1 (%) - Field0700
- XP1 (%) - Field0502
- XP2 (%) - Field0600
- XP3 (%) - Field0900

**COP:**
- YP2 (%) - Field0800
- RP2 (%) - Field0A00
- RP1 (%) - Field0900
- XP1 (%) - Field0502
- XP2 (%) - Field0600

## JavaScript 需要添加的下拉選單填充

需要在 `FullStateUpdated` 事件中添加：
- Field0800List → yp2 下拉選單
- Field0900List → rp1/xp3 下拉選單
- Field0A00List → rp2/yp3 下拉選單
- Field0502List → xp1 下拉選單
- Field0600List → xp2 下拉選單
- Field0700List → yp1/min-duty 下拉選單

## 實施步驟

1. 更新 HTML：將所有 XP/YP 的 `<input type="text">` 改為 `<select>`
2. 更新 JavaScript：添加所有欄位的下拉選單填充邏輯
3. 測試：確保 WPF 發送的 List 數據能正確填充到 HTML 下拉選單
