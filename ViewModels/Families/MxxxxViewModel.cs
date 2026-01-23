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
    /// MXXXX Family ViewModel (MXXXX.json)
    /// Manages chip switching, snapshots, and toolbar logic for the MXXXX family.
    /// </summary>
    public partial class MxxxxViewModel : ObservableObject, IChipFamilyViewModel
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ChipDefinitionLoader _chipDefinitionLoader;
        private readonly RegisterViewViewModel _registerViewViewModel;
        private readonly IOperationModeService _operationModeService;
        private readonly IMxxxxOperationService _mxxxxOpService;
        private readonly ILogger _logger;
        private readonly IChipStateService _chipStateService;


        public string FamilyName => "MXXXX";

        /// <summary>
        /// RegisterViewViewModel 引擎，用於存取 CRC 等全域狀態
        /// </summary>
        public RegisterViewViewModel RegisterView => _registerViewViewModel;

        [ObservableProperty]
        private MxxxxOperationMode _mxxxxOpMode;

        [ObservableProperty]
        private bool _isMxxxxOpSwitching;

        public string MxxxxOpStatusColor => MxxxxOpMode switch
        {
            MxxxxOperationMode.Programming => "#FFD700", // Gold
            MxxxxOperationMode.Online => "#00FF00",      // Green
            _ => "#808080"                               // Gray
        };

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        /// <summary>
        /// All available chips under MXXXX family (parsed from MXXXX.json)
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<ChipData> _availableChips = new();

        /// <summary>
        /// Currently selected chip
        /// </summary>
        [ObservableProperty]
        private ChipData? _selectedChip;

        [ObservableProperty]
        private string _pgmPattern = "legacy";

        [ObservableProperty]
        private bool _pgmCascadable = false;

        public string[] AvailablePatterns => new[] { "legacy", "modern", "cascade" };

        private bool _isSyncingPgmOptions = false;

        partial void OnPgmPatternChanged(string value)
        {
            if (_isSyncingPgmOptions || SelectedChip == null) return;
            if (SelectedChip.PgmOptions == null) SelectedChip.PgmOptions = new PgmOptions();
            SelectedChip.PgmOptions.Pattern = value;
            _logger.Debug($"PGM Pattern manually changed to: {value} for {SelectedChip.Name}");
        }

        partial void OnPgmCascadableChanged(bool value)
        {
            if (_isSyncingPgmOptions || SelectedChip == null) return;
            if (SelectedChip.PgmOptions == null) SelectedChip.PgmOptions = new PgmOptions();
            SelectedChip.PgmOptions.Cascadable = value;
            _logger.Debug($"PGM Cascadable manually changed to: {value} for {SelectedChip.Name}");

            // 如果取消勾選 Cascadable，且當前 Pattern 是 cascade，則自動切換回 modern
            if (!value && PgmPattern == "cascade")
            {
                PgmPattern = "modern";
            }
        }

        /// <summary>
        /// Navigation items for the sidebar (Placeholder for future expansion)
        /// </summary>
        public ObservableCollection<string> NavigationItems { get; } = new();

        public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;
        public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;

        public MxxxxViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IMxxxxOperationService mxxxxOpService,
            IChipStateService chipStateService,

            ILogger logger)
        {
            _serviceProvider = serviceProvider;
            _chipDefinitionLoader = chipDefinitionLoader;
            _registerViewViewModel = registerViewViewModel;
            _operationModeService = operationModeService;
            _mxxxxOpService = mxxxxOpService;
            _chipStateService = chipStateService;

            _logger = logger;

            // 訂閱 MXXXX 模式變更事件
            _mxxxxOpService.ModeChanged += (s, mode) =>
            {
                MxxxxOpMode = mode;
                OnPropertyChanged(nameof(MxxxxOpStatusColor));
                UpdateModeCommands();
            };

            // 訂閱操作模式變更事件，以動態顯示/隱藏 Registers 按鈕
            _chipStateService.ChipChanged += OnGlobalChipChanged;

            // 訂閱操作模式變更事件，以動態顯示/隱藏 Registers 按鈕
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            InitializeFamily();
        }

        private void OnGlobalChipChanged(string? chipName, object sender)
        {
            // 防護 1: 忽略自己發出的事件
            if (sender == this || chipName == null) return;

            // 防護 2: 如果當前已經是該晶片，直接返回
            if (SelectedChip?.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase) == true)
            {
                return;
            }

            // 防護 3: 在 AvailableChips 中尋找匹配的晶片
            var match = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                _logger.Debug($"[MXXXX] 收到全域同步訊息，切換至晶片: {chipName}");
                SelectedChip = match;
            }
        }

        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
                OnPropertyChanged(nameof(IsEngineeringMode));
            }
        }

        [RelayCommand]
        private void ShowSelectionDialog()
        {
            var dialog = new Views.Dialogs.ChipSelectionWindow(this)
            {
                Owner = App.Current.MainWindow
            };

            if (dialog.ShowDialog() == true)
            {
                // SelectedChip property change will trigger view update
                _logger.Information($"Chip selected via dialog: {SelectedChip?.Name}");
            }
        }

        private void InitializeFamily()
        {
            try
            {
                // 1. Load ONLY MXXXX.json definitions
                var devices = _chipDefinitionLoader.LoadDefinitions("MXXXX");

                if (devices.Any())
                {
                    // Aggregate all chips within this specific JSON file
                    var allChips = devices.SelectMany(d => d.Chips).ToList();
                    AvailableChips = new ObservableCollection<ChipData>(allChips);
                }
                else
                {
                    _logger.Warning("No chip definitions found in any JSON files.");
                    return;
                }

                // 2. Determine Initial Chip Selection
                string? targetChipName = null;

                // A. Priority 1: system.json configuration
                var settings = SystemSettings.Load();
                if (!string.IsNullOrEmpty(settings.ChipName))
                {
                    targetChipName = settings.ChipName;
                }

                // B. Priority 2: Registry Memory (Fallback if Config is empty AND !UserMode)
                if (string.IsNullOrEmpty(targetChipName) && _operationModeService.CurrentMode != OperationMode.UserMode)
                {
                    targetChipName = LoadLastSelectedChipFromRegistry();
                }

                // C. Set Selection (or leave null if not found/defined)
                if (!string.IsNullOrEmpty(targetChipName))
                {
                    var match = AvailableChips.FirstOrDefault(c => c.Name.Equals(targetChipName, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        // Setting this triggers OnSelectedChipChanged
                        SelectedChip = match;
                    }
                    else
                    {
                        _logger.Warning($"Target chip not found in MXXXX family: {targetChipName}");
                    }
                }
                else
                {
                    // Default behavior: Keep null (Let user select)
                    SelectedChip = null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to initialize MxxxxViewModel: {ex.Message}");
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

                // 只在晶片名稱真的改變時才廣播（避免重複廣播相同晶片）
                if (_chipStateService.CurrentChipName != value.Name)
                {
                    _chipStateService.SelectChip(value.Name, this);
                }

                if (CurrentChip is IDisposable disposable) disposable.Dispose();

                CurrentChip = ResolveSpecificViewModel(value.Name);

                if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                await _registerViewViewModel.SelectChipByNameAsync(value.Name, FamilyName);

                SyncPgmOptions(value);

                var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
                var strategy = new MxxxxSpecificStrategy(protocol, value, _logger);
                _mxxxxOpService.SetStrategy(strategy);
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
                "M8322BB" => _serviceProvider.GetRequiredService<M8322bbViewModel>(),
                "M8322BC" => _serviceProvider.GetRequiredService<M8322bcViewModel>(),
                "M8322CA" => _serviceProvider.GetRequiredService<M8322caViewModel>(),
                "M8421AA" => _serviceProvider.GetRequiredService<M8421aaViewModel>(),
                "M8421BA" => _serviceProvider.GetRequiredService<M8421baViewModel>(),
                "M8314AA" => _serviceProvider.GetRequiredService<M8314aaViewModel>(),
                "M8160AA" => _serviceProvider.GetRequiredService<M8160aaViewModel>(),
                _ => new Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
            };
        }

        private void SyncPgmOptions(ChipData chip)
        {
            var pgmOptions = chip.PgmOptions ?? new PgmOptions { Pattern = "legacy", Cascadable = false };
            _isSyncingPgmOptions = true;
            try
            {
                PgmPattern = pgmOptions.Pattern;
                PgmCascadable = pgmOptions.Cascadable;
            }
            finally
            {
                _isSyncingPgmOptions = false;
            }
        }

        #region Registry Memory

        private string? LoadLastSelectedChipFromRegistry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                return key?.GetValue("LastSelectedChip") as string;
            }
            catch
            {
                return null;
            }
        }

        private void SaveLastSelectedChipToRegistry(string chipName)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue("LastSelectedChip", chipName);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to save chip selection to registry: {ex.Message}");
            }
        }

        #endregion

        #region MXXXX Operation Modes

        [RelayCommand(CanExecute = nameof(CanEnterMxxxxProgramming))]
        private Task EnterMxxxxProgramming() => HandleModeSwitchAsync(MxxxxOperationMode.Programming);

        private bool CanEnterMxxxxProgramming() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Programming;

        [RelayCommand(CanExecute = nameof(CanEnterMxxxxOnline))]
        private Task EnterMxxxxOnline() => HandleModeSwitchAsync(MxxxxOperationMode.Online);

        private bool CanEnterMxxxxOnline() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Online;

        [RelayCommand(CanExecute = nameof(CanExitMxxxxMode))]
        private Task ExitMxxxxMode() => HandleModeSwitchAsync(MxxxxOperationMode.Exit);

        private bool CanExitMxxxxMode() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Exit;

        private async Task HandleModeSwitchAsync(MxxxxOperationMode targetMode)
        {
            IsMxxxxOpSwitching = true;
            UpdateModeCommands();
            try
            {
                await _mxxxxOpService.SetModeAsync(targetMode);
            }
            finally
            {
                IsMxxxxOpSwitching = false;
                UpdateModeCommands();
            }
        }

        private void UpdateModeCommands()
        {
            EnterMxxxxProgrammingCommand.NotifyCanExecuteChanged();
            EnterMxxxxOnlineCommand.NotifyCanExecuteChanged();
            ExitMxxxxModeCommand.NotifyCanExecuteChanged();
        }

        #endregion

        #region Proxy Commands

        [RelayCommand]
        private async Task SaveSnapshotAsync()
        {
            if (_registerViewViewModel.SaveRegisterConfigCommand.CanExecute(null))
            {
                await _registerViewViewModel.SaveRegisterConfigCommand.ExecuteAsync(null);
            }
        }

        [RelayCommand]
        private async Task LoadSnapshotAsync()
        {
            if (_registerViewViewModel.LoadRegisterConfigCommand.CanExecute(null))
            {
                await _registerViewViewModel.LoadRegisterConfigCommand.ExecuteAsync(null);
            }
        }

        [RelayCommand]
        private void OpenRegisterView()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenRegisterViewCommand.CanExecute(null))
            {
                mainVm.OpenRegisterViewCommand.Execute(null);
            }
        }

        [RelayCommand]
        private void OpenRpmPlot()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenRpmPlotCommand.CanExecute(null))
            {
                mainVm.OpenRpmPlotCommand.Execute(null);
            }
        }

        [RelayCommand]
        private void OpenPwmTest()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenPwmTestCommand.CanExecute(null))
            {
                mainVm.OpenPwmTestCommand.Execute(null);
            }
        }

        [RelayCommand]
        private void OpenGpioTest()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenGpioTestCommand.CanExecute(null))
            {
                mainVm.OpenGpioTestCommand.Execute(null);
            }
        }

        /// <summary>
        /// 開啟 Speed Curve Web View (SignalR 雙向同步)
        /// </summary>
        [RelayCommand]
        private void OpenSpeedCurveWebView()
        {
            try
            {
                var messagingService = _serviceProvider.GetRequiredService<GmtTestTool.Services.Infrastructure.IWebViewMessagingService>();

                // Construct path to HTML file in wwwroot
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                string htmlPath = System.IO.Path.Combine(appDir, "wwwroot", "m8322ca_interface_new.html");

                if (!System.IO.File.Exists(htmlPath))
                {
                    _logger.Error($"[MxxxxViewModel] HTML file not found: {htmlPath}");
                    return;
                }

                string url = new Uri(htmlPath).AbsoluteUri;

                // Open window on UI thread
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    var webWindow = new Views.Windows.WebBrowserWindow(url, messagingService)
                    {
                        Owner = System.Windows.Application.Current.MainWindow
                    };
                    webWindow.Show();
                });

                _logger.Information($"[MxxxxViewModel] Opened WebView for: {url}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MxxxxViewModel] Failed to open WebView: {ex.Message}");
            }
        }

        /// <summary>
        /// 開啟 PGM 詳細設定視窗
        /// </summary>
        [RelayCommand]
        private void OpenPgmSettings()
        {
            var pgmWindow = _serviceProvider.GetRequiredService<Views.ProgrammingModeWindow>();

            // 同步當前佈局的 PGM 設定到視窗 ViewModel
            pgmWindow.ViewModel.PgmPattern = this.PgmPattern;
            pgmWindow.ViewModel.PgmCascadable = this.PgmCascadable;

            // 監聽視窗關閉前的設定，以便同步回主介面
            pgmWindow.Closed += (s, e) =>
            {
                this.PgmPattern = pgmWindow.ViewModel.PgmPattern;
                this.PgmCascadable = pgmWindow.ViewModel.PgmCascadable;
                _logger.Information($"[MxxxxViewModel] PGM settings updated from popup: {PgmPattern}, Cascade={PgmCascadable}");
            };

            pgmWindow.Owner = App.Current.MainWindow;
            pgmWindow.Show();
        }

        #endregion

        // Interface Implementation
        public Task SelectChipAsync(string chipName)
        {
            var target = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
            if (target != null)
            {
                SelectedChip = target;
            }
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
