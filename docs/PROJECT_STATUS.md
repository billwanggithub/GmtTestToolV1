# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-02-13 18:00
> **Current Phase:** Capture Service Refactoring & RPM Measurement Improvements

## 🛠 Technical Context (Environment)

* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm) - Hierarchical Navigation
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI
* **Deployment:** Single-file publish supported
* **Plotting:** ScottPlot 5.1 (Optimized with Decimation & Throttling)
* **Web Sync:** SignalR (Embedded Kestrel) - Bidirectional WPF ↔ HTML

## 📋 Active Task List (Kanban)

### 🔄 In Progress (正在進行)

* [ ] **MXXXX User Mode Logging Privacy 硬體測試**: 驗證 MXXXX 晶片在不同操作模式下的日誌隱私行為 (TC-01 to TC-05)
* [ ] **日誌自動加密功能測試**: 驗證 User/BackDoor/Engineering 模式的日誌加密切換 (v3.7.0)
* [ ] **OPT-2 手動測試**: 執行測試場景 T1-T8,驗證晶片選擇統一化功能 (參見 `docs/OPT2_TESTING_GUIDE.md`)
* [ ] **M8322CA UI 微調**: 檢查紫色標籤在 different system scaling 下的對齊情況。
* [ ] 韌體更新實測與時序微調 (待硬體回饋)
* [ ] 暫存器自動化驗證腳本開發
* [ ] **I2C/UART 多封包快取優化**: 提升大數據量傳輸效率。

### ⏳ Pending (待辦)

* [ ] 補齊更多單元測試 (擴展至 Communication Layer)
* [ ] 擴展動態下拉選單同步至其他晶片系列 (如 M8160)

### ✅ Recently Completed (最近完成)

* [x] **RPM Moving Average Display** (2026-02-13):
  * **Purpose**: Smooth RPM readings with configurable moving average filter
  * **Implementation**:
    - Added `MovingAverageSize` property (default: 16) to both `CaptureTestViewModel` and `MxxxxViewModel`
    - Uses `Queue<double>` as sliding window buffer for RPM samples
    - Buffer auto-trims when window size is reduced; clears on stop/no-signal
    - Added "MA:" text input to both CaptureTestUserControl.xaml (Common params group) and MxxxxView.xaml (capture settings section)
  * **UI**:
    - CaptureTest: New row in Common params group with `UpdateSourceTrigger=LostFocus`
    - MXXXX View: New row below Edge dropdown in Offline Mode capture settings
  * **Modified Files**:
    - `ViewModels/CaptureTestViewModel.cs`: Moving average field/property + buffer logic
    - `ViewModels/Families/MxxxxViewModel.cs`: Moving average field/property + buffer logic
    - `Views/CaptureTestUserControl.xaml`: MA text input row
    - `Views/Families/MxxxxView.xaml`: MA text input row
  * **Build Status**: 0 errors, 0 warnings

* [x] **ICaptureService StartCaptureAsync API & MXXXX Refactoring** (2026-02-13):
  * **Purpose**: Add compound capture API and refactor MXXXX Offline Mode RPM to use `ICaptureService` instead of raw transport calls
  * **Changes**:
    1. **ICaptureService**: Added `StartCaptureAsync(channel, poles, edge, prescaler, period)` compound method
    2. **CaptureService**: Implemented as Init + delay + SetPole + delay + Subscribe + Run (single lock for init+pole sequence)
    3. **MxxxxViewModel Refactoring**:
       - Injected `ICaptureService` via constructor (DI resolves automatically)
       - Replaced raw `transport.SendCommandAsync()` calls with `_captureService.StartCaptureAsync()` / `StopAndUnsubscribeAsync()` / `SetPoleAsync()`
       - Removed `_subscribedParser` field (CaptureService manages HID subscription internally)
       - Changed `OnMeasurementDataReceived` from raw tuple to typed `CaptureData` record
    4. **Edge Value Bug Fix**:
       - Old: `ExitModeCaptureEdge` sent ComboBox index (0=Rising, 1=Falling) - **1 is wrong**, MCU expects -1
       - New: `SelectedEdgeIndex` + `EdgeOptions` list (reuses `EdgeOption` record from CaptureTestViewModel)
       - Correct values: Rising=0, Falling=-1
    5. **XAML**: Replaced hardcoded ComboBoxItem children with `ItemsSource="{Binding EdgeOptions}"`
  * **Bug Fixed**: Edge dropdown sent value `1` for Falling instead of `-1`, causing incorrect capture polarity
  * **Modified Files**:
    - `Services/Interfaces/ICaptureService.cs`: Added `StartCaptureAsync`
    - `Services/Hardware/CaptureService.cs`: Implemented `StartCaptureAsync`
    - `ViewModels/Families/MxxxxViewModel.cs`: Full refactoring
    - `Views/Families/MxxxxView.xaml`: Edge ComboBox binding update
  * **Build Status**: 0 errors, 0 warnings

* [x] **Capture Test UI Enhancement** (2026-02-13, Commit: 0e0c435):
  * **Purpose**: Enhance Capture Test UI with Start button, edge dropdown and optional run params
  * **Features**:
    - Added Start button (compound: Init + Pole + Run)
    - Added Edge dropdown with EdgeOption record (Rising=0, Falling=-1)
    - Added optional run params (Duty, Delay, Vth) with include checkboxes
    - Added tooltips to all parameters
    - Embedded PWM control with shared Singleton ViewModel

* [x] **GXXXX Multi-Chip I2C Address Fix and Optimization** (2026-02-04):
  * **Problem**: I2C addresses showing incorrect 0xA0 instead of chip-specific addresses in multi-chip mode
  * **Root Cause**: Multiple compounding issues:
    1. `SyncSettingsToHardwareService()` was overwriting service's DeviceAddress with shared ViewModel property (0xA0)
    2. 7-bit addresses from JSON not being converted to 8-bit format before service creation
    3. Protocol switch early return preventing address updates when switching between same protocol
    4. Each tab loading GXXXX.json independently (6 times total)
  * **Issues Fixed**:
    1. **I2C Address Display**: Each chip now correctly shows its specific 8-bit I2C address
       - G8202P: `0x90` (8-bit format of 7-bit address 0x48)
       - G8202L: `0xE6` (8-bit format of 7-bit address 0x73)
    2. **Duplicate JSON Loading**: GXXXX.json now loaded once and shared across all tabs
    3. **Protocol Switch Detection**: Now detects both protocol and address changes
    4. **Independent Mode Address Isolation**: Prevents shared config from overwriting chip-specific addresses
  * **Key Changes**:
    - Added `ParseI2cAddress()` helper method for 7-bit to 8-bit address conversion (RegisterViewViewModel.cs:~1579)
    - Modified `SwitchProtocol()` to convert addresses before service creation (RegisterViewViewModel.cs:~1510)
    - Fixed `SyncSettingsToHardwareService()` to skip DeviceAddress sync in independent mode (RegisterViewViewModel.cs:~635)
    - Added `PreloadChipDefinitionsAsync()` in GxxxxViewModel to cache chip definitions (GxxxxViewModel.cs:~632)
    - Created `SelectChipByNameWithPreloadedChipsAsync()` to accept pre-parsed chips (RegisterViewViewModel.cs:~1313)
    - Enhanced protocol change detection to include address changes (RegisterViewViewModel.cs:~1470)
  * **Performance Impact**:
    - JSON file reads: 6 reads → 1 read (83% reduction)
    - Each chip tab maintains correct independent I2C address
    - Eliminated duplicate "載入晶片定義檔: GXXXX.json" log messages
  * **Debugging Process**:
    - Added extensive debug logging to trace execution flow
    - Discovered address overwrite in SyncSettingsToHardwareService()
    - Verified 7-bit to 8-bit conversion working correctly
    - Confirmed service creation with correct address
    - Cleaned up all debug logs after verification
  * **Testing Results**:
    - ✅ G8202P shows correct address: 0x90
    - ✅ G8202L shows correct address: 0xE6
    - ✅ Each tab maintains independent I2C address
    - ✅ GXXXX.json loaded once, shared across tabs
    - ✅ Clean logs with correct protocol switch messages
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs` (7 key changes)
    - `ViewModels/Families/GxxxxViewModel.cs` (preloading optimization)
    - `Services/Hardware/HardwareControlService.cs` (debug logging removed after fix)
  * **Build Status**: ✅ 0 errors, 0 warnings

* [x] **RegisterViewViewModel Major Refactoring** (2026-02-04, Commit: 1581eea):
  * **Purpose**: Refactor 3,977-line "God Class" into modular architecture following SOLID principles
  * **Results**: Reduced by 569 lines (-14.3%), extracted to 5 specialized services
  * **Phase 1: Core Helper Services** (-360 lines):
    - `Helpers/RegisterTreeFilter.cs` (149 lines): Register tree filtering and search logic
    - `Helpers/I2cAddressResolver.cs` (177 lines): I2C address resolution and peripheral extraction
    - `Services/JsonExportService.cs` (228 lines): JSON export operations
  * **Phase 2: Batch Operation Service** (-148 lines):
    - `Services/RegisterBatchOperationService.cs` (431 lines): Batch read/write/verify operations
    - Supports progress callbacks, paging logic, and command delays
  * **Phase 3: Utility Helper Service** (-61 lines):
    - `Helpers/RegisterViewHelper.cs` (171 lines): CRC calculation, formatting, tree navigation
  * **Benefits**:
    - ✅ Improved testability: services can be unit tested in isolation
    - ✅ Better maintainability: changes localized to specific services
    - ✅ Enhanced reusability: services available to other ViewModels
    - ✅ Cleaner code: ViewModel focuses on coordination, not implementation
    - ✅ Zero breaking changes: all functionality preserved
  * **Build Status**: ✅ 0 errors, 0 new warnings
  * **Pattern Established**: Reusable extraction pattern for other large ViewModels
  * **Modified Files**: 7 files (5 new services, 2 modified)

* [x] **Detailed Unmatched Items List After Batch Operations** (2026-02-04):
  * **Purpose**: Show complete list of all registers that failed verification after Read All/Write All
  * **Features**:
    - List all unmatched registers with detailed info in Console window
    - Show peripheral name, register name, address, reset value, and current value
    - Respect privacy settings (MXXXX + User Mode hides address/values)
    - Format as warning-level logs with header/footer markers ("=== 不匹配項目列表 ===")
  * **Output Format**:
    - Privacy Mode (MXXXX + User): `[Peripheral] RegisterName`
    - Normal Mode: `[Peripheral] RegisterName @ 0xADDR: 預設=0xRESET, 當前=0xVALUE`
  * **Benefits**:
    - ✅ Easy to identify which specific registers failed verification
    - ✅ Complete debugging information for troubleshooting
    - ✅ Searchable in Console window logs
    - ✅ Respects existing privacy protection architecture
  * **Modified Files**: `ViewModels/RegisterViewViewModel.cs` (Added 31 lines)

* [x] **Simplify Startup Flow by Removing Parallel Task Execution** (2026-02-04):
  * **Purpose**: Remove unnecessary parallelization for power service initialization to simplify code
  * **Changes**:
    - Remove Task.Run() and Task.WhenAll() parallelization for power service
    - Convert to direct sequential execution
    - Simplify error handling from AggregateException to standard try-catch
    - Add detailed debug logging for power service initialization
  * **Benefits**:
    - ✅ Simpler, more maintainable code
    - ✅ Easier debugging with linear execution flow
    - ✅ No practical performance impact (only one task was parallel)
    - ✅ Clearer error messages
  * **Modified Files**: `App.xaml.cs`, `GmtTestTool.csproj`

* [x] **Startup Deadlock and Circular Dependency Fix** (2026-02-04):
  * **Purpose**: Fix application hanging during startup at multiple critical points
  * **Issues Fixed**:
    1. **RegistryCacheService Deadlock**:
       - Problem: App stuck at RegistryCacheService.cs:53 trying to access Logger during initialization
       - Solution: Added lazy logger initialization with nullable `_logger` field
       - Use Debug.WriteLine during Initialize() instead of Logger
       - Conditional logging with fallback to Debug.WriteLine when Logger not ready
    2. **LoggerService ↔ OperationModeService Circular Dependency**:
       - Problem: App stuck at LoggerService.cs:157 trying to get IOperationModeService
       - Solution: Removed automatic mode subscription from LoggerService constructor
       - Created public InitializeModeSubscription() method for deferred initialization
       - Call InitializeModeSubscription() in App.xaml.cs after all services ready
    3. **Duplicate Hardware Initialization**:
       - Problem: Hardware initialization sequence running twice (duplicate logs)
       - Solution: Removed duplicate call from MainViewModel, rely on automatic initialization in UsbConnectionViewModel
    4. **Duplicate UART Configuration During Property Initialization**:
       - Problem: ApplyUartSettingsAsync() called multiple times when loading configuration
       - Solution: Guard ApplyUartSettingsAsync() calls with _isUpdatingFromService check
  * **Service Initialization Order (Fixed)**:
    1. BuildServiceProvider()
    2. RegistryCacheService.Initialize() (uses Debug.WriteLine)
    3. Get ILogger (LoggerService created, no mode subscription yet)
    4. Get LanguageService
    5. Get ConfigurationManager
    6. logger.InitializeModeSubscription() (safe: all services ready)
    7. USB Auto-detection
    8. OnDeviceConnected
    9. Hardware initialization (once only)
  * **Modified Files** (7 files):
    - `App.xaml.cs`: Added InitializeModeSubscription() call
    - `Services/Infrastructure/LoggerService.cs`: Deferred mode subscription
    - `Services/Infrastructure/RegistryCacheService.cs`: Lazy logger initialization
    - `Services/Interfaces/ILogger.cs`: Added InitializeModeSubscription() method
    - `Services/Interfaces/IOperationModeService.cs`: Use Debug.WriteLine in constructor
    - `ViewModels/MainViewModel.cs`: Removed duplicate hardware init call
    - `ViewModels/RegisterViewViewModel.cs`: Guard UART config with _isUpdatingFromService
  * **Testing Results**:
    - ✅ App starts without deadlock
    - ✅ All services initialize in correct order
    - ✅ Registry cache loads successfully
    - ✅ OperationMode persists across restarts
    - ✅ Single hardware initialization sequence
    - ✅ Single UART configuration per baud rate change
    - ✅ Console Window shows clean logs

* [x] **Debug.WriteLine Migration to Logger.Debug** (2026-02-04):
  * **Purpose**: Move all Visual Studio debug output to Console window as [DEBUG] messages for better debugging experience
  * **Problem**:
    - 30+ Debug.WriteLine calls scattered across codebase
    - Debug output only visible in Visual Studio Output window
    - Inconsistent logging - some messages in Console, some in VS Output
    - Users couldn't see startup flow and diagnostic messages
  * **Solution**: Replace all Debug.WriteLine with Logger.Debug() calls
  * **Changes by File**:
    1. **App.xaml.cs** (4 calls):
       - Language service initialization messages
       - Configuration manager initialization messages
       - Moved Logger initialization earlier for better logging coverage
    2. **LanguageService.cs** (3 calls):
       - Language dictionary loading/removal
       - String cache update notifications
    3. **RegistryCacheService.cs** (8 calls):
       - Cache initialization (each key-value pair)
       - GetValue/SetValue operations
       - Registry read/write confirmations
    4. **ConfigurationManager.cs** (11 calls):
       - Added ILogger injection to constructor
       - Config migration start/complete messages
       - I2C/UART/PWM migration progress
       - Backup file notifications
    5. **IOperationModeService.cs** (3 calls):
       - Mode changes and Registry saves
       - Mode loading from Registry
       - Wrapped in try-catch to avoid circular dependency
    6. **M8322ViewModelBase.cs** (1 call removed):
       - Removed non-essential GetExtendedAttributes diagnostic
    7. **SpeedCurve Controls** (5 calls removed):
       - Removed layout import error messages (non-critical)
       - Removed plot coordinate debugging (not user-facing)
  * **Modified Files** (10 total):
    - Core services: App.xaml.cs, ConfigurationManager.cs, LanguageService.cs, RegistryCacheService.cs, IOperationModeService.cs
    - ViewModels: M8322ViewModelBase.cs
    - Views: SpeedCurveOooControl, SpeedCurveCooControl, SpeedCurveCcoControl, SpeedCurveCopControl
  * **Impact**:
    - ✅ All startup debug messages now visible in Console window with [DEBUG] prefix
    - ✅ Complete visibility into: Registry cache loading, language service, config migration
    - ✅ Operation mode changes logged to Console
    - ✅ Unified logging infrastructure - no need to check VS Output window
    - ✅ Better debugging experience for users and developers
  * **Example Debug Messages Now Visible**:
    ```
    [DEBUG] [App] 初始化語言服務...
    [DEBUG] [LanguageService] 字串快取已更新: 245 項
    [DEBUG] [RegistryCacheService] GetValue: key=Language, value=2
    [DEBUG] [ConfigurationManager] 開始初始化配置...
    [DEBUG] [OperationModeService] 從 Registry 載入模式: modeInt=0, CurrentMode=UserMode
    ```

* [x] **Auto Verify Logging Visibility Fix** (2026-02-04):
  * **Purpose**: Fix missing auto verify logs when AutoWrite + AutoVerify are enabled
  * **Problem**:
    - Auto verify logs used `_logger.Debug()` which was disabled in Release builds (`#if DEBUG`)
    - Users couldn't see verification feedback in production
    - Inconsistent with manual write verification (which used `Information` level)
  * **Solution**:
    - Changed 4 logging statements in `VerifyRegisterWrite()` from `Debug` to `Information` level
    - Lines modified: 3785, 3789 (read operation), 3797, 3801 (success verification)
    - Failure logs already used `Warning` level (no change needed)
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: Log level changes in VerifyRegisterWrite method
  * **Log Format**:
    - Read: `[AutoVerify] 讀取暫存器 {name} 以驗證寫入`
    - Success: `[AutoVerify] 驗證成功: {name} = 0x{value}`
    - Failure: `[AutoVerify] 驗證失敗: 寫入=0x{w}, 讀回=0x{r}` (Warning level)
  * **Privacy Protection Maintained**:
    - `ShouldHideRegisterDetails()` still applies to all logs
    - MXXXX + User Mode: Hides address/values, shows register names only
    - Other combinations: Shows full details
  * **Impact**:
    - ✅ Auto verify logs now visible in both Debug and Release builds
    - ✅ Consistent logging behavior with manual write verification
    - ✅ Better user experience with real-time verification feedback
    - ✅ No security/privacy regression

* [x] **Register View Toolbar Icons Replacement** (2026-02-03):
  * **Purpose**: Replace text buttons with icons for cleaner, more compact toolbar
  * **Changes**:
    - Replace "讀取全部" text with 📖 icon (Read All) - Tooltip: "讀取全部"
    - Replace "寫入全部" text with ✏️ icon (Write All) - Tooltip: "寫入全部"
    - Replace "重新載入" text with 🔄 icon (Reload) - Tooltip: "Load Reset Values"
    - Add tooltips for full descriptions on hover
    - FontSize: 16 for better visibility
  * **Modified Files**:
    - `Views/RegisterViewUserControl.xaml`: Button content and tooltip updates
  * **Impact**: More compact toolbar, better visual design, improved user experience

* [x] **GXXXX Multi-Chip Mode Register View UI Enhancement** (2026-02-03):
  * **Purpose**: Improve Register View UI for GXXXX multi-chip mode by hiding chip selection ComboBox and showing reload button
  * **Features**:
    - Hide chip selection ComboBox in multi-chip mode (each tab already knows its chip)
    - Show reload button to refresh current tab's chip definition
    - Apply to both embedded tab view and standalone Register Window
    - Maintain normal behavior for single-chip mode and other chip families
  * **Implementation**:
    - Added `IsGxxxxMultiChipMode`, `ChipComboBoxVisibility`, `ReloadButtonVisibility` properties to RegisterViewViewModel
    - Added `SetGxxxxMultiChipMode(bool)` method to configure visibility
    - Updated GxxxxViewModel to call `SetGxxxxMultiChipMode(true)` for multi-chip tabs and windows
    - Restructured RegisterViewUserControl.xaml toolbar for independent visibility control
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: Added multi-chip mode properties and method
    - `ViewModels/Families/GxxxxViewModel.cs`: Call SetGxxxxMultiChipMode for tabs/windows
    - `Views/RegisterViewUserControl.xaml`: Separate visibility bindings for ComboBox and button
  * **UI Behavior**:
    - Single-chip mode: ComboBox visible, reload button hidden
    - Multi-chip mode tab: ComboBox hidden, reload button visible
    - Multi-chip mode window: ComboBox hidden, reload button visible
  * **Impact**: Cleaner, more intuitive UI for multi-chip workflow

* [x] **Register View Menu Optimization** (2026-02-03):
  * **Purpose**: Remove duplicate refresh menu item and add Read All/Write All to menu for better accessibility
  * **Changes**:
    1. **Removed Duplicate Refresh Menu Item**:
       - Removed "重新整理(_R)" menu item that duplicated "讀取全部" toolbar button
       - Removed unused `RefreshCommand` wrapper method from RegisterViewViewModel
       - Cleaned up all `NotifyCanExecuteChangedFor(nameof(RefreshCommand))` references
    2. **Added Read All/Write All to Register Menu**:
       - Added "📖 讀取全部(_A)" menu item with book icon
       - Added "✏️ 寫入全部(_W)" menu item with pencil icon
       - Positioned between "顯示資訊面板" and "Batch Reset"
       - Keyboard shortcuts: Alt+R,A (Read All), Alt+R,W (Write All)
       - Kept toolbar buttons (both menu and toolbar available)
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: Removed RefreshCommand method and references
    - `Views/RegisterViewUserControl.xaml`: Removed duplicate menu item, added Read/Write All menu items
  * **Menu Structure**:
    ```
    暫存器(_R)
    ├── 定義檔管理 (Engineering Mode)
    ├── 配置檔管理
    ├── 顯示資訊面板
    ├── 📖 讀取全部(_A)  ← NEW
    ├── ✏️ 寫入全部(_W)  ← NEW
    └── Batch Reset (Hex)
    ```
  * **Impact**: Cleaner menu, better discoverability, no duplicate functionality

* [x] **OperationMode Persistence Fix** (2026-02-03, Commit: edce5b1):
  * **Purpose**: Fix critical DI initialization order issue causing OperationMode to always reset to UserMode on startup
  * **Problem**:
    - OperationModeService was created before RegistryCacheService.Initialize() ran
    - LoggerService construction indirectly triggered OperationModeService creation
    - OperationModeService read from empty cache (count=0), always getting default UserMode value
    - Registry persistence completely broken - mode never restored on restart
  * **Root Cause**: DI service resolution order not accounting for cache initialization dependency
  * **Solution**:
    - Move RegistryCacheService.Initialize() to execute immediately after BuildServiceProvider()
    - Initialize cache BEFORE any service requests (especially Logger)
    - Change from async background init to synchronous init
  * **Implementation**:
    - `App.xaml.cs`: Reorder initialization (line 70-73)
      ```csharp
      ServiceProvider = services.BuildServiceProvider();
      var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
      cacheService.Initialize();  // MUST be first
      var logger = ServiceProvider.GetRequiredService<ILogger>();  // Now safe
      ```
    - `IOperationModeService.cs`: Add debug logging, protect Logger calls
    - `RegistryCacheService.cs`: Add comprehensive diagnostics
  * **Impact**:
    - ✅ Operation mode correctly persists to Registry (HKCU\Software\GmtTestTool260101)
    - ✅ BackDoorMode/EngineeringMode restore on application restart
    - ✅ Status bar displays correct mode on startup
    - ✅ No breaking changes to other functionality
  * **Documentation**: CLAUDE.md new section 4 "DI 容器服務初始化順序"
  * **Lessons Learned**: DI container service initialization order is critical when services have cache dependencies

* [x] **I2C Test View Configuration Persistence Fix** (2026-02-03, Commit: e0d5dfb):
  * **Purpose**: Ensure I2C Test View respects unified appsettings.json configuration (OPT-6 compliance)
  * **Problems**:
    1. I2cTestViewModel.SaveConfig wrote to obsolete standalone file
    2. UserPreferencesService pointed to wrong path (configuration/appsettings.json)
    3. Build process created duplicate appsettings.json in configuration/ folder
    4. Configuration not synchronized with OPT-6 architecture
  * **Solution**:
    - I2cTestViewModel: Remove ConfigFilePath constant, use I2cConfigService.SaveAsync()
    - UserPreferencesService: Correct path from "configuration/appsettings.json" to "appsettings.json" (root)
    - GmtTestTool.csproj: Replace wildcard with explicit file list (gpioconfig.json, gpioconfig_gxxxx.json)
    - Views: Improve UI with collapsible Advanced settings Expander
  * **Modified Files**:
    - `ViewModels/I2cTestViewModel.cs`: Async SaveConfig using config service
    - `Services/Infrastructure/UserPreferencesService.cs`: Corrected config path
    - `GmtTestTool.csproj`: Explicit Content includes, remove .bak entries
    - `Views/I2cTestUserControl.xaml`: Wrap Advanced section in Expander
  * **Impact**:
    - ✅ I2C Test View saves/loads from root appsettings.json
    - ✅ No runtime duplicate configuration/appsettings.json
    - ✅ Full compliance with OPT-6 unified configuration architecture
    - ✅ Cleaner UI with collapsible settings
  * **Note**: UART Test View already compliant, no changes needed

* [x] **Detailed I2C Logging for Bulk Operations** (2026-02-03, Commit: a0df56a):
  * **Purpose**: Add register-level debugging visibility for Read All / Write All operations
  * **Scope**: I2C protocol only (UART remains summary-only)
  * **Implementation**: Log each register with address and value during bulk operations
    - Format: `[I2C Read/Write] 0x{address} = 0x{value}`
    - Covers both batch operations and individual operations within bulk commands
    - No privacy filtering: Always shows full details for debugging
  * **Modified Locations** in `RegisterViewViewModel.cs`:
    - Line ~2714: Batch read operations
    - Line ~2732: Individual read operations
    - Line ~2924: Individual write operations
    - Line ~2936: Batch write operations
  * **Benefits**:
    - ✅ Enhanced debugging for I2C communication issues
    - ✅ Register-level visibility in bulk operations
    - ✅ Protocol-specific logging (doesn't affect UART)

* [x] **Cleanup Obsolete Build Artifacts** (2026-02-03, Commit: 225e34f):
  * **Purpose**: Remove temporary files and old backups from repository
  * **Removed**:
    - Build logs: build_log.txt, build_output*.txt
    - Config backups: *.json.bak (i2cconfig, pwmconfig, uartconfig)
    - Temp scripts: convert_m8160.py, inspect_excel.py
    - Old investigation files: 2026-01-25-integrate-modelsi2cconfigcs-configurationua.txt
  * **Impact**: Cleaner repository, reduced noise in git status

* [x] **G8202pViewModel Refactoring** (2026-02-02):
  * **Purpose**: Eliminate code duplication and improve maintainability of G8202P chip-specific logic
  * **Scope**: Comprehensive refactoring of voltage control and fault monitoring logic
  * **Implementation**:
    - **New Helper Class**: `VoltageControlHelper` in `Helpers/VoltageControlHelper.cs`
      - Handles LSB/MSB register pairs for voltage controls
      - Provides methods: `GenerateItemList()`, `SyncFromRegisters()`, `UpdateRegisters()`, `SubscribeToChanges()`, `ReadAsync()`, `WriteAsync()`
      - Reusable pattern for other dual-register controls
    - **Modified ViewModel**: `ViewModels/G8202pViewModel.cs`
      - Replaced 6 × 100+ lines of repetitive voltage control code with dictionary-based helper pattern
      - Split 113-line `StartReadFault()` into 6 focused methods
      - Split initialization logic into 5 specialized methods
      - Simplified command methods from 40 lines to 8 lines
  * **Code Reduction**:
    - **Before**: 949 lines
    - **After**: ~590 lines (38% reduction, ~360 lines removed)
    - **Eliminated**: ~400 lines of voltage control duplication
  * **Refactored Methods**:
    1. **Voltage Controls**: 6 property handlers reduced to 1-line calls
    2. **Fault Monitoring**: Split into `ClearFaultMonitorError()`, `UpdateFaultProgressUI()`, `ResetFaultProgressUI()`, `ReadFaultRegistersAsync()`, `ReadSingleFaultRegisterAsync()`, `HandleFaultMonitorError()`
    3. **Initialization**: Split into `InitializeVoltageControls()`, `InitializeVoltageVarList()`, `InitializeFaultFlags()`, `InitializeBypassFlags()`, `InitializePgSelControl()`
    4. **Commands**: `ReadTwoBytesVoltage()`, `WriteTwoBytesVoltage()` using dictionary lookup
  * **Benefits**:
    - ✅ **DRY Principle**: Eliminated massive code duplication
    - ✅ **Single Responsibility**: Each method has one clear purpose
    - ✅ **Easier Debugging**: Smaller, focused methods
    - ✅ **Better Error Isolation**: Issues easier to locate
    - ✅ **Reusability**: `VoltageControlHelper` can be used for other chips
    - ✅ **Testability**: Separated concerns easier to unit test
  * **Modified Files**:
    - `Helpers/VoltageControlHelper.cs` (NEW - 115 lines)
    - `ViewModels/G8202pViewModel.cs` (MODIFIED - 38% reduction)
  * **Testing Status**:
    - ✅ `dotnet build` successful (0 Warnings, 0 Errors)
    - ⏳ Functional testing pending (requires G8202P hardware)
  * **Design Principles Applied**: DRY, SRP, Strategy Pattern, Template Method Pattern
  * **No Functional Changes**: All original behavior preserved

* [x] **MXXXX User Mode Logging Privacy Feature** (2026-01-30):
  * **Purpose**: Protect sensitive register information for MXXXX chips in production User Mode
  * **Scope**: Automatically hide register addresses and values in logs when:
    - Chip family is MXXXX (M8322CA, M8421, etc.)
    - AND operation mode is User Mode
  * **Implementation**:
    - **New Method**: `ShouldHideRegisterDetails()` in `RegisterViewViewModel.cs`
      - Detection logic: `MainViewModel?.CurrentFamilyViewModel is Families.MxxxxViewModel && _operationModeService.CurrentMode == OperationMode.UserMode`
    - **Modified 5 logging locations**:
      1. `ReadSingleRegister()` (~line 3076): Manual read operations
      2. `WriteSingleRegister()` (~line 3140): Manual write operations
      3. `PerformAutoWriteIfNeeded()` (~line 3625): AutoWrite operations
      4. `VerifyRegisterWrite()` (~lines 3661, 3666, 3673): AutoVerify operations (3 log statements)
  * **Logging Behavior**:
    - **MXXXX + User Mode**: Only shows register names (e.g., `[R] 讀取暫存器 REG_CTRL`)
    - **All other combinations**: Shows full addresses and values (e.g., `[R] 讀取 0x0010 = 0x5A`)
  * **What is Protected**:
    - ✅ Register physical addresses (memory map concealment)
    - ✅ Register values (sensitive configuration concealment)
    - ✅ Peripheral base addresses (calculated addresses not logged)
  * **What Remains Visible**:
    - ✅ Register functional names (e.g., "MOTOR_SPEED")
    - ✅ Operation success/failure status
    - ✅ Verification results (pass/fail)
    - ✅ UI status messages
  * **Impact Analysis**:
    - **Chip families affected**: MXXXX only
    - **Chip families unaffected**: GXXXX, Generic chips (always show full details)
    - **Operation modes unaffected**: BackDoor Mode, Engineering Mode (always show full details)
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs`: 1 new method + 5 logging locations modified
  * **Documentation**:
    - **Technical Guide**: `docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md` (comprehensive 400+ lines)
    - **CLAUDE.md Updates**: Added section 7 "日誌隱私保護規範" + document index entry + project convention rule
    - **Testing Guide**: Included manual test procedures (TC-01 to TC-05) and unit test recommendations
  * **Testing Status**:
    - ✅ `dotnet build` successful (0 Warnings, 0 Errors)
    - ⏳ Hardware testing pending (requires MXXXX chip + User Mode verification)
  * **Design Principles Applied**: SRP, OCP, DIP, DRY (see documentation)
  * **Related Features**: Works in conjunction with log encryption (v3.7.0) for enhanced security

* [x] **Log Verbosity Fix - Multi-Chip Mode Duplicate Operations** (2026-01-29):
  * **Bug #1 - Duplicate ViewModel Subscriptions (CRITICAL)**: Fixed duplicate operations in multi-chip mode
    - **Root Cause**: `ChipModelCacheService` returned shared `RegisterModel` instances, causing multiple ViewModels to subscribe to same models
    - **Solution**: Disabled cache for independent mode in `RegisterViewViewModel.cs` (lines 1805-1820)
    - **Impact**: Eliminated ALL duplicate property change notifications, CRC updates, and AutoWrite/AutoVerify operations (50% log reduction)
  * **Bug #2 - AutoVerify "Extra Write"**: Investigation revealed this was NOT a separate bug
    - **Finding**: Apparent "write" within AutoVerify was actually interleaved logs from duplicate AutoWrite (Bug #1)
    - **Timeline Analysis**: Careful timestamp analysis showed concurrent execution of duplicate operations
    - **Resolution**: Fixed by resolving Bug #1
  * **Bug #3 - Excessive DEBUG Logging**: Reduced verbosity for single-register I2C operations
    - **Root Cause**: Every I2C operation logged 5-7 DEBUG lines with per-register details
    - **Solution**: Commented out/made conditional verbose logs in `I2cOverHidService.cs` (7 locations)
    - **Changes**: Only log batch operation details when count > 1, only log I2C address changes when address actually changes
    - **Impact**: Single-register operations reduced from 7-8 lines → 2-3 lines (60-70% reduction)
  * **Overall Results**:
    - **Before**: ~30 log lines for 1-bit register change
    - **After**: ~5-8 log lines expected (73-83% reduction)
    - **Performance**: Reduced log file size, fewer property change notifications, improved UI responsiveness
  * **Modified Files**:
    - `ViewModels/RegisterViewViewModel.cs` (lines 1805-1820, 3250)
    - `Services/Hardware/I2cOverHidService.cs` (lines 326, 370, 413, 445, 500, 506, 522)
  * **Documentation**: Complete fix documentation in `docs/LOG_VERBOSITY_FIX_2026-01-29.md`
  * **Testing Status**: Build successful ✅ (0 Warnings, 0 Errors), hardware testing pending ⏳
  * **Key Learning**: Multi-chip mode requires careful cache management to avoid duplicate subscriptions

* [x] **配置檔案架構優化與 OPT-6 遷移完成** (2026-01-28):
  * **appsettings.json 位置變更**: 從 `configuration/` 移至專案根目錄
    - **Modified Files**: `SystemSettings.cs`, `BaseConfigService.cs`, `ConfigurationManager.cs`, `GmtTestTool.csproj`
    - **New Structure**:
      - 專案根目錄: `appsettings.json` (主要配置)
      - 輸出目錄: `bin/Debug/net9.0-windows/appsettings.json` (自動複製)
    - **Benefits**: 簡化專案結構，符合 .NET 專案慣例
  * **usbconfig.json 嵌入式資源化**:
    - 設為嵌入式資源，不再複製到輸出目錄
    - 擴展 `EmbeddedResourceHelper` 支援 `configuration` 資料夾
    - 移除 `UsbDeviceManager` 和 `UsbConnectionViewModel` 中的 `File.Exists()` 檢查
    - 支援使用者覆蓋：可在輸出目錄放置自訂 `usbconfig.json`
  * **RegisterViewViewModel UART 配置遷移**: 完成 OPT-6 架構遷移
    - 移除直接存取 `uartconfig.json` 的程式碼 (`SaveUartSettings()` 方法)
    - 注入 `UartConfigService`，使用統一配置服務架構
    - 新增 `UartConfigChanged` 事件和 `UartConfigChangedEventArgs` 類別
    - 更新屬性變更處理器使用 `UartConfigService.UpdateXxxAsync()`
    - 實現跨視圖參數自動同步（RegisterView ↔ UART Test View）
  * **Testing Results**:
    - ✅ `dotnet build` 編譯成功（0 警告，0 錯誤）
    - ✅ appsettings.json 位於正確位置（專案根目錄和輸出根目錄）
    - ✅ usbconfig.json 嵌入式資源載入正常
    - ✅ 所有配置服務運作正常

* [x] **Configuration File Rename: system.json → appsettings.json** (2026-01-27):
  * **Motivation**: 符合 .NET 生態慣例,語意更清晰（應用程式設定而非僅系統設定）
  * **Scope**: 全專案重新命名作業
    - **程式碼修改**: 9 個 C# 檔案（核心配置服務 + ViewModels）
    - **文件更新**: 17 個 Markdown 檔案（CLAUDE.md, GEMINI.md, OPT2/OPT6 相關文件等）
    - **檔案重新命名**: `configuration/system.json` → `configuration/appsettings.json`
    - **總引用更新數**: 89 處
  * **Modified Files**:
    - `Models/SystemSettings.cs`: 更新 Load()/Save() 預設路徑
    - `Services/Infrastructure/BaseConfigService.cs`: 更新建構子路徑
    - `Services/Infrastructure/ConfigurationManager.cs`: 更新系統路徑和遷移註解
    - `Services/Infrastructure/UserPreferencesService.cs`: 更新載入路徑
    - 5 個檔案的註解更新（ChipStateService, ConsoleViewModel, ChipFamilyViewModelBase 等）
  * **Backward Compatibility**: `ConfigurationManager` 自動遷移舊配置檔案（i2cconfig.json, uartconfig.json, pwmconfig.json）到新檔案
  * **Testing Results**:
    - ✅ `dotnet build` 編譯成功（0 警告，0 錯誤）
    - ✅ 配置載入正常
    - ✅ 所有配置服務運作正常
  * **Impact**: 無破壞性變更，ConfigurationManager 會自動處理檔案遷移

* [x] **UsbDeviceManager Thread Safety Fix: NullReferenceException** (2026-01-27):
  * **Problem**: `DisconnectAsync()` 在第 256 行拋出 `System.NullReferenceException: Object reference not set to an instance of an object`
  * **Root Cause**: **多執行緒競爭條件（Race Condition）**
    - 第 250 行檢查 `_currentDevice != null`
    - 在第 256 行執行前，另一個執行緒將 `_currentDevice` 設為 `null`
    - 嘗試取消訂閱事件時拋出 NullReferenceException
  * **Solution**: 使用 **Snapshot Pattern**（局部變數快照）避免 TOCTOU（Time-Of-Check to Time-Of-Use）錯誤
    ```csharp
    // 修復前（有競爭條件）
    if (_currentDevice != null) {
        _currentDevice.ConnectionStateChanged -= ...;  // ← 可能已為 null
    }

    // 修復後（執行緒安全）
    var device = _currentDevice;  // ← 快照
    if (device != null) {
        device.ConnectionStateChanged -= ...;  // ← 安全
    }
    ```
  * **Modified Methods**:
    - `DisconnectAsync()` (第 248-269 行)
    - `DisconnectSync()` (第 276-320 行，修復 2 處)
  * **Testing Results**:
    - ✅ 編譯成功
    - ✅ 無 NullReferenceException
  * **Key Learnings**: 在多執行緒環境中，檢查與使用參考型別欄位之間必須使用局部變數快照，這是避免競爭條件的標準做法
  * **File**: `Services/Infrastructure/UsbDeviceManager.cs`

* [x] **v3.7.0: 日誌檔案自動加密功能** (2026-01-25):
  * **Feature**: 根據操作模式自動加密應用程式日誌 (User/BackDoor Mode: XOR 加密, Engineering Mode: 明文)
  * **Implementation**:
    - 新增 `XorEncryptedFileSink`: 自訂 Serilog Sink,繞過 StreamWriter 緩衝,直接控制 XOR 加密過程
    - 新增 `XorEncryptionStream`: Stream Wrapper (已棄用,保留供參考)
    - 重構 `LoggerService`: 動態日誌引擎,模式切換時自動關閉舊日誌並創建新日誌
    - 增強 `FileHelper.AutoDetectAndDecrypt`: 支援日誌檔案解密 (非 JSON 格式)
  * **Bug Fixes**:
    - ✅ 修復 `logs/` 資料夾不存在錯誤
    - ✅ 修復 StreamWriter 緩衝導致的 XOR key 索引錯位
    - ✅ 修復 AutoDetectAndDecrypt 只接受 JSON 的問題
  * **Documentation**: 新增 3 份文件 (實作指南、程式碼更新總結、UI 結構 v1.5)
  * **Key Technical Details**:
    - XOR Key 索引計算: 使用全域 `_totalBytesWritten` 追蹤確保加密一致性
    - 偵測順序: JSON → AES → XOR (LOG) → 明文 → 未知
    - 新增 `IsReadableText()` 檢查 (控制字元 <10%)
  * **Commit**: c167739 (8 files, +1251/-71 lines)
  * **BREAKING CHANGE**: 舊的加密日誌無法解密 (需重新產生)

* [x] **OPT-6: 配置整合架構與死鎖修復** (2026-01-25):
  * **Problem**: 應用程式啟動時卡住,兩個進度對話框重疊顯示,`BaseConfigService<T>` 的 `UpdateConfigAsync()` 造成重複鎖定死鎖。
  * **Root Cause**: `SemaphoreSlim` 不是可重入鎖 (non-recursive lock),在 `UpdateConfigAsync()` 中已獲取鎖後,內部調用 `SaveAsync()` 又嘗試獲取同一個鎖,導致死鎖。
  * **Solution**: 建立不帶鎖的核心方法 `SaveAsyncCore()`,分離帶鎖和不帶鎖的實現:
    - `SaveAsync()`: 公開 API,包含鎖保護
    - `SaveAsyncCore()`: 內部核心實現,不包含鎖
    - `UpdateConfigAsync()`: 獲取鎖後調用 `SaveAsyncCore()`
  * **Architecture Benefits**:
    - 統一配置檔案: I2C/UART/PWM 整合到 `appsettings.json`
    - 模組化設計: `BaseConfigService<T>` 抽象基類 + 具體服務
    - 事件驅動同步: 跨視圖參數自動同步
    - 自動遷移: 向後兼容舊配置檔案 (i2cconfig.json, uartconfig.json, pwmconfig.json)
  * **Testing Results**:
    - ✅ 啟動正常 (無死鎖)
    - ✅ 配置載入成功
    - ✅ 跨視圖同步正常
  * **Key Learnings**: 在非同步方法中使用 `SemaphoreSlim` 時,務必避免在鎖內部調用其他也會獲取同一個鎖的方法。使用 "Core" 模式分離帶鎖和不帶鎖的實現。
  * **Commits**: 83a2d94 (Refactor), 6f83ba7 (PwmTestViewModel migration)

* [x] **MainWindow UI 結構文件與選單控制優化** (2026-01-25):
  * **Documentation**: 建立完整的 `MAINWINDOW_UI_STRUCTURE.md` 文件,涵蓋選單、工具列、狀態列和 Visibility 控制邏輯。
  * **ShowUartTests 優化**: 新增 MXXXX 晶片專屬判斷:
    - GXXXX 晶片: 只在 Engineering Mode 顯示 UART Tests
    - **MXXXX 晶片**: 在 BackDoor Mode 或 Engineering Mode 都顯示 UART Tests (新增)
    - 其他晶片: 維持原邏輯 (BackDoor/Engineering 都顯示)
  * **PropertyChanged 通知優化**: Operation Mode 變更時通知所有選單顯示相關屬性 (`ShowGxxxxEngineeringMenu`, `ShowModeSensitiveMenu`, `ShowI2cTest`, `ShowGpioTest`, `ShowUartTests`, `ShowPwmTest`)
  * **Commits**: bd4dbad (docs + fix)

* [x] **OPT-4: Startup Performance Optimization - Deadlock Fix** (2026-01-24):
  * **Problem**: Application hung indefinitely at `Task.WaitAll()` during startup due to classic WPF async deadlock.
  * **Root Cause**: Logger calls in parallel startup tasks attempted to update `ConsoleViewModel` on UI Thread, which was blocked by `Task.WaitAll()` → deadlock.
  * **Solution**: Replaced Logger calls with `System.Diagnostics.Debug.WriteLine()` in:
    - `RegistryCacheService.InitializeAsync()`: Removed `Logger.Information/Warning/Error` calls
    - `SystemPowerService.PreventSleep()`: Removed `Logger.Information/Warning/Error` calls
  * **Testing Results**:
    - ✅ Application starts successfully within 10 seconds
    - ✅ Log files written correctly (972 bytes with full startup trace)
    - ✅ Normal CPU/Memory usage (9s CPU time, 196 MB)
    - ✅ No freezing or UI blocking
  * **Key Learnings**: Never call UI-dependent services (like Logger with ViewModel binding) inside parallel tasks awaited synchronously on UI Thread.
  * **Commits**: fec98db (fix), b4c6e52 (version bump)

* [x] **OPT-2: Chip Selection Unification (Template Method Pattern)** (2026-01-24):
  * **Problem**: 三個 Family ViewModels (MxxxxViewModel, GxxxxViewModel, GenericChipFamilyViewModel) 存在 400+ 行重複的晶片初始化邏輯,且 GenericChipFamilyViewModel 的自動選擇功能完全不工作。
  * **Solution**: 實施 Template Method Pattern,建立 `ChipFamilyViewModelBase` 統一晶片載入與選擇邏輯。
  * **Architecture Changes**:
    - 新增 `IChipFamilyViewModel.InitializeAsync()` 介面方法
    - 建立 `ChipFamilyViewModelBase` 抽象基類 (419 lines):
      - Template Method: `InitializeAsync()` - 標準初始化流程
      - Virtual Hooks: `OnAfterChipsLoadedAsync()`, `OnSelectedChipChangedCoreAsync()`
      - Unified Selection Priority: `appsettings.json` → `Registry` → `null`
    - 重構 3 個 Family ViewModels 繼承基類:
      - `MxxxxViewModel`: 536 → 343 lines (↓36%)
      - `GxxxxViewModel`: 770 → 697 lines (↓9.5%)
      - `GenericChipFamilyViewModel`: 189 → 52 lines (↓72.5%) **關鍵修復!**
    - 更新 `MainViewModel` 統一呼叫 `InitializeAsync()`
  * **Code Metrics**: 總計 1497 → 1092 lines (↓27% 重複代碼消除)
  * **Bug Fixes**: 修復 GenericChipFamilyViewModel 自動選擇不工作的問題 (Scenario 6)
  * **Commits**: 5 commits (9c8b3e9, 5157ad8, 18a50fe, 97ae7fb, dd998a4)
  * **Documentation**: 新增 10 份詳細文檔 (分析報告、實施計畫、測試指南)
  * **Testing Status**: 編譯成功 ✅ (0 Warnings, 0 Errors), 手動測試待執行 ⏳

* [x] **Startup Log Reduction & Chip Selection Fix** (2026-01-24):
  * **Log Optimization**: Implemented time-based deduplication for chip switching (2s cooldown) and downgraded non-critical logs to Debug, reducing startup noise by 80%.
  * **Default Chip Selection**: Removed automatic selection of the first chip (M8322BB) in `RegisterViewViewModel`. Selection now strictly respects `appsettings.json` or Registry.
  * **Console Configuration**: Enabled `maxLineCount` configuration via `appsettings.json` -> `console` object.
  * **Build Fix**: Resolved `SystemSettings.cs` property duplication error.

* [x] **GXXXX Tab Visibility Control** (2026-01-23):
  * **User Mode Safety**: Implemented automatic hiding of "Test" and "Pattern Generator" tabs in User Mode to simplify the interface for end-users.
  * **ViewModel Logic**: Bound tab visibility to `IsBackDoorOrEngineeringMode` in `GxxxxViewModel`.

* [x] **Dynamic GPIO Configuration** (2026-01-22):
  * **Configuration File**: Enabled loading GPIO configuration from `appsettings.json` (via `gpioConfigFile` attribute) instead of hardcoded paths.
  * **Tag Mapping**: Implemented `Tag` attribute in GPIO config for flexible pin mapping in `GxxxxViewModel`.

* [x] **G8202P V1 Migration** (2026-01-22):
  * **Architecture Upgrade**: Migrated legacy `G8202PPage.xaml` to `G8202pUserControl` with full MVVM support.
  * **UI Polish**: Integrated modern UI components and Expander controls for better space management.

* [x] **Fix G8202pViewModel Background Thread Crash** (2026-01-23):
  * **InvalidOperationException Fix**: Replaced `ReadRegisterCommand.ExecuteAsync` (UI-bound) with direct `ReadRegisterAction` delegate invocation in `StartReadFault` background loop.
  * **Stability Enhancements**: Prevented cross-thread UI access exceptions during register polling, ensuring thread safety for background hardware operations.

* [x] **Main Window CRC Sync & Live Update** (2026-01-23):
  * **Multi-Chip Mode Fix**: Fixed an issue where the Main Window toolbar displayed the Global RegisterView's CRC instead of the active tab's RegisterView CRC in Multi-Chip mode.
  * **Live Synchronization**: Implemented `SubscribeToRegisterChanges` in `RegisterViewViewModel` to ensure the Main Window toolbar updates immediately when register values change (e.g., user edits).
  * **Memory Leak Prevention**: Added `UnsubscribeFromRegisterChanges` in `ClearRegisterTree` to propertly release event subscriptions.
  * **UI Cleanup**: Removed redundant "REG:" and "FILE:" static labels from `MainWindow.xaml` to prevent duplicate text.

* [x] **G8202P UI Polish** (2026-01-22):
  * **Expanders**: Added `Expander` controls to "Fault Flags", "Bypass Flags", and "PG Sel" groups in `G8202pUserControl.xaml`, collapsed by default for a cleaner interface.

* [x] **PEN Control Implementation for GXXXX GPIO** (2026-01-21):
  * **Dedicated PenControlViewModel**: Created specialized ViewModel with proper async patterns and rollback mechanism
  * **Hardware Integration**: Integrated IO1/IO2 pins (PA2/PA3) with configurable TD1/TD2 timing delays
  * **UI Integration**: Added PEN control section to GPIO control panel with enable toggle and timing inputs
  * **Error Handling**: Comprehensive cancellation support, operation rollback, and user feedback
  * **Testing**: Full unit test suite (10 tests) covering all scenarios including cancellation and error recovery
  * **Architecture**: MVVM-compliant with dependency injection and proper separation of concerns

* [x] **GXXXX GPIO Control Panel** (2026-01-21):
  * **Simplified GPIO Control**: 新增 GPIO 控制彈出視窗，僅顯示 PA4 (ENA) 單一腳位控制
  * **Unified Architecture**: 使用 `GpioPinViewModel` 統一架構（與 `GpioTestViewModel` 一致）
  * **Auto-Trigger Loop**: 支援可設定 High/Low 時間的自動循環模式，具備重複執行選項
  * **UI Integration**: 整合至 GXXXX 系列左側邊欄（僅在 BackDoor/Engineering 模式顯示）
  * **GPIO Tabs Removal**: 依使用者要求移除 G8202L/G8202P 晶片視圖中的 GPIO 標籤頁
  * **DI Cleanup**: 註解未使用的 `IGpioHardwareService` DI 註冊，保留程式碼供未來擴展

* [x] **PatternGeneratorView UI Enhancement** (2026-01-21):
  * **Expander Controls**: 將基本參數、時序參數、Offset 參數三個 GroupBox 改為可收合的 Expander 控制項
  * **Default Collapsed State**: 所有 Expander 預設為收合狀態，提供更簡潔的初始介面
  * **Space Optimization**: 使用者可根據需要展開/收合參數區塊，節省螢幕空間
  * **Layout Preservation**: 保持原有的視覺樣式、佈局和資料綁定

* [x] **GXXXX Multi-Chip Register Window Management** (2026-01-21):
  * **Single Tab Focus**: 修改 Open Register 按鈕邏輯，只為目前選取的晶片標籤開啟暫存器視窗
  * **Window Deduplication**: 新增視窗追蹤機制，防止重複開啟相同晶片的暫存器視窗
  * **Foreground Activation**: 若視窗已存在，自動將其移至前景並激活
  * **Automatic Cleanup**: 視窗關閉時自動清理追蹤記錄，防止記憶體洩漏

* [x] **Register Snapshot & Firmware Save Fix** (2026-01-20):
  * **Firmware Version Fix**: 修復了存檔時韌體版本可能為 "Unknown" 的問題。現在系統會在存檔前檢查，若為 Unknown 且硬體已連線，則即時觸發手動刷新以獲取正確版本。
  * **GXXXX 家族相容性**: 自動隱藏並禁用 GXXXX 系列的快照加密選項。存檔時跳過加密詢問，強制以純文字儲存，確保符合硬體特性。
  * **Backdoor 存檔詢問**: 在非 User Mode 下儲存快照時，新增詢問對話框，允許開發者選擇是否包含 Backdoor 暫存器數值（預設為否）。
  * **API 介面公開**: 公開了底層通訊與主控層的韌體查詢介面，支援跨模組的手動連線狀態同步。

* [x] **Register View UX Enhancements** (2026-01-20):
  * **Context-Aware Batch Operations**: 重構了 `ReadAll` 與 `WriteAll` 指令，使其具備「上下文感知」能力。當使用者選中特定周邊、暫存器或欄位時，批次操作將僅套用於該周邊模組，大幅提升效率。
  * **Deselect All 功能**: 在右鍵選單中新增「取消選取」項，支援快速清除 TreeView 選取狀態並回復全域操作範圍。
  * **日誌精確化**: 批次操作日誌現在會顯示具體的目標周邊名稱。

* [x] **Register View Synchronization (Multi-Chip Mode)** (2026-01-20):
  * **Shared Model Cache**: 引入 `ChipModelCacheService` (Singleton)，確保同一晶片的多個視圖 (如 Main Window Tab + Pop-out Window) 共享同一個 `PeripheralModel` 實例，實現即時同步。
  * **UI 獨立性**: 視圖共享數據但保持 UI 狀態 (滾動、篩選) 獨立。
  * **記憶體管理**: `RegisterItemViewModel` 實作 `IDisposable` 並改良事件訂閱機制，配合 `ClearRegisterTree` 確保視窗關閉時正確釋放資源，防止記憶體洩漏。

* [x] **WebView2 Automation & Debugging** (2026-01-20):
  * **測試自動化**: 整合 `Playwright` 與 `pytest`，建立針對嵌入式 WebView 的自動化測試流程，包含報告生成與截圖功能。
  * **同步修復**: 解決了下拉選單非同步填充的時間差問題，並修復了不同 Profile 切換時的圖表殘留 (Ghost Chart) 與 ID 錯置 Bug。
  * **偵錯指南**: 建立 `WEBVIEW_DEBUG_TUTORIAL.md`，標準化 WebView 的遠端偵錯步驟。

* [x] **GXXXX 晶片系列支援與多晶片視圖實作** (2026-01-19):
  * **新增晶片支援**: 完成 G8202L 和 G8202P 晶片整合，建立 `GxxxxViewModel`, `G8202lViewModel`, `G8202pViewModel` 與 `GxxxxView`。
  * **多晶片視圖**: 實作可同時顯示多個晶片的 UI 架構，支援晶片間快速切換。
  * **暫存器值保留**: 切換晶片時保留暫存器數值，避免數據遺失。
  * **Open Register 優化**: 在多晶片模式下優化 Register View 開啟行為與 UI 佈局。
  * **UI 修復**: 修復 Multi-Chip Register View 載入問題，新增 `BoolToGridLengthConverter` 改善佈局控制。

* [x] **M8160AA 晶片支援整合** (2026-01-19):
  * **架構擴充**: 建立 `M8160ViewModelBase` 與 `M8160aaViewModel`，並整合至 MXXXX 系列視圖。
  * **DI 註冊**: 完成服務容器註冊與路由更新。

* [x] **PWM Test 模組重構** (2026-01-19):
  * **資料驅動設計**: 重構 PWM Test UI 與邏輯，採用資料驅動預設值機制。
  * **配置優化**: 更新 `pwmconfig.json` 結構，提升可維護性。

* [x] **Plot 模組功能增強** (2026-01-19):
  * **Rectangle Zoom**: 新增矩形框選縮放功能，支援精確區域放大。
  * **互動設計指南**: 建立 `plot_interaction_design_guide.md`，文件化繪圖互動規範。

* [x] **UI 佈局與工具列優化** (2026-01-19):
  * **主介面佈局**: 優化主視窗佈局與韌體更新邏輯流程。
  * **工具列重構**: 重構主視窗工具列，新增 `IChipFamilyViewModel` 介面統一晶片系列操作。
  * **權限控管**: 優化 MXXXX 與 M8322CA 介面配置及權限控管機制。
  * **綁定修復**: 修復 `ExtendedAttributes` 綁定問題。

* [x] **開發者文件擴充** (2026-01-19):
  * **晶片新增指南**: 建立 `ADD_NEW_CHIP_INSTRUCTION.md`，提供完整的晶片添加流程說明。
  * **AI 技能定義**: 更新 `.agent/skills/add-new-chip/SKILL.md`，強化 AI 輔助開發能力。

* [x] **MXXXX Programming Module Code Simplification** (2026-01-17):
  * **Boilerplate Reduction**: Introduced `RunAsync` and `HandleModeSwitchAsync` helpers to unify busy/status/error handling across MXXXX ViewModels.
  * **Architecture**: Refactored `MxxxxViewModel` and `ProgrammingModeViewModel` to be more data-driven and cohesive.

* [x] **Register Data Structure Code Simplification** (2026-01-17):
  * **ValueFormatter**: Introduced a centralized helper for numeric formatting and parsing, eliminating duplication in `RegisterModel`.
  * **Build Stability**: Fixed `CS8618` warning in `M8322caViewModel` ensuring cleaner builds.

* [x] **硬體服務層與韌體更新模組重構** (2026-01-17):
  * **Guarded Execution**: `I2cOverHidService` 與 `UartOverHidService` 全面採用 `ExecuteGuardedAsync` 模式，統一處理連線檢查、Boot 模式防護與資源鎖定。
  * **FirmwareUpdateService**: 使用 `BinaryPrimitives` 與 C# Range Syntax 現代化二進位操作，並移除手動位移運算。
  * **代碼簡化**: 消除硬體服務中的重複佇列清理與超時邏輯，提升可維護性。

* [x] **WPF-HTML Sync Code Simplification** (2026-01-17):
  * **Data-Driven**: Replaced manual `switch` and dictionary mapping in `M8322caViewModel` with a registry-based system (`RegisterSync`), reducing boilerplate.
  * **Direct ID Matching**: Standardized HTML IDs to match WPF Property Names (PascalCase) for zero-configuration binding.
  * **Generic JS**: Refactored `speedcurve.js` to handle any field or list update dynamically without manual mapping code.

* [x] **MXXXX 系列 UI 重構與 PGM 選項優化** (2026-01-17):
  * **UI 調整**: 將 PGM (Pattern/Cascadable) 選項與「Web View」按鈕從頂部工具列移至左側側邊欄 (`Left Sidebar`)，改善視覺重心並統一操作邏輯。
  * **按鈕整合**: 在側邊欄新增「RPM Plot」按鈕，支援在 Online 模式下隨時重新開啟繪圖視窗。

* [x] **M8160 晶片定義整合與 Tag 屬性實作** (2026-01-17):
  * **定義合併**: 完成 `M8160.json` 與全域 `MXXXX.json` 的合併，實現單一入口管理 MXXXX 系列所有晶片.
  * **編輯器擴充**: 在 `ChipEditDialog` 中新增 `Tag` 屬性編輯功能，確保晶片中繼資料完整性.
  * **模型清理**: 移除了無效的 `IpdClLevelValue` 欄位與相關邏輯（確認不符合硬體定義）.

* [x] **RPM Plot 視窗重構 (ScottPlot 5)** (2026-01-15):
  * **架構升級**: 實作 `RpmPlotWindow`，使用與 Plot Module 一致的 `PlotViewModel` 架構，取代舊版 `PlotTestViewModel`。
  * **自動化註冊**: 進入 Online 模式時透過 `MxxxxOperationService` 自動向繪圖引擎註冊 "RPM" 訊號，支援即時數據流顯示。

* [x] **HTML Speed Curve 同步與 OOO 佈局修正** (2026-01-16):
  * **同步增效**: `speedcurve.js` 新增支援 `configMode`、`soType` 等標頭控制項的雙向同步.
  * **佈局校正**: 修正 HTML 端 OOO (Out of Operating) 模式的欄位順序 (YP3-YP1, XP1-XP3) 與選項內容，使其與 WPF 介面 1:1 對應.

## 🚧 Current Obstacles / Known Issues (卡點)

* **UsbCdcTransport** 目前尚未支援 `SendMixedDataAsync` (暫不影響目前 HID 主流操作)。
* **HTML Web View 離線問題**: 部分環境下 SignalR 可能因 CDN 或防火牆導致鏡像頁面連線失敗 (詳見 `HANDOFF_SpeedCurve_Debug.md`)。

## 📝 Handoff Notes (交接筆記)

### 重要架構決策

* **ICaptureService 統一 Capture API** (2026-02-13):
  * **CaptureService**: 封裝所有 `CAP:xxx` 文字命令，管理 HID 訂閱，使用 `UartChannelLock` 防止命令交錯。
  * **StartCaptureAsync**: 複合操作（Init + SetPole + Subscribe + Run），簡化呼叫端。
  * **StopAndUnsubscribeAsync**: 複合停止 + 取消訂閱。
  * **MxxxxViewModel**: 不再直接使用 `ITransportLayer` 發送 CAP 命令，改用 `ICaptureService` API。
  * **EdgeOption 共享**: `EdgeOption` record 定義在 `CaptureTestViewModel.cs`，MXXXX View 透過 `using GmtTestTool.ViewModels` 引用。
  * **Moving Average**: RPM 顯示使用可設定的移動平均（預設 16 個樣本），`Queue<double>` 滑動視窗實作。

* **OPT-6: 統一配置服務架構** (2026-01-25):
  * **ConfigurationManager**: 負責統一初始化和自動遷移,在 `App.xaml.cs` 啟動時調用。
  * **BaseConfigService<T>**: 抽象基礎類別,提供共用的載入/儲存/事件邏輯。
  * **具體服務**: `I2cConfigService`, `UartConfigService`, `PwmConfigService` 繼承基類。
  * **配置儲存**: 統一儲存在 `appsettings.json` 的巢狀屬性 (`I2c`, `Uart`, `Pwm`)。
  * **遷移策略**: 首次啟動時自動偵測舊配置檔案並遷移,將舊檔案備份為 `.bak`。
  * **死鎖修復經驗**: 使用 "Core" 模式分離帶鎖和不帶鎖的實現,避免 `SemaphoreSlim` 重複鎖定。

* **MainWindow 選單控制邏輯** (2026-01-25):
  * **晶片系列差異化**: GXXXX/MXXXX/其他晶片的選單顯示邏輯不同:
    - `ShowModeSensitiveMenu`: GXXXX 只在 Engineering 顯示,其他晶片在 BackDoor/Engineering 都顯示
    - `ShowI2cTest`: GXXXX 所有模式都顯示,其他晶片只在 BackDoor/Engineering 顯示
    - `ShowUartTests`: GXXXX 只在 Engineering 顯示,**MXXXX 在 BackDoor/Engineering 顯示**,其他晶片在 BackDoor/Engineering 顯示
    - `ShowPwmTest`: GXXXX 只在 Engineering 顯示,其他晶片在 BackDoor/Engineering 顯示
  * **屬性通知**: 晶片切換和模式切換時,必須通知所有選單控制屬性,確保 UI 即時更新。

* **Register View Synchronization (Shared Cache)** (2026-01-20):
  * **ChipModelCacheService**: 暫存器數據模型 (`PeripheralModel`) 改為 Single Source of Truth。多視窗模式下，不再為每個視窗建立新的 Model，而是從 Cache 獲取共享實例。
  * **Memory Safety**: `RegisterItemViewModel` 現在是 `IDisposable`。任何自行建立 `RegisterViewViewModel` 的元件，必須負責在銷毀時呼叫 `ClearRegisterTree()` 或確保 ViewModel 被正確 Dispose。

* **GXXXX 多晶片視圖架構** (2026-01-19):
  * **ViewModel 層級化**: GXXXX 系列採用基礎 `GxxxxViewModel` 管理多晶片切換，子類別 (`G8202lViewModel`, `G8202pViewModel`) 僅負責晶片特定邏輯。
  * **暫存器值保留機制**: 使用 `SystemSettings` 持久化當前選中晶片，切換時保留各晶片的暫存器數值狀態。
  * **Open Register 行為**: 多晶片模式下，Register View 會根據當前選中晶片自動調整視圖，支援獨立的暫存器操作。
  * **UI 佈局控制**: 使用 `BoolToGridLengthConverter` 實現條件式佈局，確保單晶片與多晶片模式的 UI 自適應。

* **IChipFamilyViewModel 介面統一** (2026-01-19):
  * 新增 `IChipFamilyViewModel` 介面，統一各晶片系列 ViewModel 的操作契約。
  * 主視窗工具列現在透過此介面動態綁定，消除了晶片系列特定的 UI 邏輯。

* **RunAsync Pattern for Commands** (2026-01-17):
  * Introduced a generic `RunAsync` helper in MXXXX ViewModels to unify `IsBusy` management, status messaging, and exception logging. Use this pattern for all new hardware commands.

* **Sidebar 為主的操作邏輯** (2026-01-17):
  * PGM 與 繪圖按鈕已統一至左側側邊欄。若未來新增 MXXXX 系列功能，請優先考慮放置於側邊欄而非頂部工具列.

* **RPM Plot 整合**:
  * `RpmPlotWindow` 依賴 `IPlotService`。當 `MxxxxViewModel` 關閉時，必須確保呼叫 `StopOperation()` 以釋放訊號訂閱，避免記憶體洩漏.

* **Speed Curve 切換機制** (2026-01-14):
  * 已從「DataTrigger 動態創建」改為「預先創建 + Visibility 切換」。
  * 注意：若未來新增第 5 個速度曲線模式，請在 Grid 中新增對應的預先創建控制項.

* **硬體服務開發規範** (2026-01-17):
  * **Guarded Execution**: 新增或修改硬體通訊服務 (`Services/Hardware/*.cs`) 時，必須使用 `ExecuteGuardedAsync` Helper 方法來確保「連線狀態檢查」、「Boot 模式防護」與「Semaphore 鎖定」的一致性。禁止手動複製貼上這些樣板代碼.

### 效能優化規範

* **渲染優化三原則**:
    1. 所有繪圖元件的 `Refresh()` 必須透過 `Dispatcher.BeginInvoke` + `Background` 優先級執行。
    2. `OnDataContextChanged` 中的繪圖調用必須使用 `Dispatcher.BeginInvoke` + `Loaded` 優先級延遲執行。
    3. 使用 `_isInitialized` 和 `_isDrawing` 防護機制避免重複繪圖.

### 技術文件

* **WPF-HTML 同步**: 遵循 `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` 中的 Rule #5 & #6.
* **M8322CA 優化**: 詳細歷程參見 `docs/M8322CA_SpeedCurve_UI_Update_Report.md`.

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved. Add handoff notes for significant architectural changes.
