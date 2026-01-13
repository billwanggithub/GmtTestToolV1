using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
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
            ILogger logger)
        {
            _serviceProvider = serviceProvider;
            _chipDefinitionLoader = chipDefinitionLoader;
            _registerViewViewModel = registerViewViewModel;
            _operationModeService = operationModeService;
            _logger = logger;

            _operationModeService.PropertyChanged += OnOperationModeChanged;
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
                if (CurrentChip is IDisposable disposable) disposable.Dispose();
                
                CurrentChip = new GenericSpecificChipViewModel(value.Name, _registerViewViewModel);

                await _registerViewViewModel.SelectChipByNameAsync(value.Name, FamilyName);

                if (_operationModeService.CurrentMode != OperationMode.UserMode)
                {
                    SaveLastSelectedChipToRegistry(value.Name);
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to switch chip in {FamilyName}: {ex.Message}");
            }
        }

        private string? LoadLastSelectedChipFromRegistry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                return key?.GetValue($"LastSelectedChip_{FamilyName}") as string;
            }
            catch { return null; }
        }

        private void SaveLastSelectedChipToRegistry(string chipName)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue($"LastSelectedChip_{FamilyName}", chipName);
            }
            catch { }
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