# M8322C (M8322CA) BitModel & VariableModel 完整參考文件

> **文件版本：** v1.2
> **建立日期：** 2026-01-06
> **最後更新：** 2026-01-07
> **適用晶片：** M8322CA (M8322C 系列)
> **資料來源：** MxxxxViewModel.M8322.cs, M8322caModel.cs

---

## 📑 目錄

- [一、M8322C 特有的 BitModel 屬性](#一m8322c-特有的-bitmodel-屬性)
  - [1.1 Kp 相關位元（閉迴路控制）](#11-kp-相關位元閉迴路控制)
  - [1.2 REG02 特有控制位元](#12-reg02-特有控制位元)
  - [1.3 輸出與控制位元](#13-輸出與控制位元)
  - [1.4 浮動角度控制位元組合](#14-浮動角度控制位元組合)
  - [1.5 IPD 檢測電流控制位元](#15-ipd-檢測電流控制位元)
  - [1.6 啟動控制位元](#16-啟動控制位元)
  - [1.7 測試模式位元](#17-測試模式位元)
- [二、M8322C 特有的 VariableModel 屬性](#二m8322c-特有的-variablemodel-屬性)
- [三、M8322C 速度曲線與通用參數 (Speed Curve & Common Variables)](#三m8322c-速度曲線與通用參數-speed-curve--common-variables)
  - [3.1 速度曲線 VariableModel](#31-速度曲線-variablemodel)
  - [3.2 M8322C OOO 模式特殊公式](#32-m8322c-ooo-模式特殊公式)
  - [3.3 速度曲線相關 BitModel](#33-速度曲線相關-bitmodel)
  - [3.4 其他通用 VariableModel](#34-其他通用-variablemodel)
- [四、M8322C 特有的 PWM 頻率配置](#四m8322c-特有的-pwm-頻率配置)
- [五、M8322C 專屬的暫存器配置差異](#五m8322c-專屬的暫存器配置差異)
- [六、M8322C 條件邏輯專屬處理](#六m8322c-條件邏輯專屬處理)
- [七、M8322C 特有的 Bank 配置](#七m8322c-特有的-bank-配置)
- [八、M8322C 測試功能專屬處理](#八m8322c-測試功能專屬處理)
- [九、程式碼識別 M8322C 的條件判斷](#九程式碼識別-m8322c-的條件判斷)
- [十、與 M8322BA/BB 的主要差異總結](#十與-m8322babb-的主要差異總結)
- [十一、重要注意事項](#十一重要注意事項)
- [附錄：快速查詢表](#附錄快速查詢表)
  - [A.0 完整欄位對照表（按暫存器地址排序）](#a0-m8322c-完整欄位對照表按暫存器地址排序)
  - [A.1 M8322C 特有 BitModel 快速查詢](#a1-m8322c-特有-bitmodel-快速查詢)
  - [A.2 M8322C 特有 VariableModel 快速查詢](#a2-m8322c-特有-variablemodel-快速查詢)
  - [A.3 M8322C 速度曲線參數快速查詢](#a3-m8322c-速度曲線參數快速查詢)
  - [A.4 M8322C 組合位元計算快速查詢](#a4-m8322c-組合位元計算快速查詢)
  - [A.5 M8322C 與 BA/BB 暫存器差異快速對照](#a5-m8322c-與-babb-暫存器差異快速對照)

---

## 一、M8322C 特有的 BitModel 屬性

### 1.1 Kp 相關位元（閉迴路控制）

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M8322UpdateTimeOption` | 0x04 | [7] | Option update time（降低穩態區占空比變化速度） | ✅ 是 |
| `M8322SteadyZoneOption` | 0x0A | [7] | Steady zone option（穩態區範圍 25%/50%） | ✅ 是 |

**重要說明：**
- **M8322BA/BB** 的 `M8322UpdateTimeOption` 位於 **REG00[6]**
- **M8322C** 將此位元移至 **REG04[7]**，REG00[6] 改為 OLT Mode
- `M8322SteadyZoneOption` 位置相同，但與 UpdateTimeOption 的組合邏輯不同

**Kp 組合計算（M8322BB/BC）：**
```csharp
M8322Kp = (M8322UpdateTimeOption.BinValue ? 1 : 0) << 1
        | (M8322SteadyZoneOption.BinValue ? 1 : 0);
// 結果: 0 (預設), 1, 2, 3 (四種 Kp 組合)
```

---

### 1.2 REG02 特有控制位元

M8322C 的 **REG02 完全重新定義**，新增 7 個控制位元：

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M8322OptionChannelOff` | 0x02 | [7] | 減速幅度過大時非互補（Option_channel_off） | ✅ 是 |
| `M8322OptionSsDouble` | 0x02 | [6] | 軟啟動時間加倍選項（Option_ss_double） | ✅ 是 |
| `FloatingOptionBit1` | 0x02 | [5] | Floating option [1]（與 0x0B[1] 組合控制浮動角度） | ✅ 是 |
| `M8322LaFixBeforeAutoMode` | 0x02 | [2] | 六開窗下進相角設定（LA fix before automode） | ✅ 是 |
| `M8322SixFloatingDutyBit` | 0x02 | [1] | 運轉開窗模式（1 floating / 6 floating） | ✅ 是 |
| `M8322AdFunctionBit` | 0x02 | [0] | 外部 AD pin 功能啟用/停止 | ✅ 是 |

**REG02 完整欄位結構（M8322C）：**
```
[7]: Option_channel_off    - 減速幅度過大時非互補
[6]: Option_ss_double      - 軟啟動加倍
[5]: Floating option [1]   - 浮動角度高位
[4:3]: LA_sel              - 進相角選擇（VariableModel）
[2]: LA fix before auto    - 六開窗下進相角設定
[1]: option_6_floating     - 1 floating / 6 floating
[0]: AD function Enable    - 外部 AD pin 功能
```

**程式碼範例：**
```csharp
// M8322caModel.cs 中的綁定
OptionChannelOffBit = (BitModel?)RegisterCollection?.Get(0x02, 7);
M8322OptionSsDouble = (BitModel?)RegisterCollection?.Get(0x02, 6);
FloatingOptionBit1 = (BitModel?)RegisterCollection?.Get(0x02, 5);
```

---

### 1.3 輸出與控制位元

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M8322StartDutyBit` | 0x06 | [7] | option_start_duty（閉迴路啟動占空比選項） | ✅ 是 |
| `M8322FgMaskBit` | 0x0F | [4] | FG follow sine pattern（FG 跟隨正弦模式） | ✅ 是 |
| `M8322LsModeBit` | 0x0F | [2] | AD pin 功能指派（LS mode with AD pin，組合1/組合2） | ✅ 是 |

**註解：**
- `M8322StartDutyBit`: 控制閉迴路啟動時的初始占空比計算方式
- `M8322FgMaskBit`: FG 輸出是否跟隨正弦波形（影響 FG 脈衝寬度）
- `M8322LsModeBit`: 與 `M8322AdFunctionBit` 搭配使用，決定 AD pin 功能

---

### 1.4 浮動角度控制位元組合

M8322C 使用 **2-bit 組合** 控制浮動角度（BA/BB 僅用單一位元）：

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M83220X0205Bit` | 0x02 | [5] | Floating option [1]（浮動角度高位） | ✅ 是 |
| `M83220X0B01Bit` | 0x0B | [1] | Floating option [0]（浮動角度低位） | ✅ 是 |
| `M8322FloatingPhase` | - | 計算值 | 浮動相位組合值（0-3） | ✅ 是 |

**計算邏輯：**
```csharp
M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)
                   | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);
// 結果: 0, 1, 2, 3 (四種浮動角度選項)
```

**程式碼實作（MxxxxViewModel.M8322.cs:812-818）：**
```csharp
M83220X0205Bit = (BitModel?)RegisterCollection?.Get(0x02, 5);
M83220X0B01Bit = (BitModel?)RegisterCollection?.Get(0x0B, 1);
if (M83220X0205Bit != null && M83220X0B01Bit != null)
{
    M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)
                       | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);
}
```

**反向操作（設定 FloatingPhase 時更新位元）：**
```csharp
partial void OnM8322FloatingPhaseChanged(int value)
{
    if (M83220X0205Bit != null)
        M83220X0205Bit.BinValue = (value & 0x02) == 0x02;
    if (M83220X0B01Bit != null)
        M83220X0B01Bit.BinValue = (value & 0x01) == 0x01;
}
```

---

### 1.5 IPD 檢測電流控制位元

M8322C 使用 **2-bit 組合** 控制 IPD 檢測電流（BA/BB 使用 IPD CL Level）：

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M83220X0D03Bit` | 0x0D | [3] | IPD option [1]（IPD 檢測電流高位） | ✅ 是 |
| `M83220X0C00Bit` | 0x0C | [0] | IPD option [0]（IPD 檢測電流低位） | ✅ 是 |
| `M8322IpdDetectionCurrent` | - | 計算值 | IPD 檢測電流組合值（0-3） | ✅ 是 |

**計算邏輯：**
```csharp
M8322IpdDetectionCurrent = (M83220X0D03Bit.BinValue == true ? 0x02 : 0x00)
                         | (M83220X0C00Bit.BinValue == true ? 0x01 : 0x00);
// 結果: 0, 1, 2, 3 (四種 IPD 檢測電流選項)
```

**程式碼實作（MxxxxViewModel.M8322.cs:819-826）：**
```csharp
M83220X0D03Bit = (BitModel?)RegisterCollection?.Get(0x0D, 3);
M83220X0C00Bit = (BitModel?)RegisterCollection?.Get(0x0C, 0);
if (M83220X0D03Bit != null && M83220X0C00Bit != null)
{
    M8322IpdDetectionCurrent = (M83220X0D03Bit.BinValue == true ? 0x02 : 0x00)
                             | (M83220X0C00Bit.BinValue == true ? 0x01 : 0x00);
}
```

**反向操作（設定 IpdDetectionCurrent 時更新位元）：**
```csharp
partial void OnM8322IpdDetectionCurrentChanged(int value)
{
    if (M83220X0D03Bit != null)
        M83220X0D03Bit.BinValue = (value & 0x02) == 0x02;
    if (M83220X0C00Bit != null)
        M83220X0C00Bit.BinValue = (value & 0x01) == 0x01;
}
```

**對比 BA/BB 版本：**
- **M8322BA/BB**: 使用 `M8322IpdClLevelValue`（組合 REG0D[3] + REG0F[2]）
- **M8322C**: 使用 `M8322IpdDetectionCurrent`（組合 REG0D[3] + REG0C[0]）
- M8322C 初始化時設定 `M8322IpdClLevelValue = -1`（停用）

---

### 1.6 啟動控制位元

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `DecreaseStartUpTime` | 0x0C | [7] | 減少啟動時間（Decrease start-up time） | ✅ 是 |

**與 BA/BB 的差異：**
- **M8322C**: REG0C[7] = `DecreaseStartUpTime`（減少啟動時間）
- **M8322BA/BB**: REG0C[7] = `OneCycleStartUpDutyChangeTime`（單周期啟動占空比變化時間）

**程式碼實作（MxxxxViewModel.M8322.cs:2120-2131）：**
```csharp
if (StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    // M8322C 特有初始化
    DecreaseStartUpTime = (BitModel?)RegisterCollection?.Get(0x0C, 7);
    OneCycleStartUpDutyChangeTime = null; // 不使用
}
else
{
    // BA/BB 初始化
    OneCycleStartUpDutyChangeTime = (BitModel?)RegisterCollection?.Get(0x0C, 7);
    DecreaseStartUpTime = null; // 不使用
}
```

---

### 1.7 測試模式位元

| 屬性名稱 | 暫存器地址 | 位元位置 | 用途說明 | M8322C 特有 |
|---------|-----------|---------|---------|-----------|
| `M8322IpdTestModeBit` | 0x82 | [4] | IPD 測試模式啟用（後門暫存器） | ✅ 是 |

**用途說明：**
- 位於 **後門暫存器 0x82**（需 BackDoor Mode）
- 啟用此位元可進入 IPD 測試模式
- 測試完畢後 **務必關閉**，否則影響正常運作

**程式碼實作（MxxxxViewModel.M8322.cs:804）：**
```csharp
M8322IpdTestModeBit = (BitModel?)RegisterCollection?.Get(0x82, 4);
```

**使用警告：**
```csharp
// ⚠️ 啟用測試模式會改變晶片行為
M8322IpdTestModeBit.BinValue = true;  // 啟動測試
// ... 執行測試 ...
M8322IpdTestModeBit.BinValue = false; // 測試完畢，務必關閉
```

---

## 二、M8322C 特有的 VariableModel 屬性

| 屬性名稱 | 暫存器地址 | 位元範圍 | Mask | 用途說明 | M8322C 特有 |
|---------|-----------|---------|------|---------|-----------|
| `M8322LaSettingIndex` | 0x02 | [4:3] | 0x03 | LA_sel（進相角選擇：9.5°/16°/22.5°/29°） | ✅ 是 |

**進相角選項（四段可調）：**
```csharp
// M8322LaSettingIndex 可能的值
0 = 9.5°  (預設)
1 = 16°
2 = 22.5°
3 = 29°
```

**程式碼實作（MxxxxViewModel.M8322.cs:792）：**
```csharp
M8322LaSettingIndex = (VariableModel?)RegisterCollection?.Get(0x02, 3);
```

**與 BA/BB 的差異：**
- **M8322BA/BB**: 無此可調進相角功能，或使用不同的控制方式
- **M8322C**: 提供 4 段可調進相角選項，精確控制馬達啟動角度

---

## 三、M8322C 速度曲線與通用參數 (Speed Curve & Common Variables)

### 3.1 速度曲線 VariableModel

| 屬性名稱 | 暫存器 | 位元範圍 | 用途說明 | M8322C 特有 |
|---------|--------|---------|---------|-----------|
| `Xp1Var` | 0x05 | [6:2] | Input duty point 1 (XP1) | 否 |
| `Xp2Var` | 0x06 | [3:0] | Input duty point 2 (XP2) | 否 |
| `Yp1Var` | 0x07 | [5:0] | Output duty point 1 (YP1) | 否 |
| `Yp2Var` | 0x08 | [5:0] | Output duty point 2 (YP2) | 否 |
| `Rp1Var` | 0x09 | [5:0] | RP1 (Max Speed) / **XP3 in OOO** | ✅ (OOO模式) |
| `Rp2Var` | 0x0A | [5:0] | RP2 (Max Speed) / **YP3 in OOO** | ✅ (OOO模式) |
| `Xp1ModeVar`| 0x08 | [7:6] | XP1 Shutdown/Min mode setting | 否 |

### 3.2 M8322C OOO 模式特殊公式

在 **OOO (Open-Open-Open)** 模式下，M8322C 對速度曲線變數有特殊定義（請見 `UpdateM8322XpYpStuff` 方法）：

1. **RP1 變更為 XP3**:
   - 名稱顯示為 `XP3(%)`
   - 公式反轉: `100 - (step * 0.782)` (一般模式為 `step * 0.782`)
2. **RP2 變更為 YP3**:
   - 名稱顯示為 `YP3(%)`
   - 作為第三段輸出點使用
3. **XP2 公式變更**:
   - 公式: `75 - (step * 3.128)`
4. **YP2 公式變更**:
   - 公式: `75 - (step * 0.782)`

### 3.3 速度曲線相關 BitModel

| 屬性名稱 | 暫存器 | 位元 | 用途說明 |
|---------|--------|-----|---------|
| `FancurveMinModeBit` | 0x06 | [4] | 0=Shutdown Mode, 1=Min Mode |
| `OptionOCLoopBit` | 0x05 | [7] | Option for open loop to closed loop |
| `OptionCOLoopBit` | 0x0A | [7] | Option for closed loop to open loop |
| `OptionRpmLimitBit` | 0x0B | [0] | RPM Limit Enable |

### 3.4 其他通用 VariableModel

| 屬性名稱 | 暫存器 | 位元 | 用途說明 |
|---------|--------|-----|---------|
| `M8322LockOffTimeVar` | 0x07 | [6] | Lock Off Time setting (Bit 6 only) |
| `M8322FgRatioVar` | 0x0B | [2] | FG Ratio setting (Bit 2 only) |
| `FanCurveModeVar` | 0x05 | [1:0]| Speed Profile Mode (COO/CCO/OOO/COP) |
| `OptionRpmLimitLatchVar`| 0x01| [4] | RPM Limit Latch setting |
| `SoTypeVar` | 0x04 | [0] | SO Type / Pole Pairs setting |

---

## 四、M8322C 特有的 PWM 頻率配置

| 屬性名稱 | 類型 | 選項清單 | M8322C 特有 |
|---------|------|---------|-----------|
| `M8322PwmFrequencyList` | List<ComboBoxDataModel> | 0: "all 32K"<br>1: "all 64k"<br>2: "32K whole/64K" | ✅ 是 |

**M8322C 選項清單（MxxxxViewModel.M8322.cs:794-799）：**
```csharp
M8322PwmFrequencyList = new()
{
    new(0, "all 32K"),         // 所有模式 32kHz
    new(1, "all 64k"),         // 所有模式 64kHz
    new(2, "32K whole/64K"),   // 整圈模式 32kHz，其他 64kHz
};
```

**對比 BA/BB 版本（MxxxxViewModel.M8322.cs:841-846）：**
```csharp
// M8322BA/BB 選項清單（順序與描述不同）
M8322PwmFrequencyList = new()
{
    new(0, "32kHz(floating)/64kHz"),     // 浮動模式 32kHz，其他 64kHz
    new(1, "All 32kHz"),                 // 所有模式 32kHz
    new(2, "32kHz(whole pattern)/64kHz"), // 整圈模式 32kHz，其他 64kHz
};
```

**重要差異：**
- **索引 0**: M8322C 為 "all 32K"，BA/BB 為 "32kHz(floating)/64kHz"
- **索引 1**: M8322C 為 "all 64k"，BA/BB 為 "All 32kHz"
- **索引 2**: 兩者相似，但描述略有不同

**使用注意：**
- 載入 BA/BB 配置檔案到 M8322C 時，PWM 頻率設定可能錯誤
- 建議針對不同晶片版本分別儲存配置檔案

---

## 五、M8322C 專屬的暫存器配置差異

### 5.1 REG00 差異

| 位元 | M8322C (CA) | M8322BA/BB |
|-----|------------|------------|
| [6] | **OLT Mode** | Update Time Option |
| [7] | Bank Select（相同） | Bank Select（相同） |

**影響：**
- M8322C 的 OLT Mode 控制位置改變
- Update Time Option 移至 REG04[7]

---

### 5.2 REG02 完全重新定義（M8322C 特有）

**M8322C REG02 完整欄位：**
```
Bit [7]: Option_channel_off    - 減速幅度過大時非互補
Bit [6]: Option_ss_double      - 軟啟動加倍
Bit [5]: Floating option [1]   - 浮動角度高位
Bit [4:3]: LA_sel              - 進相角選擇（9.5°/16°/22.5°/29°）
Bit [2]: LA fix before auto    - 六開窗下進相角設定
Bit [1]: option_6_floating     - 1 floating / 6 floating
Bit [0]: AD function Enable    - 外部 AD pin 功能
```

**M8322BA/BB REG02：**
- 用於 Customer Code 或其他用途
- 無上述 7 個控制位元

**警告：**
- **不可混用配置檔案**：REG02 在兩版本間完全不相容
- 載入錯誤版本的配置會導致功能異常

---

### 5.3 REG04[7] 新增（M8322C）

| 位元 | M8322C (CA) | M8322BA/BB |
|-----|------------|------------|
| [7] | **Update Time Option** | 無 |
| [6] | PWM Frequency Bit（相同） | PWM Frequency Bit（相同） |

**說明：**
- M8322C 將 Update Time Option 從 REG00[6] 移至 REG04[7]
- BA/BB 版本的 REG04[7] 未定義或用於其他用途

---

### 5.4 REG0C[0] 重新定義（M8322C）

| 位元 | M8322C (CA) | M8322BA/BB |
|-----|------------|------------|
| [0] | **IPD option[0]** (與 0x0D[3] 組合) | IPD Mode（單一位元） |
| [7] | Decrease start-up time | One Cycle StartUp Duty Change Time |

**說明：**
- M8322C 使用 2-bit 組合控制 IPD 檢測電流（REG0C[0] + REG0D[3]）
- BA/BB 使用單一位元控制 IPD Mode

---

### 5.5 REG0D[3] 新增用途（M8322C）

| 位元 | M8322C (CA) | M8322BA/BB |
|-----|------------|------------|
| [3] | **IPD option[1]** (與 0x0C[0] 組合) | IPD CL Level Bit0（與 0x0F[2] 組合） |

**說明：**
- M8322C: IPD option[1]，控制 IPD 檢測電流
- BA/BB: IPD CL Level Bit0，控制 IPD 閉迴路電流等級

---

### 5.6 REG0F 新增控制位元（M8322C）

| 位元 | M8322C (CA) | M8322BA/BB |
|-----|------------|------------|
| [4] | **FG follow sine pattern** | 無 |
| [2] | **LS mode with AD pin** | IPD CL Level Bit1 |

**說明：**
- M8322C 新增 FG 正弦模式控制與 AD pin 功能指派
- BA/BB 的 REG0F[2] 用於 IPD CL Level Bit1

---

## 六、M8322C 條件邏輯專屬處理

### 6.1 速度曲線 OOO 模式特殊處理

**M8322C 特有邏輯（MxxxxViewModel.M8322.cs:1184-1211）：**
```csharp
if (FanCurveMode == SpeedProfile.OOO
    && SelectedChip != null
    && SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    // RP1 變更為 XP3，公式反轉
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(100 - (rp1Count - 1 - i) * 0.782):F3}";
    Rp1Var.Name = "XP3(%)";  // 名稱改變
    Rp1Var.ItemList = rp1List.ToList();

    // RP2 變更為 YP3
    Rp2Var.Name = "YP3(%)";
    Rp2Label = "YP3";

    // YP1 計算公式改變
    for (int i = 0; i < yp1Count; i++)
        yp1List[i] = $"{(i * 0.782):F3}";
    Yp1Var.ItemList = yp1List.ToList();

    // YP2 計算公式改變
    for (int i = 0; i < yp2Count; i++)
        yp2List[i] = $"{(75 - (yp2Count - 1 - i) * 0.782):F3}";
    Yp2Var.ItemList = yp2List.ToList();

    // XP2 計算公式改變
    for (int i = 0; i < xp2Count; i++)
        xp2List[i] = $"{(75 - (xp2Count - 1 - i) * 3.128):F3}";
    Xp2Var.ItemList = xp2List.ToList();
}
```

**BA/BB 版本（無此特殊處理）：**
```csharp
else
{
    // RP1 維持原公式
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(i * 0.782):F3}";
    Rp1Var.Name = "RP1(%)";  // 名稱不變

    // RP2 維持原名稱
    Rp2Var.Name = "RP2(%)";
    Rp2Label = "RP2";

    // ... 其他參數計算不同
}
```

**差異說明：**
- **M8322C OOO 模式**: RP1→XP3, RP2→YP3，公式全部反轉（由上往下遞減）
- **BA/BB OOO 模式**: 維持 RP1/RP2 名稱與原公式（由下往上遞增）

---

### 6.2 浮動角度控制邏輯差異

**M8322C 版本（MxxxxViewModel.M8322.cs:807-827）：**
```csharp
if (StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    // M8322C: 使用 FloatingPhase 組合控制（0x02[5] + 0x0B[1]）
    M83220X0205Bit = (BitModel?)RegisterCollection?.Get(0x02, 5);
    M83220X0B01Bit = (BitModel?)RegisterCollection?.Get(0x0B, 1);
    if (M83220X0205Bit != null && M83220X0B01Bit != null)
    {
        M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)
                           | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);
    }

    // 停用 BA/BB 的單一位元控制
    OutputFloatingDegree = null;
    IpdModeBit = null;
}
```

**BA/BB 版本（MxxxxViewModel.M8322.cs:866-867）：**
```csharp
else
{
    // BA/BB: 使用 OutputFloatingDegree 單一位元
    OutputFloatingDegree = (BitModel?)RegisterCollection?.Get(0x0B, 1);
    IpdModeBit = (BitModel?)RegisterCollection?.Get(0x0C, 0);

    // 停用 M8322C 的組合控制
    M83220X0205Bit = null;
    M83220X0B01Bit = null;
    M8322FloatingPhase = -1;
}
```

**差異總結：**
- **M8322C**: 2-bit 組合，4 種浮動角度選項
- **BA/BB**: 單一 bit，2 種浮動角度選項

---

### 6.3 IPD CL Level 值控制

**M8322C 版本（MxxxxViewModel.M8322.cs:828）：**
```csharp
if (StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    M8322IpdClLevelValue = -1; // M8322C 不使用此值（改用 IpdDetectionCurrent）
}
```

**BA/BB 版本（MxxxxViewModel.M8322.cs:864）：**
```csharp
else
{
    M8322IpdClLevelValue = 0;  // BA/BB 使用此值
}
```

**差異說明：**
- **M8322C**: 使用 `M8322IpdDetectionCurrent`（組合 REG0D[3] + REG0C[0]）
- **BA/BB**: 使用 `M8322IpdClLevelValue`（組合 REG0D[3] + REG0F[2]）
- 設定為 -1 表示該變數停用，避免誤用

---

### 6.4 初始化順序差異

**M8322C 初始化流程（M8322caModel.cs）：**
```csharp
public M8322caModel(MxxxxViewModel? parent) : base(parent)
{
    ChipProperty = new("m8322ca");

    // 1. 載入暫存器定義
    InitializeRegisterDefinitions();

    // 2. 初始化欄位標籤
    InitFieldTags();

    // 3. 初始化暫存器綁定
    InitRegisterBinding();

    // 4. 初始化變數綁定（VariableModel）
    InitializeVariableBindings();

    // 5. 初始化位元綁定（BitModel）
    InitializeBitBindings();

    // 6. 同步到父級 ViewModel
    SyncToParentViewModel();

    // 7. 初始化欄位變更處理
    base.InitialFieldBinding(base.OnFieldPropertyChanged);
}
```

**重要順序要求：**
- **必須先執行 `InitializeBitBindings()`**，才能計算組合值（如 `M8322FloatingPhase`、`M8322IpdDetectionCurrent`）
- 如果順序錯誤，組合位元的計算會失敗（NullReferenceException）

---

## 七、M8322C 特有的 Bank 配置

| 屬性 | 值 | 說明 | M8322C 特有 |
|-----|---|------|-----------|
| `BankCount` | 2 | M8322CA 支援雙 Bank OTP 燒錄 | ✅ 是 |
| `M8322BurnBit` | 0x00[7] | Bank select（與 BA/BB 相同） | ❌ 否 |
| `BankStatusVar` | 0x8E[5:4] | Bank 狀態變數（與 BA/BB 相同） | ❌ 否 |
| `BankSelectionVar` | 0x8E[1:0] | Bank 選擇變數（與 BA/BB 相同） | ❌ 否 |

**Bank 配置（M8322caModel.cs:52-53）：**
```csharp
[ObservableProperty]
public new int bankCount = 2;  // M8322CA 支援雙 Bank
```

**Bank 操作範例：**
```csharp
// 讀取 Bank 狀態
byte bankStatus = (byte)((BankStatusVar?.Value ?? 0) & 0x03);
// 0: 未燒錄, 1: Bank0 已燒錄, 2: Bank1 已燒錄, 3: 兩個 Bank 皆已燒錄

// 選擇 Bank
BankSelectionVar.Value = 0;  // 選擇 Bank 0
BankSelectionVar.Value = 1;  // 選擇 Bank 1
```

**燒錄注意事項：**
- M8322C 支援雙 Bank，燒錄前需驗證目標 Bank 狀態
- Bank 索引有效範圍：0-1
- 燒錄後需讀取 `BankStatusVar` 確認燒錄成功

---

## 八、M8322C 測試功能專屬處理

### 8.1 IPD 測試模式控制

**啟用 IPD 測試模式：**
```csharp
if (StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    // M8322C 使用 IPD Test Mode bit (0x82[4])
    // 啟用測試模式
    M8322IpdTestModeBit.BinValue = true;

    // ... 執行 IPD 測試 ...

    // 測試完畢，務必關閉
    M8322IpdTestModeBit.BinValue = false;
}
```

**測試流程：**
1. 確認進入 BackDoor Mode（才能存取 0x82 暫存器）
2. 設定 `M8322IpdTestModeBit.BinValue = true`
3. 執行 IPD 檢測測試
4. 讀取測試結果
5. **重要：設定 `M8322IpdTestModeBit.BinValue = false` 恢復正常模式**

**警告：**
- ⚠️ 測試模式會改變晶片運作行為
- ⚠️ 測試完畢後 **務必關閉**，否則影響正常運作
- ⚠️ 需在 BackDoor Mode 下才能存取此位元

---

## 九、程式碼識別 M8322C 的條件判斷

### 9.1 標準判斷式

**在程式碼中，使用以下條件判斷來識別 M8322C：**
```csharp
StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase)
```

**注意：**
- 此條件會同時匹配 `m8322ca`、`m8322cb`、`m8322cc` 等所有 M8322C 系列晶片
- 大小寫不敏感（使用 `OrdinalIgnoreCase`）

### 9.2 常見使用範例

**範例 1：初始化特定屬性**
```csharp
if (StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    M8322IpdTestModeBit = (BitModel?)RegisterCollection?.Get(0x82, 4);
}
else
{
    M8322IpdTestModeBit = null;
}
```

**範例 2：計算速度曲線**
```csharp
if (FanCurveMode == SpeedProfile.OOO
    && SelectedChip != null
    && SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
{
    // M8322C OOO 模式特殊處理
    Rp1Var.Name = "XP3(%)";
}
```

**範例 3：速度曲線圖表更新**
```csharp
if (!string.IsNullOrEmpty(StaticProperty.SelectedChip)
    && StaticProperty.SelectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase)
    && FanCurveMode == SpeedProfile.OOO)
{
    // M8322C OOO 模式圖表特殊繪製
    dataX2 = new[] { dataX1.Last(), rp1Value, 100 };
    dataY2 = new[] { dataY1.Last(), rp2Value, 100 };
}
```

---

## 十、與 M8322BA/BB 的主要差異總結

| 差異項目 | M8322C (CA) | M8322BA/BB |
|---------|------------|------------|
| **REG00[6]** | OLT Mode | Update Time Option |
| **REG02** | 完全重新定義（7 個新欄位） | Customer Code 或其他用途 |
| **REG04[7]** | Update Time Option | 無 |
| **進相角控制** | 4 段可調（9.5°/16°/22.5°/29°） | 固定或不同控制方式 |
| **浮動角度控制** | 2-bit 組合（0x02[5] + 0x0B[1]） | 單一 bit（0x0B[1]） |
| **IPD 檢測電流** | 2-bit 組合（0x0D[3] + 0x0C[0]） | IPD CL Level（0x0D[3] + 0x0F[2]） |
| **啟動時間控制** | Decrease start-up time（0x0C[7]） | One Cycle StartUp Duty Change Time |
| **IPD 測試模式** | 後門暫存器 0x82[4] | 無此位元 |
| **PWM 頻率選項順序** | all 32K / all 64K / 32K whole/64K | 32kHz(floating)/64kHz / All 32kHz / 32kHz(whole pattern)/64kHz |
| **OOO 模式 RP1** | 變更為 XP3（公式反轉） | 維持 RP1 名稱與公式 |
| **REG0C[0]** | IPD option[0] | IPD Mode |
| **REG0F[2]** | LS mode with AD pin | IPD CL Level Bit1 |
| **REG0F[4]** | FG follow sine pattern | 無 |
| **Bank 數量** | 2 (雙 Bank) | 2 (雙 Bank)（相同） |

---

## 十一、重要注意事項

### 11.1 位元綁定順序

**必須遵守的初始化順序：**
```csharp
// 1. 先執行 InitializeBitBindings()
InitializeBitBindings();

// 2. 再計算組合值
if (M83220X0205Bit != null && M83220X0B01Bit != null)
{
    M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)
                       | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);
}
```

**錯誤範例（會導致 NullReferenceException）：**
```csharp
// ❌ 錯誤：先計算組合值，但位元尚未綁定
M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)  // NullReferenceException!
                   | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);

// 之後才執行綁定（太晚了）
InitializeBitBindings();
```

---

### 11.2 UI 更新觸發

**當 M8322C 的 REG02 任何位元變更時，可能需要觸發速度曲線更新：**
```csharp
// 位元變更後觸發 UI 更新
if (UpdateSpeedCurveDlg != null)
{
    ItemToTriggerUpdateSpeedCurve = "M8322OptionSsDouble";
    await UpdateSpeedCurveDlg.Invoke();
}
```

**需要觸發更新的情況：**
- `M8322OptionSsDouble` 變更（影響軟啟動時間）
- `M8322SixFloatingDutyBit` 變更（影響開窗模式）
- `FloatingOptionBit1` 變更（影響浮動角度，進而影響速度曲線）

---

### 11.3 燒錄驗證

**M8322C 的雙 Bank 配置需要特別注意：**
```csharp
// 燒錄前檢查 Bank 狀態
byte bankStatus = (byte)((BankStatusVar?.Value ?? 0) & 0x03);
if ((bankStatus & (1 << targetBankIndex)) != 0)
{
    // Bank 已燒錄，顯示警告
    LogHelper.Warning($"Bank {targetBankIndex} 已燒錄");
}

// 燒錄後驗證 Bank 狀態
bankStatus = (byte)((BankStatusVar?.Value ?? 0) & 0x03);
if ((bankStatus & (1 << targetBankIndex)) == 0)
{
    LogHelper.Error($"Bank {targetBankIndex} 燒錄失敗");
}
```

**Bank 索引範圍驗證：**
```csharp
// 確保 Bank 索引在有效範圍內
if (bankIndex < 0 || bankIndex > 1)
{
    throw new ArgumentOutOfRangeException(nameof(bankIndex), "Bank 索引必須為 0 或 1");
}
```

---

### 11.4 測試模式警告

**IPD 測試模式使用注意事項：**
```csharp
// ⚠️ 啟用測試模式前的檢查
if (!IsBackDoorMode)
{
    LogHelper.Error("IPD 測試模式需要 BackDoor Mode");
    return;
}

// 啟用測試模式
M8322IpdTestModeBit.BinValue = true;
LogHelper.Warning("已進入 IPD 測試模式，晶片行為已改變");

try
{
    // 執行測試
    await ExecuteIpdTest();
}
finally
{
    // 務必在 finally 區塊中關閉測試模式
    M8322IpdTestModeBit.BinValue = false;
    LogHelper.Information("已退出 IPD 測試模式");
}
```

---

### 11.5 暫存器衝突

**REG02 在 M8322C 中完全重新定義，載入錯誤版本的配置會導致功能錯誤：**
```csharp
// ❌ 錯誤：載入 BA/BB 配置檔案到 M8322C 晶片
if (StaticProperty.SelectedChip.Contains("m8322c") && configFile.ChipType.Contains("m8322b"))
{
    LogHelper.Error("配置檔案與晶片型號不匹配，REG02 定義不相容");
    MessageBoxHelper.ShowError("配置檔案錯誤", "此配置檔案用於 M8322BA/BB，無法用於 M8322C");
    return;
}

// ✅ 正確：驗證配置檔案與晶片型號匹配
if (!ValidateChipConfigCompatibility(StaticProperty.SelectedChip, configFile.ChipType))
{
    return;
}
```

**配置檔案版本驗證建議：**
```csharp
public bool ValidateChipConfigCompatibility(string chipType, string configChipType)
{
    // M8322C 只接受 M8322C 配置
    if (chipType.Contains("m8322c", StringComparison.OrdinalIgnoreCase))
    {
        return configChipType.Contains("m8322c", StringComparison.OrdinalIgnoreCase);
    }

    // M8322BA/BB 只接受 M8322BA/BB 配置
    if (chipType.Contains("m8322b", StringComparison.OrdinalIgnoreCase))
    {
        return configChipType.Contains("m8322b", StringComparison.OrdinalIgnoreCase);
    }

    return false;
}
```

---

### 11.6 速度曲線公式差異

**M8322C OOO 模式的公式與 BA/BB 完全不同：**
```csharp
// M8322C OOO 模式：公式反轉（由上往下遞減）
rp1List[i] = $"{(100 - (rp1Count - 1 - i) * 0.782):F3}";  // XP3
yp2List[i] = $"{(75 - (yp2Count - 1 - i) * 0.782):F3}";   // YP2
xp2List[i] = $"{(75 - (xp2Count - 1 - i) * 3.128):F3}";   // XP2

// M8322BA/BB OOO 模式：標準公式（由下往上遞增）
rp1List[i] = $"{(i * 0.782):F3}";   // RP1
yp2List[i] = $"{(100 - (yp2Count - 1 - i) * 0.782):F3}";  // YP2
xp2List[i] = $"{(100 - (xp2Count - 1 - i) * 3.128):F3}";  // XP2
```

**影響：**
- UI 顯示的數值範圍不同
- 速度曲線圖表繪製邏輯不同
- 參數設定時的驗證規則不同（如 XP2 必須介於 XP1 與 XP3 之間）

---

### 11.7 檔案格式版本控制

**建議在配置檔案中加入版本標識：**
```json
{
    "ChipType": "m8322ca",
    "FileVersion": "1.0",
    "ConfigCompatibility": "m8322c_only",
    "Registers": {
        "0x02": {
            "Value": 0x00,
            "Note": "M8322C 特有定義，不可用於 BA/BB"
        }
    }
}
```

**載入時驗證：**
```csharp
if (configFile.ConfigCompatibility != null
    && !configFile.ConfigCompatibility.Contains(currentChipFamily))
{
    LogHelper.Error($"配置檔案不相容：{configFile.ConfigCompatibility} vs {currentChipFamily}");
    return false;
}
```

---

## 附錄：快速查詢表

### A.0 M8322C 完整欄位對照表（按暫存器地址排序）

此表格列出所有 M8322C 特有欄位，包含 BitModel（bit width = 1）和 VariableModel（bit width > 1）。

| Register Address | Bit Offset | Field Bit Width | Field Name | Model Type | 用途說明 |
|------------------|-----------|-----------------|------------|------------|---------|
| 0x00 | 6 | 1 | OLT Mode | BitModel | 過載鎖定模式 |
| 0x01 | 4 | 2 | Option Rpm Limit Latch | VariableModel | RPM Limit Latch 設定 |
| 0x02 | 0 | 1 | AD function Enable | BitModel | 外部 AD pin 功能啟用/停止 |
| 0x02 | 1 | 1 | option_6_floating | BitModel | 運轉開窗模式（1 floating / 6 floating） |
| 0x02 | 2 | 1 | LA fix before auto | BitModel | 六開窗下進相角設定 |
| 0x02 | 3 | 2 | LA_sel | VariableModel | 進相角選擇（9.5°/16°/22.5°/29°） |
| 0x02 | 5 | 1 | Floating option [1] | BitModel | 浮動角度高位（與 0x0B[1] 組合） |
| 0x02 | 6 | 1 | Option_ss_double | BitModel | 軟啟動時間加倍選項 |
| 0x02 | 7 | 1 | Option_channel_off | BitModel | 減速幅度過大時非互補 |
| 0x04 | 0 | 1 | SoType | VariableModel | SO Type / Pole Pairs 設定 |
| 0x04 | 4 | 1 | CMD Type | BitModel | 指令類型 (Digital/Analog) |
| 0x04 | 7 | 1 | Update Time Option | BitModel | 降低穩態區占空比變化速度 |
| 0x05 | 0 | 2 | FanCurveMode | VariableModel | 速度曲線模式 (COO/CCO/OOO/COP) |
| 0x05 | 2 | 5 | XP1 | VariableModel | 輸入占空比點 1 (XP1) |
| 0x05 | 7 | 1 | Option OC Loop | BitModel | Open Loop to Closed Loop 選項 |
| 0x06 | 0 | 4 | XP2 | VariableModel | 輸入占空比點 2 (XP2) |
| 0x06 | 4 | 1 | Fancurve Min Mode | BitModel | 0=Shutdown, 1=Min Mode |
| 0x06 | 7 | 1 | option_start_duty | BitModel | 閉迴路啟動占空比選項 |
| 0x07 | 0 | 6 | YP1 | VariableModel | 輸出占空比點 1 (YP1) |
| 0x07 | 6 | 1 | Lock Off Time | VariableModel | Lock Off Time 設定 (Bit 6) |
| 0x08 | 0 | 6 | YP2 | VariableModel | 輸出占空比點 2 (YP2) |
| 0x08 | 6 | 2 | XP1 Mode | VariableModel | XP1 Shutdown/Min mode 設定 |
| 0x09 | 0 | 6 | RP1 | VariableModel | Max Speed / **XP3 (OOO)** |
| 0x0A | 0 | 6 | RP2 | VariableModel | Max Speed / **YP3 (OOO)** |
| 0x0A | 7 | 1 | Steady zone option | BitModel | 穩態區範圍（25%/50%） |
| 0x0A | 7 | 1 | Option CO Loop | BitModel | Closed Loop to Open Loop 選項 (同 bit) |
| 0x0B | 0 | 1 | Option Rpm Limit | BitModel | RPM Limit Enable |
| 0x0B | 1 | 1 | Floating option [0] | BitModel | 浮動角度低位（與 0x02[5] 組合） |
| 0x0B | 2 | 1 | FG Ratio | VariableModel | FG Ratio 設定 (Bit 2) |
| 0x0C | 0 | 1 | IPD option[0] | BitModel | IPD 檢測電流低位（與 0x0D[3] 組合） |
| 0x0C | 7 | 1 | Decrease start-up time | BitModel | 減少啟動時間 |
| 0x0D | 3 | 1 | IPD option[1] | BitModel | IPD 檢測電流高位（與 0x0C[0] 組合） |
| 0x0F | 2 | 1 | LS mode with AD pin | BitModel | AD pin 功能指派（組合1/組合2） |
| 0x0F | 4 | 1 | FG follow sine pattern | BitModel | FG 跟隨正弦模式 |
| 0x82 | 4 | 1 | IPD Test Mode | BitModel | IPD 測試模式啟用（後門暫存器） |

**欄位說明：**
- **Register Address**: 暫存器地址（十六進位）
- **Bit Offset**: 欄位起始位元偏移（LSB = 0）
- **Field Bit Width**: 欄位位元寬度（BitModel = 1, VariableModel ≥ 2）
- **Field Name**: 欄位名稱（與 datasheet 一致）
- **Model Type**: 程式碼中的模型類型（BitModel 或 VariableModel）

**組合欄位說明：**
- **Floating Phase**（浮動角度）: 由 REG02[5] 和 REG0B[1] 組合計算
  - 計算公式: `(REG02[5] << 1) | REG0B[1]`
  - 結果範圍: 0-3（四種浮動角度選項）

- **IPD Detection Current**（IPD 檢測電流）: 由 REG0D[3] 和 REG0C[0] 組合計算
  - 計算公式: `(REG0D[3] << 1) | REG0C[0]`
  - 結果範圍: 0-3（四種 IPD 檢測電流選項）

- **Kp**（閉迴路比例增益，M8322BB/BC）: 由 REG04[7] 和 REG0A[7] 組合計算
  - 計算公式: `(REG04[7] << 1) | REG0A[7]`
  - 結果範圍: 0-3（四種 Kp 組合）

---

### A.1 M8322C 特有 BitModel 快速查詢

| 屬性名稱 | 暫存器 | Bit | 用途 |
|---------|--------|-----|------|
| `M8322UpdateTimeOption` | 0x04 | [7] | Option update time |
| `M8322OptionChannelOff` | 0x02 | [7] | 減速幅度過大時非互補 |
| `M8322OptionSsDouble` | 0x02 | [6] | 軟啟動加倍 |
| `FloatingOptionBit1` | 0x02 | [5] | Floating option [1] |
| `M8322LaFixBeforeAutoMode` | 0x02 | [2] | 六開窗下進相角設定 |
| `M8322SixFloatingDutyBit` | 0x02 | [1] | 1 floating / 6 floating |
| `M8322AdFunctionBit` | 0x02 | [0] | AD pin 功能 |
| `M8322StartDutyBit` | 0x06 | [7] | option_start_duty |
| `M8322FgMaskBit` | 0x0F | [4] | FG follow sine pattern |
| `M8322LsModeBit` | 0x0F | [2] | AD pin 功能指派 |
| `M83220X0205Bit` | 0x02 | [5] | 浮動角度高位 |
| `M83220X0B01Bit` | 0x0B | [1] | 浮動角度低位 |
| `M83220X0D03Bit` | 0x0D | [3] | IPD option [1] |
| `M83220X0C00Bit` | 0x0C | [0] | IPD option [0] |
| `DecreaseStartUpTime` | 0x0C | [7] | 減少啟動時間 |
| `M8322IpdTestModeBit` | 0x82 | [4] | IPD 測試模式（後門） |

---

### A.2 M8322C 特有 VariableModel 快速查詢

| 屬性名稱 | 暫存器 | Bits | Mask | 選項 |
|---------|--------|------|------|------|
| `M8322LaSettingIndex` | 0x02 | [4:3] | 0x03 | 0=9.5°, 1=16°, 2=22.5°, 3=29° |

---

### A.3 M8322C 速度曲線參數快速查詢

| 變數 | 一般模式 | M8322C OOO 模式 | 備註 |
|:---:|:---:|:---:|:---|
| **RP1** | RP1 (Max Speed) | **XP3** (Input) | 公式反轉 (100 - x) |
| **RP2** | RP2 (Max Speed) | **YP3** (Output) | 名稱變更 |
| **XP2** | XP2 (Input) | XP2 (Input) | 公式範圍變更 (75 max) |
| **YP2** | YP2 (Output) | YP2 (Output) | 公式範圍變更 (75 max) |

---

### A.4 M8322C 組合位元計算快速查詢

| 組合屬性 | 計算公式 | 範圍 |
|---------|---------|------|
| `M8322FloatingPhase` | `(REG02[5] << 1) \| REG0B[1]` | 0-3 |
| `M8322IpdDetectionCurrent` | `(REG0D[3] << 1) \| REG0C[0]` | 0-3 |
| `M8322Kp` (BB/BC) | `(REG04[7] << 1) \| REG0A[7]` | 0-3 |

---

### A.5 M8322C 與 BA/BB 暫存器差異快速對照

| 暫存器 | Bit | M8322C | M8322BA/BB |
|--------|-----|--------|------------|
| 0x00 | [6] | OLT Mode | Update Time Option |
| 0x02 | [7:0] | 7 個新控制位元 | Customer Code |
| 0x04 | [7] | Update Time Option | 無 |
| 0x0C | [0] | IPD option[0] | IPD Mode |
| 0x0C | [7] | Decrease start-up time | One Cycle Duty Change |
| 0x0D | [3] | IPD option[1] | IPD CL Level Bit0 |
| 0x0F | [2] | LS mode with AD pin | IPD CL Level Bit1 |
| 0x0F | [4] | FG follow sine | 無 |

---

## 文件維護資訊

**建立時間：** 2026-01-06
**版本：** v1.2
**維護者：** Development Team
**資料來源：**
- `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXX\ViewModels\M8322\MxxxxViewModel.M8322.cs`
- `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXXV1\Models\M8322caModel.cs`
- `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXXV1\Models\MxxxxModel.cs`

**更新記錄：**
- 2026-01-07 v1.2: 新增「三、M8322C 速度曲線與通用參數」章節，補完 XP/YP/RP 及其他通用 VariableModel 說明
- 2026-01-06 v1.1: 新增附錄 A.0「完整欄位對照表」，包含 Register Address、Bit Offset、Field Bit Width、Field Name 等欄位
- 2026-01-06 v1.0: 初始版本，完整記錄 M8322C 所有 BitModel 和 VariableModel 屬性

---

**文件結束**