using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.ViewModels.Chips;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Families
{
    public partial class GenericChipFamilyViewModel : ObservableObject, IChipFamilyViewModel
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ChipDefinitionLoader _chipDefinitionLoader;
        private readonly RegisterViewViewModel _registerViewViewModel;
        private readonly IOperationModeService _operationModeService;
        private readonly ILogger _logger;
        private readonly IChipStateService _chipStateService;

        [ObservableProperty]
        private string _familyName = string.Empty;

        /// <summary>
        /// RegisterViewViewModel 引擎，用於存取 CRC 等全域狀態
        /// </summary>
        public RegisterViewViewModel RegisterView => _registerViewViewModel;

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        [ObservableProperty]
        private ObservableCollection<ChipData> _availableChips = new();

        [ObservableProperty]
        private ChipData? _selectedChip;

        public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

        public ObservableCollection<string> NavigationItems { get; } = new ObservableCollection<string>();

        public GenericChipFamilyViewModel(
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

            // 訂閱全域晶片變更事件
            _chipStateService.ChipChanged += OnGlobalChipChanged;

            _operationModeService.PropertyChanged += OnOperationModeChanged;
        }

        private void OnGlobalChipChanged(string? chipName, object sender)
        {
            if (sender == this || chipName == null) return;

            var match = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (match != null && SelectedChip != match)
            {
                _logger.Debug($"[{FamilyName}] 收到全域同步訊息，切換至晶片: {chipName}");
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

        /// <summary>
        /// Initializes the family by loading chips and restoring selection.
        /// Called after FamilyName is set.
        /// </summary>
        public void Initialize()
        {
            if (string.IsNullOrEmpty(FamilyName)) return;

            try
            {
                // 1. Load specific family JSON and aggregate chips
                var devices = _chipDefinitionLoader.LoadDefinitions(FamilyName);

                if (devices.Any())
                {
                    // Aggregate chips from this specific family file
                    var allChips = devices.SelectMany(d => d.Chips).ToList();
                    AvailableChips = new ObservableCollection<ChipData>(allChips);
                }
                else
                {
                    _logger.Warning($"No devices found in any chip definitions.");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to initialize GenericChipFamily: {ex.Message}");
            }
        }

        [RelayCommand]
        private void ShowSelectionDialog()
        {
            var dialog = new Views.Dialogs.ChipSelectionWindow(this)
            {
                Owner = App.Current.MainWindow
            };
            dialog.ShowDialog();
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
                // 0. Notify global service
                _chipStateService.SelectChip(value.Name, this);

                if (CurrentChip is IDisposable disposable) disposable.Dispose();
                
                CurrentChip = new GenericSpecificChipViewModel(value.Name, _registerViewViewModel);

                // 1.1 Inject RegisterView to the specific ViewModel
                if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                await _registerViewViewModel.SelectChipByNameAsync(value.Name, FamilyName);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to switch chip in {FamilyName}: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task SaveSnapshotAsync() => await _registerViewViewModel.SaveRegisterConfigCommand.ExecuteAsync(null);

        [RelayCommand]
        private async Task LoadSnapshotAsync() => await _registerViewViewModel.LoadRegisterConfigCommand.ExecuteAsync(null);

        [RelayCommand]
        private void OpenRegisterView()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            mainVm.OpenRegisterViewCommand.Execute(null);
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
            _operationModeService.PropertyChanged -= OnOperationModeChanged;
            if (CurrentChip is IDisposable d) d.Dispose();
        }
    }
}