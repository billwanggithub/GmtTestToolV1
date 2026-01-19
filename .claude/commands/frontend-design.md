---
description: 引導建立具有現代美學和 UX 重點的生產級、令人驚豔的網頁介面，避免通用 AI 美學
---

# Frontend Design

這個命令確保前端開發超越「基本 AI 生成」的外觀，創造獨特、高影響力、生產級的使用者體驗。

## 核心目標

**創造具有獨特性的生產級前端介面**，避免通用的 AI 生成美學，透過大膽選擇、獨特字體、調色板和高影響力動畫打造令人印象深刻的體驗。

## 設計思維階段（必須先執行）

在編寫任何程式碼之前，必須明確定義：

### 1. 美學方向（Aesthetic Direction）
選擇一個**大膽的設計方向**：

| 風格 | 特徵 | 適用場景 |
|-----|------|---------|
| **極簡主義** | 大量留白、單一焦點、精緻細節 | 高端品牌、作品集 |
| **極繁主義** | 豐富層次、大膽色彩、視覺衝擊 | 創意產業、活動網站 |
| **粗野主義** | 原始材料、不對稱、反設計 | 藝術專案、實驗性產品 |
| **復古未來** | 80s霓虹、賽博龐克、科技感 | 科技產品、遊戲 |
| **新形態主義** | 軟陰影、浮凸效果、3D感 | 行動應用、現代介面 |
| **玻璃擬態** | 半透明、模糊、分層 | 高級應用、儀表板 |

⚠️ **關鍵原則**：選擇即承諾。一旦選定方向，所有元素都必須服務於這個美學。

### 2. 目的與限制
明確回答：
- **核心目標**：這個介面要達成什麼？（轉換、展示、互動）
- **使用者旅程**：關鍵流程是什麼？
- **技術限制**：效能要求、瀏覽器支援、無障礙需求
- **內容類型**：圖片為主？文字為主？數據視覺化？

### 3. 差異化元素（The "WOW" Factor）
每個設計都需要一個**簽名元素**：

```
範例：
- 滾動驅動的視差效果
- 獨特的導航模式
- 創新的內容揭示方式
- 記憶點般的互動細節
- 不尋常的色彩組合
```

## 技術卓越標準

### 1. 視覺卓越（Visual Excellence）

#### 字體配對（Typography Pairing）
**避免預設字體**：

❌ **禁止使用的通用組合**：
```css
/* 這些組合太常見 */
font-family: 'Roboto', sans-serif;
font-family: 'Open Sans', sans-serif;
font-family: 'Lato', sans-serif;
```

✅ **大膽的字體配對**：
```css
/* 範例 1: 現代極簡 */
--font-display: 'Space Grotesk', sans-serif;      /* 標題 */
--font-body: 'Inter', sans-serif;                  /* 內文 */

/* 範例 2: 精緻優雅 */
--font-display: 'Playfair Display', serif;        /* 標題 */
--font-body: 'Source Sans Pro', sans-serif;       /* 內文 */

/* 範例 3: 科技感 */
--font-display: 'Oxanium', monospace;             /* 標題 */
--font-body: 'JetBrains Mono', monospace;         /* 內文 */

/* 範例 4: 藝術性 */
--font-display: 'Fraunces', serif;                /* 標題 */
--font-body: 'DM Sans', sans-serif;               /* 內文 */
```

#### 色彩策略（Color Strategy）
**避免陳腔濫調**：

❌ **避免這些陳舊配色**：
```css
/* 過度使用的漸層 */
background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);  /* 紫色漸層 */
background: linear-gradient(to right, #00d2ff 0%, #3a7bd5 100%); /* 藍色漸層 */
```

✅ **量身定制的調色板**：
```css
/* 使用 CSS 變數建立系統化的調色板 */
:root {
  /* 主色調 - 基於品牌或美學方向 */
  --primary-h: 280;
  --primary-s: 70%;
  --primary-l: 55%;

  /* 衍生色階（使用 HSL 確保和諧） */
  --primary: hsl(var(--primary-h), var(--primary-s), var(--primary-l));
  --primary-light: hsl(var(--primary-h), var(--primary-s), 70%);
  --primary-dark: hsl(var(--primary-h), var(--primary-s), 35%);

  /* 強調色 - 對比或補色 */
  --accent: hsl(calc(var(--primary-h) + 180), 85%, 60%);

  /* 中性色 - 溫暖或冷色調 */
  --neutral-100: hsl(220, 15%, 98%);
  --neutral-800: hsl(220, 15%, 15%);
}
```

#### 進階陰影與深度
```css
/* ❌ 預設陰影 */
box-shadow: 0 2px 4px rgba(0,0,0,0.1);

/* ✅ 多層次陰影系統 */
:root {
  /* 微妙陰影 */
  --shadow-sm:
    0 1px 2px rgba(0, 0, 0, 0.05),
    0 1px 4px rgba(0, 0, 0, 0.05);

  /* 中等陰影 */
  --shadow-md:
    0 4px 6px -1px rgba(0, 0, 0, 0.08),
    0 2px 4px -1px rgba(0, 0, 0, 0.06);

  /* 強烈陰影 - 用於模態框或重要元素 */
  --shadow-xl:
    0 20px 25px -5px rgba(0, 0, 0, 0.1),
    0 10px 10px -5px rgba(0, 0, 0, 0.04);

  /* 彩色陰影 - 現代品牌效果 */
  --shadow-primary:
    0 10px 30px -10px hsl(var(--primary-h), var(--primary-s), 50%, 0.4);
}
```

### 2. 動態與生命力（Motion & Life）

#### 微互動原則
**不要到處都加動畫**，而是**聚焦於高影響力時刻**：

✅ **值得動畫的時刻**：
```javascript
// 1. 狀態轉換（按鈕點擊、表單提交）
// 2. 內容出現（首次載入、滾動揭示）
// 3. 回饋機制（成功、錯誤、等待）
// 4. 導航變化（頁面切換、選單展開）
```

❌ **不要動畫的時刻**：
```javascript
// 1. 滑鼠在靜態元素上懸停（過度使用）
// 2. 持續的無意義動畫（分散注意力）
// 3. 過長的過渡（>500ms，除非刻意營造）
```

#### CSS 動畫範本
```css
/* 基礎緩動函數 */
:root {
  --ease-out-expo: cubic-bezier(0.19, 1, 0.22, 1);
  --ease-in-out-back: cubic-bezier(0.68, -0.55, 0.265, 1.55);
  --ease-spring: cubic-bezier(0.175, 0.885, 0.32, 1.275);
}

/* 滑入效果 */
@keyframes slide-in-up {
  from {
    opacity: 0;
    transform: translateY(30px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.fade-in-element {
  animation: slide-in-up 0.6s var(--ease-out-expo) forwards;
}

/* 分段延遲（用於列表項目） */
.stagger-item:nth-child(1) { animation-delay: 0ms; }
.stagger-item:nth-child(2) { animation-delay: 100ms; }
.stagger-item:nth-child(3) { animation-delay: 200ms; }
```

### 3. 空間與佈局（Spatial Composition）

#### 打破傳統網格
**避免預測性佈局**：

❌ **陳舊的對稱網格**：
```css
.container {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 20px;
}
```

✅ **不對稱的有趣佈局**：
```css
.dynamic-grid {
  display: grid;
  grid-template-columns: 2fr 1fr 1.5fr;
  grid-template-rows: auto 1fr auto;
  gap: clamp(1rem, 3vw, 3rem);
}

/* 打破網格的元素 */
.featured-item {
  grid-column: 1 / -1;
  grid-row: 1 / 3;
  z-index: 2;
  transform: rotate(-2deg);
}
```

#### 流動間距系統
```css
:root {
  /* 使用 clamp() 創建流動間距 */
  --space-xs: clamp(0.5rem, 1vw, 0.75rem);
  --space-sm: clamp(1rem, 2vw, 1.5rem);
  --space-md: clamp(2rem, 4vw, 3rem);
  --space-lg: clamp(3rem, 6vw, 5rem);
  --space-xl: clamp(5rem, 10vw, 8rem);
}
```

### 4. 響應式與無障礙（Responsive & Accessible）

#### 行動優先但不妥協設計
```css
/* 基礎：行動裝置 */
.hero {
  padding: var(--space-md);
  font-size: clamp(2rem, 8vw, 4rem);
}

/* 中型裝置：增強互動 */
@media (min-width: 768px) {
  .hero {
    display: grid;
    grid-template-columns: 1fr 1fr;
    align-items: center;
  }
}

/* 大型裝置：完整體驗 */
@media (min-width: 1200px) {
  .hero {
    min-height: 100vh;
    position: relative;
  }

  .hero::before {
    /* 桌面專屬的背景效果 */
    content: '';
    position: absolute;
    /* ... */
  }
}
```

#### 無障礙性檢查清單
- [ ] 所有互動元素可用鍵盤操作
- [ ] focus 狀態清晰可見
- [ ] 色彩對比度符合 WCAG AA（至少 4.5:1）
- [ ] 圖片有 alt 文字
- [ ] 動畫可透過 `prefers-reduced-motion` 停用

```css
@media (prefers-reduced-motion: reduce) {
  * {
    animation-duration: 0.01ms !important;
    animation-iteration-count: 1 !important;
    transition-duration: 0.01ms !important;
  }
}
```

## 反模式警示（Anti-Patterns to Avoid）

### ❌ 通用 AI 美學的標誌
```css
/* 1. 過度使用的漸層 */
background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);

/* 2. 無處不在的圓角 */
border-radius: 15px;

/* 3. 陳腔濫調的動畫 */
.card:hover {
  transform: translateY(-10px);
  box-shadow: 0 20px 40px rgba(0,0,0,0.2);
}

/* 4. 過度的玻璃效果 */
backdrop-filter: blur(10px);
background: rgba(255, 255, 255, 0.1);
```

### ✅ 替代方案
```css
/* 1. 定制的漸層或純色 + 紋理 */
background:
  url('noise.png'),
  linear-gradient(to bottom, var(--primary), var(--primary-dark));

/* 2. 策略性使用圓角 */
border-radius: 0; /* 大部分元素 */
border-radius: 2px; /* 微妙的軟化 */
border-radius: 50%; /* 僅用於頭像或明確的圓形 */

/* 3. 有意義的懸停效果 */
.card:hover::after {
  content: '';
  position: absolute;
  inset: 0;
  background: var(--accent);
  mix-blend-mode: multiply;
  opacity: 0.1;
}

/* 4. 節制使用玻璃效果 */
/* 僅用於浮動面板或模態框，不要全站使用 */
```

## 實作工作流程

### 步驟 1：視覺研究（5-10分鐘）
```
1. 查看 3-5 個同類型的優秀設計參考
2. 識別共同模式但**刻意偏離**
3. 選擇 2-3 個獨特的視覺元素作為設計錨點
```

### 步驟 2：建立設計系統
```css
/* design-tokens.css */
:root {
  /* 色彩 */
  --color-primary: /* 主色 */;
  --color-accent: /* 強調色 */;

  /* 字體 */
  --font-display: /* 展示字體 */;
  --font-body: /* 內文字體 */;

  /* 間距 */
  --space-unit: 8px;
  --space-xs: calc(var(--space-unit) * 1);
  --space-sm: calc(var(--space-unit) * 2);
  /* ... */

  /* 動畫 */
  --duration-fast: 200ms;
  --duration-base: 400ms;
  --duration-slow: 600ms;

  --ease-default: var(--ease-out-expo);
}
```

### 步驟 3：原型核心互動
先實作**最具標誌性的互動**，確保它是完美的：
```javascript
// 範例：獨特的滾動效果
const observerOptions = {
  threshold: 0.1,
  rootMargin: '-10% 0px'
};

const observer = new IntersectionObserver((entries) => {
  entries.forEach(entry => {
    if (entry.isIntersecting) {
      entry.target.classList.add('is-visible');
    }
  });
}, observerOptions);

document.querySelectorAll('.animate-on-scroll').forEach(el => {
  observer.observe(el);
});
```

### 步驟 4：迭代優化
- 在真實裝置上測試
- 檢查效能（Lighthouse 分數 >90）
- 驗證無障礙性
- 收集回饋並精煉

## 專案特定指南（WPF 專案）

此專案是 WPF 應用程式，但包含 HTML/JS 的 Web View 同步功能：

### WebView 設計考量
```html
<!-- 針對嵌入式 WebView 優化 -->
<style>
  :root {
    /* 使用與 WPF 主題一致的色彩 */
    --wpf-primary: #2196F3;
    --wpf-accent: #FF9800;

    /* 確保在不同 DPI 下的可讀性 */
    font-size: 16px;
  }

  /* 避免與 WPF 控制項衝突的 z-index */
  .overlay {
    z-index: 100; /* 不要超過 1000 */
  }
</style>
```

### SignalR 即時更新的視覺回饋
```javascript
// 當資料更新時提供視覺提示
function highlightUpdatedField(fieldId) {
  const element = document.getElementById(fieldId);
  element.classList.add('flash-update');

  setTimeout(() => {
    element.classList.remove('flash-update');
  }, 600);
}
```

```css
.flash-update {
  animation: flash 0.6s var(--ease-out-expo);
}

@keyframes flash {
  0%, 100% { background-color: transparent; }
  50% { background-color: var(--accent); }
}
```

## 檢查清單

完成設計後驗證：

### 視覺卓越
- [ ] 使用非預設字體組合
- [ ] 色彩調色板是定制的（非漸層模板）
- [ ] 陰影系統有層次感
- [ ] 至少有一個「簽名」視覺元素

### 互動與動畫
- [ ] 動畫僅用於高影響力時刻
- [ ] 緩動函數不是預設的 ease-in-out
- [ ] 支援 prefers-reduced-motion

### 佈局與空間
- [ ] 不是完全對稱的網格
- [ ] 使用流動間距（clamp）
- [ ] 至少有一個打破常規的佈局元素

### 技術品質
- [ ] Lighthouse Performance > 90
- [ ] 色彩對比度 WCAG AA
- [ ] 鍵盤可操作性
- [ ] 行動裝置體驗完整

---

**版本**：2.0 (Claude Code Official)
**最後更新**：2026-01-19
**核心理念**：「意圖性勝過強度，獨特性勝過完美」
