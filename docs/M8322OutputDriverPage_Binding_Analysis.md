# M8322OutputDriverPage.xaml 綁定對象分析文檔

## 文檔資訊
- **XAML 檔案**: `MXXXX/Views/M8322/M8322OutputDriverPage.xaml`
- **主要 ViewModel**: `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs`
- **建立日期**: 2026-01-10
- **分析目的**: 記錄 M8322 輸出驅動頁面所有綁定對象的實作細節、計算方式和動態綁定機制

---

## 目錄
1. [綁定對象總覽](#綁定對象總覽)
2. [綁定屬性詳細說明](#綁定屬性詳細說明)
3. [值轉換器說明](#值轉換器說明)
4. [動態綁定機制](#動態綁定機制)
5. [架構設計特點](#架構設計特點)
6. [程式碼參考位置](#程式碼參考位置)

---

## 綁定對象總覽

M8322OutputDriverPage.xaml 包含 **11 個主要綁定屬性** 和 **2 個值轉換器**：

| # | 綁定屬性名稱 | 資料型別 | XAML 行號 | 用途說明 |
|---|-------------|---------|----------|---------|
| 1 | OutputFloatingDegree | BitModel? | 23 | 浮動相位度設定 |
| 2 | M8322FloatingPhase | int | 29, 37 | 開窗相位選擇（7.5/10/15/22.5度） |
| 3 | OutputModulation | BitModel? | 58 | 調變模式控制 |
| 4 | OutputDirection | BitModel? | 72 | 旋轉方向控制 |
| 5 | M8322PwmFrequencyList | List<ComboBoxDataModel>? | 95 | PWM 驅動頻率選項列表 |
| 6 | M8322PwmFrequencySelectedIndex | uint? | 96 | PWM 頻率選擇索引 |
| 7 | OutputComplementaryBit | BitModel? | 110, 121 | 互補輸出控制 |
| 8 | OutputComplementaryBit.BinValue | bool? | 121 | 互補位元布林值（控制可見性） |
| 9 | M8322OptionChannelOff | BitModel? | 127 | 減速時通道關閉選項 |
| 10 | LeadingAngleBit | BitModel? | 137 | 最大進相角設定 |
| 11 | M8322SixFloatingDutyBit | BitModel? | 147 | 六段開窗占空比模式 |

**使用的值轉換器**:
- `NotNegativeToVisibilityConverter` - 將非負整數轉換為可見性
- `BoolToHiddenConverter` - 將布林值轉換為 Hidden/Visible

---

## 綁定屬性詳細說明

### 1. OutputFloatingDegree
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2182
[ObservableProperty]
private BitModel? outputFloatingDegree;
```

**屬性特性**:
- **型別**: `BitModel?` (可為 null 的寄存器位元模型)
- **XAML 綁定** (行 23):
  ```xaml
  <ContentControl Content="{Binding OutputFloatingDegree}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **初始化邏輯**:
  - **M8322BA/BB/CA**: 設置為 `null` (不支持此功能)
  - **M8322A**: `RegisterCollection?.Get(0x0B, 1)` (寄存器 0x0B 的第 1 位)
- **用途**: 顯示和控制浮動相位度數設定

---

### 2. M8322FloatingPhase
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:384
[ObservableProperty]
private int m8322FloatingPhase = -1;

partial void OnM8322FloatingPhaseChanged(int value)
{
    // 當 FloatingPhase 變更時，更新對應的位元值
    // 行 386-392
}
```

**屬性特性**:
- **型別**: `int` (範圍: -1 或 0-3)
- **XAML 綁定**:
  - 行 29: 可見性控制 `Visibility="{Binding M8322FloatingPhase, Converter={StaticResource NotNegativeToVisibilityConverter}}"`
  - 行 37: 下拉選單選擇 `<ComboBox SelectedIndex="{Binding M8322FloatingPhase}">`
- **ComboBox 選項映射**:
  | Index | 相位值 |
  |-------|--------|
  | 0 | 7.5° |
  | 1 | 10° |
  | 2 | 15° |
  | 3 | 22.5° |
- **複合位元計算**:
  - 由兩個獨立寄存器位元組合而成
  - **M8322CA**: `M83220X0D03Bit` (MSB) + `M83220X0C00Bit` (LSB)
  - **其他型號**: `M83220X0205Bit` (MSB) + `M83220X0B01Bit` (LSB)
  - 計算公式: `FloatingPhase = (MSB << 1) | LSB`
- **動態更新**: 當屬性值變更時，自動回寫到對應的寄存器位元

---

### 3. OutputModulation
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2185
[ObservableProperty]
private BitModel? outputModulation;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定** (行 58):
  ```xaml
  <ContentControl Content="{Binding OutputModulation}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **初始化**: `RegisterCollection?.Get(0x0D, 6)` (寄存器 0x0D 的第 6 位)
- **用途**: 控制 PWM 調變模式
- **配圖**: `Resources/M8322Modulation.png` (行 64)

---

### 4. OutputDirection
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2188
[ObservableProperty]
private BitModel? outputDirection;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定** (行 72):
  ```xaml
  <ContentControl Content="{Binding OutputDirection}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **初始化**: `RegisterCollection?.Get(0x04, 5)` (寄存器 0x04 的第 5 位)
- **用途**: 控制馬達旋轉方向（正轉/反轉）
- **配圖**: `Resources/M8322Direction.png` (行 78)

---

### 5. M8322PwmFrequencyList
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2271
[ObservableProperty]
private List<ComboBoxDataModel>? m8322PwmFrequencyList;
```

**屬性特性**:
- **型別**: `List<ComboBoxDataModel>?`
- **XAML 綁定** (行 95):
  ```xaml
  <ComboBox ItemsSource="{Binding M8322PwmFrequencyList}"
            DisplayMemberPath="Value"
            SelectedValuePath="Index" />
  ```
- **初始化 - M8322CA** (MxxxxViewModel.M8322.cs:794-796):
  ```csharp
  M8322PwmFrequencyList = new List<ComboBoxDataModel>
  {
      new(0, "32kHz(floating)/64kHz"),
      new(1, "All 32kHz"),
      new(2, "32kHz(whole pattern)/64kHz"),
  };
  ```
- **初始化 - M8322A**: 類似但頻率選項不同
- **用途**: 提供 PWM 驅動頻率的下拉選項

---

### 6. M8322PwmFrequencySelectedIndex
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2276
[ObservableProperty]
private uint? m8322PwmFrequencySelectedIndex;

partial void OnM8322PwmFrequencySelectedIndexChanged(uint? value)
{
    // 異步更新方法，使用 SemaphoreSlim 保護並發訪問
    // 行 2278-2323
}
```

**屬性特性**:
- **型別**: `uint?` (可為 null 的無符號整數)
- **XAML 綁定** (行 96):
  ```xaml
  <ComboBox SelectedValue="{Binding M8322PwmFrequencySelectedIndex,
                                    Mode=TwoWay,
                                    UpdateSourceTrigger=PropertyChanged}"
            SelectedValuePath="Index" />
  ```
- **複合位元計算**:
  - 由兩個獨立寄存器位元組成
  - `M83220X0107` (寄存器 0x01 第 7 位) - MSB
  - `M83220X0406` (寄存器 0x04 第 6 位) - LSB
  - 計算公式: `SelectedIndex = (M83220X0107 << 1) | M83220X0406`
- **值映射表**:
  | SelectedIndex | M83220X0107 (MSB) | M83220X0406 (LSB) |
  |--------------|-------------------|-------------------|
  | 0 | 0 | 0 |
  | 1 | 0 | 1 |
  | 2 | 1 | 0 |
  | 3 | 1 | 1 |
- **並發控制**:
  ```csharp
  private readonly SemaphoreSlim m8322PwmFrequencySemaphore = new(1, 1);

  // 在 OnM8322PwmFrequencySelectedIndexChanged 中使用
  await m8322PwmFrequencySemaphore.WaitAsync();
  try { /* 更新寄存器位元 */ }
  finally { m8322PwmFrequencySemaphore.Release(); }
  ```
- **雙向綁定**: 支持 UI → ViewModel 和 ViewModel → UI 的雙向數據流
- **即時更新**: `UpdateSourceTrigger=PropertyChanged` 確保選擇變更時立即觸發

---

### 7. OutputComplementaryBit
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2194
[ObservableProperty]
private BitModel? outputComplementaryBit;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定**:
  - 行 110: 主控制項
    ```xaml
    <ContentControl Content="{Binding OutputComplementaryBit}"
                    ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
    ```
  - 行 121: 控制子項可見性
    ```xaml
    <Viewbox Visibility="{Binding OutputComplementaryBit.BinValue,
                                   Converter={StaticResource BoolToHiddenConverter}}">
    ```
- **初始化**: `RegisterCollection?.Get(0x04, 3)` (寄存器 0x04 的第 3 位)
- **用途**: 控制輸出是否為互補模式
- **配圖**: `Resources/M8322Complementtary.png` (行 117)

---

### 8. OutputComplementaryBit.BinValue
```csharp
// 定義於 Register/BitModel.cs
public bool? BinValue
{
    get => Value == 1;
    set => Value = value == true ? 1u : 0u;
}
```

**屬性特性**:
- **型別**: `bool?` (OutputComplementaryBit 的子屬性)
- **XAML 綁定** (行 121):
  ```xaml
  <Viewbox Visibility="{Binding OutputComplementaryBit.BinValue,
                                 Converter={StaticResource BoolToHiddenConverter}}">
  ```
- **轉換邏輯**:
  - `BinValue = true` → `Visibility.Hidden` (隱藏 M8322OptionChannelOff)
  - `BinValue = false` → `Visibility.Visible` (顯示 M8322OptionChannelOff)
- **用途**: 根據互補模式的啟用狀態，動態顯示/隱藏相關控制項
- **設計原因**: 減速幅度過大時，非互補模式才需要顯示通道關閉選項

---

### 9. M8322OptionChannelOff
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:310
[ObservableProperty]
private BitModel? m8322OptionChannelOff;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定** (行 127):
  ```xaml
  <ContentControl Content="{Binding M8322OptionChannelOff}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **條件可見性** (行 118-130): 只有當 `OutputComplementaryBit.BinValue = false` 時才顯示
- **初始化 - 型號特定**:
  - **M8322BA/BB**: `RegisterCollection?.Get(0x02, 7)` (寄存器 0x02 的第 7 位)
  - **M8322A**: 設置為 `null` (不支持此功能)
- **用途**: 控制減速幅度過大時，是否關閉某些通道
- **註解**: XAML 行 122 標註「减速幅度过大时非互补」

---

### 10. LeadingAngleBit
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:2347
[ObservableProperty]
private BitModel? leadingAngleBit;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定** (行 137):
  ```xaml
  <ContentControl Content="{Binding LeadingAngleBit}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **初始化 - 型號特定** (MxxxxViewModel.M8322.cs:2354, 2358):
  - **M8322BA/BB**: `RegisterCollection?.Get(0x0F, 4)` (寄存器 0x0F 的第 4 位)
  - **其他型號**: `RegisterCollection?.Get(0x0F, 6)` (寄存器 0x0F 的第 6 位)
- **用途**: 設定最大進相角 (Leading Angle)
- **註解**: XAML 行 133 標註「最大进相角(M8322Bx)」，表示此功能主要用於 M8322Bx 系列

---

### 11. M8322SixFloatingDutyBit
```csharp
// 定義位置: MxxxxViewModel.M8322.cs:294
[ObservableProperty]
private BitModel? m8322SixFloatingDutyBit;
```

**屬性特性**:
- **型別**: `BitModel?`
- **XAML 綁定** (行 147):
  ```xaml
  <ContentControl Content="{Binding M8322SixFloatingDutyBit}"
                  ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />
  ```
- **初始化 - 型號特定**:
  - **M8322CA**: `RegisterCollection?.Get(0x02, 1)` (寄存器 0x02 的第 1 位)
  - **M8322A**: 設置為 `null` (不支持此功能)
- **用途**: 控制六段開窗占空比模式 (Six Floating Duty)
- **註解**: XAML 行 143 標註「运转开窗模式」
- **區域限制**: 僅適用於 M8322CA 型號

---

## 值轉換器說明

### NotNegativeToVisibilityConverter

```csharp
// 定義位置: Converters/Converter.cs:478-499
public class NotNegativeToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int val)
        {
            return val >= 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
```

**轉換規則**:
| 輸入值 | 輸出可見性 | 說明 |
|-------|-----------|------|
| int ≥ 0 | Visibility.Visible | 顯示控制項 |
| int < 0 | Visibility.Collapsed | 完全隱藏（不保留空間） |
| null 或其他型別 | Visibility.Collapsed | 預設隱藏 |

**XAML 使用** (M8322OutputDriverPage.xaml:29):
```xaml
<Viewbox Visibility="{Binding M8322FloatingPhase,
                               Converter={StaticResource NotNegativeToVisibilityConverter}}">
```

**應用場景**:
- 當 `M8322FloatingPhase = -1` 時，隱藏開窗相位選擇器（表示晶片型號不支持此功能）
- 當 `M8322FloatingPhase ≥ 0` 時，顯示選擇器並綁定到 ComboBox 的 SelectedIndex

---

### BoolToHiddenConverter

```csharp
// 定義位置: Converters/Converter.cs:86-117
public class BoolToHiddenConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isInvert = false;
        if (parameter is string paramStr)
        {
            bool.TryParse(paramStr, out isInvert);
        }

        if (value is bool boolValue)
        {
            if (isInvert)
                return boolValue ? Visibility.Visible : Visibility.Hidden;
            else
                return boolValue ? Visibility.Hidden : Visibility.Visible;
        }
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
```

**轉換規則** (無參數時):
| 輸入值 (bool?) | 輸出可見性 | 說明 |
|---------------|-----------|------|
| true | Visibility.Hidden | 隱藏但保留空間 |
| false | Visibility.Visible | 顯示控制項 |
| null 或其他型別 | Visibility.Visible | 預設顯示 |

**轉換規則** (參數 = "true" 時，反轉邏輯):
| 輸入值 (bool?) | 輸出可見性 |
|---------------|-----------|
| true | Visibility.Visible |
| false | Visibility.Hidden |

**XAML 使用** (M8322OutputDriverPage.xaml:121):
```xaml
<Viewbox Visibility="{Binding OutputComplementaryBit.BinValue,
                               Converter={StaticResource BoolToHiddenConverter}}">
    <ContentControl Content="{Binding M8322OptionChannelOff}" />
</Viewbox>
```

**應用場景**:
- 當 `OutputComplementaryBit.BinValue = true` (互補模式啟用) 時，隱藏 `M8322OptionChannelOff`
- 當 `OutputComplementaryBit.BinValue = false` (非互補模式) 時，顯示 `M8322OptionChannelOff`
- 使用 `Hidden` 而非 `Collapsed`，保留布局空間避免畫面跳動

**Hidden vs Collapsed 差異**:
- `Visibility.Hidden`: 隱藏控制項但保留其在布局中的空間
- `Visibility.Collapsed`: 完全移除控制項，其他元素會填補空白

---

## 動態綁定機制

### 1. 雙向綁定 (TwoWay Binding)

**M8322PwmFrequencySelectedIndex 實作範例**:

```xaml
<!-- XAML 綁定宣告 -->
<ComboBox SelectedValue="{Binding M8322PwmFrequencySelectedIndex,
                                  Mode=TwoWay,
                                  UpdateSourceTrigger=PropertyChanged}"
          SelectedValuePath="Index" />
```

**資料流向**:
1. **UI → ViewModel**: 使用者在 ComboBox 選擇項目
2. **觸發器**: `UpdateSourceTrigger=PropertyChanged` 立即更新來源
3. **ViewModel 處理**: `OnM8322PwmFrequencySelectedIndexChanged()` 被自動調用
4. **寄存器更新**: 將新值寫入對應的寄存器位元 (0x0107 和 0x0406)
5. **ViewModel → UI**: 如果寄存器值被外部修改，UI 自動同步更新

**程式碼流程**:
```csharp
partial void OnM8322PwmFrequencySelectedIndexChanged(uint? value)
{
    Task.Run(async () =>
    {
        await m8322PwmFrequencySemaphore.WaitAsync();
        try
        {
            // 分解選擇索引為兩個位元
            uint msb = (value >> 1) & 1;  // M83220X0107
            uint lsb = value & 1;          // M83220X0406

            // 更新寄存器位元
            M83220X0107.Value = msb;
            M83220X0406.Value = lsb;
        }
        finally
        {
            m8322PwmFrequencySemaphore.Release();
        }
    });
}
```

---

### 2. 複合位元計算

某些屬性由多個寄存器位元組合而成，需要特殊的計算邏輯。

**M8322FloatingPhase 複合計算範例**:

```csharp
// 初始化時從寄存器讀取 (MxxxxViewModel.M8322.cs:349-351)
private BitModel? M83220X0205Bit;  // MSB - 寄存器 0x02 第 5 位
private BitModel? M83220X0B01Bit;  // LSB - 寄存器 0x0B 第 1 位

// 計算組合值 (行 377-379)
if (M83220X0205Bit != null && M83220X0B01Bit != null)
{
    uint msbValue = M83220X0205Bit.Value;
    uint lsbValue = M83220X0B01Bit.Value;
    M8322FloatingPhase = (int)((msbValue << 1) | lsbValue);
    // 可能的結果: 0 (00b), 1 (01b), 2 (10b), 3 (11b)
}
```

**屬性變更時回寫到位元** (行 386-392):
```csharp
partial void OnM8322FloatingPhaseChanged(int value)
{
    if (M83220X0205Bit != null && M83220X0B01Bit != null)
    {
        // 拆解整數值為兩個位元
        M83220X0205Bit.Value = (uint)((value >> 1) & 1);  // 提取 MSB
        M83220X0B01Bit.Value = (uint)(value & 1);          // 提取 LSB
    }
}
```

**位元映射表**:
| M8322FloatingPhase | M83220X0205Bit (MSB) | M83220X0B01Bit (LSB) | 相位值 |
|-------------------|---------------------|---------------------|--------|
| 0 | 0 | 0 | 7.5° |
| 1 | 0 | 1 | 10° |
| 2 | 1 | 0 | 15° |
| 3 | 1 | 1 | 22.5° |

---

### 3. 屬性變更通知 (PropertyChanged)

使用 **CommunityToolkit.Mvvm** 的 `[ObservableProperty]` 屬性自動實作 `INotifyPropertyChanged` 介面。

**自動生成的程式碼結構**:
```csharp
// 原始宣告
[ObservableProperty]
private BitModel? outputModulation;

// 編譯時自動生成的屬性
public BitModel? OutputModulation
{
    get => outputModulation;
    set
    {
        if (!EqualityComparer<BitModel?>.Default.Equals(outputModulation, value))
        {
            OnOutputModulationChanging(value);
            outputModulation = value;
            OnOutputModulationChanged(value);
            OnPropertyChanged(nameof(OutputModulation));
        }
    }
}

// 可選的生命週期方法
partial void OnOutputModulationChanging(BitModel? value);  // 變更前
partial void OnOutputModulationChanged(BitModel? value);   // 變更後
```

**通知傳播路徑**:
1. 屬性值變更
2. `OnPropertyChanged("PropertyName")` 觸發
3. WPF 綁定系統收到通知
4. UI 元素自動更新顯示

---

### 4. 並發控制 (SemaphoreSlim)

**使用場景**: 防止多執行緒同時修改共享資源導致競態條件 (Race Condition)。

**M8322PwmFrequencySelectedIndex 的並發保護**:

```csharp
// 信號量宣告 (每次只允許一個執行緒進入)
private readonly SemaphoreSlim m8322PwmFrequencySemaphore = new(1, 1);

partial void OnM8322PwmFrequencySelectedIndexChanged(uint? value)
{
    Task.Run(async () =>
    {
        // 等待獲取信號量（如果有其他執行緒正在執行，會阻塞在這裡）
        await m8322PwmFrequencySemaphore.WaitAsync();

        try
        {
            // 臨界區：更新寄存器位元
            // 此處的程式碼同一時間只會有一個執行緒執行
            M83220X0107.Value = (value >> 1) & 1;
            M83220X0406.Value = value & 1;
        }
        finally
        {
            // 無論成功或異常，都要釋放信號量
            m8322PwmFrequencySemaphore.Release();
        }
    });
}
```

**為什麼需要並發控制**:
- 使用者可能快速連續點擊 ComboBox
- 外部寄存器讀取可能同時修改屬性值
- 防止部分寫入（只寫了 MSB 但尚未寫 LSB）導致的狀態不一致

**最佳實踐**:
- ✅ 始終使用 `try-finally` 確保信號量被釋放
- ✅ 將長時間運行的操作放在 `Task.Run` 中以避免阻塞 UI 執行緒
- ✅ 信號量宣告為 `readonly` 防止被重新賦值

---

### 5. 條件可見性 (Conditional Visibility)

透過值轉換器根據特定條件動態控制 UI 元素的顯示/隱藏。

**範例 1: 型號功能支持判斷**

```xaml
<!-- M8322FloatingPhase >= 0 時顯示，-1 時隱藏 -->
<Viewbox Visibility="{Binding M8322FloatingPhase,
                               Converter={StaticResource NotNegativeToVisibilityConverter}}">
    <StackPanel>
        <TextBlock Text="開窗相位" />
        <ComboBox SelectedIndex="{Binding M8322FloatingPhase}">
            <ComboBoxItem Content="7.5" />
            <ComboBoxItem Content="10" />
            <ComboBoxItem Content="15" />
            <ComboBoxItem Content="22.5" />
        </ComboBox>
    </StackPanel>
</Viewbox>
```

**邏輯說明**:
- M8322BA/BB/CA 不支持開窗相位功能 → `M8322FloatingPhase = -1` → 控制項隱藏
- M8322A 支持此功能 → `M8322FloatingPhase ≥ 0` → 控制項顯示

---

**範例 2: 互補模式條件顯示**

```xaml
<!-- 只有在非互補模式 (BinValue = false) 時才顯示 OptionChannelOff -->
<Viewbox Visibility="{Binding OutputComplementaryBit.BinValue,
                               Converter={StaticResource BoolToHiddenConverter}}">
    <ContentControl Content="{Binding M8322OptionChannelOff}" />
</Viewbox>
```

**邏輯流程**:
```
OutputComplementaryBit.BinValue = true (互補模式)
    ↓
BoolToHiddenConverter 轉換
    ↓
Visibility.Hidden
    ↓
M8322OptionChannelOff 控制項隱藏（但保留空間）
```

**設計考量**:
- 使用 `Hidden` 而非 `Collapsed` 避免布局跳動
- 減速幅度過大時，非互補模式需要額外的通道關閉選項
- 互補模式下此選項無效，因此隱藏以簡化 UI

---

### 6. 型號特定初始化

不同晶片型號支持不同的功能集，透過型號判斷來初始化對應的屬性。

**初始化模式** (MxxxxViewModel.M8322.cs):

```csharp
private void InitializeM8322Properties()
{
    if (StaticProperty.SelectedChip == "M8322CA")
    {
        // M8322CA 特定初始化
        M8322SixFloatingDutyBit = RegisterCollection?.Get(0x02, 1);
        M8322OptionChannelOff = null;  // 不支持
        OutputFloatingDegree = null;   // 不支持

        // M8322CA 特定的開窗相位位元
        M83220X0D03Bit = RegisterCollection?.Get(0x0D, 3);
        M83220X0C00Bit = RegisterCollection?.Get(0x0C, 0);
    }
    else if (StaticProperty.SelectedChip == "M8322A")
    {
        // M8322A 特定初始化
        M8322SixFloatingDutyBit = null;  // 不支持
        M8322OptionChannelOff = null;     // 不支持
        OutputFloatingDegree = RegisterCollection?.Get(0x0B, 1);

        // M8322A 的開窗相位位元
        M83220X0205Bit = RegisterCollection?.Get(0x02, 5);
        M83220X0B01Bit = RegisterCollection?.Get(0x0B, 1);
    }
    else // M8322BA / M8322BB
    {
        // M8322BA/BB 初始化
        M8322SixFloatingDutyBit = null;  // 不支持
        M8322OptionChannelOff = RegisterCollection?.Get(0x02, 7);
        OutputFloatingDegree = null;     // 不支持
    }

    // 計算複合屬性
    CalculateM8322FloatingPhase();
}
```

**型號功能矩陣**:

| 屬性名稱 | M8322CA | M8322BA/BB | M8322A |
|---------|---------|-----------|--------|
| M8322SixFloatingDutyBit | ✅ Reg[0x02, 1] | ❌ null | ❌ null |
| M8322OptionChannelOff | ❌ null | ✅ Reg[0x02, 7] | ❌ null |
| OutputFloatingDegree | ❌ null | ❌ null | ✅ Reg[0x0B, 1] |
| M8322FloatingPhase | ✅ 支持 (0x0D:3 + 0x0C:0) | ✅ 支持 (0x02:5 + 0x0B:1) | ✅ 支持 (0x02:5 + 0x0B:1) |
| LeadingAngleBit | ✅ Reg[0x0F, 6] | ✅ Reg[0x0F, 4] | ✅ Reg[0x0F, 6] |

**XAML 自適應**:
- 屬性為 `null` 的控制項透過 `ContentTemplateSelector` 自動隱藏或禁用
- 不需要在 XAML 中編寫複雜的可見性判斷邏輯
- 透過數據綁定實現型號間的 UI 差異

---

## 架構設計特點

### 1. MVVM 模式架構

**Model-View-ViewModel 分層**:

```
┌─────────────────────────────────────────────────────────────┐
│                         View Layer                          │
│  M8322OutputDriverPage.xaml (XAML UI 宣告)                  │
│  - ContentControl 使用 ContentTemplateSelector              │
│  - ComboBox 綁定到 SelectedIndex / SelectedValue            │
│  - Visibility 綁定到值轉換器                                │
└────────────────────┬────────────────────────────────────────┘
                     │ Data Binding
┌────────────────────▼────────────────────────────────────────┐
│                      ViewModel Layer                        │
│  MxxxxViewModel.M8322.cs (部分類別)                          │
│  - [ObservableProperty] 自動實作 INotifyPropertyChanged    │
│  - OnPropertyChanged() 自動通知 UI 更新                     │
│  - RelayCommand 處理使用者動作                               │
└────────────────────┬────────────────────────────────────────┘
                     │ Business Logic
┌────────────────────▼────────────────────────────────────────┐
│                       Model Layer                           │
│  Register/RegisterModel.cs (寄存器模型)                      │
│  Register/BitModel.cs (位元模型)                             │
│  - 封裝硬體寄存器的讀寫邏輯                                  │
│  - 透過 UART/I2C 與晉片通訊                                  │
└─────────────────────────────────────────────────────────────┘
```

**優點**:
- **分離關注點**: UI、業務邏輯、數據模型各司其職
- **可測試性**: ViewModel 可獨立於 View 進行單元測試
- **可維護性**: 修改 UI 不影響業務邏輯，反之亦然
- **可重用性**: BitModel/RegisterModel 可被多個 ViewModel 共用

---

### 2. 部分類別 (Partial Class) 組織

**MxxxxViewModel 檔案結構**:

```
MxxxxViewModel (部分類別分散於多個檔案)
├── MxxxxViewModel.cs                    # 核心初始化和建構函數
├── MxxxxViewModel.Commands.cs           # RelayCommand 定義
├── MxxxxViewModel.Properties.cs         # 可觀察屬性宣告
├── MxxxxViewModel.Burn.cs               # OTP 燒錄邏輯 (~1000+ 行)
├── MxxxxViewModel.ChipStatus.cs         # 晶片識別和狀態
├── MxxxxViewModel.Programmer.cs         # 程式化操作
├── MxxxxViewModel.RegisterTable.cs      # 寄存器表管理
├── MxxxxViewModel.File.cs               # 檔案載入/儲存
├── MxxxxViewModel.Test.cs               # 測試功能
├── MxxxxViewModel.OltTest.cs            # 線上/離線測試
└── M8322/
    └── MxxxxViewModel.M8322.cs          # M8322 特定屬性和方法 (本檔案)
```

**M8322OutputDriverPage.xaml 主要使用的部分類別**:
- `MxxxxViewModel.M8322.cs` - 所有 11 個綁定屬性的定義位置

**優點**:
- **程式碼組織**: 將龐大的 ViewModel (~5000+ 行) 拆分為邏輯相關的檔案
- **團隊協作**: 不同開發者可同時編輯不同的部分類別檔案
- **易於導航**: 根據功能快速定位到相關程式碼
- **晶片特定隔離**: M8322 特定程式碼與 M8421、M8323 分開管理

---

### 3. 寄存器位元映射

**三層抽象結構**:

```
UI 屬性 (ViewModel)
    ↕
BitModel (位元抽象層)
    ↕
RegisterModel (寄存器抽象層)
    ↕
硬體晶片 (透過 UART/I2C)
```

**範例: OutputModulation 的完整映射**:

```csharp
// 第 1 層: ViewModel 屬性 (UI 綁定目標)
[ObservableProperty]
private BitModel? outputModulation;

// 第 2 層: BitModel 初始化 (位元抽象)
OutputModulation = RegisterCollection?.Get(0x0D, 6);
// Get(address: 0x0D, bitIndex: 6) 返回 BitModel 實例

// 第 3 層: RegisterModel 內部結構
public class RegisterModel
{
    public byte Address { get; set; }  // 0x0D
    public uint Value { get; set; }    // 完整的 8 位元值
    // ...
}

// 第 4 層: BitModel 提供位元級訪問
public class BitModel
{
    private RegisterModel register;
    private int bitIndex;  // 6

    public uint Value
    {
        get => (register.Value >> bitIndex) & 1;  // 提取第 6 位
        set
        {
            uint mask = 1u << bitIndex;
            if (value != 0)
                register.Value |= mask;   // 設置位元為 1
            else
                register.Value &= ~mask;  // 清除位元為 0
        }
    }

    public bool? BinValue
    {
        get => Value == 1;
        set => Value = value == true ? 1u : 0u;
    }
}
```

**資料流向**:

**讀取流程** (晶片 → UI):
```
1. UART 讀取命令: "R1 0D"
2. 晶片回應: 0x4B (01001011b)
3. RegisterModel.Value = 0x4B
4. BitModel.Value = (0x4B >> 6) & 1 = 1
5. BitModel.BinValue = true
6. UI 顯示: 核取方塊勾選
```

**寫入流程** (UI → 晶片):
```
1. 使用者點擊核取方塊 (unchecked)
2. BitModel.BinValue = false
3. BitModel.Value = 0
4. RegisterModel.Value = 0x4B & ~(1 << 6) = 0x0B
5. UART 寫入命令: "A0 0D 0B"
6. 晶片寄存器更新
```

---

### 4. 型別安全與 Null 處理

**可為 Null 型別的使用**:

```csharp
// 所有 BitModel 屬性宣告為可為 null
[ObservableProperty]
private BitModel? outputModulation;

[ObservableProperty]
private uint? m8322PwmFrequencySelectedIndex;
```

**Null 安全訪問模式**:

```csharp
// 方法 1: Null 條件運算符 (?.)
OutputModulation = RegisterCollection?.Get(0x0D, 6);
// 如果 RegisterCollection 為 null，整個表達式返回 null

// 方法 2: Null 檢查 + 安全訪問
if (M83220X0205Bit != null && M83220X0B01Bit != null)
{
    M8322FloatingPhase = (int)((M83220X0205Bit.Value << 1) | M83220X0B01Bit.Value);
}

// 方法 3: Null 合併運算符 (??)
var frequency = M8322PwmFrequencySelectedIndex ?? 0;
```

**XAML 中的 Null 處理**:

```xaml
<!-- ContentTemplateSelector 自動處理 null 值 -->
<ContentControl Content="{Binding OutputModulation}"
                ContentTemplateSelector="{StaticResource NameItemTemplateSelector}" />

<!-- 當 OutputModulation 為 null 時:
     - NameItemTemplateSelector 返回空模板或禁用狀態的模板
     - UI 顯示為空白或灰色不可用狀態 -->
```

**設計優勢**:
- 避免 `NullReferenceException`
- 型號不支持的功能自然地設為 `null`
- UI 自動適應 null 值（透過 TemplateSelector）

---

### 5. 事件驅動架構

**屬性變更通知鏈**:

```
使用者操作 (UI 事件)
    ↓
WPF 綁定系統
    ↓
ViewModel 屬性 Setter
    ↓
OnPropertyChanged("PropertyName")  ← [ObservableProperty] 自動生成
    ↓
INotifyPropertyChanged.PropertyChanged 事件觸發
    ↓
WPF 綁定系統收到通知
    ↓
UI 元素自動更新
```

**自定義變更處理**:

```csharp
[ObservableProperty]
private int m8322FloatingPhase;

// 自動生成的方法，在屬性變更後被調用
partial void OnM8322FloatingPhaseChanged(int value)
{
    // 自定義邏輯: 同步更新寄存器位元
    if (M83220X0205Bit != null && M83220X0B01Bit != null)
    {
        M83220X0205Bit.Value = (uint)((value >> 1) & 1);
        M83220X0B01Bit.Value = (uint)(value & 1);
    }
}
```

**事件傳播路徑**:

```
ComboBox.SelectionChanged (WPF 事件)
    ↓
Binding 更新 M8322FloatingPhase
    ↓
OnM8322FloatingPhaseChanged() 被調用
    ↓
M83220X0205Bit.Value 變更
    ↓
RegisterModel.OnValueChanged() 被調用
    ↓
UART 寫入命令發送
    ↓
晶片寄存器更新
```

**優點**:
- **自動化**: 屬性變更自動觸發相關邏輯
- **解耦合**: UI 不需要知道寄存器的存在
- **可維護**: 新增變更邏輯只需實作 `OnPropertyChanged()` 方法

---

### 6. 命名慣例

**屬性命名模式**:

| 模式 | 範例 | 說明 |
|------|------|------|
| Output[功能名稱] | OutputModulation<br>OutputDirection<br>OutputComplementaryBit | 輸出相關的控制位元 |
| M8322[功能名稱] | M8322FloatingPhase<br>M8322PwmFrequencyList<br>M8322OptionChannelOff | M8322 特定功能 |
| [功能名稱]Bit | LeadingAngleBit<br>M8322SixFloatingDutyBit | 單一寄存器位元 |
| M8322[地址][位元]Bit | M83220X0107<br>M83220X0406 | 特定寄存器位元 (內部使用) |

**寄存器地址命名規則**:
```
M8322 0X 01 07
  │    │  │  └─ 位元索引 (0-7)
  │    │  └──── 寄存器地址 (十六進制)
  │    └─────── "0X" 字面量
  └──────────── 晶片型號
```

**範例**:
- `M83220X0107` = M8322 晶片，寄存器 0x01，第 7 位
- `M83220X0D03` = M8322 晶片，寄存器 0x0D，第 3 位

---

## 程式碼參考位置

### ViewModel 檔案

| 檔案路徑 | 行號範圍 | 內容說明 |
|---------|---------|---------|
| `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` | 294-2400 | M8322 所有屬性定義和初始化邏輯 |
| `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` | 349-392 | M8322FloatingPhase 複合位元計算 |
| `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` | 565-568 | M8322PwmFrequencySelectedIndex 初始化 |
| `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` | 2276-2323 | M8322PwmFrequencySelectedIndex 變更處理 (含 SemaphoreSlim) |
| `MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs` | 2332-2358 | Output 系列屬性初始化 (Modulation, Direction, Complementary, Leading) |

### View 檔案

| 檔案路徑 | 行號 | XAML 元素 |
|---------|------|-----------|
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 23 | OutputFloatingDegree 綁定 |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 29, 37 | M8322FloatingPhase 可見性 + ComboBox |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 58 | OutputModulation 綁定 |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 72 | OutputDirection 綁定 |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 95-96 | M8322PwmFrequencyList + SelectedIndex |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 110, 121 | OutputComplementaryBit + BinValue |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 127 | M8322OptionChannelOff 條件顯示 |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 137 | LeadingAngleBit 綁定 |
| `MXXXX/Views/M8322/M8322OutputDriverPage.xaml` | 147 | M8322SixFloatingDutyBit 綁定 |

### 模型與轉換器

| 檔案路徑 | 內容說明 |
|---------|---------|
| `Register/BitModel.cs` | BitModel 定義 (Value, BinValue 屬性) |
| `Register/RegisterModel.cs` | RegisterModel 定義 (寄存器讀寫邏輯) |
| `Converters/Converter.cs` | 第 478-499 行: NotNegativeToVisibilityConverter |
| `Converters/Converter.cs` | 第 86-117 行: BoolToHiddenConverter |

### 相關文檔

| 文檔路徑 | 說明 |
|---------|------|
| `CLAUDE.md` | 專案架構總覽、MVVM 模式說明 |
| `MXXXX/ViewModels/README.md` | ViewModel 部分類別組織說明 |
| `WORK_MEMO.md` | 開發工作日誌和國際化詳情 |

---

## 附錄: 完整綁定映射表

### 寄存器位元映射

| UI 屬性 | 寄存器地址 | 位元索引 | 型號支持 | 功能說明 |
|---------|-----------|---------|---------|---------|
| OutputFloatingDegree | 0x0B | 1 | M8322A only | 浮動相位度 |
| M8322FloatingPhase (MSB) | 0x02 / 0x0D | 5 / 3 | M8322A / M8322CA | 開窗相位 MSB |
| M8322FloatingPhase (LSB) | 0x0B / 0x0C | 1 / 0 | M8322A / M8322CA | 開窗相位 LSB |
| OutputModulation | 0x0D | 6 | All | 調變模式 |
| OutputDirection | 0x04 | 5 | All | 旋轉方向 |
| M8322PwmFrequencySelectedIndex (MSB) | 0x01 | 7 | All | PWM 頻率 MSB |
| M8322PwmFrequencySelectedIndex (LSB) | 0x04 | 6 | All | PWM 頻率 LSB |
| OutputComplementaryBit | 0x04 | 3 | All | 互補輸出 |
| M8322OptionChannelOff | 0x02 | 7 | M8322BA/BB only | 通道關閉選項 |
| LeadingAngleBit | 0x0F | 4 / 6 | M8322BA/BB / Others | 最大進相角 |
| M8322SixFloatingDutyBit | 0x02 | 1 | M8322CA only | 六段開窗占空比 |

### UI 控制項類型

| 屬性名稱 | UI 控制項 | 模板選擇器 | 互動方式 |
|---------|----------|-----------|---------|
| OutputFloatingDegree | ContentControl | NameItemTemplateSelector | 自動渲染 (CheckBox/Label) |
| M8322FloatingPhase | ComboBox | - | 使用者選擇 (0-3) |
| OutputModulation | ContentControl | NameItemTemplateSelector | 自動渲染 |
| OutputDirection | ContentControl | NameItemTemplateSelector | 自動渲染 |
| M8322PwmFrequencyList | ComboBox (ItemsSource) | - | 提供選項列表 |
| M8322PwmFrequencySelectedIndex | ComboBox (SelectedValue) | - | 雙向綁定 + 即時更新 |
| OutputComplementaryBit | ContentControl | NameItemTemplateSelector | 自動渲染 |
| M8322OptionChannelOff | ContentControl | NameItemTemplateSelector | 條件顯示 |
| LeadingAngleBit | ContentControl | NameItemTemplateSelector | 自動渲染 |
| M8322SixFloatingDutyBit | ContentControl | NameItemTemplateSelector | 自動渲染 |

---

## 總結

M8322OutputDriverPage.xaml 展示了以下關鍵的 WPF + MVVM 設計模式:

1. **完整的 MVVM 架構** - View 透過 DataBinding 與 ViewModel 互動，無程式碼後置
2. **型別安全的位元映射** - 透過 BitModel 抽象硬體寄存器，提供強型別存取
3. **動態綁定機制** - 雙向綁定、屬性變更通知、並發控制確保資料一致性
4. **條件可見性控制** - 透過值轉換器根據晶片型號動態顯示/隱藏功能
5. **複合屬性計算** - 多個寄存器位元組合成單一 UI 屬性，簡化使用者介面
6. **並發安全設計** - SemaphoreSlim 保護共享資源，防止競態條件
7. **型號特定適配** - 同一 XAML 透過資料綁定支援多種晶片變體 (M8322BA/BB/CA/A)

這種設計使得 UI 與業務邏輯完全分離，易於測試、維護和擴展。

---

**文檔維護**: 建議在修改綁定屬性或新增功能時同步更新此文檔。

**最後更新**: 2026-01-10
