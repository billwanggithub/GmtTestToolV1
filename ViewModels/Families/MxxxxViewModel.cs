using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels.Families
{
    /// <summary>
    /// MXXXX Family ViewModel (MXXXX.json)
    /// Manages chip switching, snapshots, and toolbar logic for the MXXXX family.
    /// </summary>
    public partial class MxxxxViewModel : ChipFamilyViewModelBase
    {
        // MXXXX-specific DI fields
        private readonly IMxxxxOperationService _mxxxOpService;

        // Override base property
        public override string FamilyName => "MXXXX";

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

        // NOTE: CurrentChip, AvailableChips, SelectedChip 已在基類中定義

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

        // NOTE: NavigationItems, IsBackDoorOrEngineeringMode 已在基類中定義
        public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;

        public MxxxxViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IMxxxxOperationService mxxxxOpService,
            IChipStateService chipStateService,

            ILogger logger)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, operationModeService, chipStateService, logger)
        {
            _mxxxOpService = mxxxxOpService;

            // 訂閱 MXXXX 模式變更事件
            _mxxxOpService.ModeChanged += (s, mode) =>
            {
                MxxxxOpMode = mode;
                OnPropertyChanged(nameof(MxxxxOpStatusColor));
                UpdateModeCommands();
            };

            // 設定 GUI 暫存器值回調（PGM 進入時寫入晶片）
            _mxxxOpService.GetGuiRegisterValuesCallback = () =>
                _registerViewViewModel.GetNonBackdoorRegisterValues();

            // 訂閱暫存器資料更新事件（A3 輪詢後更新 GUI）
            _mxxxOpService.RegisterDataUpdated += (s, e) =>
            {
                Application.Current?.Dispatcher?.BeginInvoke(() =>
                    _registerViewViewModel.UpdateRegistersFromPolledData(e.Data, e.BaseAddress));
            };

            // NOTE: 不再呼叫 InitializeFamily()，改由 MainViewModel 呼叫 InitializeAsync()
        }

        // NOTE: OnGlobalChipChanged, OnOperationModeChanged, ShowSelectionDialog, InitializeFamily 已移至基類

        #region Override Base Class Hooks

        /// <summary>
        /// Override: 晶片變更時執行 MXXXX 特定邏輯
        /// </summary>
        protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
        {
            try
            {
                _logger.Information($"[MXXXX] Switching to chip: {chipData.Name}");

                // Dispose old chip
                if (CurrentChip is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                // Resolve MXXXX-specific ViewModel
                CurrentChip = ResolveSpecificViewModel(chipData.Name);

                if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                // Select chip in RegisterView
                await _registerViewViewModel.SelectChipByNameAsync(chipData.Name, FamilyName);

                // Sync PGM options
                SyncPgmOptions(chipData);

                // Set MXXXX operation strategy
                var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
                var configService = _serviceProvider.GetRequiredService<IMxxxxConfigService>();
                var strategy = new MxxxxSpecificStrategy(protocol, chipData, _logger, configService);
                _mxxxOpService.SetStrategy(strategy);

                _logger.Debug($"[MXXXX] 晶片切換完成: {chipData.Name}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MXXXX] Failed to switch chip: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        #endregion

        #region MXXXX-Specific Logic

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

        // NOTE: Registry methods moved to base class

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
                await _mxxxOpService.SetModeAsync(targetMode);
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

        // NOTE: SaveSnapshotAsync, LoadSnapshotAsync, OpenRegisterView 已移至基類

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

            // ProgrammingModeViewModel 會從 IMxxxxConfigService 同步載入所有參數
            // 只需同步當前 UI 上可能被修改的 Pattern 和 Cascadable
            pgmWindow.ViewModel.PgmPattern = this.PgmPattern;
            pgmWindow.ViewModel.PgmCascadable = this.PgmCascadable;

            // 監聽視窗關閉前的設定，以便同步回主介面
            pgmWindow.Closed += (s, e) =>
            {
                this.PgmPattern = pgmWindow.ViewModel.PgmPattern;
                this.PgmCascadable = pgmWindow.ViewModel.PgmCascadable;
                _logger.Information($"[MxxxxViewModel] PGM settings updated from popup: Pattern={PgmPattern}, Cascade={PgmCascadable}");
            };

            pgmWindow.Owner = App.Current.MainWindow;
            pgmWindow.Show();
        }

        #endregion

        // NOTE: SelectChipAsync 已在基類中實作

        public override void Dispose()
        {
            // Call base class disposal
            base.Dispose();

            // MXXXX-specific cleanup (if any)
            // ...

            _logger.Debug("[MXXXX] MxxxxViewModel disposed");
        }
    }
}
