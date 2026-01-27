# GmtTestTool 晶片初始化與啟動系統分析及優化計劃

> **文檔版本**: v1.0  
> **建立日期**: 2026-01-24  
> **作者**: Claude (AI Assistant)  
> **目的**: 全面分析應用程式啟動流程、晶片載入機制,並提出系統性優化建議

---

## 📚 目錄

1. [啟動流程完整分析](#1-啟動流程完整分析)
2. [現況實作詳解](#2-現況實作詳解)
3. [優化計劃](#3-優化計劃)
4. [實施建議](#4-實施建議)

---

## 1. 啟動流程完整分析

### 1.1 應用程式啟動順序 (流程圖)

```
User 啟動應用
    ↓
App.xaml.cs::OnStartup()
    ├─ 1. 單實例檢查 (Mutex)
    ├─ 2. SetupGlobalExceptionHandling()
    ├─ 3. InitializeRegistry()
    ├─ 4. RegisterGlobalKeys()
    ├─ 5. BuildServiceProvider() (DI 容器建立)
    │   ├─ ChipStateService 初始化
    │   │   └─ 讀取 appsettings.json + Registry → CurrentChipName
    │   └─ UsbConnectionViewModel 初始化
    │       └─ 啟動 USB 裝置監控
    ├─ 6. Show MainWindow
    │   └─ MainViewModel.InitializeAsync()
    │       ├─ OpenConsole() (開啟控制台)
    │       ├─ PerformStartupFlowAsync()
    │       │   ├─ 等待 USB InitialDetectionTask (500-1500ms)
    │       │   ├─ 等待 FirmwareVersion (200-500ms)
    │       │   ├─ CheckForFirmwareUpdateAsync()
    │       │   └─ HardwareInitialization (100-300ms)
    │       └─ RouteToChipFamilyAsync()
    │           ├─ 讀取 appsettings.json::chipFamily
    │           ├─ 創建對應的 FamilyViewModel
    │           │   ├─ MXXXX → MxxxxViewModel
    │           │   ├─ GXXXX → GxxxxViewModel
    │           │   └─ Other → GenericChipFamilyViewModel
    │           └─ FamilyViewModel.InitializeAsync()
    │               ├─ LoadDefinitions(familyName) (50-100ms)
    │               ├─ 建立 AvailableChips 列表
    │               ├─ 讀取 ChipStateService.CurrentChipName
    │               └─ 自動選擇晶片 (如果適用)
    │                   └─ SelectChipByNameAsync()
    │                       └─ LoadChipDefinition()
    │                           └─ 建構 Register Tree (100-300ms)
    └─ 顯示主介面給用戶
```

### 1.2 關鍵路徑時間分析

| 階段 | 主要操作 | 預估時間 | 阻塞性 |
|:---|:---|:---:|:---:|
| **1. App Startup** | Mutex 檢查、Registry 初始化 | <50ms | 是 |
| **2. DI Container** | 服務註冊與實例化 | 100-200ms | 是 |
| **3. USB Detection** | HID 裝置掃描與連接 | 500-1500ms | 是 |
| **4. Firmware Query** | 透過 I2C/UART 讀取版本 | 200-500ms | 是 |
| **5. Chip Definition Loading** | 讀取並解析 JSON 檔案 | 50-100ms | 是 |
| **6. Register Tree Build** | 建構暫存器樹狀結構 | 100-300ms | 是 |
| **總計** | - | **1.0-2.7秒** | - |

> **注意**: 實際時間會因硬體連接狀態、JSON 檔案大小和系統負載而異。

---

## 2. 現況實作詳解

### 2.1 晶片選擇優先級邏輯

#### 2.1.1 ChipStateService 初始化

**檔案**: `Services/Data/ChipStateService.cs`

**現況程式碼**:
```csharp
public ChipStateService(IRegistryCacheService registryCache, IOperationModeService operationModeService)
{
    _registryCache = registryCache;
    _operationModeService = operationModeService;

    // 初始化邏輯：優先順序 appsettings.json > 註冊表 > null
    
    // 1. 優先使用 appsettings.json 的 chipName
    var settings = SystemSettings.Load();
    if (!string.IsNullOrEmpty(settings.ChipName))
    {
        _currentChipName = settings.ChipName;  // ✅ 最高優先級
    }
    // 2. 找不到才查註冊表 (若非 UserMode)
    else if (_operationModeService.CurrentMode != OperationMode.UserMode)
    {
        _currentChipName = _registryCache.GetValue<string?>("LastSelectedChip", null);
    }
    // 3. 都沒有設為 null
    else
    {
        _currentChipName = null;  // 用戶必須手動選擇
    }
}
```

#### 2.1.2 優先級決策流程圖

```
┌─────────────────────────────────────────┐
│   應用程式啟動 (ChipStateService 初始化)   │
└────────────────┬────────────────────────┘
                 │
                 ▼
      ┌──────────────────────┐
      │ 讀取 appsettings.json      │
      │ chipName 欄位         │
      └──────┬───────────────┘
             │
             ▼
    ┌────────────────────┐
    │ chipName 是否存在?  │
    └────┬───────────┬───┘
         │ YES       │ NO
         ▼           ▼
   ┌──────────┐  ┌─────────────────────┐
   │ 使用該值  │  │ 檢查 OperationMode   │
   │ (最高優先)│  └────┬───────────┬────┘
   └──────┬───┘       │ UserMode  │ Engineering/BackDoor
          │           ▼           ▼
          │     ┌──────────┐  ┌──────────────────┐
          │     │ 設為 null │  │ 讀取 Registry     │
          │     │ (等待手動)│  │ LastSelectedChip  │
          │     └─────┬────┘  └────┬─────────────┘
          │           │             │
          └───────────┴─────────────┴──────────────┐
                                                    │
                                                    ▼
                                     ┌──────────────────────────┐
                                     │ 設定 CurrentChipName      │
                                     │ (可能為 null)             │
                                     └──────────────────────────┘
```

