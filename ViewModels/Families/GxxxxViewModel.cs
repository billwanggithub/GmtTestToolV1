using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.Interfaces;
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

        // Track open register windows per chip to avoid duplicates
        private readonly Dictionary<string, Window> _openRegisterWindows = new();

        // Track event handlers for proper cleanup
        private readonly Dictionary<string, EventHandler> _windowClosedHandlers = new();

        // Store RegisterViewViewModel for each chip tab (for window reuse and synchronization)
        private readonly Dictionary<string, RegisterViewViewModel> _tabRegisterViewModels = new();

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
            IMcuService mcuService)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, operationModeService, chipStateService, logger)
        {
            _mcuService = mcuService;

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
                // 檢查是否啟用多晶片視圖
                var settings = Models.SystemSettings.Load();
                if (settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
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

                // Select chip in RegisterView
                await _registerViewViewModel.SelectChipByNameAsync(chipData.Name, FamilyName);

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

            // Helper to find config by Tag (case-insensitive)
            GpioConfigItem? FindConfig(string tag) =>
                gpioConfigs.FirstOrDefault(g => string.Equals(g.Tag, tag, StringComparison.OrdinalIgnoreCase));

            // 1. ENA Pin
            var enaConfig = FindConfig("ENA");
            if (enaConfig != null)
            {
                EnablePin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = enaConfig.Port,
                    Pin = enaConfig.Pin,
                    Mode = enaConfig.Mode,
                    Value = enaConfig.Value,
                    Name = enaConfig.Name,
                    Tag = enaConfig.Tag
                };
                _logger.Information($"Initialized EnablePin from config: {enaConfig.Name} (Tag={enaConfig.Tag})");
            }
            else
            {
                _logger.Warning("Config for ENA not found. Using default PA4.");
                EnablePin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = 0,
                    Pin = 4,
                    Mode = 3,
                    Value = false,
                    Name = "ENA",
                    Tag = "ENA"
                };
            }

            // 2. IO1 Pin (TX2/PA2)
            var io1Config = FindConfig("IO1");
            if (io1Config != null)
            {
                Io1Pin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = io1Config.Port,
                    Pin = io1Config.Pin,
                    Mode = io1Config.Mode,
                    Value = io1Config.Value,
                    Name = io1Config.Name,
                    Tag = io1Config.Tag
                };
                _logger.Information($"Initialized IO1 Pin from config: {io1Config.Name}");
            }
            else
            {
                _logger.Warning("Config for IO1 not found. Using default PA2.");
                Io1Pin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = 0,
                    Pin = 2,
                    Mode = 3,
                    Value = false,
                    Name = "PA2(TX2)",
                    Tag = "IO1"
                };
            }

            // 3. IO2 Pin (RX2/PA3)
            var io2Config = FindConfig("IO2");
            if (io2Config != null)
            {
                Io2Pin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = io2Config.Port,
                    Pin = io2Config.Pin,
                    Mode = io2Config.Mode,
                    Value = io2Config.Value,
                    Name = io2Config.Name,
                    Tag = io2Config.Tag
                };
                _logger.Information($"Initialized IO2 Pin from config: {io2Config.Name}");
            }
            else
            {
                _logger.Warning("Config for IO2 not found. Using default PA3.");
                Io2Pin = new GpioPinViewModel(_mcuService, _logger)
                {
                    Port = 0,
                    Pin = 3,
                    Mode = 3,
                    Value = false,
                    Name = "PA3(RX2)",
                    Tag = "IO2"
                };
            }

            // Initialize PEN Control ViewModel
            PenControl = new PenControlViewModel(Io1Pin, Io2Pin, _logger);
            PenControl.Td1Duration = Td1Duration;
            PenControl.Td2Duration = Td2Duration;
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
                "G8202P" => _serviceProvider.GetRequiredService<G8202pViewModel>(),
                // Add future G-series chips here
                _ => new GmtTestTool.ViewModels.Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
            };
        }

        // NOTE: SelectChipAsync 已在基類中實作

        public override void Dispose()
        {
            // Dispose CancellationTokenSource FIRST using Snapshot Pattern
            var cts = _gpioCts;
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
                _gpioCts = null;
            }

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
                    // 多晶片模式:只為目前選取的 Tab 開啟暫存器視圖視窗
                    if (SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
                    {
                        var selectedTab = MultiChipTabs[SelectedTabIndex];
                        var chipName = selectedTab.ChipName;

                        // 檢查是否已經有為此晶片開啟的視窗
                        if (_openRegisterWindows.TryGetValue(chipName, out var existingWindow) &&
                            existingWindow.IsLoaded && !existingWindow.IsVisible)
                        {
                            // 視窗已關閉但還在追蹤中，移除舊記錄
                            _openRegisterWindows.Remove(chipName);
                            existingWindow = null;
                        }

                        if (existingWindow != null)
                        {
                            // 視窗已存在，將其移至前景
                            if (existingWindow.WindowState == WindowState.Minimized)
                            {
                                existingWindow.WindowState = WindowState.Normal;
                            }
                            existingWindow.Activate();
                            existingWindow.Topmost = true; // 臨時置頂
                            existingWindow.Topmost = false; // 恢復正常
                            existingWindow.Focus();

                            _logger.Information($"[MultiChipView] Activated existing register window for chip: {chipName}");
                        }
                        else
                        {
                            // Reuse the exact same RegisterViewViewModel from the tab for synchronization
                            RegisterViewViewModel viewModel;
                            if (_tabRegisterViewModels.TryGetValue(chipName, out var tabViewModel))
                            {
                                // Use the tab's ViewModel instance (enables real-time sync between tab and window)
                                viewModel = tabViewModel;
                                _logger.Debug($"[MultiChipView] Reusing tab RegisterViewViewModel for window: {chipName}");
                            }
                            else
                            {
                                // Fallback: should not happen in multi-chip mode, but handle gracefully
                                _logger.Warning($"[MultiChipView] Tab ViewModel not found for {chipName}, creating new instance");
                                viewModel = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
                                await viewModel.SelectChipByNameAsync(chipName, FamilyName);
                            }

                            // Hide chip selection toolbar for popup window (spec requirement)
                            viewModel.HideChipSelectionToolbar();

                            // 建立視窗（不傳入晶片名稱，因為已經載入）
                            var registerViewWindow = new Views.RegisterViewWindow(viewModel);
                            registerViewWindow.Title = $"Register View - {chipName}";

                            // Create and store event handler for proper cleanup
                            EventHandler closedHandler = (sender, args) =>
                            {
                                // Restore toolbar visibility when window closes (so tab view remains usable)
                                if (_tabRegisterViewModels.TryGetValue(chipName, out var tabVm))
                                {
                                    tabVm.ShowChipSelectionToolbar();
                                    _logger.Debug($"[MultiChipView] Restored toolbar visibility for chip: {chipName}");
                                }

                                _openRegisterWindows.Remove(chipName);
                                _windowClosedHandlers.Remove(chipName);
                                _logger.Debug($"[MultiChipView] Removed closed register window for chip: {chipName}");
                            };
                            _windowClosedHandlers[chipName] = closedHandler;
                            registerViewWindow.Closed += closedHandler;

                            // 加入追蹤清單
                            _openRegisterWindows[chipName] = registerViewWindow;

                            registerViewWindow.Show();

                            _logger.Information($"[MultiChipView] Opened new register window for chip: {chipName}");
                        }
                    }
                }
                else
                {
                    // 單一晶片模式:開啟一個暫存器視圖視窗
                    var registerViewWindow = _serviceProvider.GetService<Views.RegisterViewWindow>();
                    if (registerViewWindow != null)
                    {
                        registerViewWindow.Show();
                        registerViewWindow.Activate();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"開啟暫存器視圖時發生錯誤: {ex.Message}");
            }
        }

        /// <summary>
        /// 載入多晶片視圖
        /// </summary>
        private async Task LoadMultiChipViewAsync(List<string> chipNames)
        {
            try
            {
                MultiChipTabs.Clear();

                foreach (var chipName in chipNames)
                {
                    var chipData = AvailableChips.FirstOrDefault(c =>
                        c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));

                    if (chipData != null)
                    {
                        try
                        {
                            var viewModel = ResolveSpecificViewModel(chipName);

                            // --- 為每個 Tab 建立 RegisterViewViewModel，使用獨立模式 ---
                            // 重要：在多晶片模式下，每個 Tab 必須有獨立的 RegisterModel 實例
                            // 這樣不同晶片（例如 G8202L 和 G8202P）才能顯示各自的暫存器數值
                            var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
                            independentRegisterView.SetIndependentMode();  // 不使用快取，每個 Tab 獨立
                            independentRegisterView.HideChipSelectionToolbar();

                            // 預先載入該晶片的定義
                            await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);

                            // Store the tab's RegisterViewViewModel for window reuse (enables tab-window synchronization)
                            _tabRegisterViewModels[chipName] = independentRegisterView;

                            // 將獨立的 RegisterView 指派給該晶片的 ViewModel
                            if (viewModel is SpecificChipViewModelBase baseVm)
                            {
                                baseVm.RegisterView = independentRegisterView;
                            }

                            var tabItem = new MultiChipTabItem
                            {
                                ChipName = chipName,
                                ChipData = chipData,
                                ViewModel = viewModel
                                // RegisterSnapshot 不再需要，因為每個 Tab 都有活體的 ViewModel 保存狀態
                            };
                            MultiChipTabs.Add(tabItem);

                            _logger.Information($"[MultiChipView] Loaded independent view for chip: {chipName}");
                        }
                        catch (Exception ex)
                        {
                            _logger.Error($"[MultiChipView] Failed to load chip '{chipName}': {ex.Message}");
                            // Continue loading other chips
                        }
                    }
                    else
                    {
                        _logger.Warning($"[MultiChipView] Chip '{chipName}' not found in GXXXX.json");
                    }
                }

                _logger.Information($"[MultiChipView] Loaded {MultiChipTabs.Count} chips in multi-chip view mode");

                if (MultiChipTabs.Count > 0)
                {
                    SelectedTabIndex = 0;
                    // 通知 MainViewModel IsChipSelectionVisible 已改變
                    OnPropertyChanged(nameof(MultiChipTabs));
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[MultiChipView] Critical error loading multi-chip view: {ex.Message}");
                IsMultiChipMode = false; // Fallback to single-chip mode
            }
        }

        [ObservableProperty]
        private int _selectedTabIndex = -1;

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
            if (IsMultiChipMode && value >= 0 && value < MultiChipTabs.Count)
            {
                var tab = MultiChipTabs[value];
                var address = tab.ChipData?.Address ?? "Unknown";

                // Address logic might need 7-bit to 8-bit conversion for logging if we want to show effective address,
                // but user asked for "i2c address of the selected tab(chip)". Displaying the JSON value (e.g. 0x58) is probably sufficient,
                // or I could show both if I had the logic here.
                // Given the context of previous task where we converted 0x58 -> 0xB0, maybe showing what is being used is better.
                // But ChipData.Address is the raw string from JSON (e.g. "0x58").
                // If the user wants to see the *used* address, I should ideally calculate it.
                // However, GxxxxViewModel doesn't hold the conversion logic (RegisterViewViewModel does).
                // I will log the raw address from JSON as it identifies the chip configuration.

                _logger.Information($"[MultiChipView] Switched to tab: {tab.ChipName} (I2C Address: {address})");

                // 获取新的 Active Register View 並強制更新 CRC
                 var vm = tab.ViewModel as SpecificChipViewModelBase;
                if (vm?.RegisterView is RegisterViewViewModel concreteVm)
                {
                    // Sync I2C address to shared config service (for I2C Test View synchronization)
                    // Method internally checks if protocol is I2C
                    _ = concreteVm.SyncI2cAddressToConfigServiceAsync();

                    // 強制觸發一次 CRC 更新檢查，確保數值最新
                    concreteVm.UpdateChipCrc();
                    _logger.Information($"[MultiChipView] Active RegisterView CRC: {concreteVm.ChipCrc} (File: {concreteVm.FileCrc})");

                    // Force chip ViewModel to notify RegisterView property changed
                    // This ensures the DataTemplate binding re-evaluates
                    vm.NotifyRegisterViewChanged();
                }

                // Notify that the active RegisterView has changed
                OnPropertyChanged(nameof(RegisterView));
            }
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
