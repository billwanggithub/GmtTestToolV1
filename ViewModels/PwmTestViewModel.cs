using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// PWM 預設值項目 ViewModel
    /// </summary>
    public partial class PwmPresetItem : ObservableObject
    {
        [ObservableProperty]
        private double _value;

        private readonly Action _onChanged;

        public PwmPresetItem(double value, Action onChanged)
        {
            _value = value;
            _onChanged = onChanged;
        }

        partial void OnValueChanged(double value)
        {
            _onChanged?.Invoke();
        }
    }

    /// <summary>
    /// PWM 測試 ViewModel
    /// 提供 PWM 控制和測試功能，完全匹配原始 PwmPage.xaml 佈局
    /// </summary>
    public partial class PwmTestViewModel : ObservableObject, IDisposable
    {
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;
        private readonly IPwmService? _pwmService;
        private readonly IOperationModeService _operationModeService;
        private readonly Services.Infrastructure.PwmConfigService _pwmConfigService;
        private readonly GpioTestViewModel _gpioTestViewModel;
        private PwmConfig _pwmConfig;
        private bool _isInitializing = true; // 標記是否正在初始化（避免載入時觸發自動保存）
        private readonly SemaphoreSlim _pwmApplyLock = new(1, 1); // 序列化 TRIGGER+PWM 命令對
        private CancellationTokenSource? _applyDebounceCts; // 防彈跳：快速連續變更時只套用最後一次

        public PwmTestViewModel(
            UsbDeviceManager usbDeviceManager,
            ILogger logger,
            IServiceProvider serviceProvider,
            Services.Infrastructure.PwmConfigService pwmConfigService)
        {
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pwmConfigService = pwmConfigService ?? throw new ArgumentNullException(nameof(pwmConfigService));
            _operationModeService = serviceProvider.GetRequiredService<IOperationModeService>();
            _gpioTestViewModel = serviceProvider.GetRequiredService<GpioTestViewModel>();

            // 訂閱操作模式變更
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            // 從 PwmConfigService 載入配置
            _pwmConfig = _pwmConfigService.CurrentConfig;
            _logger.Information($"已從 PwmConfigService 載入 PWM 配置：頻率={_pwmConfig.Frequency}Hz, 佔空比={_pwmConfig.Duty}%, 反相={_pwmConfig.IsInverted}");

            // 從 DI 獲取 PWM 服務
            _pwmService = serviceProvider.GetService(typeof(IPwmService)) as IPwmService;

            // 初始化 PWM 列表
            PwmList = new ObservableCollection<string>();

            // 如果有可用的 PWM 服務，從中載入
            if (_pwmService != null && _pwmService.Pwms != null)
            {
                foreach (var pwm in _pwmService.Pwms)
                {
                    PwmList.Add(pwm.Name ?? $"PWM Channel {pwm.Channel}");
                }
            }

            // 如果沒有 PWM 或為空，添加預設選項
            if (PwmList.Count == 0)
            {
                PwmList.Add("PWM Channel 1");
                PwmList.Add("PWM Channel 2");
                PwmList.Add("PWM Channel 3");
                PwmList.Add("PWM Channel 4");
            }

            SelectedPwmIndex = 0;

            // 初始化預設值（從配置檔應用到 UI）
            Frequency = _pwmConfig.Frequency;
            Duty = _pwmConfig.Duty;
            IsInverted = _pwmConfig.IsInverted;
            FrequencyStep = _pwmConfig.FrequencyStep;

            // 初始化預設占空比集合
            PresetItems = new ObservableCollection<PwmPresetItem>();
            if (_pwmConfig.PresetDuties != null)
            {
                foreach (var val in _pwmConfig.PresetDuties)
                {
                    PresetItems.Add(new PwmPresetItem(val, AutoSavePresets));
                }
            }

            // 初始化預設頻率集合
            FrequencyPresetItems = new ObservableCollection<PwmPresetItem>();
            if (_pwmConfig.PresetFrequencies != null)
            {
                foreach (var val in _pwmConfig.PresetFrequencies)
                {
                    FrequencyPresetItems.Add(new PwmPresetItem(val, AutoSavePresets));
                }
            }

            // 確保設定檔存在 (如果第一次運行)
            AutoSavePresets();

            // 計算解析度和步數
            UpdateResolution();

            // 訂閱 USB 設備連接事件
            _usbDeviceManager.DeviceConnected += OnUsbDeviceConnected;

            // 初始化完成，啟用自動保存
            _isInitializing = false;

            _logger.Information("PWM 測試視圖已初始化");

            // 初始化時預設為簡易模式
            IsSimpleView = true;
        }

        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                OnPropertyChanged(nameof(IsEngineeringOrBackdoor));
                
                // 自動切換視圖模式
                if (!IsEngineeringOrBackdoor)
                {
                    // User Mode -> Simple View
                    IsSimpleView = true;
                }
                else
                {
                    // Non-User Mode -> Full View (Default)
                    IsSimpleView = false;
                }
            }
        }

        /// <summary>
        /// 自動儲存預設值 (僅儲存預設值列表，不更新頻率、佔空比)
        /// </summary>
        private async void AutoSavePresets()
        {
            _pwmConfig.PresetDuties = PresetItems.Select(x => x.Value).ToList();
            _pwmConfig.PresetFrequencies = FrequencyPresetItems.Select(x => x.Value).ToList();
            await _pwmConfigService.UpdatePresetDutiesAsync(_pwmConfig.PresetDuties, this);
            await _pwmConfigService.UpdatePresetFrequenciesAsync(_pwmConfig.PresetFrequencies, this);
        }

        /// <summary>
        /// 自動儲存完整配置（包含頻率、佔空比、反相設定)
        /// </summary>
        private async void AutoSaveConfig()
        {
            try
            {
                await _pwmConfigService.UpdateFrequencyAsync(Frequency, this);
                await _pwmConfigService.UpdateDutyAsync(Duty, this);
                await _pwmConfigService.UpdateIsInvertedAsync(IsInverted, this);
                await _pwmConfigService.UpdateFrequencyStepAsync(FrequencyStep, this);
                await _pwmConfigService.UpdatePresetDutiesAsync(PresetItems.Select(x => x.Value).ToList(), this);
                await _pwmConfigService.UpdatePresetFrequenciesAsync(FrequencyPresetItems.Select(x => x.Value).ToList(), this);
                _logger.Debug("已自動儲存 PWM 配置到 system.json");
            }
            catch (Exception ex)
            {
                _logger.Warning($"自動儲存 PWM 配置失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 載入配置命令 (手動)
        /// </summary>
        [RelayCommand]
        private async Task LoadConfig()
        {
            try
            {
                // 從 PwmConfigService 重新載入配置
                await _pwmConfigService.LoadAsync();
                _pwmConfig = _pwmConfigService.CurrentConfig;

                Frequency = _pwmConfig.Frequency;
                Duty = _pwmConfig.Duty;
                IsInverted = _pwmConfig.IsInverted;
                FrequencyStep = _pwmConfig.FrequencyStep;

                // 更新預設值列表
                PresetItems.Clear();
                if (_pwmConfig.PresetDuties != null)
                {
                    foreach (var val in _pwmConfig.PresetDuties)
                    {
                        PresetItems.Add(new PwmPresetItem(val, AutoSavePresets));
                    }
                }

                // 更新頻率預設值列表
                FrequencyPresetItems.Clear();
                if (_pwmConfig.PresetFrequencies != null)
                {
                    foreach (var val in _pwmConfig.PresetFrequencies)
                    {
                        FrequencyPresetItems.Add(new PwmPresetItem(val, AutoSavePresets));
                    }
                }

                _logger.Information("已手動載入 PWM 配置");
            }
            catch (Exception ex)
            {
                _logger.Error($"載入配置失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 儲存配置命令 (手動，包含頻率與佔空比)
        /// </summary>
        [RelayCommand]
        private async Task SaveConfig()
        {
            try
            {
                // 使用 PwmConfigService 更新所有配置
                await _pwmConfigService.UpdateFrequencyAsync(Frequency, this);
                await _pwmConfigService.UpdateDutyAsync(Duty, this);
                await _pwmConfigService.UpdateIsInvertedAsync(IsInverted, this);
                await _pwmConfigService.UpdateFrequencyStepAsync(FrequencyStep, this);
                await _pwmConfigService.UpdatePresetDutiesAsync(PresetItems.Select(x => x.Value).ToList(), this);
                await _pwmConfigService.UpdatePresetFrequenciesAsync(FrequencyPresetItems.Select(x => x.Value).ToList(), this);
                
                _logger.Information("已手動儲存 PWM 配置 (含頻率/佔空比)");
            }
            catch (Exception ex)
            {
                _logger.Error($"儲存配置失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 取得當前選中的 PWM 實例
        /// </summary>
        private IPwm? GetCurrentPwm()
        {
            if (_pwmService?.Pwms == null)
                return null;

            int index = 0;
            foreach (var pwm in _pwmService.Pwms)
            {
                if (index == SelectedPwmIndex)
                    return pwm;
                index++;
            }

            return null;
        }

        #region 屬性

        /// <summary>
        /// PWM 通道列表
        /// </summary>
        public ObservableCollection<string> PwmList { get; }

        /// <summary>
        /// 選中的 PWM 索引
        /// </summary>
        [ObservableProperty]
        private int _selectedPwmIndex;

        partial void OnSelectedPwmIndexChanged(int value)
        {
            _logger.Information($"選中 PWM 通道變更為 {value + 1}");
            _ = ApplyPwmSettingsAsync();
        }

        /// <summary>
        /// Timer Channel 索引 (對應 TIM_CHANNEL_X)
        /// 僅用於 PWM:init 指令
        /// </summary>
        private int _channel;

        public int Channel
        {
            get => _channel;
            set => SetProperty(ref _channel, value);
        }

        /// <summary>
        /// 頻率 (Hz)
        /// </summary>
        [ObservableProperty]
        private double _frequency;

        partial void OnFrequencyChanged(double value)
        {
            _logger.Information($"PWM 頻率變更為 {value:N1} Hz");
            UpdateResolution();
            _ = DebouncedApplyPwmSettingsAsync();

            // 自動保存配置（初始化完成後）
            if (!_isInitializing)
            {
                AutoSaveConfig();
            }
        }

        /// <summary>
        /// 占空比 (%)
        /// </summary>
        [ObservableProperty]
        private double _duty;

        partial void OnDutyChanged(double value)
        {
            _logger.Information($"PWM 占空比變更為 {value:N1}%");
            _ = DebouncedApplyPwmSettingsAsync();

            // 自動保存配置（初始化完成後）
            if (!_isInitializing)
            {
                AutoSaveConfig();
            }
        }

        /// <summary>
        /// 是否反相
        /// </summary>
        [ObservableProperty]
        private bool _isInverted;

        partial void OnIsInvertedChanged(bool value)
        {
            _logger.Information($"PWM 反相設定為 {value}");
            _ = DebouncedApplyPwmSettingsAsync();

            // 自動保存配置（初始化完成後）
            if (!_isInitializing)
            {
                AutoSaveConfig();
            }
        }

        /// <summary>
        /// 預設占空比項目集合
        /// </summary>
        public ObservableCollection<PwmPresetItem> PresetItems { get; }

        /// <summary>
        /// 頻率步進大小 (Hz)
        /// </summary>
        [ObservableProperty]
        private double _frequencyStep;

        partial void OnFrequencyStepChanged(double value)
        {
            _logger.Information($"頻率步進大小變更為 {value:N0} Hz");

            // 自動保存配置（初始化完成後）
            if (!_isInitializing)
            {
                AutoSaveConfig();
            }
        }

        /// <summary>
        /// 預設頻率項目集合
        /// </summary>
        public ObservableCollection<PwmPresetItem> FrequencyPresetItems { get; }

        /// <summary>
        /// PWM 解析度 (%)
        /// </summary>
        [ObservableProperty]
        private double _pwmResolution;

        /// <summary>
        /// PWM 步數
        /// </summary>
        [ObservableProperty]
        private int _pwmSteps;

        /// <summary>
        /// 是否為簡易模式 (隱藏非核心設定)
        /// </summary>
        [ObservableProperty]
        private bool _isSimpleView = true;

        public bool IsEngineeringOrBackdoor => 
            _operationModeService.CurrentMode == OperationMode.EngineeringMode || 
            _operationModeService.CurrentMode == OperationMode.BackDoorMode;

        #endregion

        #region 命令

        /// <summary>
        /// 初始化 PWM
        /// </summary>
        [RelayCommand]
        private async Task InitPwm()
        {
            try
            {
                _logger.Information($"初始化 PWM - 通道 {SelectedPwmIndex + 1}");

                // 安全起見，初始化時強制將佔空比設為 0%
                Duty = 0;

                var pwm = GetCurrentPwm();
                if (pwm != null)
                {
                    // 更新 Channel 設定到 PWM 實例
                    pwm.Channel = Channel;

                    // 調用 PWM InitializeAsync 方法 (發送 PWM:init)
                    await SendTriggerPulseAsync();
                    await pwm.InitializeAsync((decimal)Frequency, (decimal)Duty, IsInverted);
                    _logger.Information($"PWM 初始化成功 - 頻率: {Frequency:N1} Hz, 占空比: {Duty:N1}%, Channel: {Channel}");
                }
                else
                {
                    _logger.Warning("PWM 實例未可用，使用模擬模式");
                    // 模擬模式
                    await Task.Delay(100);
                }

                UpdateResolution();
            }
            catch (Exception ex)
            {
                _logger.Error($"初始化 PWM 失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 微調 PWM 占空比
        /// </summary>
        [RelayCommand]
        private async Task FineTunePwm(string parameter)
        {
            try
            {
                if (double.TryParse(parameter, out double adjustment))
                {
                    double newDuty = Duty + adjustment;

                    // 限制範圍 0-100
                    newDuty = Math.Max(0, Math.Min(100, newDuty));

                    Duty = newDuty;

                    _logger.Information($"微調 PWM: {(adjustment >= 0 ? "+" : "")}{adjustment} → {newDuty:N1}%");
                    
                    // 注意：這裡不再需要手動呼叫 pwm.SetAsync，因為 Duty 屬性變更會觸發 OnDutyChanged 繼而呼叫 ApplyPwmSettingsAsync
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"微調 PWM 失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 設定 PWM 占空比到特定值
        /// </summary>
        [RelayCommand]
        private async Task SetPwm(object parameter)
        {
            try
            {
                double targetDuty = 0;

                // 處理參數（可能是 string 或 double）
                if (parameter is string strValue)
                {
                    if (!double.TryParse(strValue, out targetDuty))
                    {
                        _logger.Warning($"無法解析占空比值: {strValue}");
                        return;
                    }
                }
                else if (parameter is double doubleValue)
                {
                    targetDuty = doubleValue;
                }
                else if (parameter is int intValue)
                {
                    targetDuty = intValue;
                }

                // 限制範圍 0-100
                targetDuty = Math.Max(0, Math.Min(100, targetDuty));

                Duty = targetDuty;

                _logger.Information($"設定 PWM 占空比為 {targetDuty:N1}%");

                // 注意：這裡不再需要手動呼叫 pwm.SetAsync，因為 Duty 屬性變更會觸發 OnDutyChanged 繼而呼叫 ApplyPwmSettingsAsync
            }
            catch (Exception ex)
            {
                _logger.Error($"設定 PWM 失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 設定 PWM 頻率到特定值
        /// </summary>
        [RelayCommand]
        private void SetFrequency(object parameter)
        {
            try
            {
                double targetFrequency = 0;

                // 處理參數（可能是 string 或 double）
                if (parameter is string strValue)
                {
                    if (!double.TryParse(strValue, out targetFrequency))
                    {
                        _logger.Warning($"無法解析頻率值: {strValue}");
                        return;
                    }
                }
                else if (parameter is double doubleValue)
                {
                    targetFrequency = doubleValue;
                }
                else if (parameter is int intValue)
                {
                    targetFrequency = intValue;
                }

                // 限制範圍 0-250000 Hz
                targetFrequency = Math.Max(0, Math.Min(250000, targetFrequency));

                Frequency = targetFrequency;

                _logger.Information($"設定 PWM 頻率為 {targetFrequency:N1} Hz");
            }
            catch (Exception ex)
            {
                _logger.Error($"設定 PWM 頻率失敗: {ex.Message}");
            }
        }

        #endregion

        #region 輔助方法

        /// <summary>
        /// 在 PWM 硬體寫入前發送 TRIGGER 脈衝：PA7 → High → Low
        /// 使用 GpioTestViewModel 的 SetPinValueByTagAsync 確保 GPIO 正確初始化
        /// </summary>
        private async Task SendTriggerPulseAsync()
        {
            if (!_usbDeviceManager.IsConnected) return;
            try
            {
                await _gpioTestViewModel.SetPinValueByTagAsync("TRIGGER", true);
                await _gpioTestViewModel.SetPinValueByTagAsync("TRIGGER", false);
            }
            catch (Exception ex)
            {
                _logger.Warning($"TRIGGER pulse failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 防彈跳包裝：快速連續變更時取消前一次，只執行最後一次
        /// 確保每次 PWM 硬體寫入前都有完整的 TRIGGER 脈衝
        /// </summary>
        private async Task DebouncedApplyPwmSettingsAsync()
        {
            // 取消前一次尚未開始的套用
            _applyDebounceCts?.Cancel();
            var cts = new CancellationTokenSource();
            _applyDebounceCts = cts;

            try
            {
                // 等待 50ms，若期間有新的變更則被取消
                await Task.Delay(50, cts.Token);
                await ApplyPwmSettingsAsync();
            }
            catch (OperationCanceledException)
            {
                // 被後續變更取消，正常行為
            }
        }

        /// <summary>
        /// 將當前 UI 設定套用到硬體
        /// 使用 SemaphoreSlim 序列化，確保 TRIGGER + PWM:set 成對發送不被交錯
        /// </summary>
        private async Task ApplyPwmSettingsAsync()
        {
            // 只有在已連接時才發送指令
            if (!_usbDeviceManager.IsConnected) return;

            if (!await _pwmApplyLock.WaitAsync(3000))
            {
                _logger.Warning("套用 PWM 設定逾時（鎖等待超過 3 秒）");
                return;
            }

            try
            {
                var pwm = GetCurrentPwm();
                if (pwm != null)
                {
                    await SendTriggerPulseAsync();
                    await pwm.SetAsync((decimal)Frequency, (decimal)Duty, IsInverted);
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"套用 PWM 設定失敗: {ex.Message}");
            }
            finally
            {
                _pwmApplyLock.Release();
            }
        }

        private void OnUsbDeviceConnected(object? sender, string deviceName)
        {
            if (deviceName != null && deviceName.Contains("Normal", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Information($"檢測到 Normal 模式 USB 設備連接: {deviceName}，準備自動初始化 PWM0");
                // 異步執行自動初始化，避免阻塞事件處理
                _ = AutoInitializePwm0();
            }
            else
            {
                _logger.Debug($"檢測到 USB 設備連接 ({deviceName})，非 Normal 模式，跳過 PWM 自動初始化");
            }
        }

        /// <summary>
        /// 自動初始化 Timer PWM 0
        /// 參數優先使用 pwmconfig.json 中的設定
        /// 注意：只初始化 MCU Timer PWM，不初始化 Chip PWM
        /// </summary>
        private async Task AutoInitializePwm0()
        {
            try
            {
                // 確保在 UI 線程上更新
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    _logger.Information("開始自動初始化 Timer PWM 0...");

                    // 選擇 PWM0 (索引 0)
                    SelectedPwmIndex = 0;

                    // 執行初始化前先檢查 PWM 類型
                    var pwm = GetCurrentPwm();
                    if (pwm == null)
                    {
                        _logger.Warning("⚠️ PWM 實例未可用，自動初始化失敗");
                        return;
                    }

                    // 檢查是否為 Timer PWM（而非 Chip PWM）
                    if (pwm.Name != null && pwm.Name.Contains("Chip PWM"))
                    {
                        _logger.Warning($"⚠️ 跳過自動初始化：檢測到 Chip PWM ({pwm.Name})，只自動初始化 Timer PWM");
                        return;
                    }

                    // 確認是 Timer PWM 後才繼續初始化
                    _logger.Information($"📍 檢測到 {pwm.Name ?? "未知 PWM"}，開始初始化...");

                    // 從 Config 恢復設定
                    Frequency = _pwmConfig.Frequency;
                    Duty = _pwmConfig.Duty;
                    IsInverted = _pwmConfig.IsInverted;

                    // 等待一小段時間確保屬性更新完成
                    await Task.Delay(100);

                    // 執行初始化
                    await pwm.InitializeAsync((decimal)Frequency, (decimal)Duty, IsInverted);
                    _logger.Information($"✅ {pwm.Name} 自動初始化成功 - 頻率: {Frequency:N1} Hz, 占空比: {Duty:N1}%, 反相: {IsInverted}");

                    UpdateResolution();
                });
            }
            catch (Exception ex)
            {
                _logger.Error($"❌ Timer PWM 0 自動初始化失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 更新解析度和步數
        /// 假設 PWM 基於 72 MHz 系統時鐘，16 位計數器
        /// </summary>
        private void UpdateResolution()
        {
            try
            {
                // 根據 PWM_TECHNICAL_GUIDE.md，系統時鐘為 96 MHz
                const double systemClock = 96_000_000.0;
                const int prescaler = 72; // 預設分頻器

                if (Frequency > 0)
                {
                    // ARR = (SystemClock / (Prescaler * Frequency)) - 1
                    double arr = (systemClock / (prescaler * Frequency)) - 1;

                    // 限制在 16 位範圍內
                    arr = Math.Min(arr, 65535);

                    PwmSteps = (int)arr + 1;

                    // 解析度 = 100% / Steps
                    PwmResolution = 100.0 / PwmSteps;
                }
                else
                {
                    PwmSteps = 0;
                    PwmResolution = 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"更新解析度失敗: {ex.Message}");
                PwmSteps = 0;
                PwmResolution = 0;
            }
        }

        /// <summary>
        /// 釋放資源
        /// </summary>
        public void Dispose()
        {
            // 取消訂閱 USB 事件
            if (_usbDeviceManager != null)
            {
                _usbDeviceManager.DeviceConnected -= OnUsbDeviceConnected;
            }

            if (_operationModeService != null)
            {
                _operationModeService.PropertyChanged -= OnOperationModeChanged;
            }

            _applyDebounceCts?.Cancel();
            _applyDebounceCts?.Dispose();
            _pwmApplyLock.Dispose();
        }

        #endregion
    }
}

