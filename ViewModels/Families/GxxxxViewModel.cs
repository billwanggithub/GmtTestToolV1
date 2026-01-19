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

                // Default selection logic could go here if needed
                SelectedChip = null; 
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
    }
}
