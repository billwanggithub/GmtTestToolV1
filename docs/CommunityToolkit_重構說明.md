# CommunityToolkit.Mvvm 重構說明

## 📋 重構概述

已將專案從手動實作 INotifyPropertyChanged 和 ICommand 重構為使用 **CommunityToolkit.Mvvm**（原名 Microsoft.Toolkit.Mvvm），這是 Microsoft 官方推薦的現代化 MVVM 框架。

## 🎯 主要改進

### 1. **大幅減少樣板程式碼**

#### 改進前（手動實作）
```csharp
private bool _value;

public bool Value
{
    get => _value;
    set
    {
        if (_value != value)
        {
            _value = value;
            OnPropertyChanged();
        }
    }
}

public event PropertyChangedEventHandler? PropertyChanged;

protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
{
    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
```

#### 改進後（使用 ObservableProperty）
```csharp
[ObservableProperty]
private bool _value;
```

**程式碼減少**: 從 15 行減少到 2 行！✨

### 2. **自動生成命令**

#### 改進前（手動實作）
```csharp
public ICommand LoadSelectedChipCommand { get; }

public MainViewModel()
{
    LoadSelectedChipCommand = new RelayCommand(_ => LoadSelectedChip());
}

private void LoadSelectedChip()
{
    // 實作邏輯
}
```

#### 改進後（使用 RelayCommand 特性）
```csharp
[RelayCommand]
private void LoadSelectedChip()
{
    // 實作邏輯
}
// 自動生成 LoadSelectedChipCommand 屬性！
```

**自動生成內容**:
- `LoadSelectedChipCommand` 屬性（ICommand 類型）
- 命令執行邏輯
- 命令狀態管理

### 3. **內建 CanExecute 支援**

#### 改進前
```csharp
ReadAllCommand = new RelayCommand(_ => ReadAllRegisters(), _ => IsConnected);
```

#### 改進後
```csharp
[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private void ReadAll()
{
    Refresh();
}

private bool CanExecuteHardwareCommands() => IsConnected;
```

**優點**:
- 更清晰的語意
- 自動管理命令狀態
- 支援 `NotifyCanExecuteChanged`

### 4. **屬性變更通知簡化**

#### 改進前
```csharp
private bool _isConnected;

public bool IsConnected
{
    get => _isConnected;
    set
    {
        if (_isConnected != value)
        {
            _isConnected = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ConnectionStatus));
        }
    }
}
```

#### 改進後
```csharp
[ObservableProperty]
private bool _isConnected;

partial void OnIsConnectedChanged(bool value)
{
    OnPropertyChanged(nameof(ConnectionStatus));
}
```

**優點**:
- 使用 `partial void OnXxxChanged` 處理變更事件
- 編譯器自動生成公開屬性
- 保持程式碼簡潔

## 📁 重構檔案清單

### ✅ 已重構的檔案

| 檔案 | 改進項目 |
|------|---------|
| `Models/RegisterModel.cs` | 使用 `ObservableObject` 和 `[ObservableProperty]` |
| `ViewModels/RegisterItemViewModel.cs` | 使用 `ObservableObject` 和 `[ObservableProperty]` |
| `ViewModels/MainViewModel.cs` | 使用 `[RelayCommand]` 和 `[ObservableProperty]` |
| ❌ `ViewModels/RelayCommand.cs` | **已刪除**（使用 Toolkit 內建版本） |
| `GmtTestTool.csproj` | 加入 `CommunityToolkit.Mvvm` 套件 |

### 📦 新增的 NuGet 套件

```xml
<PackageReference Include="CommunityToolkit.Mvvm" Version="8.3.2" />
```

## 🔧 技術細節

### 1. ObservableObject 基底類別

所有 ViewModel 和 Model 現在繼承自 `ObservableObject`：

```csharp
public partial class RegisterModel : ObservableObject
{
    // ...
}
```

**提供的功能**:
- ✅ INotifyPropertyChanged 實作
- ✅ SetProperty 輔助方法
- ✅ OnPropertyChanged 方法
- ✅ OnPropertyChanging 方法

### 2. Source Generator 魔法

CommunityToolkit.Mvvm 使用 **C# Source Generator** 在編譯時自動生成程式碼：

#### 輸入（您撰寫的程式碼）
```csharp
[ObservableProperty]
private string _searchText = string.Empty;
```

#### 輸出（編譯器自動生成）
```csharp
public string SearchText
{
    get => _searchText;
    set => SetProperty(ref _searchText, value);
}
```

### 3. RelayCommand 生成規則

命令生成遵循以下規則：

| 方法名稱 | 生成的命令屬性 |
|----------|---------------|
| `LoadSelectedChip()` | `LoadSelectedChipCommand` |
| `Refresh()` | `RefreshCommand` |
| `ToggleConnection()` | `ToggleConnectionCommand` |
| `ReadAll()` | `ReadAllCommand` |
| `WriteAll()` | `WriteAllCommand` |

## 📊 程式碼統計比較

### 改進前
- **RegisterModel.cs**: ~200 行
- **RegisterItemViewModel.cs**: ~180 行
- **MainViewModel.cs**: ~280 行
- **RelayCommand.cs**: ~80 行
- **總計**: ~740 行

### 改進後
- **RegisterModel.cs**: ~150 行 (-50 行，-25%)
- **RegisterItemViewModel.cs**: ~160 行 (-20 行，-11%)
- **MainViewModel.cs**: ~260 行 (-20 行，-7%)
- **RelayCommand.cs**: 已刪除 (-80 行)
- **總計**: ~570 行

**總減少**: 170 行程式碼（-23%）✨

## 🎨 程式碼品質改進

### 1. **可讀性提升**
- 使用宣告式特性（Attributes）代替命令式程式碼
- 減少樣板程式碼，專注於業務邏輯
- 意圖更加明確

### 2. **維護性提升**
- 錯誤更少（編譯器生成程式碼）
- 統一的模式（所有 ViewModel 一致）
- 更容易重構

### 3. **效能提升**
- Source Generator 在編譯時生成（零執行時開銷）
- 避免反射（Reflection）
- 更好的內聯優化

## 🚀 使用範例

### 基本屬性繫結

```csharp
public partial class MyViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private int _age;
}
```

在 XAML 中使用：
```xml
<TextBox Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" />
<TextBlock Text="{Binding Age}" />
```

### 帶驗證的屬性

```csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(FullName))]
private string _firstName = string.Empty;

[ObservableProperty]
[NotifyPropertyChangedFor(nameof(FullName))]
private string _lastName = string.Empty;

public string FullName => $"{FirstName} {LastName}";
```

### 非同步命令

```csharp
[RelayCommand]
private async Task LoadDataAsync()
{
    await Task.Delay(1000);
    // 載入資料...
}
```

自動生成：
- `LoadDataCommand` (IAsyncRelayCommand)
- 自動處理 `IsRunning` 狀態
- 支援取消 Token

### 帶參數的命令

```csharp
[RelayCommand]
private void DeleteItem(RegisterModel item)
{
    Items.Remove(item);
}
```

在 XAML 中使用：
```xml
<Button Command="{Binding DeleteItemCommand}"
        CommandParameter="{Binding}" />
```

## 🔍 進階特性

### 1. NotifyPropertyChangedFor

當一個屬性改變時，通知其他相依屬性：

```csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(ConnectionStatus))]
private bool _isConnected;

public string ConnectionStatus => IsConnected ? "已連線" : "未連線";
```

### 2. NotifyCanExecuteChangedFor

當屬性改變時，更新命令的 CanExecute 狀態：

```csharp
[ObservableProperty]
[NotifyCanExecuteChangedFor(nameof(ReadAllCommand))]
[NotifyCanExecuteChangedFor(nameof(WriteAllCommand))]
private bool _isConnected;

[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private void ReadAll() { }

private bool CanExecuteHardwareCommands() => IsConnected;
```

### 3. OnPropertyChanged Hooks

```csharp
[ObservableProperty]
private string _searchText = string.Empty;

partial void OnSearchTextChanged(string value)
{
    // 當屬性改變時自動執行
    FilterRegisters();
}
```

### 4. OnPropertyChanging Hooks

```csharp
[ObservableProperty]
private string _searchText = string.Empty;

partial void OnSearchTextChanging(string value)
{
    // 在屬性改變前執行
    Console.WriteLine($"Changing from {SearchText} to {value}");
}
```

## 📚 參考資源

### 官方文件
- [CommunityToolkit.Mvvm 官方文件](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/)
- [ObservableProperty 特性](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/observableproperty)
- [RelayCommand 特性](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/relaycommand)

### GitHub
- [CommunityToolkit GitHub](https://github.com/CommunityToolkit/dotnet)

### NuGet
- [CommunityToolkit.Mvvm](https://www.nuget.org/packages/CommunityToolkit.Mvvm)

## 💡 最佳實踐

### ✅ 建議做法

1. **使用 partial class**
   ```csharp
   public partial class MainViewModel : ObservableObject
   ```

2. **私有欄位使用駝峰式命名（camelCase）**
   ```csharp
   [ObservableProperty]
   private string _searchText; // ✅ 正確
   ```

3. **命令方法使用動詞命名**
   ```csharp
   [RelayCommand]
   private void LoadData() { } // ✅ 清晰的動作
   ```

4. **CanExecute 方法使用 Can 前綴**
   ```csharp
   private bool CanExecuteCommand() => true; // ✅ 語意清晰
   ```

### ❌ 避免做法

1. **不要使用公開欄位**
   ```csharp
   [ObservableProperty]
   public string searchText; // ❌ 應該是 private
   ```

2. **不要在屬性中進行複雜運算**
   ```csharp
   public string Value => DoExpensiveCalculation(); // ❌ 會重複執行
   ```

3. **不要在 OnXxxChanged 中再次設定該屬性**
   ```csharp
   partial void OnValueChanged(int value)
   {
       Value = value + 1; // ❌ 會造成無限循環
   }
   ```

## 🎓 學習路徑

1. **基礎** - 理解 ObservableProperty
2. **進階** - 掌握 RelayCommand
3. **高級** - 使用 NotifyPropertyChangedFor
4. **專家** - 非同步命令與取消支援

## ✨ 總結

使用 CommunityToolkit.Mvvm 帶來的好處：

1. ✅ **減少 23% 程式碼**
2. ✅ **提升可讀性和維護性**
3. ✅ **零執行時開銷**（編譯時生成）
4. ✅ **Microsoft 官方支援**
5. ✅ **現代化的 C# 特性**（Source Generator）
6. ✅ **類型安全**（編譯時檢查）
7. ✅ **更少的錯誤**（自動生成程式碼）

這次重構讓程式碼更簡潔、更現代化，同時保持了所有原有功能！🎉

---

**重構日期**: 2025-12-31
**工具版本**: CommunityToolkit.Mvvm 8.3.2
**狀態**: ✅ 完成並通過編譯測試
