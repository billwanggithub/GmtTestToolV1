# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).

---

## [Unreleased]

### In Progress
- Hardware testing for MXXXX User Mode logging privacy
- Manual testing for OPT-2 chip selection unification
- Firmware update testing with timing adjustments

---

## [2026-02-04]

### Added
- **I2C Test View Synchronization in Multi-Chip Mode** ✅
  - **Feature**: I2C Test View now automatically synchronizes with the active chip tab's I2C address
  - **Behavior**: When switching between chip tabs, I2C Test View updates to show the currently active chip's address
  - **Use Case**: Allows testing different chips without manually changing the address in I2C Test View
  - **Root Cause**: `[ObservableProperty]` doesn't trigger OnChanged handler when value doesn't change
    - Setting `I2cDeviceAddress = 0x90` when it's already `0x90` doesn't fire `OnI2cDeviceAddressChanged()`
    - Event chain was breaking before reaching I2cConfigService
  - **Solution**: Directly call `I2cConfigService.UpdateDeviceAddressAsync()` instead of relying on property setter
  - **Implementation**:
    - `SyncI2cAddressToConfigServiceAsync()` now directly updates config service (RegisterViewViewModel.cs:~1247)
    - `GxxxxViewModel.UpdateActiveRegisterView()` triggers sync on tab change (GxxxxViewModel.cs:~933)
  - **Logging**: Shows complete event chain:
    ```
    [MultiChip Sync] Current chip I2C address: 0xE6 → Syncing to I2C Test View
    [I2cConfigService] ConfigChanged event raised, forwarding to I2cConfigChanged. DeviceAddress=0xE6
    [I2C Test View] Received config update from I2cConfigService: Device Address: 0xE6
    [I2C Test View] Config updated - DisplayDeviceAddress is now: 0x73
    ```
  - **Test Results**:
    - ✅ G8202P tab → I2C Test View shows 0x48 (7-bit) / 0x90 (8-bit)
    - ✅ G8202L tab → I2C Test View shows 0x73 (7-bit) / 0xE6 (8-bit)
    - ✅ Event propagation confirmed via logs
  - **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs` (fixed sync method to directly call config service)
    - `ViewModels/Families/GxxxxViewModel.cs` (triggers sync on tab change)

- **GXXXX Multi-Chip I2C Address Fix and Optimization**
  - **Problem**: I2C addresses showing incorrect 0xA0 instead of chip-specific addresses in multi-chip mode
  - **Issues Fixed**:
    1. **I2C Address Display**: Each chip now correctly shows its specific 8-bit I2C address
       - G8202P: `0x90` (8-bit format of 7-bit address 0x48)
       - G8202L: `0xE6` (8-bit format of 7-bit address 0x73)
    2. **Duplicate JSON Loading**: GXXXX.json now loaded once and shared across all tabs (was loading 6 times)
    3. **Protocol Switch Detection**: Now detects both protocol and address changes (I2C→I2C with different address)
    4. **Independent Mode Address Isolation**: Prevents shared config from overwriting chip-specific addresses
  - **Key Changes**:
    - Added `ParseI2cAddress()` helper method for 7-bit to 8-bit address conversion (RegisterViewViewModel.cs:~1579)
    - Modified `SwitchProtocol()` to convert addresses before service creation (RegisterViewViewModel.cs:~1510)
    - Fixed `SyncSettingsToHardwareService()` to skip DeviceAddress sync in independent mode (RegisterViewViewModel.cs:~635)
    - Added `PreloadChipDefinitionsAsync()` in GxxxxViewModel to cache chip definitions (GxxxxViewModel.cs:~632)
    - Created `SelectChipByNameWithPreloadedChipsAsync()` to accept pre-parsed chips (RegisterViewViewModel.cs:~1313)
    - Enhanced protocol change detection to include address changes (RegisterViewViewModel.cs:~1470)
  - **Performance Impact**:
    - JSON file reads: 6 reads → 1 read (83% reduction)
    - Each chip tab maintains correct independent I2C address
  - **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs` (7 key changes)
    - `ViewModels/Families/GxxxxViewModel.cs` (preloading optimization)
    - `Services/Hardware/HardwareControlService.cs` (debug logging for investigation)

- **Detailed Unmatched Items List After Batch Operations** (Commit: 22567cd)
  - **Purpose**: Show complete list of all registers that failed verification after Read All/Write All
  - **Features**:
    - List all unmatched registers with detailed info in Console window
    - Show peripheral name, register name, address, reset value, and current value
    - Respect privacy settings (MXXXX + User Mode hides address/values)
    - Format as warning-level logs with header/footer markers ("=== 不匹配項目列表 ===")
  - **Output Format**:
    - Privacy Mode (MXXXX + User): `[Peripheral] RegisterName`
    - Normal Mode: `[Peripheral] RegisterName @ 0xADDR: 預設=0xRESET, 當前=0xVALUE`
  - **Benefits**:
    - Easy to identify which specific registers failed verification
    - Complete debugging information for troubleshooting
    - Searchable in Console window logs
    - Respects existing privacy protection architecture
  - **Modified Files**: `ViewModels/RegisterViewViewModel.cs` (Added 31 lines)

### Changed
- **Replace Debug.WriteLine with Logger.Debug for Console Window Visibility**
  - **Purpose**: Move all Visual Studio debug output to Console window as [DEBUG] messages
  - **Changes**:
    - App.xaml.cs: 4 calls → Logger.Debug (startup flow logging)
    - LanguageService.cs: 3 calls → Logger.Debug (language dictionary loading)
    - RegistryCacheService.cs: 8 calls → Logger.Debug (cache operations)
    - ConfigurationManager.cs: 11 calls → Logger.Debug (config initialization & migration) + ILogger injection
    - IOperationModeService.cs: 3 calls → Logger.Debug with try-catch (mode changes)
    - M8322ViewModelBase.cs: 1 call removed (non-essential diagnostic)
    - SpeedCurve controls: 5 calls removed (layout import errors - non-critical)
  - **Impact**:
    - ✅ All startup debug messages now visible in Console window with [DEBUG] prefix
    - ✅ Better debugging experience - no need to check VS Output window
    - ✅ Consistent logging infrastructure across the application
    - ✅ Startup flow: Registry cache → Language service → Configuration manager all logged
  - **Modified Files** (10 files):
    - App.xaml.cs, ConfigurationManager.cs, LanguageService.cs, RegistryCacheService.cs
    - IOperationModeService.cs, M8322ViewModelBase.cs
    - SpeedCurveOooControl.xaml.cs, SpeedCurveCooControl.xaml.cs
    - SpeedCurveCcoControl.xaml.cs, SpeedCurveCopControl.xaml.cs

- **Simplify Startup Flow by Removing Parallel Task Execution** (Commit: 56528f3)
  - **Changes**:
    - Remove Task.Run() and Task.WhenAll() parallelization for power service initialization
    - Convert to direct sequential execution
    - Simplify error handling from AggregateException to standard try-catch
    - Add detailed debug logging for power service initialization
  - **Benefits**:
    - Simpler, more maintainable code
    - Easier debugging with linear execution flow
    - No practical performance impact (only one task was parallel)
    - Clearer error messages
  - **Modified Files**: `App.xaml.cs`, `GmtTestTool.csproj`

### Fixed
- **Startup Deadlock and Circular Dependency Issues** (Commit: edcfc99)
  - **Problem**: Application hung during startup at multiple points
  - **Issues Fixed**:
    1. **RegistryCacheService Deadlock**:
       - App stuck at RegistryCacheService.cs:53 trying to access Logger during initialization
       - **Solution**: Added lazy logger initialization with nullable `_logger` field
       - Use Debug.WriteLine during Initialize() instead of Logger
       - Conditional logging with fallback to Debug.WriteLine when Logger not ready
    2. **LoggerService ↔ OperationModeService Circular Dependency**:
       - App stuck at LoggerService.cs:157 trying to get IOperationModeService
       - **Solution**: Removed automatic mode subscription from LoggerService constructor
       - Created public InitializeModeSubscription() method for deferred initialization
       - Call InitializeModeSubscription() in App.xaml.cs after all services ready
    3. **Duplicate Hardware Initialization**:
       - Hardware initialization running twice (duplicate logs)
       - **Solution**: Removed duplicate call from MainViewModel, rely on automatic initialization in UsbConnectionViewModel
    4. **Duplicate UART Configuration During Property Initialization**:
       - ApplyUartSettingsAsync() called multiple times when loading configuration
       - **Solution**: Guard ApplyUartSettingsAsync() calls with _isUpdatingFromService check
  - **Service Initialization Order (Fixed)**:
    1. BuildServiceProvider()
    2. RegistryCacheService.Initialize() (uses Debug.WriteLine)
    3. Get ILogger (LoggerService created, no mode subscription yet)
    4. Get LanguageService
    5. Get ConfigurationManager
    6. logger.InitializeModeSubscription() (safe: all services ready)
    7. USB Auto-detection
    8. OnDeviceConnected
    9. Hardware initialization (once only)
  - **Modified Files** (7 files):
    - `App.xaml.cs`, `Services/Infrastructure/LoggerService.cs`
    - `Services/Infrastructure/RegistryCacheService.cs`, `Services/Interfaces/ILogger.cs`
    - `Services/Interfaces/IOperationModeService.cs`, `ViewModels/MainViewModel.cs`
    - `ViewModels/RegisterViewViewModel.cs`
  - **Testing**:
    - ✅ App starts without deadlock
    - ✅ All services initialize in correct order
    - ✅ Registry cache loads successfully
    - ✅ OperationMode persists across restarts
    - ✅ Single hardware initialization sequence
    - ✅ Single UART configuration per baud rate change
    - ✅ Console Window shows clean logs

- **Auto Verify Logging Visibility Issue**
  - **Problem**: Auto verify logs invisible when AutoWrite + AutoVerify enabled
  - **Root Cause**:
    - `VerifyRegisterWrite()` used `_logger.Debug()` disabled in Release builds (`#if DEBUG`)
    - Manual write verification used `_logger.Information()` (always visible)
    - Inconsistent logging levels caused user confusion
  - **Solution**: Changed auto verify logs from `Debug` to `Information` level
  - **Modified Lines** in `ViewModels/RegisterViewViewModel.cs`:
    - Line 3785, 3789: Read operation logs
    - Line 3797, 3801: Success verification logs
    - (Failure logs already used `Warning` level - no change)
  - **Log Format**:
    - `[AutoVerify] 讀取暫存器 {name} 以驗證寫入`
    - `[AutoVerify] 驗證成功: {name} = 0x{value}`
    - `[AutoVerify] 驗證失敗: 寫入=0x{w}, 讀回=0x{r}` (Warning)
  - **Privacy Protection**:
    - `ShouldHideRegisterDetails()` still applies
    - MXXXX + User Mode: Shows register names only (hides address/values)
    - Other combinations: Shows full details
  - **Impact**:
    - ✅ Auto verify logs now visible in Debug AND Release builds
    - ✅ Consistent behavior with manual write verification
    - ✅ Better UX with real-time verification feedback in Console window
    - ✅ No security/privacy regression

---

## [2026-02-03]

### Changed
- **Register View Toolbar Buttons to Icons**
  - Replace "讀取全部" and "寫入全部" text buttons with emoji icons
  - 📖 icon for Read All button (FontSize: 16) - Tooltip: "讀取全部"
  - ✏️ icon for Write All button (FontSize: 16) - Tooltip: "寫入全部"
  - 🔄 icon for Reload button (FontSize: 16) - Tooltip: "Load Reset Values"
  - Added tooltips to show full descriptions on hover
  - **Impact**: Cleaner, more compact toolbar; better visual recognition
  - **Modified**: `Views/RegisterViewUserControl.xaml`

### Fixed
- **OperationMode Persistence Issue** (Commit: edce5b1)
  - **Problem**: OperationModeService was created before RegistryCacheService initialization, always reading default UserMode
  - **Root Cause**: LoggerService indirectly triggered OperationModeService creation during DI container setup, causing read from empty cache (count=0)
  - **Solution**: Move RegistryCacheService.Initialize() to run immediately after BuildServiceProvider(), before any service requests
  - **Impact**:
    - ✅ Operation mode now correctly persists to Registry (HKCU\Software\GmtTestTool260101)
    - ✅ Mode restores on application restart (BackDoorMode/EngineeringMode)
    - ✅ Status bar displays correct mode on startup
  - **Modified Files**:
    - `App.xaml.cs`: Initialize RegistryCacheService before getting Logger (line 70-73)
    - `IOperationModeService.cs`: Add debug logging, protect Logger calls from circular dependency
    - `RegistryCacheService.cs`: Add comprehensive debug logging for diagnostics
    - `CLAUDE.md`: Document critical DI initialization order requirement (new section 4)
  - **Initialization Timeline**:
    1. `BuildServiceProvider()` - Create DI container
    2. `RegistryCacheService.Initialize()` - Load all values from Registry to cache
    3. `GetRequiredService<ILogger>()` - Safe: cache ready
    4. `OperationModeService` constructed - Reads correct OperationMode value from cache

- **I2C Test View Configuration Persistence** (Commit: e0d5dfb)
  - **Problem**:
    1. I2cTestViewModel SaveConfig wrote to old standalone file instead of appsettings.json
    2. UserPreferencesService used old configuration/appsettings.json path
    3. Build process copied configuration/** wildcard including non-existent appsettings.json
    4. Duplicate appsettings.json created in configuration/ folder at runtime
  - **Solution**:
    - I2cTestViewModel: Remove obsolete ConfigFilePath, use I2cConfigService.SaveAsync()
    - UserPreferencesService: Change _configPath from "configuration/appsettings.json" to "appsettings.json" (root)
    - GmtTestTool.csproj: Replace configuration/** wildcard with explicit file list (gpioconfig.json, gpioconfig_gxxxx.json)
  - **Impact**:
    - ✅ I2C Test View now properly saves/loads from root appsettings.json
    - ✅ No duplicate configuration/appsettings.json created at runtime
    - ✅ Consistent with OPT-6 unified configuration architecture
  - **Modified Files**:
    - `ViewModels/I2cTestViewModel.cs`: Async SaveConfig using I2cConfigService
    - `Services/Infrastructure/UserPreferencesService.cs`: Corrected config path to root
    - `GmtTestTool.csproj`: Explicit file list, remove .bak entries
    - `Views/I2cTestUserControl.xaml`: Wrap Advanced settings in Expander control

### Changed
- **GXXXX Multi-Chip Mode Register View UI Enhancement**
  - **Purpose**: Improve Register View UX for GXXXX multi-chip mode
  - **Changes**:
    - Hide chip selection ComboBox in multi-chip mode (redundant - each tab knows its chip)
    - Show reload button to refresh current tab's chip definition
    - Apply to both embedded tab view and standalone Register Window
    - Normal behavior maintained for single-chip mode and other chip families
  - **Implementation**:
    - Added `IsGxxxxMultiChipMode`, `ChipComboBoxVisibility`, `ReloadButtonVisibility` properties
    - Added `SetGxxxxMultiChipMode(bool)` method in RegisterViewViewModel
    - GxxxxViewModel calls SetGxxxxMultiChipMode(true) for multi-chip tabs/windows
    - Restructured toolbar XAML for independent visibility control
  - **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: Multi-chip mode properties and method
    - `ViewModels/Families/GxxxxViewModel.cs`: Set multi-chip mode flags
    - `Views/RegisterViewUserControl.xaml`: Separate ComboBox/button visibility bindings

- **Register View Menu Optimization**
  - **Removed Duplicate**: "重新整理(_R)" menu item (duplicate of "讀取全部" toolbar button)
  - **Added Menu Items**:
    - "📖 讀取全部(_A)" - Read All registers with book icon
    - "✏️ 寫入全部(_W)" - Write All registers with pencil icon
    - Positioned between "顯示資訊面板" and "Batch Reset"
    - Keyboard shortcuts: Alt+R,A (Read All), Alt+R,W (Write All)
  - **Code Cleanup**:
    - Removed unused `RefreshCommand` wrapper method
    - Removed all `NotifyCanExecuteChangedFor(nameof(RefreshCommand))` references
  - **Impact**: Better menu accessibility, no duplicate functionality, cleaner codebase
  - **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: Removed RefreshCommand and references
    - `Views/RegisterViewUserControl.xaml`: Updated menu structure

### Added
- **Detailed I2C Logging for Bulk Operations** (Commit: a0df56a)
  - **Purpose**: Add register-level debugging for Read All / Write All operations when I2C protocol is selected
  - **Implementation**:
    - Log each register read/write with address and value: `[I2C Read/Write] 0x{address} = 0x{value}`
    - Activates for both batch operations and individual operations within bulk commands
    - Protocol-specific: Only for I2C, UART remains summary-only
    - No privacy filtering: Always shows full details for debugging purposes
  - **Modified Locations** in `RegisterViewViewModel.cs`:
    - Line ~2714: Batch reads
    - Line ~2732: Individual reads
    - Line ~2924: Individual writes
    - Line ~2936: Batch writes

### Removed
- **Obsolete Build Artifacts and Backups** (Commit: 225e34f)
  - Build logs (build_log.txt, build_output*.txt)
  - Configuration backups (*.json.bak)
  - Temporary Python scripts (convert_m8160.py, inspect_excel.py)
  - Old investigation files

### Documentation
- **CLAUDE.md**: New section 4 "DI 容器服務初始化順序" explaining RegistryCacheService initialization requirement

---

## [2026-02-02]

### Refactored
- **G8202pViewModel Comprehensive Refactoring**
  - 建立 `VoltageControlHelper` 類別消除 ~400 行重複程式碼
  - 將電壓控制邏輯從 6 × 100+ 行簡化為字典模式
  - 將 113 行的 `StartReadFault()` 分割為 6 個專注的方法
  - 將初始化邏輯分割為 5 個專門方法
  - 簡化命令方法從 40 行到 8 行
  - **程式碼減少**: 949 行 → ~590 行 (38% 減少)
  - **優勢**: DRY 原則、單一職責、易於除錯、更好的錯誤隔離、可重用性、可測試性
  - **修改檔案**:
    - `Helpers/VoltageControlHelper.cs` (新增 - 115 行)
    - `ViewModels/G8202pViewModel.cs` (修改 - 38% 減少)
  - **測試狀態**: ✅ dotnet build 成功 (0 警告, 0 錯誤)
  - **無功能變更**: 保留所有原始行為

## [2026-02-02-1]

### Fixed
- **G8202P Voltage Controls Duplicate Hardware Writes**
  - 修復 VPOS/VNEG ComboBox 變更時的重複硬體寫入問題
  - 移除手動 WriteRegisterCommand 調用，改依賴 AutoWrite 機制
  - 減少 50% I2C 匯流排流量（每次變更從 4 次寫入降至 2 次）
  - 新增 CheckValueChange() 調用支援變更追蹤視覺化
  - Commit: `3a2e73c`

### Added
- **GXXXX Register Window-Tab Synchronization**
  - 實作共享 ViewModel 架構：Tab 與 Window 使用相同的 RegisterViewViewModel 實例
  - 實現零延遲雙向同步：任一視圖的變更立即反映到另一視圖
  - 確保資料一致性：單一資料來源（Single Source of Truth）
  - 記憶體高效：無需重複資料結構
  - 技術實作：WPF INotifyPropertyChanged 機制 + 共享實例
  - Commit: `a48e6a5`

### Documentation
- **GXXXX Documentation Restructuring**
  - **新建** `GXXXX_USER_OPERATION_GUIDE.md` (~850 lines)：
    - 使用者操作、配置、故障排除專屬指南
    - 整合自 `Gxxxx_multi-chip_register_operation guide.md`
    - 新增電壓控制 AutoWrite 行為說明（含效能指標）
    - 新增即時同步機制解釋（零延遲、共享 ViewModel）
    - 包含視覺化架構圖和完整的故障排除章節
  - **更新** `GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md`：
    - 新增開發者專屬標註和交叉引用
    - 保持完整的架構、程式碼範例、檢查清單
    - 更新參考文件區段指向新的使用者操作指南
  - **保留** `Gxxxx_multi-chip_register_operation guide.md`：
    - 原文件保留供歷史參考
    - 使用者操作內容已整合至新的 USER_OPERATION_GUIDE
  - 更新 `GXXXX_USER_MANUAL_ZH.md`：
    - 新增自動寫入機制說明（含效能優化數據）
    - 新增「視窗與標籤頁即時同步」章節（含使用範例）
  - 更新 `GXXXX_QUICK_REFERENCE.md`：
    - 新增故障排除條目（G8202P 重複寫入、視窗標籤不同步）
    - 更新關鍵設計原則（Shared ViewModel、AutoWrite 優先）
    - 新增「最近更新」章節記錄 2026-02-02 變更
    - 修正配置檔案路徑（appsettings.json 移至根目錄）
  - 更新 `CLAUDE.md`：
    - 功能指南區段新增 GXXXX 三份文件的索引
    - 清楚標註各文件的目標受眾與用途
  - 新增 Tab Switching Behavior 說明（Commit: `423de27`）

### Status
- 所有變更已編譯通過（0 警告，0 錯誤）
- 文件更新完成，包含技術細節與使用者指南

---

## [2026-01-30]

### Added
- **MXXXX User Mode Logging Privacy Feature**
  - 實作 MXXXX 晶片在 User Mode 下的暫存器日誌隱私保護
  - 新增 `ShouldHideRegisterDetails()` 方法：檢測 MXXXX 晶片 + User Mode 組合
  - 修改 5 個日誌記錄位置：ReadSingleRegister, WriteSingleRegister, PerformAutoWriteIfNeeded, VerifyRegisterWrite (3 處)

### Changed
- **行為變更**：
  - MXXXX + User Mode: 僅顯示暫存器名稱（例：`[R] 讀取暫存器 REG_CTRL`）
  - 其他組合: 顯示完整位址和數值（例：`[R] 讀取 0x0010 = 0x5A`）
- **不影響**: GXXXX 晶片、Generic 晶片、BackDoor/Engineering 模式

### Documentation
- 新增完整技術文件：`docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md`
- 更新 CLAUDE.md 新增「日誌隱私保護規範」章節

### Status
- 編譯成功（0 警告，0 錯誤），等待硬體測試

---

## [2026-01-29]

### Fixed
- **Log Verbosity Fix - Multi-Chip Mode Duplicate Operations**
  - 修復多晶片模式下的重複操作問題（1 bit 變更產生 ~30 行日誌 → ~5-8 行）

### Bug Fixes
- **Bug #1**: `ChipModelCacheService` 共享 RegisterModel 實例導致多個 ViewModel 訂閱同一模型
  - 修復 `RegisterViewViewModel.cs:1805-1820`：獨立模式禁用快取
  - 消除所有重複的屬性變更通知、CRC 更新和 AutoWrite/AutoVerify 操作
- **Bug #2**: AutoVerify "額外寫入" 實際上是 Bug #1 的重複操作日誌交錯顯示（非獨立錯誤）
- **Bug #3**: 過度詳細的 DEBUG 日誌記錄
  - 修復 `I2cOverHidService.cs`（7 處）：單一暫存器操作減少日誌輸出
  - 僅在批次操作（count > 1）時記錄詳細資訊
  - 僅在 I2C 地址實際變更時記錄

### Performance
- 日誌檔案減少 77%
- 減少 UI 執行緒工作
- 改善 UI 回應性

### Documentation
- 完整修復文件位於 `docs/LOG_VERBOSITY_FIX_2026-01-29.md`

### Status
- 編譯成功（0 警告，0 錯誤），等待硬體測試

---

## [2026-01-28]

### Changed
- **配置檔案架構優化**
  - `appsettings.json` 從 `configuration/` 移至專案根目錄，簡化專案結構
  - 更新 `SystemSettings.cs`、`BaseConfigService.cs`、`ConfigurationManager.cs` 的預設路徑
  - 更新 `GmtTestTool.csproj` 新增根目錄 `appsettings.json` 複製規則

- **usbconfig.json 嵌入式資源化**
  - `configuration/usbconfig.json` 設為嵌入式資源，不再複製到輸出目錄
  - 擴展 `EmbeddedResourceHelper` 支援 `configuration` 資料夾的嵌入式資源
  - 更新 `SystemConfigLoader`、`UsbDeviceManager`、`UsbConnectionViewModel` 移除 `File.Exists()` 檢查
  - 支援使用者覆蓋：可在輸出目錄放置 `configuration/usbconfig.json` 覆蓋嵌入式資源

### Completed
- **RegisterViewViewModel UART 配置遷移完成**
  - 完成 OPT-6 遷移，移除直接存取 `uartconfig.json` 的程式碼
  - 注入 `UartConfigService`，使用統一配置服務架構
  - 新增 `UartConfigChanged` 事件和 `UartConfigChangedEventArgs` 類別
  - 移除 `SaveUartSettings()` 方法，屬性變更改用 `UartConfigService.UpdateXxxAsync()`
  - 實現跨視圖參數自動同步（RegisterView ↔ UART Test View）

---

## [2026-01-27]

### Changed
- **Configuration File Rename: system.json → appsettings.json**
  - 全專案重新命名作業：9 個 C# 檔案 + 17 個 Markdown 檔案，共 89 處引用更新
  - 符合 .NET 生態慣例，語意更清晰（應用程式設定）
  - `ConfigurationManager` 自動遷移舊配置檔案（i2cconfig.json, uartconfig.json, pwmconfig.json）
  - 無破壞性變更，向後兼容
  - 編譯測試通過（0 警告，0 錯誤）

### Fixed
- **UsbDeviceManager Thread Safety Fix**
  - 修復 `DisconnectAsync()` 的 NullReferenceException（競爭條件）
  - 使用 Snapshot Pattern（局部變數快照）避免 TOCTOU 錯誤
  - 修復 `DisconnectAsync()` 和 `DisconnectSync()` 方法（3 處）

### Documentation
- 關鍵經驗：在多執行緒環境中，檢查與使用參考型別欄位之間必須使用局部變數快照
- 新增「多執行緒安全規範」章節到 CLAUDE.md

---

## [2026-01-25]

### Added - v3.7.0
- **日誌檔案自動加密功能**
  - 根據操作模式自動加密日誌: User/BackDoor Mode (XOR 加密), Engineering Mode (明文)
  - 新增 `XorEncryptedFileSink`: 繞過 StreamWriter 緩衝,直接控制加密過程
  - 增強 `AutoDetectAndDecrypt`: 支援日誌檔案 (非 JSON) 解密
  - 新增 `IsReadableText()` 檢查: 控制字元 <10% 判定為可讀文字
  - 動態日誌引擎: 模式切換時自動關閉舊日誌並創建新日誌

### Fixed
- 修復 StreamWriter 緩衝導致的 XOR key 索引錯位問題

### Breaking Changes
- **BREAKING CHANGE**: 舊的加密日誌無法解密 (需重新產生)

### Commit
- Commit: c167739 (8 files, +1251/-71 lines)

### Completed
- **OPT-6: 配置整合架構與死鎖修復**
  - 統一 I2C/UART/PWM 配置到 `appsettings.json`,建立 `BaseConfigService<T>` 抽象基類
  - 修復 `SemaphoreSlim` 重複鎖定死鎖:使用 "Core" 模式分離帶鎖和不帶鎖的實現
  - 實作 `ConfigurationManager` 自動遷移舊配置檔案
  - 完成 `PwmTestViewModel` 遷移到 `PwmConfigService`

### Documentation
- **MainWindow UI 結構文件與選單控制優化**
  - 建立完整的 `MAINWINDOW_UI_STRUCTURE.md` (545 lines),涵蓋選單、工具列、狀態列和 Visibility 控制矩陣
  - 優化 `ShowUartTests` 邏輯:新增 MXXXX 晶片專屬判斷 (BackDoor Mode 顯示)
  - 修正 PropertyChanged 通知邏輯:Operation Mode 變更時通知所有選單控制屬性

---

## [2026-01-24]

### Fixed
- **OPT-4: 啟動死鎖修復**
  - 修復 `Task.WaitAll()` 導致的 UI Thread 死鎖
  - 移除啟動任務中的 Logger 調用,改用 `Debug.WriteLine`
  - 關鍵經驗:避免在平行啟動任務中調用 UI 依賴的服務

### Completed
- **OPT-2: 晶片選擇統一化**
  - 實施 Template Method Pattern,建立 `ChipFamilyViewModelBase`
  - 修復 `GenericChipFamilyViewModel` 自動選擇不工作的問題
  - 消除 400+ 行重複代碼,整體減少 27%

---

## [2026-01-23]

### Added
- Initial project setup and core architecture
- MVVM pattern implementation with CommunityToolkit
- Dependency Injection infrastructure
- USB HID communication layer
- Register visualization system

### Documentation
- Created comprehensive CLAUDE.md
- Added developer guides for various subsystems
- Established coding standards and best practices

---

**Last Updated**: 2026-02-02
**Maintainer**: Development Team
