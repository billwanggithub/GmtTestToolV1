# G8202L Pattern Generator 實作指南

> **文件版本**: 2.0  
> **更新日期**: 2026-01-20  
> **狀態**: ✅ 已完成並提交 (Commit 6cfd53f)

---

## 📋 目錄

1. [專案概述](#專案概述)
2. [技術架構](#技術架構)
3. [已完成的實作](#已完成的實作)
4. [測試驗證](#測試驗證)
5. [故障排除](#故障排除)
6. [已知問題與修復](#已知問題與修復)

---

## 專案概述

### 目標
將 G8202L Pattern Generator 功能從 V0 專案移植到 V1 專案,**作為 G8202L 晶片的第 3 個 Tab** (Test | Register | **Pattern**)。

### 專案路徑
- **V1 (目標)**: `D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV1`
- **V0 (參考)**: `D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV0`

### 關鍵特性
- ✅ 整合為 G8202L 的子元件 (Tab 3)
- ✅ 完整參數配置 (58 bytes ConfigStruct)
- ✅ SVG 時序圖即時切換 (Mode 0-3)
- ✅ JSON 配置匯入/匯出
- ✅ 韌體版本檢查 (0x25062400)
- ✅ Chunked I2C 通訊 (16 bytes/chunk)
- ✅ 微秒轉換即時顯示

### 架構決策
**重要**: Pattern Generator **不是**獨立晶片,而是 G8202L 的功能子集:
- ❌ 不在 `chips/GXXXX.json` 中定義
- ❌ 不在 `GxxxxViewModel` 中單獨處理
- ✅ 作為 `G8202lViewModel.PatternGenerator` 屬性
- ✅ 在 `GxxxxView.xaml` 的 G8202L DataTemplate 中顯示為第 3 個 Tab

---

## 技術架構

### 1. I2C 通訊規格

```
MCU Address:
  - 7-bit: 0x12
  - 8-bit: 0x24 (0x12 << 1)

Data Structure:
  - ConfigStruct: 58 bytes total
  - Layout: Sequential, Pack = 1

Chunked I/O:
  - Chunk size: 16 bytes
  - Full chunks: 3 (48 bytes)
  - Remainder: 10 bytes
  - Delay: 100ms per operation
```

### 2. ConfigStruct 定義 (58 bytes)

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public unsafe struct ConfigStruct
{
    public byte command;           // 1 byte  - 控制命令
    public byte mode;              // 1 byte  - Mode 0-3
    public ushort frameLength;     // 2 bytes - 幀長度
    public ushort totalLineCount;  // 2 bytes - 總行數
    public ushort activeCount;     // 2 bytes - 活動計數
    public ushort vgh1Offset;      // 2 bytes - VGH1 偏移
    public ushort vgh2Offset;      // 2 bytes - VGH2 偏移
    public ushort gclk1Delay;      // 2 bytes - GCLK1 延遲
    public ushort gclk2Delay;      // 2 bytes - GCLK2 延遲
    public ushort spv1Offset;      // 2 bytes - SPV1 偏移
    public ushort spv2Offset;      // 2 bytes - SPV2 偏移
    public ushort rsti1Offset;     // 2 bytes - RSTI1 偏移
    public ushort rsti2Offset;     // 2 bytes - RSTI2 偏移
    public ushort endDelayOffset;  // 2 bytes - 結束延遲偏移
    public ushort xon1Delay;       // 2 bytes - XON1 延遲
    public ushort xon2Delay;       // 2 bytes - XON2 延遲
    public ushort prescaler;       // 2 bytes - 預分頻器
    public float frequency;        // 4 bytes - GCLK 頻率 (Hz)
    public float gclk1Duty;        // 4 bytes - GCLK1 佔空比 (%)
    public float gclk2Duty;        // 4 bytes - GCLK2 佔空比 (%)
    public float gclk2Phase;       // 4 bytes - GCLK2 相位 (%)
    public float spv_duty;         // 4 bytes - SPV 佔空比 (%)
    public uint version;           // 4 bytes - 韌體版本
}
```

### 3. 命令定義

```
Start Command:  0x01 (寫入 address 0x00)
Stop Command:   0x02 (寫入 address 0x00)
Read Config:    讀取 58 bytes from address 0x00
Write Config:   寫入 58 bytes to address 0x00
```

### 4. 韌體版本

```
Required Version: 0x25062400
Read Location:    ConfigStruct.version field
Behavior:         如果版本不符,顯示警告並阻止 Start
```

### 5. SVG 資源映射

```
Mode 0 → Resources/G8202L_Pattern_Generator_Mode0.svg
Mode 1 → Resources/G8202L_Pattern_Generator_Mode1.svg
Mode 2 → Resources/G8202L_Pattern_Generator_Mode2.svg
Mode 3 → Resources/G8202L_Pattern_Generator_Mode3.svg

Pack URI 格式:
pack://application:,,,/Resources/G8202L_Pattern_Generator_Mode{0-3}.svg
```

---

## 已完成的實作

### ✅ Phase 1: 基礎建設

#### 1.1 安裝 SharpVectors NuGet 套件
```bash
dotnet add package SharpVectors --version 1.8.5
```

**檔案**: `GmtTestTool.csproj` (line 31)
```xml
<PackageReference Include="SharpVectors" Version="1.8.5" />
```

#### 1.2 啟用 Unsafe Code
**檔案**: `GmtTestTool.csproj` (line 13)
```xml
<AllowUnsafeBlocks>true</AllowUnsafeBlocks>
```

#### 1.3 註冊 SVG 資源
**檔案**: `GmtTestTool.csproj` (lines 58-62)
```xml
<!-- Pattern Generator SVG 資源 -->
<Resource Include="Resources\G8202L_Pattern_Generator_Mode0.svg" />
<Resource Include="Resources\G8202L_Pattern_Generator_Mode1.svg" />
<Resource Include="Resources\G8202L_Pattern_Generator_Mode2.svg" />
<Resource Include="Resources\G8202L_Pattern_Generator_Mode3.svg" />
```

#### 1.4 複製 SVG 資源檔案
從 V0 複製 4 個 SVG 檔案到 `Resources/`:
- ✅ `G8202L_Pattern_Generator_Mode0.svg`
- ✅ `G8202L_Pattern_Generator_Mode1.svg`
- ✅ `G8202L_Pattern_Generator_Mode2.svg`
- ✅ `G8202L_Pattern_Generator_Mode3.svg`

---

### ✅ Phase 2: ViewModel 實作

#### 2.1 建立 PatternGeneratorViewModel.cs
**檔案**: `ViewModels/PatternGeneratorViewModel.cs` (~650 行)

**關鍵特性**:
- 繼承自 `SpecificChipViewModelBase`
- 實作 `IDisposable`
- 使用 CommunityToolkit.Mvvm Source Generators
- Unsafe code for struct marshaling

**主要區段**:
```csharp
// Constants
private const uint MCU_ADDRESS_8BIT = 0x24;
private const int I2C_CHUNK_SIZE = 16;
private const uint REQUIRED_FIRMWARE_VERSION = 0x25062400;

// ConfigStruct (58 bytes, unsafe, Pack=1)
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public unsafe struct ConfigStruct { ... }

// ConfigClass (Observable properties for UI binding)
public partial class ConfigClass : ObservableObject { ... }

// Properties
[ObservableProperty] private ConfigClass _configData;
[ObservableProperty] private List<byte> _modeList = new() { 0, 1, 2, 3 };
[ObservableProperty] private SvgViewbox? _svgView;

// Commands
[RelayCommand] private async Task StartPatternGenerator() { ... }
[RelayCommand] private async Task StopPatternGenerator() { ... }
[RelayCommand] private void SaveConfiguration() { ... }
[RelayCommand] private void LoadConfiguration() { ... }

// I2C Communication
private async Task<ConfigStruct?> ReadMcuConfigAsync() { ... }
private async Task WriteMcuConfigAsync(ConfigStruct config) { ... }

// SVG Management
private void InitializeSvgView() { ... }
private void UpdateSvgForMode(byte mode) { ... }
private void OnConfigDataPropertyChanged(...) { ... }
```

#### 2.2 註冊 ViewModel 到 DI 容器
**檔案**: `Services/Infrastructure/ServiceCollectionExtensions.cs` (line 166)
```csharp
services.AddTransient<ViewModels.PatternGeneratorViewModel>();
```

#### 2.3 整合到 G8202lViewModel
**檔案**: `ViewModels/G8202lViewModel.cs` (lines 28-35)
```csharp
/// <summary>
/// Pattern Generator 的 ViewModel (只在 BackDoor 模式下可見)
/// </summary>
public PatternGeneratorViewModel PatternGenerator { get; }

public G8202lViewModel(ILogger logger, II2cService i2cService, IMcuService mcuService, 
                       PatternGeneratorViewModel patternGeneratorViewModel)
{
    // ...
    PatternGenerator = patternGeneratorViewModel;
    // ...
}
```

---

### ✅ Phase 3: View 實作

#### 3.1 建立 PatternGeneratorView.xaml
**檔案**: `Views/PatternGeneratorView.xaml` (~450 行)

**架構**:
```xml
<UserControl>
    <Grid> <!-- 兩欄式佈局 -->
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="400"/> <!-- 控制面板 -->
            <ColumnDefinition Width="*"/>   <!-- SVG 時序圖 -->
        </Grid.ColumnDefinitions>
        
        <!-- Left: Control Panel -->
        <ScrollViewer Grid.Column="0">
            <StackPanel>
                <!-- Control Buttons (Start/Stop/Load/Save) -->
                <GroupBox Header="控制">...</GroupBox>
                
                <!-- Basic Parameters (Mode, Frequency, Duty) -->
                <GroupBox Header="基本參數">...</GroupBox>
                
                <!-- Timing Parameters (Offsets with μs display) -->
                <GroupBox Header="時序參數">...</GroupBox>
            </StackPanel>
        </ScrollViewer>
        
        <!-- Right: SVG Timing Diagram -->
        <Border Grid.Column="1">
            <ContentPresenter Content="{Binding SvgView}"/>
        </Border>
    </Grid>
</UserControl>
```

**重要**: 沒有內部的 `TabControl`,直接是 `Grid` 佈局,因為這個 View 本身會被放在 G8202L 的 Tab 中。

#### 3.2 建立 Code-Behind
**檔案**: `Views/PatternGeneratorView.xaml.cs`
```csharp
public partial class PatternGeneratorView : UserControl
{
    public PatternGeneratorView()
    {
        InitializeComponent();
    }
}
```

#### 3.3 建立微秒轉換 Converter
**檔案**: `Converters/UIntToDecimalWithScalingMultiConverter.cs`
```csharp
public class UIntToDecimalWithScalingMultiConverter : IMultiValueConverter
{
    public object Convert(object[] values, ...)
    {
        // values[0]: Offset (ushort/uint)
        // values[1]: GclkPeriodUs (decimal)
        // Returns: "(≈ XXX.XX μs)"
    }
}
```

#### 3.4 整合到 GxxxxView.xaml
**檔案**: `Views/Families/GxxxxView.xaml` (lines 38-42)

在 G8202L 的 DataTemplate 中新增第 3 個 Tab:
```xml
<DataTemplate DataType="{x:Type vm:G8202lViewModel}">
    <TabControl>
        <TabItem Header="Test" Width="80" Height="40">...</TabItem>
        <TabItem Header="Register" Width="80" Height="40">...</TabItem>
        
        <!-- NEW: Pattern Generator Tab -->
        <TabItem Header="Pattern" Width="80" Height="40">
            <views:PatternGeneratorView DataContext="{Binding PatternGenerator}" />
        </TabItem>
    </TabControl>
</DataTemplate>
```

---

## 測試驗證

### 測試清單

#### ✅ 基本功能測試
1. **應用程式啟動**
   - [ ] 建置成功 (0 警告,0 錯誤)
   - [ ] 應用程式可正常啟動

2. **UI 結構測試**
   - [ ] 選擇 G8202L 晶片後,顯示 3 個 Tab: Test | Register | Pattern
   - [ ] 點擊 Pattern Tab,顯示控制面板 + SVG 時序圖
   - [ ] 沒有巢狀 TabControl (不應該有 Tab 中的 Tab)

3. **Mode 切換測試**
   - [ ] Mode 下拉選單可正常選擇 (0, 1, 2, 3)
   - [ ] 沒有紅色錯誤底線
   - [ ] 選擇不同 Mode 時,右側 SVG 時序圖立即切換
   - [ ] 主控台輸出: `[PATTERN_GENERATOR] Mode 切換至: X`

4. **參數編輯測試**
   - [ ] 所有 TextBox 可正常編輯
   - [ ] 修改 Frequency 後,微秒轉換值自動更新
   - [ ] 修改 Offset 後,微秒轉換值自動更新
   - [ ] 微秒顯示格式: `(≈ XXX.XX μs)`

5. **Load/Save 測試**
   - [ ] 點擊 "Save Configuration" 開啟儲存對話框
   - [ ] 儲存 JSON 檔案成功
   - [ ] 點擊 "Load Configuration" 開啟載入對話框
   - [ ] 載入 JSON 檔案後,參數正確更新

#### 🔧 硬體功能測試 (需要 G8202L 硬體)
6. **連線測試**
   - [ ] I2C 裝置正確連接 (Address 0x12)
   - [ ] 韌體版本可正確讀取

7. **Start/Stop 測試**
   - [ ] 點擊 "啟動" 發送 Start 命令
   - [ ] 韌體版本檢查通過 (0x25062400)
   - [ ] 配置正確寫入 MCU
   - [ ] 點擊 "停止" 發送 Stop 命令

---

## 故障排除

### 問題 1: SVG 顯示紅色錯誤矩形

**症狀**: 選擇 Mode 後,右側顯示紅色矩形,不顯示 SVG 時序圖

**可能原因**:
1. SVG 資源未正確註冊到 `.csproj`
2. SharpVectors 套件未安裝
3. SVG 檔案路徑錯誤

**解決方案**:
```bash
# 1. 確認 SVG 檔案存在
ls Resources/G8202L_Pattern_Generator_Mode*.svg

# 2. 確認 .csproj 包含 SVG 資源
grep "Pattern_Generator" GmtTestTool.csproj

# 3. 重新建置
dotnet clean
dotnet build --configuration Release
```

**檢查項目**:
- ✅ `GmtTestTool.csproj` 包含 `<Resource Include="Resources\G8202L_Pattern_Generator_Mode*.svg" />`
- ✅ `GmtTestTool.csproj` 包含 `<PackageReference Include="SharpVectors" Version="1.8.5" />`
- ✅ SVG 檔案存在於 `Resources/` 目錄

---

### 問題 2: Mode ComboBox 顯示紅色底線

**症狀**: Mode 下拉選單有紅色錯誤底線,選擇後無反應

**根本原因**: **類型不匹配**
- `ModeList` 是 `List<uint>`
- `ConfigData.Mode` 是 `byte`
- WPF ComboBox 的 `SelectedItem` 綁定要求類型完全一致

**✅ 已修復** (Commit 6cfd53f):
```csharp
// ViewModels/PatternGeneratorViewModel.cs (line 241)
// 修復前: List<uint>
// 修復後: List<byte>
[ObservableProperty]
private System.Collections.Generic.List<byte> _modeList = new() { 0, 1, 2, 3 };
```

**驗證方法**:
1. 重新建置並執行
2. 選擇 Mode 下拉選單
3. 不應該有紅色底線
4. 選擇不同 Mode,SVG 應立即切換

---

### 問題 3: 巢狀 TabControl (Tab 中還有 Tab)

**症狀**: Pattern Tab 點進去後,裡面又有 TabControl,顯示 "Pattern Config" Tab

**根本原因**: `PatternGeneratorView.xaml` 內部有 `<TabControl>`,但它本身已經被放在 G8202L 的 Tab 中

**✅ 已修復** (Commit 6cfd53f):
- 移除 `PatternGeneratorView.xaml` 內部的 `<TabControl>`
- 改為直接使用 `<Grid>` 兩欄式佈局

**正確結構**:
```
G8202L (DataTemplate)
└─ TabControl
   ├─ Tab 1: Test
   ├─ Tab 2: Register
   └─ Tab 3: Pattern ← PatternGeneratorView (Grid,無 TabControl)
      ├─ Column 0: Control Panel
      └─ Column 1: SVG Diagram
```

---

### 問題 4: LSP 報錯 "只有在編譯時指定了 /unsafe,才會出現 unsafe 程式碼"

**症狀**: Visual Studio / VS Code 顯示紅色波浪線

**原因**: LSP 伺服器尚未同步 `.csproj` 的 `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` 設定

**解決方案**:
```bash
# 1. 重新建置 (會自動解決)
dotnet build

# 2. 或重啟 LSP 伺服器 (VS Code)
Ctrl+Shift+P → "Reload Window"
```

**確認**: 如果 `dotnet build` 成功且無錯誤,LSP 錯誤可以忽略。

---

## 已知問題與修復

### ✅ 已修復的問題

#### 1. ComboBox 類型不匹配 (Commit 6cfd53f)
- **問題**: `ModeList` (List<uint>) 與 `ConfigData.Mode` (byte) 類型不匹配
- **修復**: 改為 `List<byte>`
- **檔案**: `ViewModels/PatternGeneratorViewModel.cs` (line 241)

#### 2. 巢狀 TabControl (Commit 6cfd53f)
- **問題**: `PatternGeneratorView.xaml` 內部有 TabControl,導致 Tab 中還有 Tab
- **修復**: 移除內部 TabControl,改為 Grid 佈局
- **檔案**: `Views/PatternGeneratorView.xaml`

#### 3. SVG 資源未註冊 (Commit 6cfd53f)
- **問題**: SVG 檔案未在 `.csproj` 中註冊,導致 Pack URI 找不到資源
- **修復**: 加入 `<Resource Include="Resources\G8202L_Pattern_Generator_Mode*.svg" />`
- **檔案**: `GmtTestTool.csproj` (lines 58-62)

---

## 開發備註

### 為什麼選擇 Tab 而非獨立晶片?

**原因**:
1. **邏輯關聯**: Pattern Generator 是 G8202L 的附加功能,不是獨立晶片
2. **I2C 地址衝突**: 兩者可能共用相同的 I2C 匯流排
3. **使用者體驗**: 集中在同一個晶片下,避免切換混亂
4. **架構簡化**: 不需要在 `GXXXX.json` 中定義額外晶片

### 技術選擇

#### 1. SharpVectors vs 其他 SVG 庫
- **選擇**: SharpVectors 1.8.5
- **原因**: 
  - WPF 原生整合 (SvgViewbox)
  - 支援 Pack URI
  - 效能穩定

#### 2. Unsafe Code vs Reflection
- **選擇**: Unsafe code with `StructLayout(Pack=1)`
- **原因**:
  - 效能更好 (直接記憶體操作)
  - 與 MCU 通訊需要精確的 byte 對齊
  - 避免反射的效能開銷

#### 3. List<byte> vs List<uint> for ModeList
- **選擇**: `List<byte>`
- **原因**:
  - 與 `ConfigData.Mode` (byte) 類型一致
  - 避免 WPF ComboBox 綁定失敗
  - Mode 值範圍 0-3,byte 已足夠

---

## 相關文件

- **專案概覽**: `README.md`
- **開發指南**: `AGENTS.md`
- **架構說明**: `WPF_DI_DataContext綁定機制.md`
- **MVVM 重構**: `CommunityToolkit_重構說明.md`
- **USB 通訊**: `USB_HID自動偵測與讀寫流程.md`

---

## Git Commit 資訊

**Commit ID**: `6cfd53f`  
**Commit Message**: 
```
feat: integrate G8202L Pattern Generator as tab with SVG timing diagrams

- Add PatternGeneratorViewModel with I2C communication (MCU address 0x12/0x24)
- Add PatternGeneratorView with two-column layout (controls + SVG diagram)
- Integrate as 3rd tab under G8202L (Test | Register | Pattern)
- Add 4 SVG timing diagram resources for Mode 0-3 with dynamic switching
- Add UIntToDecimalWithScalingMultiConverter for microsecond conversion display
- Fix ComboBox binding: change ModeList from List<uint> to List<byte>
- Add SharpVectors package v1.8.5 for SVG rendering
- Enable unsafe code for struct marshaling (58-byte ConfigStruct)
- Register PatternGeneratorViewModel in DI container as transient
```

**檔案變更**:
- 12 files changed
- 1191 insertions(+)
- 2 deletions(-)

---

## 結論

Pattern Generator 功能已成功整合到 V1 專案中,作為 G8202L 晶片的第 3 個 Tab。所有核心功能已實作完成:
- ✅ I2C 通訊 (Chunked Read/Write)
- ✅ SVG 時序圖動態切換
- ✅ 參數配置與微秒轉換
- ✅ JSON 匯入/匯出
- ✅ 韌體版本檢查

**待硬體測試**: Start/Stop 命令功能需要實際 G8202L 硬體進行驗證。

---

**文件維護者**: Development Team  
**最後更新**: 2026-01-20
