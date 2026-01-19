---
description: 自動化新增晶片實作，包含 ViewModel、View、JSON 定義和選擇性的 HTML 介面
---

# Add New Chip

> 📄 **另請參閱**: [ADD_NEW_CHIP_INSTRUCTION.md](../docs/ADD_NEW_CHIP_INSTRUCTION.md) - 使用者快速參考範本

這個命令引導你為 GmtTestTool 新增晶片支援，提供兩種模式：**Register-Only**（簡化版）和 **Full Custom**（含 HTML 介面）。

## 前提條件
- **晶片名稱**：晶片型號（例如：`M8051AA`、`M8314AA`）
- **系列**：晶片所屬系列（例如：`MXXXX`）
- **JSON 定義**：晶片必須在 JSON 檔案中定義（例如：`chips/MXXXX.json`）

---

## 模式 1：Register-Only 晶片（簡化版）

當你只需要標準暫存器檢視而不需要自訂 HTML 介面時使用此模式。

### 步驟 1：驗證 JSON 定義
1. 檢查晶片是否存在於系列 JSON 檔案（例如：`chips/MXXXX.json`）
2. 如果不存在，在 JSON 檔案的適當 `device` 下新增晶片定義
3. 確保 `Tag` 屬性與晶片名稱完全匹配（例如：`"Tag": "M8314AA"`）

### 步驟 2：建立 ViewModel

建立 `ViewModels/<ChipName>ViewModel.cs`：

```csharp
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

/// <summary>
/// <ChipName> 晶片的 ViewModel。
/// 使用通用暫存器檢視 - 不需要自訂 HTML 介面。
/// </summary>
public partial class <ChipName>ViewModel : <FamilyBase>ViewModelBase, IDisposable
{
    public override string ChipName => "<CHIPNAME>";  // 例如："M8314AA"
    private readonly ILogger _logger;

    public <ChipName>ViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[<CHIPNAME>] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[<CHIPNAME>] Disposing...");
}
```

**基底類別選擇：**
- 如果晶片系列已有基底類別（例如：`M8314ViewModelBase`），從它繼承
- 否則，建立新的系列基底類別或直接從 `SpecificChipViewModelBase` 繼承

### 步驟 3：建立系列基底類別（如果是新系列）

如果這是**新晶片系列**，建立 `ViewModels/Base/<FamilyName>ViewModelBase.cs`：

```csharp
using System.Collections.Generic;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// <FamilyName> 晶片系列的基底類別。
    /// </summary>
    public abstract partial class <FamilyName>ViewModelBase : SpecificChipViewModelBase
    {
        // 如需要，在此新增系列特定屬性

        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            return base.GetExtendedAttributes();
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);
        }
    }
}
```

### 步驟 4：在 DI 容器中註冊

新增至 `Services/Infrastructure/ServiceCollectionExtensions.cs`：

```csharp
services.AddTransient<<ChipName>ViewModel>(); // <ChipName> 專用 ViewModel
```

### 步驟 5：在系列導航中註冊

更新系列 ViewModel 中的 `ResolveSpecificViewModel` 方法（例如：`ViewModels/Families/MxxxxViewModel.cs`）：

```csharp
private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
{
    return chipName.ToUpper() switch
    {
        "<CHIPNAME>" => _serviceProvider.GetRequiredService<<ChipName>ViewModel>(),
        // ... 其他晶片
        _ => new Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
    };
}
```

### 步驟 6：驗證 View

由於這是 **register-only** 晶片，系統將自動使用 `GenericSpecificChipView`，它承載標準的 `RegisterViewUserControl`。不需要額外的 View 檔案。

DataTemplate 匹配在 `MxxxxView.xaml` 中自動處理：
```xml
<DataTemplate DataType="{x:Type vm:<ChipName>ViewModel}">
    <chips:GenericSpecificChipView />
</DataTemplate>
```

如果找不到明確的 DataTemplate，ContentControl 會回退到通用檢視。

---

## 模式 2：Full Custom 晶片（含 HTML 介面）

當你需要具有 WPF-HTML 同步的自訂 HTML 介面時使用此模式。

遵循模式 1 的所有步驟，再加上：

### 額外步驟 A：建立自訂 UserControl

建立 `Views/Chips/<ChipName>UserControl.xaml`：

```xml
<UserControl x:Class="GmtTestTool.Views.Chips.<ChipName>UserControl"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:local="clr-namespace:GmtTestTool">
    <DockPanel Background="#F8F8F8">
        <Border DockPanel.Dock="Top" Background="#E9E9E9" Padding="10,5">
            <StackPanel Orientation="Horizontal">
                <TextBlock Text="Chip:" FontWeight="Bold" VerticalAlignment="Center"/>
                <TextBlock Text="{Binding ChipName}" FontSize="16" FontWeight="SemiBold"/>
            </StackPanel>
        </Border>

        <!-- 承載標準暫存器檢視 -->
        <local:RegisterViewUserControl DataContext="{Binding RegisterView}" />
    </DockPanel>
</UserControl>
```

### 額外步驟 B：新增 DataTemplate

在 `Views/Families/MxxxxView.xaml` 中新增明確的 DataTemplate：

```xml
<DataTemplate DataType="{x:Type vm:<ChipName>ViewModel}">
    <chips:<ChipName>UserControl />
</DataTemplate>
```

### 額外步驟 C：建立 HTML/JS 介面（選擇性）

僅在晶片需要基於網頁的 UI 同步時才建立 HTML/JS 檔案。
參考 `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` 了解模式。

---

## 快速參考命令

要新增晶片，告訴 AI：

```
新增晶片 M8051AA 到 MXXXX 系列（僅暫存器，不需要 HTML）。
晶片已在 MXXXX.json 中定義。
```

或針對新系列：

```
從 GXXXX.json 新增晶片 G1234AB。
這是新系列（GXXXX），因此如需要請建立系列基礎架構。
僅需暫存器檢視，不需要 HTML。
```

---

## 檢查清單

### Register-Only 晶片
- [ ] 晶片定義存在於系列 JSON 檔案（例如：`MXXXX.json`）
- [ ] 已建立 ViewModel，從適當的基底類別繼承
- [ ] ViewModel 已在 `ServiceCollectionExtensions.cs` 中註冊
- [ ] ViewModel 已新增至 `ResolveSpecificViewModel` switch
- [ ] 建置成功，0 個錯誤

### 需要新系列
- [ ] 系列 JSON 檔案存在於 `chips/` 資料夾
- [ ] 已建立系列基底 ViewModel（例如：`GxxxxViewModelBase.cs`）
- [ ] 已建立系列 ViewModel（例如：`GxxxxViewModel.cs`）
- [ ] 已建立系列 View（例如：`GxxxxView.xaml`）
- [ ] 在 `MainViewModel.cs` 中新增導航邏輯
