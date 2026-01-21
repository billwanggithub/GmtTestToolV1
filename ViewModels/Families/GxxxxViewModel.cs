using CommunityToolkit.Mvvm.ComponentModel;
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
    public partial class GxxxxViewModel : ObservableObject, Interfaces.IChipFamilyViewModel
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ChipDefinitionLoader _chipDefinitionLoader;
        private readonly RegisterViewViewModel _registerViewViewModel;
        private readonly IOperationModeService _operationModeService;
        private readonly IChipStateService _chipStateService;
        private readonly ILogger _logger;
        private readonly IMcuService _mcuService;

        // Track open register windows per chip to avoid duplicates
        private readonly Dictionary<string, Window> _openRegisterWindows = new();
        
        // GPIO Control Window 實例
        private Window? _gpioControlWindow;

        public string FamilyName => "GXXXX";
        
        public RegisterViewViewModel RegisterView 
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

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        [ObservableProperty]
        private ObservableCollection<ChipData> _availableChips = new();

        [ObservableProperty]
        private ChipData? _selectedChip;

        [ObservableProperty]
        private bool _isMultiChipMode;

        [ObservableProperty]
        private ObservableCollection<MultiChipTabItem> _multiChipTabs = new();

        public ObservableCollection<string> NavigationItems { get; } = new();

        public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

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

        private System.Threading.CancellationTokenSource? _gpioCts;

        private System.Threading.CancellationTokenSource? _penCts;

        // Logging hooks for PEN properties
        async partial void OnIsPenEnabledChanged(bool value)
        {
            _logger?.Information($"PEN enabled changed: {value}");
            System.Diagnostics.Debug.WriteLine($"PEN enabled changed: {value}");

            // Cancel any existing PEN operation
            _penCts?.Cancel();
            _penCts = new System.Threading.CancellationTokenSource();
            var ct = _penCts.Token;

            try
            {
                // Check for null pins before proceeding
                if (Io1Pin == null || Io2Pin == null)
                {
                    _logger?.Error("PEN control pins not initialized");
                    return;
                }

                // Control IO1/IO2 pins for PEN using MCU API
                if (value)
                {
                    // Set IO1 (PA2) HIGH
                    await _mcuService.SetGpioPinAsync(0, 2, 1, ct);
                    Io1Pin.Value = true;

                    await Task.Delay((int)Td1Duration, ct);

                    // Set IO2 (PA3) HIGH
                    await _mcuService.SetGpioPinAsync(0, 3, 1, ct);
                    Io2Pin.Value = true;
                }
                else
                {
                    // Set IO2 (PA3) LOW
                    await _mcuService.SetGpioPinAsync(0, 3, 0, ct);
                    Io2Pin.Value = false;

                    await Task.Delay((int)Td2Duration, ct);

                    // Set IO1 (PA2) LOW
                    await _mcuService.SetGpioPinAsync(0, 2, 0, ct);
                    Io1Pin.Value = false;
                }
            }
            catch (OperationCanceledException)
            {
                _logger?.Information("PEN operation was cancelled");
            }
            catch (Exception ex)
            {
                _logger?.Error($"Failed to execute PEN control sequence: {ex.Message}");
                // TODO: Consider rollback to safe state
            }

            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd1DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td1Duration changed: {value} ms");
            System.Diagnostics.Debug.WriteLine($"PEN Td1Duration changed: {value} ms");
            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd2DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td2Duration changed: {value} ms");
            System.Diagnostics.Debug.WriteLine($"PEN Td2Duration changed: {value} ms");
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
            catch
            {
                // Ignore if cannot force open console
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
        {
            _serviceProvider = serviceProvider;
            _chipDefinitionLoader = chipDefinitionLoader;
            _registerViewViewModel = registerViewViewModel;
            _operationModeService = operationModeService;
            _chipStateService = chipStateService;
            _logger = logger;
            _mcuService = mcuService;

            _chipStateService.ChipChanged += OnGlobalChipChanged;
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            InitializeFamily();
            InitializeGpio();
        }

        /// <summary>
        /// 初始化 GPIO - 只保留 PA4 (ENA)
        /// </summary>
        private void InitializeGpio()
        {
            // 使用 GpioPinViewModel (統一架構，自動觸發硬體操作)
            EnablePin = new GpioPinViewModel(_mcuService, _logger)
            {
                Port = 0,
                Pin = 4,
                Mode = 3,  // Output Push-Pull
                Value = false,
                Name = "ENA"
            };

            // Init IO1/IO2 pins for PEN control
            Io1Pin = new GpioPinViewModel(_mcuService, _logger)
            {
                Port = 0,
                Pin = 2,
                Mode = 3,  // Output Push-Pull
                Value = false,
                Name = "PA2(TX2)"
            };

            Io2Pin = new GpioPinViewModel(_mcuService, _logger)
            {
                Port = 0,
                Pin = 3,
                Mode = 3,  // Output Push-Pull
                Value = false,
                Name = "PA3(RX2)"
            };

            _logger.Debug("GPIO EnablePin (PA4) initialized using GpioPinViewModel");
        }

        private void InitializeFamily()
        {
            try
            {
                var devices = _chipDefinitionLoader.LoadDefinitions("GXXXX");
                if (devices.Any())
                {
                    var allChips = devices.SelectMany(d => d.Chips).ToList();
                    AvailableChips = new ObservableCollection<ChipData>(allChips);
                }
                else
                {
                    _logger.Warning("No chip definitions found for GXXXX.");
                }

                // 檢查是否啟用多晶片視圖
                var settings = Models.SystemSettings.Load();
                if (settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
                {
                    IsMultiChipMode = true;
                    LoadMultiChipView(settings.MultiChipView.ChipNames);
                }
                else
                {
                    IsMultiChipMode = false;
                    SelectedChip = null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to initialize GxxxxViewModel: {ex.Message}");
            }
        }

        private void OnGlobalChipChanged(string? chipName, object sender)
        {
            if (sender == this || chipName == null) return;

            var match = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (match != null && SelectedChip != match)
            {
                _logger.Debug($"[{FamilyName}] Syncing to chip: {chipName}");
                SelectedChip = match;
            }
        }

        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
            }
        }

        async partial void OnSelectedChipChanged(ChipData? value)
        {
            if (value == null)
            {
                if (CurrentChip is IDisposable d) d.Dispose();
                CurrentChip = null;
                return;
            }

            try
            {
                _logger.Information($"Switching to chip: {value.Name}");
                _chipStateService.SelectChip(value.Name, this);

                if (CurrentChip is IDisposable disposable) disposable.Dispose();

                CurrentChip = ResolveSpecificViewModel(value.Name);

                if (CurrentChip is SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                await _registerViewViewModel.SelectChipByNameAsync(value.Name, FamilyName);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to switch chip: {ex.Message}");
            }
        }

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

        public Task SelectChipAsync(string chipName)
        {
            var target = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (target != null) SelectedChip = target;
            return Task.CompletedTask;
        }

        public void SelectChip(string chipName) => _ = SelectChipAsync(chipName);

        public void Dispose()
        {
            _chipStateService.ChipChanged -= OnGlobalChipChanged;
            _operationModeService.PropertyChanged -= OnOperationModeChanged;
            if (CurrentChip is IDisposable d) d.Dispose();

            // 清理所有開啟的暫存器視窗追蹤
            foreach (var window in _openRegisterWindows.Values)
            {
                if (window.IsLoaded)
                {
                    window.Close();
                }
            }
            _openRegisterWindows.Clear();
        }
        
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private async Task SaveSnapshotAsync() {
             if (_registerViewViewModel.SaveRegisterConfigCommand.CanExecute(null))
                await _registerViewViewModel.SaveRegisterConfigCommand.ExecuteAsync(null);
        }

        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private async Task LoadSnapshotAsync() {
             if (_registerViewViewModel.LoadRegisterConfigCommand.CanExecute(null))
                await _registerViewViewModel.LoadRegisterConfigCommand.ExecuteAsync(null);
        }

        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private void OpenRegisterView()
        {
            var registerViewWindow = _serviceProvider.GetService<Views.RegisterViewWindow>();
            if (registerViewWindow != null)
            {
                registerViewWindow.Show();
                registerViewWindow.Activate();
            }
        }

        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private void ShowSelectionDialog()
        {
            var dialog = new Views.Dialogs.ChipSelectionWindow(this);
            dialog.ShowDialog();
        }
        
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private async Task OpenRegister()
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
                        // 建立新視窗
                        var viewModel = _serviceProvider.GetRequiredService<RegisterViewViewModel>();

                        // 啟用獨立模式，禁用全域晶片同步
                        viewModel.SetIndependentMode(true);

                        // 先載入晶片定義到 ViewModel
                        await viewModel.SelectChipByNameAsync(chipName, FamilyName);

                        // 建立視窗（不傳入晶片名稱，因為已經載入）
                        var registerViewWindow = new Views.RegisterViewWindow(viewModel);
                        registerViewWindow.Title = $"Register View - {chipName}";

                        // 當視窗關閉時，從追蹤清單中移除
                        registerViewWindow.Closed += (sender, args) =>
                        {
                            _openRegisterWindows.Remove(chipName);
                            _logger.Debug($"[MultiChipView] Removed closed register window for chip: {chipName}");
                        };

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

        /// <summary>
        /// 載入多晶片視圖
        /// </summary>
        private async void LoadMultiChipView(List<string> chipNames)
        {
            MultiChipTabs.Clear();

            foreach (var chipName in chipNames)
            {
                var chipData = AvailableChips.FirstOrDefault(c =>
                    c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));

                if (chipData != null)
                {
                    var viewModel = ResolveSpecificViewModel(chipName);
                    
                    // --- 關鍵修改: 為每個 Tab 建立獨立的 RegisterViewViewModel ---
                    var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
                    independentRegisterView.SetIndependentMode(true);
                    
                    // 預先載入該晶片的定義
                    await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);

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
                else
                {
                    _logger.Warning($"[MultiChipView] Chip '{chipName}' not found in GXXXX.json");
                }
            }

            _logger.Information($"[MultiChipView] Loaded {MultiChipTabs.Count} chips in multi-chip view mode");
            
            if (MultiChipTabs.Count > 0)
            {
                SelectedTabIndex = 0;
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

            // 確保結束時為 LOW 狀態
            EnablePin.Value = false;
            EnableLoopValue = 0;
            _logger.Information("Stop GPIO Enable Loop");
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
            // 如果視窗已開啟，直接激活
            if (_gpioControlWindow != null)
            {
                if (_gpioControlWindow.IsVisible)
                {
                    _gpioControlWindow.Activate();
                    _logger.Debug("GPIO Control Window already open, activating...");
                    return;
                }
            }

            // 從 DI 容器取得視窗
            _gpioControlWindow = _serviceProvider.GetRequiredService<Views.GpioControlWindow>();

            // 設定 DataContext 為當前 ViewModel
            _gpioControlWindow.DataContext = this;

            // 視窗關閉時清理引用
            _gpioControlWindow.Closed += (s, e) =>
            {
                _gpioControlWindow = null;
                _logger.Debug("GPIO Control Window closed");
            };

            _gpioControlWindow.Show();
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
                
                // Notify that the active RegisterView has changed
                OnPropertyChanged(nameof(RegisterView));
            }
        }
        
        // _previousTabIndex, CreateSnapshotForTab, LoadChipWithSnapshotAsync, GetRegisterAbsoluteAddress 
        // 皆不再需要，因為現在是多實例並存，切換 Tab 只是切換顯示，不需要重新載入或保存快照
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
