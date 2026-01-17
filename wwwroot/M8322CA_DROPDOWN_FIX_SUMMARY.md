# M8322CA 下拉選單修正摘要

## 問題

所有速度曲線中的 XP 和 YP 欄位在 HTML 中是文字輸入框（`<input type="text">`），但在 WPF 中它們都是下拉選單（ComboBox）。

## 解決方案

由於這是一個大規模的修改（需要將約 20+ 個輸入框改為下拉選單），我建議以下兩種方案：

### 方案 A：完全重建（推薦）
創建一個新的 HTML 文件，正確地將所有 XP/YP 欄位定義為 `<select>` 元素。

**優點：**
- 確保所有欄位類型正確
- 可以重新組織程式碼結構
- 避免遺漏任何欄位

**缺點：**
- 需要較長時間
- 需要重新測試所有功能

### 方案 B：逐步修正（快速）
只修正當前顯示的配置（例如 COO），然後逐步修正其他配置。

**優點：**
- 可以快速看到結果
- 可以分階段測試

**缺點：**
- 可能遺漏某些欄位
- 需要多次修改

## 建議的修改範例

### 原始（錯誤）：
```html
<div class="field-control" style="position: absolute; left: 10px; top: 25px; width: 220px; height: 40px;">
    <label class="label-purple">YP2 (%)</label>
    <input type="text" class="input-field" id="coo-yp2" value="100.000">
</div>
```

### 修正後（正確）：
```html
<div class="field-control" style="position: absolute; left: 10px; top: 25px; width: 220px; height: 40px;">
    <label class="label-purple">YP2 (%)</label>
    <select class="select-field" id="coo-yp2">
        <!-- 選項將由 JavaScript 從 WPF 動態填充 -->
    </select>
</div>
```

## JavaScript 修改

需要在 `FullStateUpdated` 事件處理中添加：

```javascript
// 在 connection.on('FullStateUpdated', (fields) => { ... }) 中添加：

// YP2 欄位（所有配置）
if (fields.Field0800List) {
    populateDropdown('coo-yp2', fields.Field0800List);
    populateDropdown('cco-yp2', fields.Field0800List);
    populateDropdown('ooo-yp2', fields.Field0800List);
    populateDropdown('cop-yp2', fields.Field0800List);
}

// XP1 欄位（所有配置）
if (fields.Field0502List) {
    populateDropdown('coo-xp1', fields.Field0502List);
    populateDropdown('cco-xp1', fields.Field0502List);
    populateDropdown('ooo-xp1', fields.Field0502List);
    populateDropdown('cop-xp1', fields.Field0502List);
}

// XP2 欄位（所有配置）
if (fields.Field0600List) {
    populateDropdown('coo-xp2', fields.Field0600List);
    populateDropdown('cco-xp2', fields.Field0600List);
    populateDropdown('ooo-xp2', fields.Field0600List);
    populateDropdown('cop-xp2', fields.Field0600List);
}

// RP1 欄位
if (fields.Field0900List) {
    populateDropdown('coo-rp1-field', fields.Field0900List);
    populateDropdown('cco-rp1-field', fields.Field0900List);
    populateDropdown('ooo-rp1-field', fields.Field0900List);
    populateDropdown('cop-rp1-field', fields.Field0900List);
}

// RP2 欄位
if (fields.Field0A00List) {
    populateDropdown('cco-rp2-field', fields.Field0A00List);
    populateDropdown('cop-rp2-field', fields.Field0A00List);
    populateDropdown('ooo-yp3', fields.Field0A00List);  // OOO 的 YP3 使用相同的 Field
}

// OOO 的 YP1 和 XP3
if (fields.Field0700List) {
    populateDropdown('ooo-yp1', fields.Field0700List);
}
if (fields.Field0900List) {
    populateDropdown('ooo-xp3', fields.Field0900List);
}
```

## 需要您的決定

請告訴我您希望：
1. **方案 A**：我重新創建一個完整的、正確的 HTML 文件
2. **方案 B**：我先快速修正 COO 配置，讓您可以立即測試

哪一個方案更適合您的需求？
