using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.Interfaces;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.ViewModels.Base;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels.Families
{
    public partial class GxxxxViewModel : ChipFamilyViewModelBase
    {
        // GXXXX-specific DI fields
        private readonly IMcuService _mcuService;
        private readonly I2cConfigService _i2cConfigService;

        // Track open register windows per chip to avoid duplicates
        private readonly Dictionary<string, Window> _openRegisterWindows = new();

        // Track event handlers for proper cleanup
        private readonly Dictionary<string, EventHandler> _windowClosedHandlers = new();

        // Store RegisterViewViewModel for each chip tab (for window reuse and synchronization)
        private readonly Dictionary<string, RegisterViewViewModel> _tabRegisterViewModels = new();

        // Cache for preloaded chips from GXXXX.json (shared across all tabs)
        private List<ChipInfo>? _preloadedChips;
        private string? _preloadedChipsFilePath;

        // GPIO Control Window 實例
        private Window? _gpioControlWindow;

        // Override base property
        public override string FamilyName => "GXXXX";

        /// <summary>
        /// Override RegisterView to support multi-chip mode
        /// </summary>
        public override RegisterViewViewModel RegisterView
        {
            get
            {
                if (IsMultiChipMode && SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
                {
                    // In multi-chip mode, return the RegisterView from the specific chip VM in the active tab
                    var vm = MultiChipTabs[SelectedTabIndex].ViewModel as SpecificChipViewModelBase;
                    if (vm?.RegisterView is RegisterViewViewModel concreteVm)
                    {
                        return concreteVm;
                    }
                }
                return _registerViewViewModel;
            }
        }

        // NOTE: CurrentChip, AvailableChips, SelectedChip, NavigationItems, IsBackDoorOrEngineeringMode 已在基類中定義

        // GXXXX-specific properties: Multi-chip mode support
        [ObservableProperty]
        private bool _isMultiChipMode;

        [ObservableProperty]
        private ObservableCollection<MultiChipTabItem> _multiChipTabs = new();

        // GPIO 相關屬性 - 只保留 PA4 (ENA)
        [ObservableProperty]
        private GpioPinViewModel? _enablePin;

        [ObservableProperty]
        private GpioPinViewModel? _io1Pin;

        [ObservableProperty]
        private GpioPinViewModel? _io2Pin;

        [ObservableProperty]
        private bool _isGpioLoopRepeat = false;

        [ObservableProperty]
        private int _enableHighTime = 1000;

        [ObservableProperty]
        private int _enableLowTime = 1000;

        [ObservableProperty]
        private int _enableLoopValue = 0;

        // PEN control properties
        [ObservableProperty]
        private bool _isPenEnabled = false;

        [ObservableProperty]
        private uint _td1Duration = 0u;

        [ObservableProperty]
        private uint _td2Duration = 0u;

        // PEN Control ViewModel
        [ObservableProperty]
        private PenControlViewModel? _penControl;

        private System.Threading.CancellationTokenSource? _gpioCts;

        // Property change notification for PEN control
        partial void OnIsPenEnabledChanged(bool value)
        {
            // Fire-and-forget with comprehensive error handling
            _ = Task.Run(async () =>
            {
                try
                {
                    await ExecutePenControlAsync(value);
                }
                catch (Exception ex)
                {
                    _logger?.Error($"Unhandled exception in PEN control: {ex.Message}");
                }
            });
        }

        private async Task ExecutePenControlAsync(bool value)
        {
            if (PenControl == null)
            {
                _logger?.Error("PEN control not initialized");
                return;
            }

            try
            {
                await PenControl.SetEnabledAsync(value);
            }
            catch (Exception ex)
            {
                _logger?.Error($"PEN operation failed: {ex.Message}");
            }

            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd1DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td1Duration changed: {value} ms");
            if (PenControl != null)
            {
                PenControl.Td1Duration = value;
            }
            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd2DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td2Duration changed: {value} ms");
            if (PenControl != null)
            {
                PenControl.Td2Duration = value;
            }
            // Force open console if needed
            ForceOpenConsole();
        }

        private void ForceOpenConsole()
        {
            try
            {
                // Try to get MainViewModel from DI container
                if (_serviceProvider != null)
                {
                    var mainViewModel = _serviceProvider.GetService(typeof(MainViewModel)) as MainViewModel;
                    if (mainViewModel?.OpenConsoleCommand?.CanExecute(null) == true)
                    {
                        mainViewModel.OpenConsoleCommand.Execute(null);
                    }
                }
            }
            catch (Exception ex)
            {
                // Expected failure - console may already be open or unavailable
                _logger?.Debug($"無法自動開啟 Console 視窗: {ex.Message}");
            }
        }

        public GxxxxViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IChipStateService chipStateService,
            ILogger logger,
            IMcuService mcuService,
            I2cConfigService i2cConfigService)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, operationModeService, chipStateService, logger)
        {
            _mcuService = mcuService;
            _i2cConfigService = i2cConfigService;

            // NOTE: 不再呼叫 InitializeFamily(),改由 MainViewModel 呼叫 InitializeAsync()
            // TODO: Move InitializeGpio() to override InitializeAsync() for consistency with OPT-2 pattern
            // Currently performs synchronous file I/O in constructor (GpioConfigLoader.Load())
            InitializeGpio();
        }

        #region Override Base Class Hooks

        /// <summary>
        /// Override: 晶片定義載入後檢查多晶片模式
        /// </summary>
        protected override async Task OnAfterChipsLoadedAsync()
        {
            try
            {
                // 檢查是否啟用多晶片視圖（MXXXX 晶片不支援多晶片視圖）
                var settings = Models.SystemSettings.Load();
                var isMxxxx = settings.ChipFamily?.Equals("MXXXX", StringComparison.OrdinalIgnoreCase) == true;
                if (!isMxxxx && settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
                {
                    _logger.Information("[GXXXX] Multi-chip mode enabled, skipping auto-selection");
                    IsMultiChipMode = true;
                    await LoadMultiChipViewAsync(settings.MultiChipView.ChipNames);
                    // Return early - skip auto-selection in multi-chip mode
                    return;
                }
                else
                {
                    IsMultiChipMode = false;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[GXXXX] Failed to check multi-chip mode: {ex.Message}");
            }

            // Proceed with base class logic (auto-selection)
            await base.OnAfterChipsLoadedAsync();
        }

        /// <summary>
        /// Override: 在多晶片模式下跳過自動選擇
        /// </summary>
        protected override async Task AutoSelectChipAsync()
        {
            if (IsMultiChipMode)
            {
                _logger.Information("[GXXXX] 多晶片模式已啟用，跳過 AutoSelectChipAsync");
                return;
            }

            // 單晶片模式：執行基類邏輯
            await base.AutoSelectChipAsync();
        }

        /// <summary>
        /// Override: 晶片變更時執行 GXXXX 特定邏輯
        /// </summary>
        protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
        {
            try
            {
                _logger.Information($"[GXXXX] Switching to chip: {chipData.Name}");

                // Dispose old chip
                if (CurrentChip is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                // Resolve GXXXX-specific ViewModel
                CurrentChip = ResolveSpecificViewModel(chipData.Name);

                if (CurrentChip is SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                // Select chip in RegisterView (使用 Tag 作為唯一識別)
                await _registerViewViewModel.SelectChipByNameAsync(chipData.Tag, FamilyName);

                _logger.Debug($"[GXXXX] 晶片切換完成: {chipData.Name}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[GXXXX] Failed to switch chip: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        #endregion

        #region GXXXX-Specific Logic

        // NOTE: InitializeFamily, OnGlobalChipChanged, OnOperationModeChanged, OnSelectedChipChanged 已移至基類或重寫為 Override

        /// <summary>
        /// 初始化 GPIO - 使用設定檔指定的 Pin (Tag: ENA, IO1, IO2)
        /// </summary>
        private void InitializeGpio()
        {
            var gpioConfigs = Helpers.GpioConfigLoader.Load();
            GpioConfigItem? FindConfig(string tag) =>
                gpioConfigs.FirstOrDefault(g => string.Equals(g.Tag, tag, StringComparison.OrdinalIgnoreCase));

            // Initialize GPIO pins with config or defaults
            EnablePin = CreateGpioPinFromConfig(FindConfig("ENA"), "ENA", port: 0, pin: 4, name: "ENA");
            Io1Pin = CreateGpioPinFromConfig(FindConfig("IO1"), "IO1", port: 0, pin: 2, name: "PA2(TX2)");
            Io2Pin = CreateGpioPinFromConfig(FindConfig("IO2"), "IO2", port: 0, pin: 3, name: "PA3(RX2)");

            // Initialize PEN Control ViewModel
            PenControl = new PenControlViewModel(Io1Pin, Io2Pin, _logger);
            PenControl.Td1Duration = Td1Duration;
            PenControl.Td2Duration = Td2Duration;
        }

        /// <summary>
        /// Creates a GPIO pin ViewModel from config or uses default values
        /// </summary>
        private GpioPinViewModel CreateGpioPinFromConfig(
            GpioConfigItem? config,
            string tag,
            int port,
            int pin,
            string name)
        {
            if (config != null)
            {
                _logger.Information($"Initialized {tag} Pin from config: {config.Name} (Tag={config.Tag})");
                return new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = config.Port,
                    Pin = config.Pin,
                    Mode = config.Mode,
                    Value = config.Value,
                    Name = config.Name,
                    Tag = config.Tag
                };
            }
            else
            {
                _logger.Warning($"Config for {tag} not found. Using default {name}.");
                return new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = port,
                    Pin = pin,
                    Mode = 3,
                    Value = false,
                    Name = name,
                    Tag = tag
                };
            }
        }

        /// <summary>
        /// Resolves chip-specific ViewModel from DI container
        /// TODO: Extract to base class with strategy pattern or registration dictionary
        /// (duplicated in MxxxxViewModel.cs:155-168)
        /// </summary>
        private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
        {
            return chipName.ToUpper() switch
            {
                "G8202L" => _serviceProvider.GetRequiredService<G8202lViewModel>(),
                "G8201" => _serviceProvider.GetRequiredService<G8201ViewModel>(),
                "G8202P" => _serviceProvider.GetRequiredService<G8202pViewModel>(),
                "G8203" => _serviceProvider.GetRequiredService<G8203ViewModel>(),
                // Add future G-series chips here
                _ => new GmtTestTool.ViewModels.Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
            };
        }

        // NOTE: SelectChipAsync 已在基類中實作

        public override void Dispose()
        {
            // Persist current multi-chip addresses to appsettings.json before disposal
            SaveMultiChipAddresses();

            // Dispose CancellationTokenSource FIRST using Snapshot Pattern
            var cts = _gpioCts;
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
                _gpioCts = null;
            }

            // Unsubscribe from I2C config changes
            _i2cConfigService.I2cConfigChanged -= OnI2cConfigChangedForMultiChip;

            // Dispose multi-chip ViewModels to prevent memory leaks
            foreach (var tab in MultiChipTabs)
            {
                // Dispose both the chip ViewModel and its independent RegisterView
                if (tab.ViewModel is IDisposable chipVmDisposable)
                {
                    chipVmDisposable.Dispose();
                }

                // Also dispose the independent RegisterView if it's IDisposable
                if (tab.ViewModel is SpecificChipViewModelBase baseVm &&
                    baseVm.RegisterView is IDisposable registerViewDisposable)
                {
                    registerViewDisposable.Dispose();
                }
            }
            MultiChipTabs.Clear();

            // Call base class disposal
            base.Dispose();

            // GXXXX-specific cleanup - Unsubscribe event handlers first
            foreach (var kvp in _windowClosedHandlers.ToList())
            {
                if (_openRegisterWindows.TryGetValue(kvp.Key, out var window))
                {
                    window.Closed -= kvp.Value;
                }
            }
            _windowClosedHandlers.Clear();

            // Clear tab RegisterViewViewModel references
            _tabRegisterViewModels.Clear();

            // Use Snapshot Pattern for window dictionary
            var windowsToClose = _openRegisterWindows.Values.ToArray();
            _openRegisterWindows.Clear();

            foreach (var window in windowsToClose)
            {
                try
                {
                    if (window.IsLoaded && window.IsVisible)
                    {
                        window.Close();
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Warning($"Failed to close register window during disposal: {ex.Message}");
                }
            }

            // Dispose GPIO control window
            var gpioWindow = _gpioControlWindow;
            if (gpioWindow != null)
            {
                try
                {
                    if (gpioWindow.IsLoaded && gpioWindow.IsVisible)
                    {
                        gpioWindow.Close();
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Warning($"Failed to close GPIO control window during disposal: {ex.Message}");
                }
                _gpioControlWindow = null;
            }
        }

        /// <summary>
        /// Persists each multi-chip tab's current I2C address back to appsettings.json chipNames list.
        /// Format: "ChipName:0xAddress" (7-bit hex).
        /// </summary>
        private void SaveMultiChipAddresses()
        {
            if (!IsMultiChipMode || MultiChipTabs.Count == 0)
                return;

            try
            {
                var settings = SystemSettings.Load();
                if (settings.MultiChipView == null)
                    return;

                var updatedChipNames = new List<string>();
                foreach (var tab in MultiChipTabs)
                {
                    if (tab.ViewModel is SpecificChipViewModelBase vm &&
                        vm.RegisterView is RegisterViewViewModel concreteVm)
                    {
                        var address7Bit = (byte)(concreteVm.I2cDeviceAddress >> 1);
                        updatedChipNames.Add($"{tab.ChipName}:0x{address7Bit:X2}");
                    }
                    else
                    {
                        updatedChipNames.Add(tab.ChipName);
                    }
                }

                settings.MultiChipView.ChipNames = updatedChipNames;
                SystemSettings.Save(settings);
                _logger?.Debug($"[MultiChipView] Saved chip addresses to appsettings.json: {string.Join(", ", updatedChipNames)}");
            }
            catch (Exception ex)
            {
                _logger?.Warning($"[MultiChipView] Failed to save chip addresses: {ex.Message}");
            }
        }

        // NOTE: SaveSnapshotAsync, LoadSnapshotAsync, OpenRegisterView, ShowSelectionDialog 已在基類中實作

        /// <summary>
        /// NOTE: GXXXX overrides base class OpenRegisterView behavior with custom OpenRegister
        /// command to support multi-chip mode window tracking (_openRegisterWindows dictionary).
        /// In multi-chip mode, each tab gets its own independent register view window.
        /// Base class provides single-window implementation via OpenRegisterViewCommand.
        /// XAML Binding: OpenRegisterCommand (not OpenRegisterViewCommand)
        /// </summary>
        [RelayCommand]
        private async Task OpenRegister()
        {
            try
            {
                if (IsMultiChipMode)
                {
                    await OpenMultiChipRegisterWindow();
                }
                else
                {
                    OpenSingleChipRegisterWindow();
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"開啟暫存器視圖時發生錯誤: {ex.Message}");
            }
        }

        /// <summary>
        /// Opens register window for the currently selected tab in multi-chip mode
        /// </summary>
        private async Task OpenMultiChipRegisterWindow()
        {
            if (SelectedTabIndex < 0 || SelectedTabIndex >= MultiChipTabs.Count)
                return;

            var selectedTab = MultiChipTabs[SelectedTabIndex];
            var chipName = selectedTab.ChipName;

            // Clean up stale window references
            if (_openRegisterWindows.TryGetValue(chipName, out var existingWindow) &&
                existingWindow.IsLoaded && !existingWindow.IsVisible)
            {
                _openRegisterWindows.Remove(chipName);
                existingWindow = null;
            }

            if (existingWindow != null)
            {
                ActivateExistingWindow(existingWindow, chipName);
            }
            else
            {
                await CreateNewRegisterWindow(chipName);
            }
        }

        /// <summary>
        /// Activates an existing register window
        /// </summary>
        private void ActivateExistingWindow(Window window, string chipName)
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }
            window.Activate();
            window.Topmost = true;  // Temporarily bring to front
            window.Topmost = false;
            window.Focus();

            _logger.Information($"[MultiChipView] Activated existing register window for chip: {chipName}");
        }

        /// <summary>
        /// Creates a new register window for the specified chip
        /// </summary>
        private async Task CreateNewRegisterWindow(string chipName)
        {
            // Reuse the tab's RegisterViewViewModel for synchronization
            var viewModel = await GetOrCreateRegisterViewModel(chipName);
            viewModel.SetGxxxxMultiChipMode(true);  // Ensure multi-chip mode is set for window

            var registerViewWindow = new Views.RegisterViewWindow(viewModel);
            registerViewWindow.Title = $"Register View - {chipName}";

            // Setup window closed handler
            var closedHandler = CreateWindowClosedHandler(chipName);
            _windowClosedHandlers[chipName] = closedHandler;
            registerViewWindow.Closed += closedHandler;

            _openRegisterWindows[chipName] = registerViewWindow;
            registerViewWindow.Show();

            _logger.Information($"[MultiChipView] Opened new register window for chip: {chipName}");
        }

        /// <summary>
        /// Gets the existing RegisterViewViewModel for a chip or creates a new one
        /// </summary>
        private async Task<RegisterViewViewModel> GetOrCreateRegisterViewModel(string chipName)
        {
            if (_tabRegisterViewModels.TryGetValue(chipName, out var tabViewModel))
            {
                _logger.Debug($"[MultiChipView] Reusing tab RegisterViewViewModel for window: {chipName}");
                return tabViewModel;
            }

            // Fallback: should not happen in multi-chip mode, but handle gracefully
            _logger.Warning($"[MultiChipView] Tab ViewModel not found for {chipName}, creating new instance");
            var viewModel = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
            viewModel.SetIndependentMode();
            viewModel.SetGxxxxMultiChipMode(true);  // Hide ComboBox, show reload button
            await viewModel.SelectChipByNameAsync(chipName, FamilyName);
            return viewModel;
        }

        /// <summary>
        /// Creates an event handler for window closed event
        /// </summary>
        private EventHandler CreateWindowClosedHandler(string chipName)
        {
            return (sender, args) =>
            {
                // Restore toolbar visibility when window closes
                if (_tabRegisterViewModels.TryGetValue(chipName, out var tabVm))
                {
                    tabVm.ShowChipSelectionToolbar();
                    _logger.Debug($"[MultiChipView] Restored toolbar visibility for chip: {chipName}");
                }

                _openRegisterWindows.Remove(chipName);
                _windowClosedHandlers.Remove(chipName);
                _logger.Debug($"[MultiChipView] Removed closed register window for chip: {chipName}");
            };
        }

        /// <summary>
        /// Opens register window in single-chip mode
        /// </summary>
        private void OpenSingleChipRegisterWindow()
        {
            var registerViewWindow = _serviceProvider.GetService<Views.RegisterViewWindow>();
            if (registerViewWindow != null)
            {
                registerViewWindow.Show();
                registerViewWindow.Activate();
            }
        }

        /// <summary>
        /// 載入多晶片視圖
        /// </summary>
        private async Task LoadMultiChipViewAsync(List<string> chipNames)
        {
            Views.ProgressWindow? progressWindow = null;

            try
            {
                MultiChipTabs.Clear();

                // 顯示進度視窗（置中於主視窗，不設定 Owner）
                progressWindow = _serviceProvider.GetRequiredService<Views.ProgressWindow>();
                progressWindow.ViewModel.UpdateProgress(0);
                progressWindow.ViewModel.UpdateMessage($"正在載入多晶片視圖 (0/{chipNames.Count})...");
                progressWindow.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow != null)
                {
                    progressWindow.Left = mainWindow.Left + (mainWindow.ActualWidth - progressWindow.Width) / 2;
                    progressWindow.Top = mainWindow.Top + (mainWindow.ActualHeight - progressWindow.Height) / 2;
                }
                progressWindow.Show();

                // 預先載入 GXXXX.json 一次（所有晶片共用）
                await PreloadChipDefinitionsAsync();

                for (int i = 0; i < chipNames.Count; i++)
                {
                    progressWindow.ViewModel.UpdateMessage($"正在載入 {chipNames[i]} ({i + 1}/{chipNames.Count})...");
                    progressWindow.ViewModel.UpdateProgress((i + 1) * 100 / chipNames.Count);

                    await LoadChipTabAsync(chipNames[i]);
                }

                FinalizeMultiChipViewLoading();
            }
            catch (Exception ex)
            {
                _logger.Error($"[MultiChipView] Critical error loading multi-chip view: {ex.Message}");
                IsMultiChipMode = false; // Fallback to single-chip mode
            }
            finally
            {
                progressWindow?.Close();
            }
        }

        /// <summary>
        /// 預先載入 GXXXX.json 晶片定義（僅載入一次，所有 Tab 共用）
        /// </summary>
        private async Task PreloadChipDefinitionsAsync()
        {
            if (_preloadedChips != null)
            {
                _logger.Debug("[MultiChipView] 使用已快取的晶片定義，跳過重複載入");
                return;
            }

            try
            {
                var settings = SystemSettings.Load();
                string jsonFileName = !string.IsNullOrEmpty(settings.ChipFamily) ? settings.ChipFamily : FamilyName;
                string targetJsonFile = $"{jsonFileName}.json";
                string filePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", targetJsonFile);

                _logger.Information($"[MultiChipView] 預先載入晶片定義檔: {targetJsonFile}");

                // 使用 JsonParser 載入晶片列表
                var jsonParser = _serviceProvider.GetRequiredService<JsonParser>();
                var chips = await jsonParser.GetAvailableChipsAsync(filePath, null);

                _preloadedChips = chips.ToList();
                _preloadedChipsFilePath = filePath;

                _logger.Debug($"[MultiChipView] 成功預先載入 {_preloadedChips.Count} 個晶片定義");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MultiChipView] 預先載入晶片定義失敗: {ex.Message}");
                throw; // 重新拋出異常，讓上層處理
            }
        }

        /// <summary>
        /// Loads a single chip tab with independent RegisterViewViewModel.
        /// Supports address override format: "ChipName:0xAddress" (7-bit hex).
        /// </summary>
        private async Task LoadChipTabAsync(string chipNameEntry)
        {
            var (chipName, addressOverride) = Helpers.ChipNameParser.Parse(chipNameEntry);

            var chipData = AvailableChips.FirstOrDefault(c =>
                c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));

            if (chipData == null)
            {
                _logger.Warning($"[MultiChipView] Chip '{chipName}' not found in GXXXX.json");
                return;
            }

            try
            {
                var viewModel = ResolveSpecificViewModel(chipName);
                var independentRegisterView = await CreateIndependentRegisterView(chipName, addressOverride);

                // Assign independent RegisterView to chip ViewModel
                if (viewModel is SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = independentRegisterView;
                }

                var tabItem = new MultiChipTabItem
                {
                    ChipName = chipName,
                    ChipData = chipData,
                    ViewModel = viewModel
                };
                MultiChipTabs.Add(tabItem);

                var addrInfo = addressOverride.HasValue ? $" (address override: 0x{addressOverride.Value:X2})" : "";
                _logger.Information($"[MultiChipView] Loaded independent view for chip: {chipName}{addrInfo}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MultiChipView] Failed to load chip '{chipName}': {ex.Message}");
            }
        }

        /// <summary>
        /// Creates an independent RegisterViewViewModel for a chip tab
        /// </summary>
        /// <param name="chipName">Chip name (without address override suffix)</param>
        /// <param name="addressOverride7Bit">Optional 7-bit I2C address override from appsettings.json</param>
        private async Task<RegisterViewViewModel> CreateIndependentRegisterView(string chipName, byte? addressOverride7Bit = null)
        {
            // Each tab must have independent RegisterModel instance
            // This allows different chips (e.g., G8202L and G8202P) to display their own register values
            var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
            independentRegisterView.SetIndependentMode();  // Disable cache, each tab is independent
            independentRegisterView.SetGxxxxMultiChipMode(true);  // Hide ComboBox, show reload button

            // Set address override BEFORE chip loading so it's available when LoadChipDefinition runs
            if (addressOverride7Bit.HasValue)
            {
                independentRegisterView.SetI2cAddressOverride(addressOverride7Bit.Value);
            }

            // 使用預先載入的晶片列表（避免重複載入 GXXXX.json）
            if (_preloadedChips != null && _preloadedChipsFilePath != null)
            {
                await independentRegisterView.SelectChipByNameWithPreloadedChipsAsync(
                    _preloadedChips,
                    chipName,
                    _preloadedChipsFilePath);
            }
            else
            {
                // Fallback: 如果預載失敗，使用原本的方法
                _logger.Warning($"[MultiChipView] 預載晶片列表為空，回退到標準載入方法");
                await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);
            }

            // Store for window reuse (enables tab-window synchronization)
            _tabRegisterViewModels[chipName] = independentRegisterView;

            return independentRegisterView;
        }

        /// <summary>
        /// Finalizes multi-chip view loading by selecting first tab and notifying property changes
        /// </summary>
        private void FinalizeMultiChipViewLoading()
        {
            _logger.Information($"[MultiChipView] Loaded {MultiChipTabs.Count} chips in multi-chip view mode");

            if (MultiChipTabs.Count > 0)
            {
                SelectedTabIndex = 0;
                OnPropertyChanged(nameof(MultiChipTabs));
            }

            // Subscribe to I2C config changes to forward address overrides from I2C Test View to active tab
            _i2cConfigService.I2cConfigChanged += OnI2cConfigChangedForMultiChip;
        }

        [ObservableProperty]
        private int _selectedTabIndex = -1;

        // Track previous tab for restoring original I2C address on tab switch
        private int _previousTabIndex = -1;

        /// <summary>
        /// 開始 GPIO Enable Loop
        /// </summary>
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private async Task StartEnableLoopAsync()
        {
            try
            {
                // Dispose old CTS before creating new one (Snapshot Pattern)
                var oldCts = _gpioCts;
                if (oldCts != null)
                {
                    oldCts.Cancel();
                    oldCts.Dispose();
                }

                _gpioCts = new System.Threading.CancellationTokenSource();
                var ct = _gpioCts.Token;
                EnableLoopValue = 0;
                _logger.Information("Start GPIO Enable Loop");

                // 檢查 EnablePin 是否存在
                if (EnablePin == null)
                {
                    _logger.Warning("EnablePin (PA4) not initialized");
                    return;
                }

                var tasks = new List<Task>
                {
                    // Task 1: 更新進度條
                    Task.Run(async () =>
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            EnableLoopValue = (EnableLoopValue + 1) % 11;
                            await Task.Delay(1000, ct);
                        }
                    }, ct),

                    // Task 2: GPIO 切換邏輯 (使用 GpioPinViewModel 自動觸發硬體操作)
                    Task.Run(async () =>
                    {
                        try
                        {
                            while (!ct.IsCancellationRequested)
                            {
                                // High (自動觸發 WriteAsync)
                                EnablePin.Value = true;
                                await Task.Delay(EnableHighTime, ct);

                                // Low (自動觸發 WriteAsync)
                                EnablePin.Value = false;

                                if (!IsGpioLoopRepeat)
                                {
                                    _gpioCts?.Cancel();
                                    break;
                                }

                                await Task.Delay(EnableLowTime, ct);
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            // 正常取消，不需處理
                        }
                    }, ct)
                };

                try
                {
                    await Task.WhenAll(tasks);
                }
                catch (OperationCanceledException)
                {
                    _logger.Information("GPIO Loop was canceled");
                }

                // 確保結束時為 LOW 狀態 (使用 Snapshot Pattern)
                var enablePin = EnablePin;
                if (enablePin != null)
                {
                    enablePin.Value = false;
                }
                EnableLoopValue = 0;
                _logger.Information("Stop GPIO Enable Loop");
            }
            catch (OperationCanceledException)
            {
                // Already handled, ensure cleanup
                var enablePin = EnablePin;
                if (enablePin != null)
                    enablePin.Value = false;
                EnableLoopValue = 0;
            }
            catch (Exception ex)
            {
                _logger.Error($"GPIO Enable Loop 執行時發生錯誤: {ex.Message}");
                var enablePin = EnablePin;
                if (enablePin != null)
                    enablePin.Value = false;
                EnableLoopValue = 0;
            }
        }

        /// <summary>
        /// 停止 GPIO Enable Loop
        /// </summary>
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private void StopEnableLoop()
        {
            _gpioCts?.Cancel();
        }

        /// <summary>
        /// 開啟 GPIO 控制面板視窗
        /// </summary>
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private void OpenGpioControl()
        {
            // Use Snapshot Pattern to avoid TOCTOU
            var window = _gpioControlWindow;

            if (window != null && window.IsVisible)
            {
                window.Activate();
                _logger.Debug("GPIO Control Window already open, activating...");
                return;
            }

            // Create new window
            var newWindow = _serviceProvider.GetRequiredService<Views.GpioControlWindow>();
            newWindow.DataContext = this;

            // Window closed event handler
            newWindow.Closed += (s, e) =>
            {
                _gpioControlWindow = null;
                _logger.Debug("GPIO Control Window closed");
            };

            // Assign to field AFTER event handler is registered
            _gpioControlWindow = newWindow;

            newWindow.Show();
            _logger.Information("GPIO Control Window opened");
        }

        partial void OnSelectedTabIndexChanged(int value)
        {
            if (!IsMultiChipMode || value < 0 || value >= MultiChipTabs.Count)
                return;

            // Each tab keeps its own I2C address — no restore on switch

            var tab = MultiChipTabs[value];
            LogTabSwitch(tab);
            UpdateActiveRegisterView(tab);
            OnPropertyChanged(nameof(RegisterView));

            _previousTabIndex = value;
        }

        /// <summary>
        /// Restores the original I2C address on the previous tab so any override is forgotten.
        /// </summary>
        private void RestorePreviousTabOriginalAddress()
        {
            if (_previousTabIndex < 0 || _previousTabIndex >= MultiChipTabs.Count)
                return;

            var prevTab = MultiChipTabs[_previousTabIndex];
            if (prevTab.ViewModel is SpecificChipViewModelBase prevVm &&
                prevVm.RegisterView is RegisterViewViewModel prevConcreteVm)
            {
                prevConcreteVm.RestoreOriginalI2cAddress();
            }
        }

        /// <summary>
        /// Logs the tab switch event with chip information
        /// </summary>
        private void LogTabSwitch(MultiChipTabItem tab)
        {
            // 顯示實際使用的 I2C 地址（包含 appsettings 覆寫），而非 chip JSON 原始地址
            var address = tab.ChipData?.Address ?? "Unknown";
            if (tab.ViewModel is SpecificChipViewModelBase vm &&
                vm.RegisterView is RegisterViewViewModel concreteVm)
            {
                address = $"0x{(concreteVm.I2cDeviceAddress >> 1):X2}";
            }
            _logger.Information($"[MultiChipView] Switched to tab: {tab.ChipName} (I2C Address: {address})");
        }

        /// <summary>
        /// Updates and synchronizes the active register view for the selected tab
        /// </summary>
        private void UpdateActiveRegisterView(MultiChipTabItem tab)
        {
            if (tab.ViewModel is not SpecificChipViewModelBase vm)
                return;

            if (vm.RegisterView is not RegisterViewViewModel concreteVm)
                return;

            // Each tab's I2C address is independent — no sync to I2C Test View on tab switch

            // Force CRC update to ensure values are current
            concreteVm.UpdateChipCrc();
            _logger.Information($"[MultiChipView] Active RegisterView CRC: {concreteVm.ChipCrc} (File: {concreteVm.FileCrc})");

            // Force chip ViewModel to notify RegisterView property changed
            vm.NotifyRegisterViewChanged();
        }

        /// <summary>
        /// Handles I2C config changes from I2C Test View.
        /// In independent mode, multi-chip tab addresses are not affected by I2C Test View changes.
        /// </summary>
        private void OnI2cConfigChangedForMultiChip(object? sender, I2cConfigChangedEventArgs e)
        {
            // Each chip tab's I2C address is independent of I2C Test View — no forwarding
        }

        // _previousTabIndex, CreateSnapshotForTab, LoadChipWithSnapshotAsync, GetRegisterAbsoluteAddress
        // 皆不再需要，因為現在是多實例並存，切換 Tab 只是切換顯示，不需要重新載入或保存快照

        #endregion
    }

    /// <summary>
    /// 多晶片視圖的 Tab 項目
    /// </summary>
    public class MultiChipTabItem
    {
        public string ChipName { get; set; } = string.Empty;
        public ChipData? ChipData { get; set; }
        public ISpecificChipViewModel ViewModel { get; set; } = null!;
    }
}
