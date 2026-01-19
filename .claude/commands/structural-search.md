---
description: 使用解析腳本而不是文字搜尋來可靠驗證大型檔案（JSON、XML 等）中的資料
---

# Structural Search & Inspection

這個命令提供一種強健的方法來驗證大型或複雜檔案中資料的存在和結構，其中標準文字搜尋（grep/find）可能因格式、行長度、編碼或結構巢狀而產生假陰性。

## 何時使用
- **大型 JSON/XML 定義**：像 `MXXXX.json`（8000+ 行）這樣的檔案，標準 grep 可能在長行或複雜階層上失敗
- **模糊文字**：當搜尋「Name」可能返回 1000 個不相關結果，但你需要 `Parent.Child.Name`
- **驗證**：當你需要 100% 確定某個條目存在（或不存在）以避免「使用者說它在那裡，代理說它不在」的幻覺

## 策略：「解析器優先」方法

不使用正則表達式或字串匹配，**總是解析資料結構**。

### 1. 識別目標
確定檔案格式（JSON、CSV、XML）和你要尋找的結構路徑（例如：「在 `chips/` 中尋找所有包含標籤為 `M8421AA` 晶片的設備」）。

### 2. 建立檢查器腳本
不要猜測。編寫小型 python 腳本來載入和檢查檔案。
- 使用 `json`、`pandas` 或 `xml.etree`
- **列印結構，而非內容**：對於大型檔案，列印階層（鍵、ID、標籤）而不是原始文字

#### 範本：JSON 結構探索器

```python
import json
import os

def inspect(file_path):
    with open(file_path, 'r', encoding='utf-8') as f:
        data = json.load(f)

    # 自訂邏輯來遍歷和列印摘要
    # 例如：列出所有 'devices' 及其 'chips'
    if 'devices' in data:
        for d in data['devices']:
            print(f"Device: {d.get('name')}")
            for c in d.get('chips', []):
                print(f"  - Chip: {c.get('name')} (Tag: {c.get('tag')})")
```

### 3. 執行並分析
使用 `python scripts/temp_inspector.py` 執行腳本。
- **正面結果**：結構確認存在
- **負面結果**：如果解析器正確且項目未列印，則它確實不存在

### 4. 清理
使用後刪除臨時腳本以保持工作區清潔。

## 要避免的常見陷阱
- **對 JSON 使用 Grep**：`grep` 是基於行的。多行 JSON 物件或最小化的單行 JSON 會破壞 grep 邏輯
- **部分匹配**：搜尋「M8322」可能匹配「M8322CA」和「M8322BB」，混淆診斷。結構搜尋明確分離這些
- **檔案大小限制**：某些搜尋工具會悄悄截斷大型檔案。Python 的 `json.load` 將整個檔案讀入記憶體（對於 100MB 以下的文字檔案通常沒問題）
