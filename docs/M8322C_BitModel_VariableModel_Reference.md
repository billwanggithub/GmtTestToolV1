# M8322C (M8322CA) BitModel & VariableModel 完整參考文件

> **文件版本：** v1.3
> **建立日期：** 2026-01-06
> **最後更新：** 2026-01-14
> **適用晶片：** M8322CA (M8322C 系列)
> **資料來源：** ViewModels/M8322caViewModel.cs

---

## 一、M8322C 特有的屬性 (移除 M8322 前綴)

### 1.1 Kp 相關位元 (閉迴路控制)

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 |
|---------|-----------|---------|---------|
| `Field0407` | 0x04 | [7] | Update time option |
| `Field0A07` | 0x0A | [7] | Steady zone option |
| `Kp` | - | 計算值 | 組合位元 (0-3) |

**Kp 組合計算：**
```csharp
Kp = (Field0407.Field.NumericValue == 1 ? 2 : 0) | (Field0A07.Field.NumericValue == 1 ? 1 : 0);
```

---

### 1.2 REG02 特有控制位元

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 |
|---------|-----------|---------|---------|
| `Field0207` | 0x02 | [7] | 減速幅度過大時通道關閉 (Option_channel_off) |
| `Field0206` | 0x02 | [6] | 軟啟動時間加倍選項 (Option_ss_double) |
| `Field0205` | 0x02 | [5] | Floating option [1] (MSB) |
| `Field0201` | 0x02 | [1] | 六段開窗模式 (Six Floating) |

---

### 1.3 浮動角度控制位元組合

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 |
|---------|-----------|---------|---------|
| `Field0205` | 0x02 | [5] | Floating option [1] (MSB) |
| `Field0B01` | 0x0B | [1] | Floating option [0] (LSB) |
| `FloatingPhase` | - | 計算值 | 浮動相位組合值 (0-3) |

---

### 1.4 IPD 檢測電流控制位元

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 |
|---------|-----------|---------|---------|
| `Field0D03` | 0x0D | [3] | IPD option [1] (MSB) |
| `Field0C00` | 0x0C | [0] | IPD option [0] (LSB) |
| `IpdDetectionCurrent` | - | 計算值 | IPD 檢測電流組合值 (0-3) |

---

### 1.5 速度曲線參數 (移除 M8322 前綴)

| 變數 | 一般模式 | OOO 模式 | 說明 |
|:---:|:---:|:---:|:---|
| `Rpm1Setting` | RP1 Calculated | XP3 Calculated | RP1 對應轉速 |
| `Xp1Setting` | XP1 % | XP1 % | 曲線點 1 % |
| `RunStartPoint`| Start Point | Start Point | 起轉點 % |

---

## 二、重要更新紀錄 (2026-01-14)

1.  **命名簡化**：所有合成屬性與計算屬性移除了 `M8322` 前綴 (例如 `M8322Kp` -> `Kp`)。
2.  **ViewModel 遷移**：核心邏輯現在集中於 `M8322caViewModel.cs`。
3.  **位元引用**：在程式碼中優先使用 `FieldXXXX` (如 `Field0407`) 進行定位，以提升可讀性與維護性。

---
*文件結束*
