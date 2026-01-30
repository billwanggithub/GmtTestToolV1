# Mermaid to SVG Conversion Guide

本指南說明如何將 Mermaid 圖表轉換為 SVG 格式。

## 快速開始

### 方法 1: 使用轉換腳本（推薦）

```bash
# 基本用法
./docs/convert-mermaid.sh diagram.mmd

# 指定輸出檔案名稱
./docs/convert-mermaid.sh diagram.mmd output.svg
```

### 方法 2: 直接使用 npx

```bash
cd docs
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -t default -b transparent
```

## 已生成的範例

### USB Communication Flow (範例)

**原始檔**: `docs/usb-flow-sample.mmd`
**SVG 輸出**: `docs/usb-flow-sample.svg`

此範例展示了 USB 通訊流程的簡化版本。

## 建立新的 Mermaid 圖表

### 1. 建立 .mmd 檔案

建立一個新的 `.mmd` 檔案，例如 `my-diagram.mmd`:

```mermaid
graph TD
    A[開始] --> B{判斷}
    B -->|是| C[動作1]
    B -->|否| D[動作2]
    C --> E[結束]
    D --> E
```

### 2. 轉換為 SVG

```bash
./docs/convert-mermaid.sh my-diagram.mmd
```

### 3. 在文件中使用

在 Markdown 中嵌入 SVG:

```markdown
![圖表說明](./my-diagram.svg)
```

或在 HTML 中:

```html
<img src="./my-diagram.svg" alt="圖表說明">
```

## 支援的圖表類型

Mermaid CLI 支援所有 Mermaid 圖表類型：

### 1. 流程圖 (Flowchart)
```mermaid
graph TD
    Start --> Stop
```

### 2. 序列圖 (Sequence Diagram)
```mermaid
sequenceDiagram
    Alice->>Bob: Hello
    Bob-->>Alice: Hi
```

### 3. 類別圖 (Class Diagram)
```mermaid
classDiagram
    Animal <|-- Dog
    Animal <|-- Cat
```

### 4. 狀態圖 (State Diagram)
```mermaid
stateDiagram-v2
    [*] --> State1
    State1 --> [*]
```

### 5. ER 圖 (Entity Relationship)
```mermaid
erDiagram
    CUSTOMER ||--o{ ORDER : places
```

### 6. 甘特圖 (Gantt Chart)
```mermaid
gantt
    title 專案時程
    section 階段1
    任務1 :a1, 2024-01-01, 30d
```

## 自訂樣式

### 使用內建主題

```bash
# 深色主題
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -t dark

# 森林主題
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -t forest

# 中性主題
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -t neutral
```

可用主題:
- `default` - 預設主題
- `dark` - 深色主題
- `forest` - 森林綠主題
- `neutral` - 中性灰階主題
- `base` - 基礎主題

### 自訂節點樣式

在 Mermaid 圖表中使用 `style` 指令:

```mermaid
graph TD
    A[節點A] --> B[節點B]
    style A fill:#4a9eff,stroke:#333,stroke-width:2px,color:#fff
    style B fill:#50fa7b,stroke:#333,stroke-width:2px,color:#000
```

### 背景設定

```bash
# 透明背景（預設）
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -b transparent

# 白色背景
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -b white

# 自訂背景色
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -b "#f0f0f0"
```

## 批次轉換

轉換目錄中所有 `.mmd` 檔案:

```bash
# 建立批次轉換腳本
for file in docs/*.mmd; do
    ./docs/convert-mermaid.sh "$file"
done
```

或建立一個專用腳本 `convert-all.sh`:

```bash
#!/bin/bash
for mmd in docs/*.mmd; do
    svg="${mmd%.mmd}.svg"
    echo "Converting $mmd to $svg..."
    npx -y @mermaid-js/mermaid-cli -i "$mmd" -o "$svg" -t default -b transparent
done
echo "✅ All conversions complete"
```

## 進階選項

### 指定輸出寬度

```bash
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -w 1920
```

### 指定輸出高度

```bash
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -H 1080
```

### 配置檔案

建立 `mermaid-config.json`:

```json
{
  "theme": "default",
  "themeVariables": {
    "primaryColor": "#4a9eff",
    "primaryTextColor": "#fff",
    "primaryBorderColor": "#333",
    "lineColor": "#666",
    "secondaryColor": "#50fa7b",
    "tertiaryColor": "#bd93f9"
  },
  "flowchart": {
    "curve": "basis",
    "padding": 20
  }
}
```

使用配置檔案:

```bash
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -c mermaid-config.json
```

## 故障排除

### 問題：轉換失敗

**可能原因**:
1. Mermaid 語法錯誤
2. 缺少 Node.js 或 npm
3. 網路問題（首次下載 CLI）

**解決方法**:
```bash
# 檢查 Mermaid 語法
# 使用線上編輯器驗證: https://mermaid.live/

# 檢查 Node.js 版本
node --version  # 需要 >= 14.x

# 手動安裝 Mermaid CLI
npm install -g @mermaid-js/mermaid-cli
```

### 問題：SVG 顯示不正確

**可能原因**:
1. 瀏覽器快取
2. 樣式衝突

**解決方法**:
```bash
# 清除瀏覽器快取或硬重整 (Ctrl+F5)

# 使用不同的主題重新生成
npx -y @mermaid-js/mermaid-cli -i diagram.mmd -o diagram.svg -t neutral
```

### 問題：中文字型顯示異常

**解決方法**:

在 Mermaid 配置中指定字型:

```json
{
  "themeVariables": {
    "fontFamily": "Microsoft YaHei, sans-serif"
  }
}
```

## 整合到工作流程

### Git Pre-commit Hook

自動在提交前轉換 Mermaid 圖表:

```bash
# .git/hooks/pre-commit
#!/bin/bash
for mmd in $(git diff --cached --name-only --diff-filter=ACM | grep '\.mmd$'); do
    svg="${mmd%.mmd}.svg"
    ./docs/convert-mermaid.sh "$mmd" "$svg"
    git add "$svg"
done
```

### VS Code 整合

安裝擴充套件:
- **Mermaid Preview** - 即時預覽
- **Markdown Preview Mermaid Support** - Markdown 中預覽

## 參考資源

- [Mermaid 官方文件](https://mermaid.js.org/)
- [Mermaid Live Editor](https://mermaid.live/)
- [Mermaid CLI GitHub](https://github.com/mermaid-js/mermaid-cli)

## 已安裝工具

- **Mermaid CLI 版本**: 11.12.0
- **位置**: npx (自動下載)
- **轉換腳本**: `docs/convert-mermaid.sh`

---

**最後更新**: 2026-01-30
**Mermaid CLI 版本**: 11.12.0
