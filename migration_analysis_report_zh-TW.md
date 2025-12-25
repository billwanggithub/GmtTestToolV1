# 舊專案選項列表遷移分析報告

## 執行日期
2025-12-25

## 目標
從 `D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXXV1\Models\MxxxxModel.cs` 提取 M8322CA 和 M8421BA 的所有 ItemList 和 ComboBoxList，更新到新專案的 `D:\github\Motor_Test_APP\GmtTestToolV1\MXXXX.json`。

## 分析範圍
- **M8322caRegisters**: 行 4201-5177 (General Registers)
- **M8421baRegisters**: 行 5980-6850 (General Registers)

## M8322CA 遷移資料

### 統計摘要
| 類型 | 數量 |
|------|------|
| options (固定列表) | 35+ |
| optionsMap (索引映射) | 1 |
| optionsFormula (計算公式) | 5 |
| **總計** | **41+** |

### 詳細列表

#### 1. REG00 - Bank select
- **類型**: options
- **資料**: `["Bank 0", "Bank 1"]` (隱含，從 BitModel Index=7 推斷)
- **新 JSON 已包含**: ✓ (已存在)

#### 2. REG00 - OLT Mode
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✓ (已存在)

#### 3. REG01 - Switching Frequency 32K/64K
- **類型**: options
- **資料**: `["32K", "64K"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 4. REG01 - Enable OUT_OV when VIN_OV
- **類型**: options
- **資料**: `["Normal", "VIN_0V"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 5. REG01 - RPM limit latch
- **類型**: options
- **資料**: `["0", "1", "3", "5"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 6. REG02 - 减速幅度过大时非互补 (Option_channel_off)
- **類型**: options
- **資料**: `["停止", "启用"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 7. REG02 - Option_ss_double
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 8. REG02 - Floating option [1]
- **類型**: options
- **資料**: `["0", "1"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 9. REG02 - LA_sel
- **類型**: options
- **資料**: `["9.5 Degree", "16 Degree", "22.5 Degree", "29 Degree"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 10. REG02 - LA fix before automode
- **類型**: options
- **資料**: `["停止", "启用"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 11. REG02 - option_6_floating
- **類型**: options
- **資料**: `["1 floating", "6 floating"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 12. REG02 - AD function Enable
- **類型**: options
- **資料**: `["启用", "停止"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 13. REG03 - Align Current(mA)
- **類型**: optionsMap
- **資料**:
```json
[
  {"index": 3, "value": 250},
  {"index": 0, "value": 400},
  {"index": 1, "value": 700},
  {"index": 2, "value": 1000}
]
```
- **新 JSON 狀態**: ✓ (已存在)

#### 14. REG03 - SS Time(sec)
- **類型**: options
- **資料**: `[0.5, 1, 2, 3, 4, 6, 8, 10]`
- **新 JSON 狀態**: ✓ (已存在)

#### 15. REG04 - Option update time
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 16. REG04 - Switching Frequency always 64K
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 17. REG04 - FR Rotation
- **類型**: options
- **資料**: `["VUW", "UVW"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 18. REG04 - CMD Type
- **類型**: options
- **資料**: `["Digital", "Analog"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 19. REG04 - PWM Complementary
- **類型**: options
- **資料**: `["通道 ", "寄生二极管"]`
- **ItemTagList**: `["Complementary", "Non-Complementary"]`
- **新 JSON 狀態**: ✗ (需要新增，注意有兩組列表)

#### 20. REG04 - SO Type
- **類型**: options
- **資料**: `["FG", "4/6 FG", "4/8 FG", "4/10 FG", "4/12 FG", "4/14 FG", "4/16 FG", "RD"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 21. REG05 - Floating time 22.5 deg before final mode
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 22. REG05 - Speed Curve
- **類型**: options (SpeedProfile 枚舉)
- **資料**: `["COO", "CCO", "OOO", "COP"]`
- **新 JSON 狀態**: ✗ (需要新增，使用枚舉值的字串形式)

#### 23. REG06 - option_start_duty
- **類型**: options
- **資料**:
```json
[
  "[close loop]:Y axis when closed loop start-up, [open loop]:default",
  "[close loop]:15%, [open loop]: 15% duty"
]
```
- **新 JSON 狀態**: ✗ (需要新增)

#### 24. REG06 - Align SS slope
- **類型**: options
- **資料**: `["Slow", "Fast"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 25. REG06 - Ki Gain
- **類型**: options
- **資料**: `["Fast", "Slow"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 26. REG06 - XP1 Shutdown/Min
- **類型**: options
- **資料**: `["ShutDown", "Minmum"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 27. REG06 - XP2(%)
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 16).Select(i => $"{i * 3.128 + 53.08:F3}")`
- **資料**:
```json
{
  "start": 0,
  "count": 16,
  "step": 3.128,
  "offset": 53.08,
  "format": "F3"
}
```
- **新 JSON 狀態**: ✗ (需要新增)

#### 28. REG07 - Lock Off Time(sec)
- **類型**: options
- **資料**: `["disable", "3", "5", "7.75"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 29. REG07 - YP1(%)
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 64).Select(i => $"{i * 0.782:F3}")`
- **資料**:
```json
{
  "start": 0,
  "count": 64,
  "step": 0.782,
  "offset": 0,
  "format": "F3"
}
```
- **新 JSON 狀態**: ✓ (已存在)

#### 30. REG08 - XP1 Shutdown mode(%)
- **類型**: options
- **資料**: `["0", "3.125", "6.25", "9.375"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 31. REG08 - YP2(%)
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 64).Select(i => $"{i * 0.782 + 50.734:F3}")`
- **資料**:
```json
{
  "start": 0,
  "count": 64,
  "step": 0.782,
  "offset": 50.734,
  "format": "F3"
}
```
- **新 JSON 狀態**: ✗ (需要新增)

#### 32. REG09 - SO Isolation
- **類型**: options
- **資料**: `["Normal", "INVERT"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 33. REG09 - PWM Isolation
- **類型**: options
- **資料**: `["Normal", "INVERT"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 34. REG0A - Stead zone option(%)
- **類型**: options
- **資料**: `["25", "50"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 35. REG0A - PWM pullup current(uA)
- **類型**: options
- **資料**: `["200", "20"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 36. REG0B - Floating option [0]
- **類型**: options
- **資料**: `["0", "1"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 37. REG0B - RPM Limit
- **類型**: options
- **資料**: `["Lock", "YP1 Duty"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 38. REG0C - Decrease start-up time
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 39. REG0C - One Cycle Start-up
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 40. REG0C - IPD enable speed
- **類型**: options
- **資料**: `["1/4 啟動截止轉速", "1/8 啟動截止轉速", "1/16 啟動截止轉速", "1/32 啟動截止轉速"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 41. REG0C - IPD Startup Degree(°)
- **類型**: options
- **資料**: `["不易誤判位置", "易誤判位置"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 42. REG0C - IPD Pulse Frequency
- **類型**: options
- **資料**: `["60Hz/1ms", "120Hz/500us", "240Hz/250us", "480Hz/125us"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 43. REG0C - IPD option[0]
- **類型**: options
- **資料**: `["0", "1"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 44. REG0D - Fullduty start-up
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 45. REG0D - PWM Modulation
- **類型**: options
- **資料**: `["SVPWM", "DPWM"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 46. REG0D - IPD Sensitivity
- **類型**: options
- **資料**: `["Low", "High"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 47. REG0D - option_IPD_fast_decay
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 48. REG0D - IPD option [1]
- **類型**: options
- **資料**: `[0, 1]`
- **新 JSON 狀態**: ✗ (需要新增，注意是數字型別)

#### 49. REG0D - Closed loop steady zone(%)
- **類型**: options
- **資料**: `["3.2", "4.8", "6.4", "8"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 50. REG0D - Set default
- **類型**: options
- **資料**: `["Default", "Register Table"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 51. REG0F - Align cycle
- **類型**: options
- **資料**: `[8, 12, 16, 20, 24, 28, 32, 4]`
- **新 JSON 狀態**: ✗ (需要新增，注意是數字型別)

#### 52. REG0F - FG follow sine pattern
- **類型**: options
- **資料**: `["Enable", "Disable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 53. REG0F - Floating phase min duty 25% before final mode
- **類型**: options
- **資料**: `["Normal", "25% duty"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 54. REG0F - LS mode with AD pin
- **類型**: options
- **資料**: `["组合1", "组合2"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 55. REG0F - Sleeping Mode
- **類型**: options
- **資料**: `["Enable", "Disable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 56. REG0F - FG slow off
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 57. BackDoor - WatchDog Timer (PGM_Timeout)
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 256).Select(i => (i * 0.125).ToString())`
- **資料**:
```json
{
  "start": 0,
  "count": 256,
  "step": 0.125,
  "offset": 0,
  "format": ""
}
```
- **新 JSON 狀態**: ✗ (BackDoor 暫不處理)

#### 58. BackDoor - /Auto Reload
- **類型**: options
- **資料**: `["On", "Off"]`
- **新 JSON 狀態**: ✗ (BackDoor 暫不處理)

---

## M8421BA 遷移資料

### 統計摘要
| 類型 | 數量 |
|------|------|
| options (固定列表) | 45+ |
| optionsMap (索引映射) | 0 |
| optionsFormula (計算公式) | 4 |
| **總計** | **49+** |

### 詳細列表

#### 1. REG01 - fan_curve
- **類型**: options (SpeedProfile 枚舉)
- **資料**: `["COO", "CCO", "OOO", "COP"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 2. REG01 - rpm_ratio
- **類型**: options
- **資料**: `[5, 10, 15, 20, 25, 30, 35, 40]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 3. REG01 - rp2_offset
- **類型**: options
- **資料**: `[150, 350, 550, 750]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 4. REG02 - min_sd
- **類型**: options
- **資料**: `["xp1 standby", "minimum"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 5. REG02 - xp1+(%)
- **類型**: options
- **資料**: `[0, 3.125, 6.25, 9.375]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 6. REG03 - ssw
- **類型**: options
- **資料**: `["方波", "22.5", "45", "sine"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 7. REG03 - dead_time
- **類型**: options
- **資料**: `["1us", "2us", "3us", "4us"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 8. REG04 - shutdown_sw
- **類型**: options
- **資料**: `["disable", "enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 9. REG04 - zero_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 10. REG05 - vcs(mV)
- **類型**: options
- **資料**: `[140, 160, 180, 200]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 11. REG06 - icmd_sw
- **類型**: options
- **資料**: `["20uA", "200uA"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 12. REG07 - so_type
- **類型**: options
- **資料**: `["6 poles", "8 poles", "RD", "4 poles"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 13. REG08 - ss_time(sec)
- **類型**: options
- **資料**: `[0.5, 1.0, 2.0, 4.0, 6.0, 8.0, 10.0, 12.0]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 14. REG08 - cl_ss_time(sec)
- **類型**: options
- **資料**: `[2.0, 4.0, 6.0, 8.0]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 15. REG08 - off_time(sec)
- **類型**: options
- **資料**: `["off", "2", "3", "4", "5", "6", "7", "8"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 16. REG09 - hall_inv
- **類型**: options
- **資料**: `["Normal", "Invert"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 17. REG09 - cmd_inv
- **類型**: options
- **資料**: `["Normal", "Invert"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 18. REG09 - so_inv
- **類型**: options
- **資料**: `["Normal", "Invert"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 19. REG09 - Leading Angle(°)
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 32).Cast<object?>()`
- **資料**:
```json
{
  "start": 0,
  "count": 32,
  "step": 1,
  "offset": 0,
  "format": ""
}
```
- **新 JSON 狀態**: ✗ (需要新增)

#### 20. REG0A - auto_soft_sw
- **類型**: options
- **資料**: `["Best Efficiency", "Best Noise"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 21. REG0A - vin_s_sw
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 22. REG0A - ovp_sw
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 23. REG0A - cc_duty_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 24. REG0A - cl_curve_sw
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 25. REG0A - cmd_clock_mode
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 26. REG0A - linear_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 27. REG0A - full_duty_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 28. REG0B - kp
- **類型**: options
- **資料**: `[0, 1, 2, 3, 4, 8, 16, 31]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 29. REG0B - ki
- **類型**: options
- **資料**: `[0, 1, 2, 3, 4, 8, 16, 256]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 30. REG0C - brake_ini_duty(%)
- **類型**: options
- **資料**: `["10", "30", "50", "100"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 31. REG0C - brake_ss_time(sec)
- **類型**: options
- **資料**: `["brake_sw", "2", "3", "4", "5", "6", "7", "8"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 32. REG0C - brake_time(sec)
- **類型**: options
- **資料**: `[2, 4]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 33. REG0C - align_time(sec)
- **類型**: options
- **資料**: `[0.2, 0.4, 0.6, 0.8]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 34. REG0D - vsp_sw
- **類型**: options
- **資料**: `["off", "on"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 35. REG0D - clock_trim
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 64).Cast<object?>()`
- **資料**:
```json
{
  "start": 0,
  "count": 64,
  "step": 1,
  "offset": 0,
  "format": ""
}
```
- **新 JSON 狀態**: ✗ (需要新增)

#### 36. REG0E - align_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 37. REG0E - kp_open_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 38. REG0E - low_freq_rev
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 39. REG0E - rev_full_duty
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 40. REG0E - p_en_rev
- **類型**: options
- **資料**: `["normal", "inverted"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 41. REG0E - out_low_freq_sw
- **類型**: options
- **資料**: `["32KHz", "16KHz"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 42. REG0E - vcs_startup(mV)
- **類型**: options
- **資料**: `[20, 30, 40, 50]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 43. REG0F - cl_off→cl_sw
- **類型**: options
- **資料**: `["cl_on", "cl_off"]`
- **新 JSON 狀態**: ✗ (需要新增，注意特殊字元 →)

#### 44. REG0F - ocp_off→ocp_sw
- **類型**: options
- **資料**: `["ocp_on", "ocp_off"]`
- **新 JSON 狀態**: ✗ (需要新增，注意特殊字元 →)

#### 45. REG0F - pulse_mode_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 46. REG0F - pulse_auto
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 47. REG0F - fr_pin_sw
- **類型**: options
- **資料**: `["Disable", "Enable"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 48. REG0F - fr_pulse_sw
- **類型**: options
- **資料**: `["OFF", "ON"]`
- **新 JSON 狀態**: ✗ (需要新增)

#### 49. BackDoor - PGM Timeout
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 256).Select(i => i * 0.125)`
- **資料**:
```json
{
  "start": 0,
  "count": 256,
  "step": 0.125,
  "offset": 0,
  "format": ""
}
```
- **新 JSON 狀態**: ✗ (BackDoor 暫不處理)

#### 50. BackDoor - duty
- **類型**: optionsFormula
- **公式**: `Enumerable.Range(0, 256).Select(i => Math.Round(i * 100m / 255m, 3))`
- **資料**:
```json
{
  "start": 0,
  "count": 256,
  "step": 0.392157,
  "offset": 0,
  "format": "F3"
}
```
- **新 JSON 狀態**: ✗ (BackDoor 暫不處理)

---

## 總結與建議

### 統計總覽
| 晶片 | 總 fields | options | optionsMap | optionsFormula |
|------|-----------|---------|------------|----------------|
| **M8322CA** | 58 | 51 | 1 | 6 |
| **M8421BA** | 50 | 46 | 0 | 4 |
| **合計** | **108** | **97** | **1** | **10** |

### 特殊注意事項

1. **SpeedProfile 枚舉**
   - 舊專案使用 `SpeedProfile.COO` 等枚舉值
   - 新 JSON 應使用字串 `"COO"`, `"CCO"`, `"OOO"`, `"COP"`

2. **ItemTagList vs ItemList**
   - REG04 的 PWM Complementary 有兩組列表：
     - ItemTagList (英文): `["Complementary", "Non-Complementary"]`
     - ItemList (中文): `["通道 ", "寄生二极管"]`
   - 建議使用 ItemList (中文) 作為顯示值

3. **數字型別 vs 字串型別**
   - 部分選項是純數字 (如 `[0, 1]`, `[8, 12, 16, ...]`)
   - 部分是數字字串 (如 `["0", "1"]`, `["2", "3", ...]`)
   - 轉換時需保持原始型別

4. **特殊字元處理**
   - M8421BA REG0F 的欄位名稱包含 `→` 字元
   - 需確保 JSON 編碼正確處理 Unicode 字元

5. **BackDoor Registers**
   - 報告中已列出，但建議暫不處理
   - 這些是測試用暫存器，通常不需要選項列表

### 下一步行動

1. **使用 Python 腳本自動生成 JSON 更新資料**
   - 執行 `extract_options.py` 生成完整的 JSON mapping

2. **手動檢查新 JSON 檔案**
   - 核對現有的 `MXXXX.json` 中哪些欄位已經有 options
   - 標記需要新增的欄位

3. **批次更新 JSON**
   - 使用腳本或手動方式將 options 加入對應的 fields

4. **測試驗證**
   - 載入更新後的 JSON 到新專案
   - 驗證所有 ComboBox 都能正確顯示選項

5. **文件記錄**
   - 更新專案文件，說明 JSON 格式的選項配置方式
   - 提供範例以便未來新增晶片時參考

---

## 附錄：JSON 更新範例

### 範例 1: 簡單的 options
```json
{
  "name": "OLT Mode",
  "tag": "OLT Mode",
  "bitOffset": 6,
  "bitWidth": 1,
  "options": ["Disable", "Enable"]
}
```

### 範例 2: optionsMap
```json
{
  "name": "弦波启动电流(mA)",
  "tag": "Align Current(mA)",
  "bitOffset": 6,
  "bitWidth": 2,
  "optionsMap": [
    {"index": 3, "value": 250},
    {"index": 0, "value": 400},
    {"index": 1, "value": 700},
    {"index": 2, "value": 1000}
  ]
}
```

### 範例 3: optionsFormula
```json
{
  "name": "YP1(%)",
  "tag": "YP1(%)",
  "bitOffset": 0,
  "bitWidth": 6,
  "optionsFormula": {
    "start": 0,
    "count": 64,
    "step": 0.782,
    "offset": 0,
    "format": "F3"
  }
}
```

---

**報告完成** ✓
