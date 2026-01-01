# WPF 設計時預覽資料 (Design-Time Data)

## 概述

本文件說明如何在 WPF XAML Designer 中啟用設計時預覽功能，讓開發者無需執行應用程式就能在 Visual Studio 2022 中即時預覽 UI 佈局和樣式。

## 什麼是設計時預覽？

**設計時預覽 (Design-Time Data)** 是一種在 Visual Studio XAML Designer 中顯示範例資料的技術，讓開發者能夠：

- ✅ 在不執行應用程式的情況下預覽 UI 外觀
- ✅ 即時調整佈局並立即看到效果
- ✅ 驗證 DataTemplate 和樣式是否正確套用
- ✅ 提升開發效率，減少編譯-執行-測試的循環次數

## 為什麼需要設計時預覽？

在 MVVM 架構中，UI 控制項通常透過資料綁定 (Data Binding) 來顯示內容。在設計時，ViewModel 的集合通常是空的，導致：

❌ Designer 中看不到任何內容
❌ 無法預覽 ItemTemplate 的實際效果
❌ 需要執行應用程式才能看到 UI 外觀
❌ 調整佈局效率低下

透過設計時資料，可以在 Designer 中填充範例資料，解決上述問題。

## 技術原理

### 核心概念

WPF 提供兩種機制來區分「設計時」和「執行時」：

1. **XAML 層級**：使用 `d:` 命名空間前綴的屬性
   - `xmlns:d="http://schemas.microsoft.com/expression/blend/2008"`
   - `mc:Ignorable="d"` - 告訴執行時引擎忽略所有 `d:` 屬性

2. **程式碼層級**：使用 `DesignerProperties.GetIsInDesignMode()`
   - 設計時返回 `true`
   - 執行時返回 `false`

### 工作流程

```
┌─────────────────────────────────────────────────────────────┐
│                     Visual Studio 2022                      │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  開啟 XAML 檔案                                              │
│       ↓                                                     │
│  XAML Designer 啟動                                          │
│       ↓                                                     │
│  建立 ViewModel 實例（用於預覽）                              │
│       ↓                                                     │
│  檢測到 DesignerProperties.GetIsInDesignMode() = true        │
│       ↓                                                     │
│  執行設計時資料初始化程式碼                                    │
│       ↓                                                     │
│  填充範例資料到集合 (例如 MonitoredFields)                     │
│       ↓                                                     │
│  套用 DataTemplate 並渲染 UI                                 │
│       ↓                                                     │
│  顯示預覽畫面 ✅                                              │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

## 實現方法

### 方法 1：ViewModel 中添加設計時資料（本專案採用）

#### 步驟 1：在 ViewModel 中偵測設計時模式

```csharp
using System.ComponentModel;

public class TaggedFieldsViewModel : ObservableObject
{
    public ObservableCollection<RegisterItemViewModel> MonitoredFields { get; } = new();

    public TaggedFieldsViewModel(ILogger logger)
    {
        _logger = logger;

        // 設計時資料 (只在 Designer 中使用)
        if (DesignerProperties.GetIsInDesignMode(new System.Windows.DependencyObject()))
        {
            // 建立範例資料
            LoadDesignTimeData();
        }
    }

    private void LoadDesignTimeData()
    {
        for (int i = 0; i < 5; i++)
        {
            var dummyField = new FieldModel
            {
                Name = $"範例欄位 {i + 1}",
                Description = $"這是第 {i + 1} 個設計時預覽欄位",
                NumericValue = (uint)(i * 10),
                BitOffset = 0,
                BitWidth = 8,
                Tag = $"DEMO_TAG_{i}"
            };

            var dummyRegister = new RegisterModel
            {
                Name = $"範例暫存器 {i + 1}",
                AddressOffset = (uint)(0x1000 + i * 4),
                Value = (uint)(0x12345678 + i)
            };

            MonitoredFields.Add(RegisterItemViewModel.FromField(dummyField, dummyRegister, _logger));
        }
    }
}
```

#### 步驟 2：XAML 中設定設計時 DataContext

```xaml
<UserControl x:Class="GmtTestTool.TaggedFields.TaggedFieldsView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
             xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
             xmlns:local="clr-namespace:GmtTestTool.TaggedFields"
             mc:Ignorable="d"
             d:DataContext="{d:DesignInstance Type=local:TaggedFieldsViewModel}">

    <!-- UI 元素會自動使用設計時資料 -->
    <GroupBox Header="監控欄位">
        <StackPanel>
            <ContentPresenter Content="{Binding MonitoredFields[0]}"
                              ContentTemplate="{StaticResource SimpleFieldNodeTemplate}" />
            <!-- 更多欄位... -->
        </StackPanel>
    </GroupBox>
</UserControl>
```

**關鍵屬性說明**：
- `d:DataContext="{d:DesignInstance Type=local:TaggedFieldsViewModel}"`
  - 告訴 Designer 使用 `TaggedFieldsViewModel` 作為設計時資料上下文
  - Designer 會建立該 ViewModel 的實例，觸發建構函式中的設計時資料載入

### 方法 2：使用 XAML 中的 `d:ContentTemplate`（參考專案採用）

在 `@D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool` 專案中使用的方法：

```xaml
<ContentControl Content="{Binding M8421SpeedCurveModeVar}"
                ContentTemplateSelector="{StaticResource NameItemTemplateSelector}"
                d:ContentTemplate="{StaticResource NameItemVariableModel}" />
```

**說明**：
- `ContentTemplateSelector` - 執行時使用（根據資料類型動態選擇樣板）
- `d:ContentTemplate` - 設計時使用（固定使用特定樣板以便預覽）

## 使用方式

### 在 Visual Studio 2022 中預覽

1. **開啟 XAML 檔案**
   - 在 Solution Explorer 中雙擊 `TaggedFields\TaggedFieldsView.xaml`

2. **啟用 Designer 視圖**
   - **方法 1**：視窗底部或側邊應該會自動顯示 Designer
   - **方法 2**：按快捷鍵 `Ctrl+\, D` 或選擇 **View** → **Designer**

3. **選擇視圖模式**（視窗頂部工具列）
   - **Split View** (分割視圖) - 同時顯示 XAML 和設計畫面 ✅ 推薦
   - **Design View** (設計視圖) - 只顯示設計畫面
   - **XAML View** (程式碼視圖) - 只顯示 XAML

4. **查看預覽內容**
   - Designer 會顯示 5 個範例欄位
   - 每個欄位會套用 `SimpleFieldNodeTemplate` 樣板
   - 修改 XAML 佈局時會即時更新預覽

### 即時編輯體驗

當您修改 XAML 時，Designer 會立即反映變更：

```xaml
<!-- 調整 Margin -->
<StackPanel Margin="10">  <!-- Designer 立即顯示 10px 邊距 -->

<!-- 改變對齊方式 -->
<StackPanel HorizontalAlignment="Center">  <!-- Designer 立即置中顯示 -->

<!-- 改變方向 -->
<StackPanel Orientation="Horizontal">  <!-- Designer 改為水平排列 -->
```

## 注意事項與最佳實踐

### ✅ DO（建議做法）

1. **只在設計時載入範例資料**
   ```csharp
   if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
   {
       // 設計時資料載入
   }
   ```

2. **建立足夠數量的範例資料**
   - 至少建立 3-5 筆資料以便測試排版
   - 涵蓋不同長度的文字以測試換行和截斷

3. **使用真實的資料結構**
   - 範例資料應該與執行時資料結構完全一致
   - 包含所有必要的屬性初始化

4. **提供有意義的範例值**
   ```csharp
   Name = $"範例欄位 {i + 1}",  // 有意義的名稱
   NumericValue = (uint)(i * 10),  // 不同的數值
   ```

### ❌ DON'T（避免做法）

1. **不要在執行時載入設計時資料**
   ```csharp
   // ❌ 錯誤：沒有檢查設計時模式
   public MyViewModel()
   {
       MonitoredFields.Add(new DummyData());  // 執行時也會載入！
   }
   ```

2. **不要依賴設計時資料進行業務邏輯**
   - 設計時資料僅供視覺預覽
   - 不應該被執行時程式碼使用

3. **不要過度複雜化設計時資料**
   - 避免在設計時資料中呼叫外部 API
   - 避免複雜的資料處理邏輯

### ⚠️ 常見問題

**Q1：Designer 顯示空白，沒有看到範例資料？**

可能原因：
1. ViewModel 建構函式需要無法在設計時提供的參數
   - **解決**：使用預設值或建立設計時專用的建構函式
2. XAML 中缺少 `d:DataContext` 屬性
   - **解決**：添加 `d:DataContext="{d:DesignInstance Type=...}"`
3. 建置失敗導致 Designer 無法載入類型
   - **解決**：執行 `dotnet build` 確認無編譯錯誤

**Q2：設計時資料在執行時也出現了？**

檢查是否正確使用 `DesignerProperties.GetIsInDesignMode()`：
```csharp
// ✅ 正確
if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
{
    LoadDesignTimeData();
}

// ❌ 錯誤：缺少條件判斷
LoadDesignTimeData();  // 執行時也會載入！
```

**Q3：修改 ViewModel 後 Designer 沒有更新？**

1. 重新建置專案：`dotnet build`
2. 關閉並重新開啟 XAML 檔案
3. 如果還是不行，重啟 Visual Studio

## 效能考量

設計時資料的載入只發生在 Designer 中，不會影響應用程式執行效能：

| 情境 | 設計時資料是否載入 | 效能影響 |
|------|-------------------|---------|
| VS Designer 開啟 XAML | ✅ 是 | 無（僅 Designer） |
| 執行應用程式 | ❌ 否 | 無影響 |
| 發布的應用程式 | ❌ 否 | 無影響 |

## 參考範例

### 本專案實作

- **檔案**：`TaggedFields/TaggedFieldsViewModel.cs`
- **行數**：33-58
- **方法**：ViewModel 中使用 `DesignerProperties.GetIsInDesignMode()`

### 參考專案實作

- **專案**：`@D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool`
- **檔案**：`MXXXX\Views\M8421\M8421SpeedCurve.xaml`
- **行數**：21, 29, 203 等
- **方法**：XAML 中使用 `d:ContentTemplate`

## 延伸閱讀

- [Microsoft 官方文件：Design-time data with the XAML Designer](https://learn.microsoft.com/en-us/visualstudio/xaml-tools/xaml-designtime-data)
- [WPF MVVM Design-Time Data](https://www.wpftutorial.net/DesignTimeData.html)
- [DesignerProperties.GetIsInDesignMode Method](https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.designerproperties.getisindesignmode)

## 修訂歷史

| 日期 | 版本 | 說明 |
|------|------|------|
| 2026-01-01 | 1.0 | 初始版本，記錄 TaggedFieldsView 設計時預覽實作 |
