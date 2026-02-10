using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Families
{
    /// <summary>
    /// 晶片家族 ViewModel 的抽象基類
    /// 使用 Template Method Pattern 統一晶片載入與選擇邏輯
    /// </summary>
    public abstract partial class ChipFamilyViewModelBase : ObservableObject, IChipFamilyViewModel
    {
        // Protected DI fields - Available to derived classes
        protected readonly IServiceProvider _serviceProvider;
        protected readonly ChipDefinitionLoader _chipDefinitionLoader;
        protected readonly RegisterViewViewModel _registerViewViewModel;
        protected readonly IOperationModeService _operationModeService;
        protected readonly ILogger _logger;
        protected readonly IChipStateService _chipStateService;

        // Abstract property - Must be implemented by derived classes
        public abstract string FamilyName { get; }

        /// <summary>
        /// RegisterViewViewModel 引擎,用於存取 CRC 等全域狀態
        /// Derived classes can override if they need custom logic (e.g., multi-chip mode)
        /// </summary>
        public virtual RegisterViewViewModel RegisterView => _registerViewViewModel;

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        [ObservableProperty]
        private ObservableCollection<ChipData> _availableChips = new();

        [ObservableProperty]
        private ChipData? _selectedChip;

        public ObservableCollection<string> NavigationItems { get; } = new();

        public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

        /// <summary>
        /// Constructor - Called by derived classes
        /// </summary>
        protected ChipFamilyViewModelBase(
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

            // Subscribe to global events
            _chipStateService.ChipChanged += OnGlobalChipChanged;
            _operationModeService.PropertyChanged += OnOperationModeChanged;
        }

        #region Template Method Pattern - Implemented in Base Class

        /// <summary>
        /// Template Method: 初始化晶片家族的標準流程
        /// 1. 載入晶片定義
        /// 2. 呼叫 Hook: OnAfterChipsLoadedAsync()
        /// 3. 自動選擇晶片 (如果適用)
        /// </summary>
        public async Task InitializeAsync()
        {
            try
            {
                _logger.Debug($"[{FamilyName}] 開始初始化晶片家族...");

                // Step 1: Load chip definitions
                await LoadChipDefinitionsAsync();

                if (!AvailableChips.Any())
                {
                    _logger.Warning($"[{FamilyName}] 未找到任何晶片定義");
                    return;
                }

                _logger.Information($"[{FamilyName}] 成功載入 {AvailableChips.Count} 個晶片定義");

                // Step 2: Hook - Derived classes can override to add custom logic
                await OnAfterChipsLoadedAsync();

                // Step 3: Auto-select chip (unified logic)
                await AutoSelectChipAsync();

                _logger.Debug($"[{FamilyName}] 晶片家族初始化完成");
            }
            catch (Exception ex)
            {
                _logger.Error($"[{FamilyName}] 初始化失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 載入晶片定義檔 (Common logic)
        /// </summary>
        protected virtual async Task LoadChipDefinitionsAsync()
        {
            await Task.Run(() =>
            {
                var devices = _chipDefinitionLoader.LoadDefinitions(FamilyName);
                if (devices.Any())
                {
                    var allChips = devices.SelectMany(d => d.Chips).ToList();
                    AvailableChips = new ObservableCollection<ChipData>(allChips);
                }
            });
        }

        /// <summary>
        /// 自動選擇晶片 (Unified selection priority)
        /// Priority 1: appsettings.json → chipName
        /// Priority 2: Registry → LastSelectedChip (only in Engineering/BackDoor Mode)
        /// Priority 3: null (user must manually select)
        /// </summary>
        protected virtual async Task AutoSelectChipAsync()
        {
            string? targetChipName = null;

            // Priority 1: appsettings.json configuration (applies to ALL modes)
            var settings = SystemSettings.Load();
            if (!string.IsNullOrEmpty(settings.ChipName))
            {
                targetChipName = settings.ChipName;
                _logger.Debug($"[{FamilyName}] Priority 1: 從 appsettings.json 載入晶片 '{targetChipName}'");
            }

            // MXXXX in User Mode without appsettings chipName: skip auto-select, wait for hardware identification (Verify Chip)
            if (FamilyName == "MXXXX" && _operationModeService.CurrentMode == OperationMode.UserMode
                && string.IsNullOrEmpty(targetChipName))
            {
                _logger.Debug($"[{FamilyName}] User Mode: 略過自動選擇晶片，等待硬體識別");
                SelectedChip = null;
                return;
            }

            // Priority 2: Registry Memory (Fallback if Config is empty AND !UserMode)
            if (string.IsNullOrEmpty(targetChipName) && _operationModeService.CurrentMode != OperationMode.UserMode)
            {
                targetChipName = LoadLastSelectedChipFromRegistry();
                if (!string.IsNullOrEmpty(targetChipName))
                {
                    _logger.Debug($"[{FamilyName}] Priority 2: 從 Registry 載入晶片 '{targetChipName}'");
                }
            }

            // Attempt selection
            if (!string.IsNullOrEmpty(targetChipName))
            {
                await SelectChipAsync(targetChipName);
            }
            else
            {
                _logger.Debug($"[{FamilyName}] Priority 3: 無預設晶片,等待使用者手動選擇");
                SelectedChip = null;
            }
        }

        #endregion

        #region Virtual Hooks - Override Points for Derived Classes

        /// <summary>
        /// Hook: 在晶片定義載入後執行 (Override point)
        /// Derived classes can override this to add custom logic.
        /// Example: GxxxxViewModel checks for multi-chip mode and returns early to skip auto-selection.
        /// </summary>
        protected virtual Task OnAfterChipsLoadedAsync()
        {
            // Default: No-op
            return Task.CompletedTask;
        }

        /// <summary>
        /// Hook: 晶片變更時執行 (Override point)
        /// Derived classes can override this to add chip-specific initialization.
        /// Called automatically when SelectedChip changes.
        /// </summary>
        protected virtual Task OnSelectedChipChangedCoreAsync(ChipData chipData)
        {
            // Default: Create generic ViewModel
            if (CurrentChip is IDisposable disposable) disposable.Dispose();
            CurrentChip = new Chips.GenericSpecificChipViewModel(chipData.Name, _registerViewViewModel);
            
            if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
            {
                baseVm.RegisterView = _registerViewViewModel;
            }

            return Task.CompletedTask;
        }

        #endregion

        #region Property Change Handlers

        /// <summary>
        /// 處理 SelectedChip 變更 (Orchestration logic)
        /// </summary>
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
                _logger.Information($"[{FamilyName}] 切換至晶片: {value.Name}");

                // Call virtual hook for derived classes FIRST
                // (this ensures RegisterView loads via SelectChipByNameAsync before broadcasting)
                await OnSelectedChipChangedCoreAsync(value);

                // Notify global service AFTER chip-specific setup is complete
                // (avoids race condition where RegisterViewVM.OnGlobalChipChanged
                //  sets SelectedChip before OnSelectedChipChangedCoreAsync runs)
                if (_chipStateService.CurrentChipName != value.Tag)
                {
                    _chipStateService.SelectChip(value.Tag, this);
                }

                // Save to Registry (only in Engineering/BackDoor Mode)
                if (_operationModeService.CurrentMode != OperationMode.UserMode)
                {
                    SaveLastSelectedChipToRegistry(value.Tag);
                }

                _logger.Debug($"[{FamilyName}] 晶片切換完成: {value.Name}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[{FamilyName}] 切換晶片時發生錯誤: {ex.Message}");
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// 選擇指定晶片
        /// </summary>
        public async Task SelectChipAsync(string chipName)
        {
            if (string.IsNullOrWhiteSpace(chipName))
            {
                _logger.Warning($"[{FamilyName}] SelectChipAsync: chipName 為空");
                return;
            }

            var chip = AvailableChips.FirstOrDefault(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (chip == null)
            {
                _logger.Warning($"[{FamilyName}] 晶片 '{chipName}' (Tag) 不在可用清單中");
                return;
            }

            SelectedChip = chip;
            await Task.CompletedTask;
        }

        #endregion

        #region Registry Management

        /// <summary>
        /// 從 Registry 載入上次選擇的晶片
        /// </summary>
        protected virtual string? LoadLastSelectedChipFromRegistry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey($@"Software\GmtTestTool\{FamilyName}");
                var value = key?.GetValue("LastSelectedChip") as string;
                _logger.Debug($"[{FamilyName}] Registry.LastSelectedChip = '{value}'");
                return value;
            }
            catch (Exception ex)
            {
                _logger.Error($"[{FamilyName}] 從 Registry 讀取失敗: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 儲存最後選擇的晶片到 Registry
        /// </summary>
        protected virtual void SaveLastSelectedChipToRegistry(string chipName)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey($@"Software\GmtTestTool\{FamilyName}");
                key.SetValue("LastSelectedChip", chipName);
                _logger.Debug($"[{FamilyName}] 已儲存 Registry.LastSelectedChip = '{chipName}'");
            }
            catch (Exception ex)
            {
                _logger.Error($"[{FamilyName}] 儲存到 Registry 失敗: {ex.Message}");
            }
        }

        #endregion

        #region Event Handlers

        /// <summary>
        /// 全域晶片變更事件處理
        /// </summary>
        private void OnGlobalChipChanged(string? chipName, object sender)
        {
            // 防護 1: 忽略自己發出的事件
            if (sender == this || chipName == null) return;

            // 防護 2: 如果是 GXXXX 多晶片模式，忽略全域晶片變更事件
            if (this is GxxxxViewModel gxxxxVm && gxxxxVm.IsMultiChipMode)
            {
                _logger.Debug($"[{FamilyName}] 多晶片模式已啟用，忽略全域晶片變更事件: {chipName}");
                return;
            }

            // 防護 3: 如果當前已經是該晶片，直接返回（使用 Tag 識別）
            if (SelectedChip?.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase) == true) return;

            _logger.Debug($"[{FamilyName}] 全域晶片變更: {chipName}");
            _ = SelectChipAsync(chipName);
        }

        /// <summary>
        /// 操作模式變更事件處理
        /// </summary>
        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                _logger.Debug($"[{FamilyName}] 操作模式變更: {_operationModeService.CurrentMode}");
                OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
                OnPropertyChanged(nameof(RegisterView));
            }
        }

        #endregion

        #region Proxy Commands (Delegate to RegisterViewViewModel/MainViewModel)

        /// <summary>
        /// 儲存快照命令 (代理到 RegisterViewViewModel)
        /// </summary>
        [RelayCommand]
        private async Task SaveSnapshotAsync()
        {
            if (_registerViewViewModel.SaveRegisterConfigCommand.CanExecute(null))
            {
                await _registerViewViewModel.SaveRegisterConfigCommand.ExecuteAsync(null);
            }
        }

        /// <summary>
        /// 載入快照命令 (代理到 RegisterViewViewModel)
        /// </summary>
        [RelayCommand]
        private async Task LoadSnapshotAsync()
        {
            if (_registerViewViewModel.LoadRegisterConfigCommand.CanExecute(null))
            {
                await _registerViewViewModel.LoadRegisterConfigCommand.ExecuteAsync(null);
            }
        }

        /// <summary>
        /// 開啟暫存器視窗命令 (代理到 MainViewModel)
        /// </summary>
        [RelayCommand]
        private void OpenRegisterView()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenRegisterViewCommand.CanExecute(null))
            {
                mainVm.OpenRegisterViewCommand.Execute(null);
            }
        }

        /// <summary>
        /// 顯示晶片選擇對話框命令
        /// </summary>
        [RelayCommand]
        private void ShowSelectionDialog()
        {
            var dialog = new Views.Dialogs.ChipSelectionWindow(this);
            if (dialog.ShowDialog() == true)
            {
                _logger.Information($"[{FamilyName}] Chip selected via dialog: {SelectedChip?.Name}");
            }
        }

        #endregion

        #region IDisposable

        public virtual void Dispose()
        {
            _chipStateService.ChipChanged -= OnGlobalChipChanged;
            _operationModeService.PropertyChanged -= OnOperationModeChanged;

            if (CurrentChip is IDisposable disposable)
            {
                disposable.Dispose();
            }

            _logger.Debug($"[{FamilyName}] ChipFamilyViewModelBase 已釋放");
        }

        #endregion
    }
}
