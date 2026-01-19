using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.Interfaces;
using GmtTestTool.ViewModels.Base;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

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

        public string FamilyName => "GXXXX";
        public RegisterViewViewModel RegisterView => _registerViewViewModel;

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

        public GxxxxViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IChipStateService chipStateService,
            ILogger logger)
        {
            _serviceProvider = serviceProvider;
            _chipDefinitionLoader = chipDefinitionLoader;
            _registerViewViewModel = registerViewViewModel;
            _operationModeService = operationModeService;
            _chipStateService = chipStateService;
            _logger = logger;

            _chipStateService.ChipChanged += OnGlobalChipChanged;
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            InitializeFamily();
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
            var dialog = new Views.Dialogs.ChipSelectionWindow(this)
            {
                Owner = System.Windows.Application.Current.MainWindow
            };
            dialog.ShowDialog();
        }
        
        [CommunityToolkit.Mvvm.Input.RelayCommand]
        private async Task OpenRegister()
        {
            if (IsMultiChipMode)
            {
                // 多晶片模式:為每個晶片開啟獨立的暫存器視圖視窗
                var settings = Models.SystemSettings.Load();
                if (settings.MultiChipView?.ChipNames != null)
                {
                    foreach (var chipName in settings.MultiChipView.ChipNames)
                    {
                        // 為每個視窗建立獨立的 RegisterViewViewModel 實例
                        var viewModel = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
                        
                        // 啟用獨立模式，禁用全域晶片同步
                        viewModel.SetIndependentMode(true);
                        
                        // 先載入晶片定義到 ViewModel
                        await viewModel.SelectChipByNameAsync(chipName, FamilyName);
                        
                        // 建立視窗（不傳入晶片名稱，因為已經載入）
                        var registerViewWindow = new Views.RegisterViewWindow(viewModel);
                        registerViewWindow.Title = $"Register View - {chipName}";
                        registerViewWindow.Show();
                        
                        _logger.Information($"[MultiChipView] Opened register window for: {chipName}");
                        
                        // 添加短暫延遲以確保視窗完全顯示
                        await System.Threading.Tasks.Task.Delay(200);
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
        private void LoadMultiChipView(List<string> chipNames)
        {
            MultiChipTabs.Clear();

            foreach (var chipName in chipNames)
            {
                var chipData = AvailableChips.FirstOrDefault(c =>
                    c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));

                if (chipData != null)
                {
                    var viewModel = ResolveSpecificViewModel(chipName);
                    
                    // 設定 RegisterView
                    if (viewModel is SpecificChipViewModelBase baseVm)
                    {
                        baseVm.RegisterView = _registerViewViewModel;
                    }
                    
                    var tabItem = new MultiChipTabItem
                    {
                        ChipName = chipName,
                        ChipData = chipData,
                        ViewModel = viewModel
                    };
                    MultiChipTabs.Add(tabItem);
                    
                    _logger.Information($"[MultiChipView] Loaded chip: {chipName}");
                }
                else
                {
                    _logger.Warning($"[MultiChipView] Chip '{chipName}' not found in GXXXX.json");
                }
            }

            _logger.Information($"[MultiChipView] Loaded {MultiChipTabs.Count} chips in multi-chip view mode");
            
            // 載入第一個晶片的定義
            if (MultiChipTabs.Count > 0)
            {
                SelectedTabIndex = 0;
            }
        }
        
        [ObservableProperty]
        private int _selectedTabIndex = -1;
        
        private int _previousTabIndex = -1;
        
        /// <summary>
        /// 當選中的 Tab 變更時,保存前一個 Tab 的數值並載入新 Tab 的晶片定義
        /// </summary>
        partial void OnSelectedTabIndexChanged(int value)
        {
            if (value >= 0 && value < MultiChipTabs.Count)
            {
                // 1. 保存前一個 Tab 的暫存器數值
                if (_previousTabIndex >= 0 && _previousTabIndex < MultiChipTabs.Count)
                {
                    var previousTab = MultiChipTabs[_previousTabIndex];
                    previousTab.RegisterSnapshot = CreateSnapshotForTab(previousTab);
                    _logger.Debug($"[MultiChipView] Saved snapshot for: {previousTab.ChipName}");
                }
                
                // 2. 載入新 Tab 的晶片定義並套用快照
                var tabItem = MultiChipTabs[value];
                _logger.Information($"[MultiChipView] Switching to tab: {tabItem.ChipName}");
                _ = LoadChipWithSnapshotAsync(tabItem);
                
                _previousTabIndex = value;
            }
        }
        
        /// <summary>
        /// 為指定的 Tab 建立暫存器快照
        /// </summary>
        private ChipSnapshotModel CreateSnapshotForTab(MultiChipTabItem tabItem)
        {
            var registers = _registerViewViewModel.RegisterTree
                .SelectMany(p => p.Children)
                .Where(r => r.Type == RegisterItemViewModel.ItemType.Register && r.Register != null)
                .Select(r => new RegisterValueEntry
                {
                    Name = r.DisplayName,
                    Address = GetRegisterAbsoluteAddress(r),
                    Value = r.Register!.Value,
                    Size = r.Register!.Size
                })
                .ToList();
            
            return new ChipSnapshotModel
            {
                ChipTag = tabItem.ChipName,
                ChipName = tabItem.ChipName,
                Registers = registers,
                Timestamp = DateTime.Now
            };
        }
        
        /// <summary>
        /// 載入晶片定義並套用快照 (若存在)
        /// </summary>
        private async Task LoadChipWithSnapshotAsync(MultiChipTabItem tabItem)
        {
            // 載入晶片定義
            await _registerViewViewModel.SelectChipByNameAsync(tabItem.ChipName, FamilyName);
            
            // 若該晶片有快照,則套用
            if (tabItem.RegisterSnapshot != null)
            {
                _registerViewViewModel.ApplySnapshotData(tabItem.RegisterSnapshot);
                _logger.Debug($"[MultiChipView] Restored snapshot for: {tabItem.ChipName}");
            }
        }
        
        /// <summary>
        /// 取得暫存器的絕對位址
        /// </summary>
        private uint GetRegisterAbsoluteAddress(RegisterItemViewModel item)
        {
            if (item.Register == null) return 0;
            
            var peripheral = item.Peripheral ?? item.Parent?.Peripheral;
            uint baseAddr = peripheral?.BaseAddress ?? 0;
            return baseAddr + item.Register.AddressOffset;
        }
    }

    /// <summary>
    /// 多晶片視圖的 Tab 項目
    /// </summary>
    public class MultiChipTabItem
    {
        public string ChipName { get; set; } = string.Empty;
        public ChipData? ChipData { get; set; }
        public ISpecificChipViewModel ViewModel { get; set; } = null!;
        
        /// <summary>
        /// 該晶片的暫存器快照 (用於保存數值)
        /// </summary>
        public ChipSnapshotModel? RegisterSnapshot { get; set; }
    }
}
