# 📝 技術備忘錄：M8322CA 暫存器檢視整合架構

## 1. 導航模式：ViewModel-First
本專案採用 **ViewModel-First** 導航模式來整合 `RegisterView` 模組，以達到邏輯與 UI 的深度解耦。

### 核心機制
*   **容器化 (Containerization)**：`M8322caViewModel` 作為父容器，透過建構子注入並持有 `RegisterViewViewModel` 的實例。
*   **視圖映射 (DataTemplate)**：在資源字典中定義 `DataType` 與 `UserControl` 的對應關係。WPF 會根據 ViewModel 的類型自動渲染對應的 UI 元件。
*   **動態加載 (ContentControl)**：UI 中使用 `ContentControl` 綁定 ViewModel 實例，作為視圖切換的占位符。

### 優點
*   **狀態持久化 (State Persistence)**：切換分頁時，ViewModel 實例不會被銷毀，保留了暫存器的搜尋關鍵字、展開狀態與歷史紀錄。
*   **DI 友善**：方便透過相依注入 (DI) 傳遞硬體通訊服務。

## 2. 數據與硬體同步機制 (Synchronized State)
確保 `RegisterView` 與 `M8322ca` 主介面（如控制儀表板、參數設定）數據一致性的三大關鍵：

### A. 單一數據源 (Single Source of Truth)
*   **記憶體共享**：兩個 ViewModel 在初始化時，其內部的暫存器模型 (Register Model) 指向相同的記憶體位址。
*   **連動更新**：當在「暫存器分頁」修改某個 Bit 時，由於實作了 `INotifyPropertyChanged`，所有綁定到該位元的 UI 元件（無論在哪個分頁）都會同步更新。

### B. Singleton 服務層
*   **硬體存取鎖定**：所有的暫存器讀寫皆透過單例 (Singleton) 的 `IHardwareInterface` 執行，並由 `SemaphoreSlim` 確保序列化存取，預防 I2C/UART 匯流排衝突。

### C. 訊息傳遞 (IMessenger)
*   對於跨模組的複雜邏輯（例如：修改某個暫存器後需要觸發主介面的重新校正計算），使用 `CommunityToolkit.Mvvm` 的 `WeakReferenceMessenger` 進行鬆耦合通訊。

## 4. 實作規範 (Implementation Guidelines)

### XAML 結構範例
```xml
<!-- 在 TabControl 中使用 ContentControl -->
<TabItem Header="Register View">
    <ContentControl Content="{Binding RegisterViewModel}" />
</TabItem>
```

### ViewModel 結構範例
```csharp
public partial class M8322caViewModel : ObservableObject 
{
    [ObservableProperty] 
    private RegisterViewViewModel _registerViewModel;

    public M8322caViewModel(RegisterViewViewModel regVM) 
    {
        _registerViewModel = regVM;
        // 初始化載入特定的晶片定義 (M8322CA)
    }
}
```

## 5. 可維護性目標
*   **模組化**：`RegisterView` 模組不依賴 `M8322ca` 任何邏輯，可自由抽換至其他晶片專案。
*   **可測試性**：可透過 `MockHardwareService` 單獨對 `RegisterViewViewModel` 進行自動化單元測試，模擬暫存器讀寫失敗等邊界情況。
