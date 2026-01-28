# MainWindow 快速參考指南

**版本**: v1.1
**建立日期**: 2026-01-28
**適用範圍**: GmtTestTool v3.7.0+

---

## 📖 目錄

1. [核心概念](#核心概念)
2. [Commands 速查表](#commands-速查表)
3. [Visibility 控制屬性](#visibility-控制屬性)
4. [選單結構快速對照](#選單結構快速對照)
5. [狀態列元素](#狀態列元素)
6. [熱鍵綁定](#熱鍵綁定)
7. [子視窗管理](#子視窗管理)
8. [常用模式判斷邏輯](#常用模式判斷邏輯)

---

## 核心概念

### 架構角色

MainViewModel 是應用程式的 **Shell Router（外殼路由器）**：
- 不負責具體業務邏輯（委派給 Family ViewModels）
- 負責視窗管理、模式控制、全域導航
- 協調 USB 連線、韌體更新、操作模式切換

### MVVM 架構

```
MainWindow (View)
    ↓ DataContext
MainViewModel (ViewModel)
    ↓ Routes to
CurrentFamilyViewModel (IChipFamilyViewModel)
    ↓ Contains
RegisterViewViewModel (Core Engine)
```

---

## Commands 速查表

### 系統生命週期

| Command | 觸發時機 | 用途 |
|---------|---------|------|
| `InitializeCommand` | Window.Loaded | 啟動應用程式（USB 偵測、硬體初始化、晶片路由） |
| `CleanupCommand` | Window.Closing | 清理資源（關閉子視窗、恢復系統休眠） |

### 模式切換

| Command | 熱鍵 | 切換邏輯 |
|---------|------|---------|
| `ToggleBackDoorModeCommand` | `Ctrl+Shift+Alt+F11` | UserMode ↔ BackDoorMode |
| `ToggleEngineeringModeCommand` | `Ctrl+Shift+Alt+F1` | UserMode ↔ EngineeringMode |

### 視窗開啟

| Command | 對應視窗 | Visibility 控制 |
|---------|---------|----------------|
| `OpenConsoleCommand` | ConsoleWindow | 所有模式 |
| `OpenChipsEditorCommand` | ChipsEditorWindow | `ShowModeSensitiveMenu` |
| `OpenRegisterViewCommand` | RegisterViewWindow | `IsChipSelectionVisible` |
| `OpenUsbConnectionCommand` | UsbConnectionWindow | `IsEngineeringMode` |
| `OpenI2cTestCommand` | I2cTestWindow | `ShowI2cTest` |
| `OpenUartTestCommand` | UartTestWindow | `ShowUartTests` |
| `OpenUartCdcCommand` | UartCdcWindow | `ShowUartTests` |
| `OpenHidTestCommand` | HidTestWindow | `IsEngineeringMode` |
| `OpenPwmTestCommand` | PwmTestWindow | `ShowPwmTest` |
| `OpenGpioTestCommand` | GpioTestWindow | `ShowGpioTest` |
| `OpenFirmwareUpdateCommand` | FirmwareUpdateWindow | 所有模式 |
| `OpenPlotTestCommand` | PlotTestWindow | `IsEngineeringMode` |
| `OpenM8322caTestCommand` | M8322caTestWindow | `Collapsed` (已停用) |
| `OpenUartHidApiTestCommand` | UartHidApiTestWindow | `IsEngineeringMode` |
| `OpenMxxxxApiTestCommand` | MxxxxApiTestWindow | `IsEngineeringMode` |

### 檔案操作

| Command | 功能 | Visibility 控制 |
|---------|------|----------------|
| `LoadFileCommand` | 載入暫存器定義檔 | `ShowModeSensitiveMenu` |
| `EncryptFileCommand` | 加密檔案 (AES/XOR) | `IsEngineeringMode` |
| `DecryptFileCommand` | 解密檔案 (自動偵測) | `IsEngineeringMode` |
| `CurrentFamilyViewModel.SaveSnapshotCommand` | 儲存配置快照 | 所有模式 |
| `CurrentFamilyViewModel.LoadSnapshotCommand` | 載入配置快照 | 所有模式 |

### 其他

| Command | 功能 | Visibility 控制 |
|---------|------|----------------|
| `PreviewLayoutCommand` | 預覽並匯出 XAML 佈局 | `IsBackDoorOrEngineeringMode` |
| `FinalizeUpdateCommand` | 完成韌體更新並解鎖系統 | 韌體更新成功時 |

---

## Visibility 控制屬性

### 基礎模式屬性

| 屬性 | 定義 | 用途 |
|------|------|------|
| `IsBackDoorOrEngineeringMode` | `CurrentMode != UserMode` | BackDoor/Engineering 共用功能 |
| `IsEngineeringMode` | `CurrentMode == EngineeringMode` | Engineering 專屬功能 |

### 晶片系列屬性

| 屬性 | 定義 | 用途 |
|------|------|------|
| `IsGxxxxChipSelected` | `CurrentFamilyViewModel is GxxxxViewModel` | 判斷是否為 GXXXX 系列 |

### 組合控制屬性（關鍵差異點）

| 屬性 | 定義 | GXXXX 邏輯 | 其他晶片邏輯 |
|------|------|-----------|-------------|
| `ShowModeSensitiveMenu` | `IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode` | **只在 Engineering 顯示** | BackDoor/Engineering 都顯示 |
| `ShowI2cTest` | `IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode` | **所有模式都顯示** | BackDoor/Engineering 顯示 |
| `ShowGpioTest` | `IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode` | **所有模式都顯示** | BackDoor/Engineering 顯示 |
| `ShowUartTests` | 複雜邏輯（見下方） | **只在 Engineering 顯示** | MXXXX: BackDoor/Engineering<br>其他: BackDoor/Engineering |
| `ShowPwmTest` | `IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode` | **只在 Engineering 顯示** | BackDoor/Engineering 顯示 |

#### ShowUartTests 詳細邏輯

```csharp
public bool ShowUartTests
{
    get
    {
        // GXXXX: 只在 Engineering Mode 顯示
        if (IsGxxxxChipSelected)
            return ShowGxxxxEngineeringMenu;
        
        // MXXXX: BackDoor/Engineering 都顯示
        if (CurrentFamilyViewModel is MxxxxViewModel)
            return IsBackDoorOrEngineeringMode;
        
        // 其他晶片: BackDoor/Engineering 都顯示
        return IsBackDoorOrEngineeringMode;
    }
}
```

### Chip Selection 控制

| 屬性 | 定義 | 邏輯說明 |
|------|------|---------|
| `IsChipSelectionVisible` | 複雜邏輯 | **優先級**:<br>1. GXXXX 多晶片模式 → 隱藏<br>2. BackDoor/Engineering → 顯示<br>3. MXXXX User 模式 → 隱藏 |
| `IsChipSelectionEnabled` | `!(CurrentFamilyViewModel is GxxxxViewModel gvm && gvm.IsMultiChipMode)` | GXXXX 多晶片模式停用 ComboBox |

---

## 選單結構快速對照

### File 選單

```
File(_F)
├─ Load Register Definition(_O)...              [ShowModeSensitiveMenu]
├─ ────────────────────────────────             [ShowModeSensitiveMenu]
├─ Security Tools                               [IsEngineeringMode]
│  ├─ Encrypt File...
│  ├─ Decrypt File...
│  ├─ ──────────────
│  └─ Encryption Mode
│     ├─ AES (Advanced)           [Checkable]
│     └─ XOR (Stream)             [Checkable]
├─ ────────────────────────────────
├─ 儲存配置(_S)...
└─ 載入配置(_L)...
```

### Tools 選單

```
Tools
├─ View & Edit                                  [ShowModeSensitiveMenu]
│  ├─ Register View
│  └─ Chips Editor
├─ ────────────────────────────────             [ShowModeSensitiveMenu]
├─ Communication
│  ├─ USB Connection                            [IsEngineeringMode]
│  ├─ I2C Test                                  [ShowI2cTest]
│  ├─ UART Test (HID)                           [ShowUartTests]
│  ├─ UART Test (CDC)                           [ShowUartTests]
│  └─ HID Test                                  [IsEngineeringMode]
├─ ────────────────────────────────             [IsBackDoorOrEngineeringMode]
├─ Peripheral
│  ├─ PWM Test                                  [ShowPwmTest]
│  └─ GPIO Test                                 [ShowGpioTest]
├─ ────────────────────────────────             [IsBackDoorOrEngineeringMode]
├─ Test                                         [IsEngineeringMode]
│  ├─ Plot Test
│  ├─ M8322CA Specific Test       [Collapsed]
│  ├─ ──────────────
│  └─ API Test
│     ├─ UART HID API Test
│     └─ M8XXX API Test
├─ ────────────────────────────────             [IsEngineeringMode]
└─ System
   ├─ Settings
   │  └─ Prevent Sleep Mode       [Checkable]
   ├─ ──────────────
   └─ Console(_C)
```

### Context Menu（右鍵選單）

```
Edit Mode                  [Checkable, IsBackDoorOrEngineeringMode]
────────────────           [IsBackDoorOrEngineeringMode]
Preview & Export Layout    [IsBackDoorOrEngineeringMode]
```

---

## 狀態列元素

| 區塊 | 顯示內容 | 綠色條件 | 紅色條件 |
|------|---------|---------|---------|
| **USB 連線** | 圖示 + 狀態文字 | `UsbIsConnected == true`<br>顯示: "Normal" 或裝置名稱 | `UsbIsConnected == false`<br>顯示: "Removed" |
| **操作模式** | 模式文字 | - | - |
| | 顯示: "BackDoor Mode" / "Engineering Mode" / 空白 | | |
| **Auto Write** | 圖示 + "Auto Write" | `RegisterView.AutoWrite == true` | 灰色（停用） |
| **Verify** | 圖示 + "Verify" | `RegisterView.AutoVerify == true` | 灰色（停用） |
| **載入指示** | "Loading..." | - | 橙色文字 |
| | Visibility: `IsBusy` | | |

**圖示代碼**（Segoe MDL2 Assets）:
- USB: `&#xE88E;`
- Auto Write: `&#xE70F;`
- Verify: `&#xE73E;`

---

## 熱鍵綁定

| 熱鍵 | Command | 功能 | 全域支援 |
|------|---------|------|---------|
| `Ctrl+Shift+Alt+F11` | `ToggleBackDoorModeCommand` | 切換 BackDoor 模式 | ✅ 是 |
| `Ctrl+Shift+Alt+F1` | `ToggleEngineeringModeCommand` | 切換 Engineering 模式 | ✅ 是 |

**注意**: 熱鍵綁定在 MainWindow 的 `InputBindings` 中定義，可在任何焦點狀態下觸發。

---

## 子視窗管理

### 視窗管理模式

- **單例模式**: 同一視窗只能開啟一個實例
- **自動激活**: 重複開啟時自動聚焦現有視窗（`window.Activate()`）
- **生命週期**: 視窗關閉時自動清理參考（`Closed` 事件）
- **無 Owner**: 子視窗不設定 `Owner` 屬性（避免 WPF 焦點問題）

### 子視窗清單

| 私有欄位 | 視窗類型 | 開啟 Command |
|---------|---------|-------------|
| `_consoleWindow` | ConsoleWindow | `OpenConsoleCommand` |
| `_chipsEditorWindow` | ChipsEditorWindow | `OpenChipsEditorCommand` |
| `_usbConnectionWindow` | UsbConnectionWindow | `OpenUsbConnectionCommand` |
| `_i2cTestWindow` | I2cTestWindow | `OpenI2cTestCommand` |
| `_hidTestWindow` | HidTestWindow | `OpenHidTestCommand` |
| `_uartTestWindow` | UartTestWindow | `OpenUartTestCommand` |
| `_uartCdcWindow` | UartCdcWindow | `OpenUartCdcCommand` |
| `_pwmTestWindow` | PwmTestWindow | `OpenPwmTestCommand` |
| `_gpioTestWindow` | GpioTestWindow | `OpenGpioTestCommand` |
| `_firmwareUpdateWindow` | FirmwareUpdateWindow | `OpenFirmwareUpdateCommand` |
| `_registerViewWindow` | RegisterViewWindow | `OpenRegisterViewCommand` |
| `_registerTestWindow` | RegisterTestWindow | (自動開啟) |
| `_plotTestWindow` | PlotTestWindow | `OpenPlotTestCommand` |
| `_m8322caTestWindow` | M8322caTestWindow | `OpenM8322caTestCommand` |
| `_uartHidApiTestWindow` | UartHidApiTestWindow | `OpenUartHidApiTestCommand` |
| `_mxxxxApiTestWindow` | MxxxxApiTestWindow | `OpenMxxxxApiTestCommand` |
| `_rpmPlotWindow` | RpmPlotWindow | (訊息驅動) |

### 視窗開啟範例模式

```csharp
[RelayCommand]
private void OpenConsole()
{
    if (_consoleWindow == null || !_consoleWindow.IsLoaded)
    {
        _consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();
        _consoleWindow.Closed += (s, e) => { _consoleWindow = null; };
        _consoleWindow.Show();
    }
    else
    {
        _consoleWindow.Activate();
    }
}
```

---

## 常用模式判斷邏輯

### 依操作模式顯示/隱藏

```csharp
// 所有模式都顯示
Visibility="{Binding IsEditMode, Converter={StaticResource BoolToVisibilityConverter}}"

// BackDoor/Engineering 顯示
Visibility="{Binding IsBackDoorOrEngineeringMode, Converter={StaticResource BoolToVisibilityConverter}}"

// 只有 Engineering 顯示
Visibility="{Binding IsEngineeringMode, Converter={StaticResource BoolToVisibilityConverter}}"
```

### 依晶片系列顯示/隱藏

```csharp
// GXXXX 所有模式都顯示，其他晶片只在 BackDoor/Engineering 顯示
Visibility="{Binding ShowI2cTest, Converter={StaticResource BoolToVisibilityConverter}}"

// GXXXX 只在 Engineering 顯示，其他晶片在 BackDoor/Engineering 顯示
Visibility="{Binding ShowModeSensitiveMenu, Converter={StaticResource BoolToVisibilityConverter}}"
```

### Chip Selection 控制

```csharp
// Chip ComboBox 可見性
Visibility="{Binding IsChipSelectionVisible, Converter={StaticResource BoolToVisibilityConverter}}"

// Chip ComboBox 啟用狀態
IsEnabled="{Binding IsChipSelectionEnabled}"
```

---

## 加密/解密功能

### 加密方法選擇

| 屬性 | 綁定 | 用途 |
|------|------|------|
| `SelectedEncryptionMethod` | Enum | 當前選擇的加密方法 (AES/XOR) |
| `IsAesMethodSelected` | bool | AES 選項勾選狀態 |
| `IsXorMethodSelected` | bool | XOR 選項勾選狀態 |

### 加密方法差異

| 方法 | 用途 | User Mode | BackDoor Mode | Engineering Mode |
|------|------|-----------|---------------|------------------|
| **AES** | 暫存器配置檔 | 強制使用 | 可選 | 可選 |
| **XOR** | 日誌檔案 | **自動加密**（無法關閉） | **自動加密**（無法關閉） | **明文輸出**（可手動加密） |

### 日誌加密行為

| 模式 | 日誌加密 | 檔名格式 |
|------|---------|---------|
| User Mode | ✅ 自動 XOR 加密 | `app-{timestamp}_encrypted.log` |
| BackDoor Mode | ✅ 自動 XOR 加密 | `app-{timestamp}_encrypted.log` |
| Engineering Mode | ❌ 明文輸出 | `app-{timestamp}.log` |

---

## Toolbar 結構

### Top Area (DockPanel)

```
┌─────────────────────────────────────────────────┐
│ [Menu] [Firmware]  [Chip:▼] [Registers] [CRC] [Logo] │
└─────────────────────────────────────────────────┘
```

**從左到右順序**:
1. **Menu Bar** (左側)
2. **Firmware Button** (左側，橙色 `#FF9800`)
3. **Chip Selection ComboBox** (右側，Width=150)
4. **Registers Button** (右側，藍色 PrimaryBrush)
5. **CRC Displays** (右側，FileCRC 灰色 / ChipCRC 藍色)
6. **Logo** (右側，高度 36px)

---

## 事件訂閱

### IOperationModeService.PropertyChanged

**監聽**: `CurrentMode`, `ModeStatusText`

**更新屬性**:
- `OperationModeStatusText`
- `IsBackDoorOrEngineeringMode`
- `IsEngineeringMode`
- `IsChipSelectionVisible`
- `ShowGxxxxEngineeringMenu`
- `ShowModeSensitiveMenu`
- `ShowI2cTest`, `ShowGpioTest`, `ShowUartTests`, `ShowPwmTest`

**特殊行為**: 切換到 UserMode 時自動關閉編輯模式 (`IsEditMode = false`)

### UsbConnectionViewModel.PropertyChanged

**監聽**: `IsConnected`, `ConnectedDeviceName`, `ConnectionStatus`, `FirmwareVersion`

**更新屬性**:
- `UsbIsConnected`
- `UsbConnectionStatusText`
- `UsbConnectionDetails`
- `WindowTitle`（包含韌體版本）

**特殊行為**: 
- 韌體版本變更時執行自動版本比對
- 跳過更新中與 BOOT 模式裝置的檢查

### IChipStateService.ChipChanged

**用途**: 跨系列晶片切換導航

**觸發**: `GlobalSelectChipAsync(chipName)`

**保護機制**: 2 秒冷卻時間防止重複觸發

### IMessenger (WeakReferenceMessenger)

| 訊息類型 | 行為 |
|---------|------|
| `AddRegisterToTestMessage` | 自動開啟 Register Test Window |
| `PlotMessage` | 開啟 RPM Plot Window |
| `EditModeChangedMessage` | 廣播編輯模式變更 |

---

## 初始化流程

### InitializeAsync() 執行順序

```
1. OpenConsole()
   └─ 開啟控制台視窗（捕捉啟動日誌）

2. PerformStartupFlowAsync()
   ├─ Step 0: ConfigurationManager.InitializeAsync()
   │          （載入並遷移 i2c, uart, pwm 配置）
   ├─ Step 1: USB 自動偵測
   │          （掃描並連接 HID 裝置）
   ├─ Step 2: 韌體版本檢查
   │          （查詢硬體版本並比對，跳過 BOOT 模式裝置）
   ├─ Step 3: 硬體初始化
   │          （IHardwareInitializationService）
   └─ RegisterViewViewModel.InitializeAsync()
              （初始化暫存器引擎）

3. RouteToChipFamilyAsync()
   ├─ 根據 SystemSettings.ChipFamily 路由
   ├─ 創建對應的 Family ViewModel (MXXXX/GXXXX/Generic)
   └─ CurrentFamilyViewModel.InitializeAsync()
              （OPT-2 統一初始化流程）
```

---

## 韌體更新覆蓋層

### 顯示條件

`IsFirmwareMismatch == true` 時顯示半透明黑色覆蓋層，阻擋所有 UI 互動。

### 結構

```
Grid (Panel.ZIndex=1000, Background=#AA000000)
└─ Border (半透明黑色 + 陰影)
   └─ StackPanel
      ├─ Title: "韌體強制更新 (Mandatory Update Required)"
      ├─ Message: 版本不符說明
      ├─ FirmwareUpdateUserControl
      └─ Button: "完成並進入系統" (FinalizeUpdateCommand)
          Visibility: FirmwareUpdateVM.IsUpdateSuccess
```

---

## 核心服務依賴

MainViewModel 透過建構子注入以下核心服務：

| 服務 | 介面/類型 | Lifetime | 職責 |
|------|----------|----------|------|
| **ILogger** | `ILogger` | Singleton | 結構化日誌記錄 (Serilog) |
| **IServiceProvider** | `IServiceProvider` | - | 服務定位器，用於建立子視窗 |
| **RegisterViewViewModel** | `RegisterViewViewModel` | Singleton | 暫存器檢視核心引擎 |
| **UsbConnectionViewModel** | `UsbConnectionViewModel` | Singleton | USB 連線狀態管理 |
| **IOperationModeService** | `IOperationModeService` | Singleton | 操作模式管理 |
| **LayoutSerializationService** | `LayoutSerializationService` | Singleton | XAML 佈局序列化 |
| **IHardwareInitializationService** | `IHardwareInitializationService` | Singleton | 硬體初始化協調器 |
| **IChipStateService** | `IChipStateService` | Singleton | 全域晶片狀態管理 |
| **IMessenger** | `IMessenger` | Singleton | MVVM 訊息傳遞 |
| **ConfigurationManager** | `ConfigurationManager` | Singleton | 統一配置管理 |
| **UserPreferencesService** | `UserPreferencesService` | Singleton | 使用者偏好持久化 |

---

## 常用 Converters

| Converter | 用途 | 範例 |
|-----------|------|------|
| `BooleanToVisibilityConverter` | bool → Visibility | true → Visible, false → Collapsed |
| `InverseBooleanConverter` | bool 反轉 | true → false |
| `NotNullToVisibilityConverter` | 非空檢查 | null → Collapsed |

---

## 參考文件

- **詳細規格**: `docs/spec_walkthrough/MAINWINDOW_UI_STRUCTURE.md`
- **架構說明**: `WPF_DI_DataContext綁定機制.md`
- **MVVM 重構**: `CommunityToolkit_重構說明.md`
- **開發指南**: `AGENTS.md`

---

**最後更新**: 2026-01-28
**維護者**: Development Team

---

## 版本歷史

### v1.1 (2026-01-28)
- ✅ 更新配置檔案引用（OPT-6）
  - 統一使用 `appsettings.json`（位於專案根目錄）
  - `usbconfig.json` 改為嵌入式資源

### v1.0 (2026-01-25)
- 初始版本，快速參考指南
