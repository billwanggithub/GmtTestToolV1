---
description: 從 GXXXX.json 讀取指定晶片，克隆 G8201 的 GUI 佈局（XAML + ViewModel），自動綁定欄位到 Controls tab
---

# Clone G8201 Chip GUI

這個 skill 從 `chips/GXXXX.json` 讀取使用者指定的晶片定義，然後克隆 G8201 的完整 GUI 實作（ViewModel、UserControl XAML、DataTemplate、DI 註冊），並根據晶片的暫存器定義自動綁定控制項。

## 使用方式

```
/clone-g8201-chip <ChipName>
```

例如：`/clone-g8201-chip G8200` 或 `/clone-g8201-chip G8202P`

如果使用者未指定晶片名稱，請詢問要克隆哪顆晶片。

---

## 執行步驟

### 階段 1：讀取晶片定義

1. 讀取 `chips/GXXXX.json`
2. 在 `devices[].chips[]` 中找到使用者指定的晶片（不區分大小寫）
3. 解析晶片的：
   - `name`、`protocol`、`address`（I2C 位址）
   - `peripherals[].registers[]` - 所有暫存器及其欄位
4. 如果找不到晶片，列出所有可用的晶片名稱讓使用者選擇
5. **檢查是否已存在** ViewModel（`ViewModels/<ChipName>ViewModel.cs`）。如果已存在，詢問使用者是否要覆蓋

### 階段 2：分析暫存器結構

根據 G8201 的佈局模式，從晶片定義中識別以下暫存器群組：

#### 2a. 電壓控制（Voltage Controls）
尋找名稱包含 `VPOS`、`VNEG`、`VGH`、`VGL` 的暫存器對（LSB + MSB）。
- 識別規則：名稱含 `_SETTING` 且下一個暫存器為 `_SETTING2` → 構成一對
- 每對建立一個 `VoltageControlHelper`
- 從暫存器欄位的 `optionsFormula` 或 `optionsPython` 推算 `baseVoltage`、`stepSize`、`lsbBits`

如果無法自動推算電壓參數，使用以下預設值並加上 `// TODO: verify voltage parameters` 註解：
```csharp
new VoltageControlHelper("NAME", 0m, 0.01m)  // TODO: verify voltage parameters
```

#### 2b. 電壓變數列表（Voltage Variable Lists）
尋找包含多個非保留欄位的暫存器（如 VCOM、VPDD、VDD、溫度設定等），這些不屬於電壓對的暫存器。
- 使用 `SimpleFieldNodeTemplate` 渲染
- 在 XAML 中以 `GroupBox` 分組

#### 2c. 故障旗標（Fault Flags）
尋找 `access: "read-only"` 且名稱含 `FAULT` 或 `FLT` 的暫存器。

#### 2d. 旁路控制（Bypass Flags）
尋找名稱含 `BYPASS` 的暫存器。

#### 2e. PG 選擇（PG Select）
尋找名稱含 `PGSEL` 或 `PG_SEL` 的暫存器，且欄位有 `itemList`。

#### 2f. Backdoor 暫存器
尋找名稱含 `BACKDOOR` 或位址為 `0xF0` 的暫存器。

**如果某個群組找不到對應暫存器，就跳過該群組的 UI 區塊**（不要產生空的 GroupBox）。

### 階段 3：產生 ViewModel

建立 `ViewModels/<ChipName>ViewModel.cs`，克隆 G8201ViewModel 的結構：

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Models;
using GmtTestTool.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class <ChipName>ViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "<CHIPNAME>";
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;
        private readonly IOperationModeService _operationModeService;

        [ObservableProperty] private bool _isBackdoorControlsVisible;
        [ObservableProperty] private string _backDoorStatus = "Unknown";
        [ObservableProperty] private Brush _backDoorStatusColor = Brushes.Gray;

        // --- 根據分析結果產生電壓控制屬性 ---
        private readonly Dictionary<string, VoltageControlHelper> _voltageControls = new();

        // 每個電壓對產生：
        // [ObservableProperty] public int _<name>Value;
        // [ObservableProperty] public List<decimal> _<name>ItemList = new();

        // --- 根據分析結果產生變數列表屬性 ---
        // [ObservableProperty] private List<RegisterItemViewModel> _<name>VarList = new();

        // --- 故障旗標 ---
        // [ObservableProperty] private List<FieldModel> _faultFlagList = new();
        // [ObservableProperty] private int _faultLoopValue;
        // [ObservableProperty] private bool _isFaultMonitorError = false;
        // [ObservableProperty] private string _faultMonitorErrorMessage = string.Empty;

        // --- 旁路控制 ---
        // [ObservableProperty] private List<FieldModel> _bypassBitList = new();

        // --- PG 選擇 ---
        // [ObservableProperty] private List<string> _pgSelItemList = new();
        // [ObservableProperty] private int _pgSelValue;

        // AllowEditReadOnly proxy
        public bool AllowEditReadOnly => RegisterView is RegisterViewViewModel rv && rv.AllowEditReadOnly;

        // 初始化守衛
        private bool _isInitializing = false;
        private bool _isInitialized = false;

        // 建構子：注入 ILogger, II2cService, IOperationModeService
        // 方法：完全克隆 G8201ViewModel 的初始化流程
        // - InitializeVoltageControlHelpers()
        // - OnPropertyChanged → InitializeBindings()
        // - InitializeVoltageControls()（根據實際暫存器位址）
        // - InitializeVoltageVarList()（根據實際暫存器位址）
        // - InitializeFaultFlags()（根據實際暫存器位址）
        // - InitializeBypassFlags()（根據實際暫存器位址）
        // - InitializePgSelControl()（根據實際暫存器位址）
        // - FindRegisterItem(uint address)
        // - 電壓 R/W 命令
        // - 故障監控命令
        // - 旁路寫入命令
        // - Backdoor Enter/Exit 命令（使用晶片的 I2C 地址）
        // - PG Sel 變更處理
        // - Dispose()
    }
}
```

**關鍵規則**：
- ViewModel 必須是 `partial class`
- 使用 `[ObservableProperty]` 和 `[RelayCommand]`
- 私有欄位使用 `_camelCase`
- Backdoor 的 I2C 地址從 `GetI2cAddress()` 取得（使用晶片 JSON 中的 `address` 欄位）
- 暫存器位址使用從 JSON 分析出的實際 `addressOffset` 值（`baseAddress + addressOffset`）

### 階段 4：產生 UserControl XAML

建立 `Views/Families/<ChipName>UserControl.xaml`，克隆 G8201UserControl 的佈局：

```xml
<UserControl x:Class="GmtTestTool.Views.Families.<ChipName>UserControl"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
             xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
             xmlns:vm="clr-namespace:GmtTestTool.ViewModels"
             xmlns:root="clr-namespace:GmtTestTool"
             mc:Ignorable="d"
             d:DataContext="{d:DesignInstance Type=vm:<ChipName>ViewModel}"
             d:DesignHeight="800" d:DesignWidth="1200">

    <UserControl.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <ResourceDictionary Source="/Resources/RegisterTemplates.xaml"/>
            </ResourceDictionary.MergedDictionaries>
            <BooleanToVisibilityConverter x:Key="BoolToVisibilityConverter" />
        </ResourceDictionary>
    </UserControl.Resources>

    <DockPanel Margin="10">
        <!-- LEFT COLUMN: 電壓控制（如果有的話） -->
        <!-- RIGHT COLUMN: 旗標 & PG Sel（如果有的話） -->
    </DockPanel>
</UserControl>
```

佈局規則（克隆 G8201）：
- **左欄**（ScrollViewer, DockPanel.Dock="Left"）：
  - 電壓控制 ComboBox（每個電壓一行：R/W 按鈕 + 標籤 + ComboBox）
  - 電壓變數列表（GroupBox + ItemsControl + SimpleFieldNodeTemplate）
- **右欄**（ScrollViewer）：
  - 故障旗標（Expander + Read Once/Monitor/Stop 按鈕 + 進度條 + CheckBox 列表）
  - 旁路控制（Expander + Write 按鈕 + CheckBox 列表）
  - PG 選擇（Expander + ComboBox + RadioButton ListBox，Engineering Mode Only）

**如果某個群組不存在，整個區塊省略**。如果左欄或右欄完全沒有內容，使用單欄佈局。

### 階段 4b：建立 Code-Behind

建立 `Views/Families/<ChipName>UserControl.xaml.cs`：

```csharp
using System.Windows.Controls;

namespace GmtTestTool.Views.Families
{
    public partial class <ChipName>UserControl : UserControl
    {
        public <ChipName>UserControl()
        {
            InitializeComponent();
        }
    }
}
```

### 階段 5：註冊到系統

#### 5a. DI 容器註冊

在 `Services/Infrastructure/ServiceCollectionExtensions.cs` 的 G-Series ViewModels 區域加入：
```csharp
services.AddTransient<ViewModels.<ChipName>ViewModel>();
```

#### 5b. 系列導航註冊

在 `ViewModels/Families/GxxxxViewModel.cs` 的 `ResolveSpecificViewModel` 方法的 switch 中加入：
```csharp
"<CHIPNAME>" => _serviceProvider.GetRequiredService<<ChipName>ViewModel>(),
```

#### 5c. DataTemplate 註冊

在 `Views/Families/GxxxxView.xaml` 的 `<UserControl.Resources>` 中加入 DataTemplate：
```xml
<DataTemplate DataType="{x:Type vm:<ChipName>ViewModel}">
    <TabControl Background="White" TabStripPlacement="Left">
        <TabItem Width="80" Height="40" Header="Register">
            <root:RegisterViewUserControl DataContext="{Binding RegisterView}" />
        </TabItem>
        <TabItem Width="80" Height="40"
                 Visibility="{Binding IsBackdoorControlsVisible, Converter={StaticResource BoolToVisibilityConverter}}"
                 Header="Test">
            <!-- Backdoor Enter/Exit UI（克隆 G8201 的 Test tab） -->
        </TabItem>
        <TabItem Width="80" Height="40" Header="Controls">
            <families:<ChipName>UserControl />
        </TabItem>
    </TabControl>
</DataTemplate>
```

### 階段 6：建置驗證

執行 `dotnet build` 確保：
- 0 個編譯錯誤
- XAML binding 正確（無明顯的拼寫錯誤）

如果建置失敗，修復錯誤後重新建置。

---

## 重要注意事項

1. **暫存器位址必須從 JSON 分析**：不要硬編碼 G8201 的位址，要用目標晶片的實際 `addressOffset`
2. **電壓參數**：如果無法從 `optionsFormula` 推算，加上 `// TODO` 註解
3. **不存在的功能區塊**：直接省略（不要產生空殼）
4. **命名規範**：
   - ViewModel 類名：`<ChipName>ViewModel`（例如 `G8200ViewModel`）
   - UserControl 類名：`<ChipName>UserControl`
   - 屬性名：PascalCase（例如 `Vpos1Value`）
   - 私有欄位：`_camelCase`（例如 `_vpos1Value`）
5. **Backdoor I2C 地址**：使用 `GetI2cAddress()` 方法，預設值從 JSON 的 `address` 欄位取得（7-bit 地址）

---

## 檢查清單

- [ ] 晶片定義已在 `chips/GXXXX.json` 中找到
- [ ] 已分析暫存器結構（電壓對、變數列表、故障旗標、旁路、PG Sel）
- [ ] 已建立 ViewModel（`ViewModels/<ChipName>ViewModel.cs`）
- [ ] 已建立 UserControl XAML（`Views/Families/<ChipName>UserControl.xaml`）
- [ ] 已建立 Code-Behind（`Views/Families/<ChipName>UserControl.xaml.cs`）
- [ ] 已在 `ServiceCollectionExtensions.cs` 註冊 DI
- [ ] 已在 `GxxxxViewModel.ResolveSpecificViewModel()` 註冊
- [ ] 已在 `GxxxxView.xaml` 加入 DataTemplate
- [ ] `dotnet build` 成功，0 個錯誤
