---
description: 專家級程式碼簡化，改善可讀性、可維護性和清晰度，而不改變功能
---

# Code Simplifier

這個命令專注於將複雜、糾結或過度工程化的程式碼轉換為乾淨、可讀且「無聊」的程式碼，易於維護。

## 核心原則

### 1. 保留功能（絕對規則）
**絕對不要改變程式碼的行為**。行為必須保持完全相同：
- 相同的輸入 → 相同的輸出
- 相同的副作用
- 相同的錯誤處理行為
- 相同的效能特性（除非明顯改善）

### 2. 專案標準優先
遵循專案中定義的特定標準：
- 參考 `CLAUDE.md` 中的編碼規範
- 使用專案偏好的語法（例如：明確類型 vs var）
- 遵守 MVVM、DI 等架構模式
- 保持與現有程式碼風格一致

### 3. 清晰勝過聰明
「無聊的程式碼是好程式碼」：
- 優先選擇簡單、直接的實作
- 避免過度抽象和設計模式濫用
- 重寫「聰明」或混淆的程式碼
- 追求一眼就能理解的程式碼

## 簡化技術矩陣

### Level 1: 結構簡化

#### 減少巢狀（Guard Clauses）
```csharp
// ❌ 避免：深層巢狀
public void Process(Data data)
{
    if (data != null)
    {
        if (data.IsValid)
        {
            if (data.HasItems)
            {
                // 實際邏輯在第4層
                ProcessItems(data.Items);
            }
        }
    }
}

// ✅ 改善：使用 Guard Clauses
public void Process(Data data)
{
    if (data == null) return;
    if (!data.IsValid) return;
    if (!data.HasItems) return;

    ProcessItems(data.Items);  // 邏輯在第1層
}
```

#### 早期返回（Early Returns）
```csharp
// ❌ 避免：單一出口點導致複雜結構
public string GetStatus()
{
    string result;
    if (IsConnected)
    {
        if (IsAuthenticated)
        {
            result = "Ready";
        }
        else
        {
            result = "Not Authenticated";
        }
    }
    else
    {
        result = "Disconnected";
    }
    return result;
}

// ✅ 改善：早期返回
public string GetStatus()
{
    if (!IsConnected) return "Disconnected";
    if (!IsAuthenticated) return "Not Authenticated";
    return "Ready";
}
```

### Level 2: 消除過度抽象

#### 移除不必要的包裝器
```csharp
// ❌ 避免：無意義的抽象層
public interface IDataProcessor
{
    void Process(Data data);
}

public class DataProcessorWrapper : IDataProcessor
{
    private readonly IDataProcessor _inner;

    public void Process(Data data)
    {
        _inner.Process(data);  // 僅轉發，無附加價值
    }
}

// ✅ 改善：直接使用實際實作
public class DataProcessor
{
    public void Process(Data data)
    {
        // 實際邏輯
    }
}
```

#### 簡化過度泛型化
```csharp
// ❌ 避免：過度泛型
public interface IRepository<T, TKey, TContext>
    where T : IEntity<TKey>
    where TContext : IDbContext
{
    Task<T> GetByIdAsync(TKey id, TContext context);
}

// ✅ 改善：針對實際需求
public interface IChipRepository
{
    Task<Chip> GetByIdAsync(int id);
}
```

### Level 3: 整合邏輯

#### 合併重複檢查
```csharp
// ❌ 避免：重複驗證
public void Save()
{
    if (string.IsNullOrEmpty(Name))
        throw new ValidationException("Name required");
    if (string.IsNullOrEmpty(Name))
        _logger.Warning("Empty name");

    if (Age < 0)
        throw new ValidationException("Invalid age");
    if (Age < 0)
        _logger.Warning("Negative age");
}

// ✅ 改善：統一驗證
public void Save()
{
    var errors = Validate();
    if (errors.Any())
    {
        _logger.Warning("Validation failed: {Errors}", errors);
        throw new ValidationException(errors);
    }
}
```

#### 提取共同模式
```csharp
// ❌ 避免：重複的 try-catch 模式
public async Task Method1()
{
    try { await _service.DoWork1(); }
    catch (Exception ex)
    {
        _logger.Error(ex, "Error in Method1");
        throw;
    }
}

public async Task Method2()
{
    try { await _service.DoWork2(); }
    catch (Exception ex)
    {
        _logger.Error(ex, "Error in Method2");
        throw;
    }
}

// ✅ 改善：提取共用方法
private async Task ExecuteWithLogging(
    Func<Task> action,
    string operationName)
{
    try
    {
        await action();
    }
    catch (Exception ex)
    {
        _logger.Error(ex, "Error in {Operation}", operationName);
        throw;
    }
}

public Task Method1() => ExecuteWithLogging(
    () => _service.DoWork1(),
    nameof(Method1));
```

### Level 4: 改善命名

#### 描述性命名
```csharp
// ❌ 避免：模糊或誤導的名稱
public void DoStuff(List<int> data)
{
    var temp = data.Where(x => x > 0).ToList();
    var result = temp.Sum();
}

// ✅ 改善：清晰的意圖
public void CalculateTotalOfPositiveValues(List<int> values)
{
    var positiveValues = values.Where(v => v > 0).ToList();
    var total = positiveValues.Sum();
}
```

#### 一致的術語
```csharp
// ❌ 避免：混用術語
public class UserManager
{
    public void AddPerson() { }
    public void DeleteUser() { }
    public void UpdateAccount() { }
}

// ✅ 改善：統一術語
public class UserManager
{
    public void AddUser() { }
    public void DeleteUser() { }
    public void UpdateUser() { }
}
```

### Level 5: 分解函數

#### 單一職責原則
```csharp
// ❌ 避免：上帝函數
public void ProcessOrder(Order order)
{
    // 驗證 (20 行)
    // 計算價格 (30 行)
    // 更新庫存 (25 行)
    // 發送通知 (15 行)
    // 記錄日誌 (10 行)
}

// ✅ 改善：分解為小函數
public void ProcessOrder(Order order)
{
    ValidateOrder(order);
    var totalPrice = CalculateTotalPrice(order);
    UpdateInventory(order);
    SendNotification(order);
    LogOrderProcessed(order);
}
```

## 專案特定簡化模式

### WPF/MVVM 簡化

#### 簡化屬性變更通知
```csharp
// ❌ 舊式：手動實作
private string _name;
public string Name
{
    get => _name;
    set
    {
        if (_name != value)
        {
            _name = value;
            OnPropertyChanged(nameof(Name));
            SaveCommand.NotifyCanExecuteChanged();
        }
    }
}

// ✅ 簡化：Source Generator
[ObservableProperty]
[NotifyCanExecuteChangedFor(nameof(SaveCommand))]
private string _name;
```

#### 簡化命令實作
```csharp
// ❌ 舊式：手動實作
public ICommand SaveCommand { get; }

public MainViewModel()
{
    SaveCommand = new RelayCommand(
        execute: () => Save(),
        canExecute: () => CanSave());
}

// ✅ 簡化：Source Generator
[RelayCommand(CanExecute = nameof(CanSave))]
private void Save() { }

private bool CanSave() => /* 條件 */;
```

### 簡化 LINQ 查詢
```csharp
// ❌ 避免：過度複雜
var result = data
    .Where(x => x != null)
    .Select(x => x)
    .Where(x => x.IsActive)
    .Select(x => new { x.Id, x.Name })
    .Where(x => x.Name != null)
    .ToList();

// ✅ 簡化：合併操作
var result = data
    .Where(x => x?.IsActive == true && x.Name != null)
    .Select(x => new { x.Id, x.Name })
    .ToList();
```

## 使用流程

### 步驟 1：分析
在簡化之前，理解：
- 程式碼的真正目的是什麼？
- 為什麼原本寫得這麼複雜？
- 有沒有隱藏的需求或邊界情況？

### 步驟 2：逐步重構
不要一次改太多：
1. 先執行測試（如果有）
2. 進行一個小改動
3. 重新執行測試
4. 重複直到完成

### 步驟 3：驗證
確認簡化後的程式碼：
- [ ] 功能完全相同
- [ ] 測試全部通過
- [ ] 可讀性提升
- [ ] 效能沒有退化

## 何時使用

應用此命令當使用者說：
- 「簡化這段程式碼」
- 「重構以提高可讀性」
- 「清理這個檔案」
- 「讓這段程式碼更簡單」
- 「這段程式碼太複雜了」

## 何時不使用

避免在以下情況簡化：
- ❌ 效能關鍵程式碼（除非有明確的改善）
- ❌ 已有完善測試且運行穩定的舊程式碼
- ❌ 複雜性來自業務需求而非實作
- ❌ 簡化會破壞團隊約定的模式

## 簡化清單

完成簡化後，檢查：
- [ ] 移除了不必要的巢狀
- [ ] 使用了早期返回
- [ ] 消除了無意義的抽象
- [ ] 合併了重複的邏輯
- [ ] 改善了變數和函數命名
- [ ] 分解了過大的函數
- [ ] 保持了原有功能
- [ ] 沒有引入新的 bug

---

**版本**：2.0 (Claude Code Official)
**最後更新**：2026-01-19
**哲學**：「無聊的程式碼是好程式碼」
