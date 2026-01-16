using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;

using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;

namespace GmtTestTool.ViewModels;

public partial class M8322caViewModel : M8322ViewModelBase, IDisposable
{
    public override string ChipName => "M8322CA";

    private readonly ILogger _logger;
    private readonly IOperationModeService _operationModeService;
    private readonly IMessenger _messenger;
    private readonly GmtTestTool.Services.Infrastructure.ISpeedCurveWebService _speedCurveWebService;
    private bool _isDisposed = false;
    private bool _isInitialLoading = false;
    private string? _lastBoundChip = null;
    private System.Threading.CancellationTokenSource? _bindingCts;

    public bool IsUserMode => _operationModeService.CurrentMode == OperationMode.UserMode;

    [ObservableProperty] private RegisterItemViewModel? _field0006;
    [ObservableProperty] private RegisterItemViewModel? _field0104;
    [ObservableProperty] private RegisterItemViewModel? _field0107;
    [ObservableProperty] private RegisterItemViewModel? _field0200;
    [ObservableProperty] private RegisterItemViewModel? _field0201;
    [ObservableProperty] private RegisterItemViewModel? _field0202;
    [ObservableProperty] private RegisterItemViewModel? _field0203;
    [ObservableProperty] private RegisterItemViewModel? _field0205;
    [ObservableProperty] private RegisterItemViewModel? _field0206;
    [ObservableProperty] private RegisterItemViewModel? _field0207;
    [ObservableProperty] private RegisterItemViewModel? _field0300;
    [ObservableProperty] private RegisterItemViewModel? _field0303;
    [ObservableProperty] private RegisterItemViewModel? _field0400;
    [ObservableProperty] private RegisterItemViewModel? _field0403;
    [ObservableProperty] private RegisterItemViewModel? _field0404;
    [ObservableProperty] private RegisterItemViewModel? _field0405;
    [ObservableProperty] private RegisterItemViewModel? _field0406;
    [ObservableProperty] private RegisterItemViewModel? _field0407;
    [ObservableProperty] private RegisterItemViewModel? _field0500;
    [ObservableProperty] private RegisterItemViewModel? _field0502;
    [ObservableProperty] private RegisterItemViewModel? _field0507;
    [ObservableProperty] private RegisterItemViewModel? _field0600;
    [ObservableProperty] private RegisterItemViewModel? _field0604;
    [ObservableProperty] private RegisterItemViewModel? _field0607;
    [ObservableProperty] private RegisterItemViewModel? _field0700;
    [ObservableProperty] private RegisterItemViewModel? _field0706;
    [ObservableProperty] private RegisterItemViewModel? _field0A07;
    [ObservableProperty] private RegisterItemViewModel? _field0800;
    [ObservableProperty] private RegisterItemViewModel? _field0806;
    [ObservableProperty] private RegisterItemViewModel? _field0900;
    [ObservableProperty] private RegisterItemViewModel? _field0A00;
    [ObservableProperty] private RegisterItemViewModel? _field0B00;
    [ObservableProperty] private RegisterItemViewModel? _field0B01;
    [ObservableProperty] private RegisterItemViewModel? _field0B02;
    [ObservableProperty] private RegisterItemViewModel? _field0C00;
    [ObservableProperty] private RegisterItemViewModel? _field0C04;
    [ObservableProperty] private RegisterItemViewModel? _field0C06;
    [ObservableProperty] private RegisterItemViewModel? _field0C07;
    [ObservableProperty] private RegisterItemViewModel? _field0D03;
    [ObservableProperty] private RegisterItemViewModel? _field0D06;
    [ObservableProperty] private RegisterItemViewModel? _field0D07;
    [ObservableProperty] private RegisterItemViewModel? _field0F02;
    [ObservableProperty] private RegisterItemViewModel? _field0F03;
    [ObservableProperty] private RegisterItemViewModel? _field0F05;
    [ObservableProperty] private RegisterItemViewModel? _field8204;

    /// <summary>
    /// 是否正在執行全域刷新
    /// </summary>
    [ObservableProperty] private bool _isRefreshing = false;

    /// <summary>
    /// 是否已成功綁定欄位
    /// </summary>
    [ObservableProperty]
    private bool _hasFields = false;

    #region Commands

    /// <summary>
    /// 刷新所有相關暫存器的數值
    /// </summary>
    [RelayCommand]
    private async Task RefreshAllAsync()
    {
        if (IsRefreshing || !HasFields || _isDisposed) return;

        IsRefreshing = true;
        _logger.Information("[M8322CA] 開始執行全域刷新...");

        try
        {
            // 收集所有不重複的暫存器 ViewModel
            var registers = this.GetType().GetProperties()
                .Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel))
                .Select(p => p.GetValue(this) as RegisterItemViewModel)
                .Where(item => item != null && item.Parent != null)
                .Select(item => item!.Parent) // 欄位的 Parent 是 Register
                .Distinct()
                .ToList();

            int count = 0;
            foreach (var reg in registers)
            {
                if (_isDisposed) break;
                if (reg != null && reg.ReadRegisterCommand.CanExecute(null))
                {
                    await reg.ReadRegisterCommand.ExecuteAsync(null);
                    count++;
                }
            }

            _logger.Information($"[M8322CA] 全域刷新完成，共讀取 {count} 個暫存器。");
        }
        catch (Exception ex)
        {
            _logger.Error($"[M8322CA] 全域刷新失敗: {ex.Message}");
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    #endregion

    #region UI Synthesis Properties (Bidirectional Bindings)

    /// <summary>
    /// Kp (Synthetic 2-bit value from 0x04[7] and 0x0A[7])
    /// </summary>
    [ObservableProperty] private int? _kp;

    /// <summary>
    /// Rpm1Setting (RPM calculated from RP1)
    /// </summary>
    [ObservableProperty] private string? _rpm1Setting;

    /// <summary>
    /// Rpm2Setting (RPM calculated from RP2)
    /// </summary>
    [ObservableProperty] private string? _rpm2Setting;

    /// <summary>
    /// Calculated Percentage Displays
    /// </summary>
    [ObservableProperty] private string? _xp1Setting;
    [ObservableProperty] private string? _xp2Setting;
    [ObservableProperty] private string? _yp1Setting;
    [ObservableProperty] private string? _yp2Setting;

    /// <summary>
    /// Calculated Start/Stop and Transition Points
    /// </summary>
    [ObservableProperty] private decimal? _runStartPoint;
    [ObservableProperty] private decimal? _runStopPoint;
    [ObservableProperty] private decimal? _close2OpenPoint;
    [ObservableProperty] private decimal? _open2ClosePoint;

    #endregion

    /// <summary>
    /// Event called when the plot needs to be redrawn
    /// </summary>
    public event Action? RequestPlotUpdate;

    private bool _isPlotUpdatePending = false;

    /// <summary>
    /// 節流後的繪圖更新請求 (合併同一個 Dispatcher 週期內的多次請求)
    /// </summary>
    public void ThrottleRequestPlotUpdate()
    {
        if (_isDisposed || _isPlotUpdatePending) return;
        
        _isPlotUpdatePending = true;
        // 提升優先權至 DataBind，確保在資料更新後立即執行繪圖
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isPlotUpdatePending = false;
            if (!_isDisposed) 
            {
                _logger.Debug("[M8322CA] 執行繪圖更新 Invoke");
                RequestPlotUpdate?.Invoke();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private bool _isWebBroadcastPending = false;
    private System.Threading.Timer? _broadcastDebounceTimer;
    private readonly object _broadcastLock = new object();

    /// <summary>
    /// 節流後的 Web 廣播請求 (合併短時間內的多次請求)
    /// 使用 Timer 防抖機制,避免重複廣播
    /// </summary>
    public void ThrottleBroadcastFullStateToWeb()
    {
        if (_isDisposed || _speedCurveWebService == null || !_speedCurveWebService.HasClients) return;

        lock (_broadcastLock)
        {
            // 取消先前的計時器
            _broadcastDebounceTimer?.Dispose();
            
            // 設定新的計時器,200ms 後執行 (合併所有在此期間的請求)
            _broadcastDebounceTimer = new System.Threading.Timer(_ =>
            {
                if (!_isDisposed && _speedCurveWebService.HasClients)
                {
                    Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
                    {
                        if (!_isDisposed)
                        {
                            BroadcastFullStateToWeb();
                        }
                    }), System.Windows.Threading.DispatcherPriority.Background);
                }
                
                lock (_broadcastLock)
                {
                    _broadcastDebounceTimer?.Dispose();
                    _broadcastDebounceTimer = null;
                }
            }, null, 200, System.Threading.Timeout.Infinite);
        }
    }

    /// <summary>
    /// PwmFrequency (Synthetic 2-bit value from 0x04[6] and 0x01[7])
    /// </summary>
    [ObservableProperty] private int? _pwmFrequency;

    /// <summary>
    /// IpdDetectionCurrent (Synthetic 2-bit value from 0x0D[3] and 0x0C[0])
    /// </summary>
    [ObservableProperty] private int? _ipdDetectionCurrent;

    /// <summary>
    /// FloatingPhase (Synthetic 2-bit value from 0x02[5] and 0x0B[1])
    /// </summary>
    [ObservableProperty] private int? _floatingPhase;

    /// <summary>
    /// AccelerationStability (Synthetic 2-bit logic from 0x0F[3] and 0x05[7])
    /// </summary>
    [ObservableProperty] private int? _accelerationStability;

    /// <summary>
    /// IpdClLevelValue (Synthetic 2-bit value from 0x0F[2] and 0x0D[3])
    /// </summary>
    [ObservableProperty] private int? _ipdClLevelValue;

    /// <summary>
    /// StartupMode (Synthetic control for 0x0C[6] and 0x0D[7])
    /// 0: Normal, 1: OneCycle, 2: FullDuty
    /// </summary>
    [ObservableProperty] private int? _startupMode;

    /// <summary>
    /// Target RPM Speed List calculated from Align Cycle
    /// </summary>
    [ObservableProperty] private List<object?>? _targetRpmSpeedList;

    [ObservableProperty] private List<ComboBoxDataModel>? _rpmSettingOpenLoop;
    [ObservableProperty] private List<ComboBoxDataModel>? _rpmSettingCloseLoop;
    [ObservableProperty] private int? _rpmSettingOpenLoopSelectedIndex;

    [ObservableProperty] private bool _isEditMode;

    /// <summary>
    /// 控制 Speed Curve 圖表的游標顯示
    /// </summary>
    [ObservableProperty] private bool _isShowCursor = false;

    /// <summary>
    /// 顯示游標當前的座標數值
    /// </summary>
    [ObservableProperty] private string _cursorStatusText = "";

            public override async Task OnPostLoadActionAsync()
            {
                _logger.Information("[M8322CA] Snapshot loaded, performing post-load actions...");
                
                // 執行全域動態綁定初始化 (包含合成屬性、列表與繪圖更新)
                await InitializeDynamicBindingsAsync();
                
                _logger.Information("[M8322CA] Post-load actions completed.");
            }
                
                        public override IDictionary<string, object?> GetExtendedAttributes()
                        {
                            var attributes = base.GetExtendedAttributes();
                            // You can add more M8322CA specific attributes here if needed
                            return attributes;
                        }
                
                        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
                        {
                            base.ApplyExtendedAttributes(attributes);
                            // You can handle more M8322CA specific attributes here if needed
                        }            
                    #region Guard Flags
                    private bool _isUpdatingKp = false;
                    private bool _isUpdatingPwmFreq = false;
                    private bool _isUpdatingIpdCurrent = false;
                    private bool _isUpdatingIpdClLevel = false;
                    private bool _isUpdatingFloatingPhase = false;
                    private bool _isUpdatingAccelStability = false;
                    private bool _isUpdatingStartupMode = false;
                    private bool _isUpdatingAlignSpeed = false;
                    private bool _isUpdatingOutputDuty = false;
                    private bool _isUpdatingIpdSpeed = false;
                    private bool _isUpdatingSpeedCurveLists = false;
                    private bool _isUpdatingFgRatio = false;
                    #endregion
    // 用於追蹤已訂閱的 FieldModel，以便解綁
    private readonly List<FieldModel> _monitoredFieldModels = new();

    public M8322caViewModel(ILogger logger, 
                           IRegisterViewViewModel registerViewViewModel,
                           IMessenger messenger,
                           IOperationModeService operationModeService,
                           GmtTestTool.Services.Infrastructure.ISpeedCurveWebService speedCurveWebService)
    {
        _logger = logger;
        RegisterView = registerViewViewModel;
        _messenger = messenger;
        _operationModeService = operationModeService;
        _speedCurveWebService = speedCurveWebService;

        _operationModeService.PropertyChanged += OnOperationModeServicePropertyChanged;

        // 訂閱 HTML → WPF 同步事件
        _speedCurveWebService.OnFieldUpdateReceived += OnWebFieldUpdateReceived;
        _speedCurveWebService.OnFullStateRequested += BroadcastFullStateToWeb;

        // 初始化暫存器檢視引擎，載入 M8322CA 定義 (MXXXX 系列)
        _ = RegisterView.SelectChipByNameAsync("M8322CA", "MXXXX");

        // 監聽晶片載入訊息
        _messenger.Register<ChipLoadedMessage>(this, (r, m) =>
        {
            if (_lastBoundChip == m.Value) return; // 如果已經綁定過同型號，則忽略
            _logger.Debug($"[M8322CA] 收到訊息: {m.Value}，執行同步綁定");
            
            Application.Current?.Dispatcher?.BeginInvoke(new Action(() => 
            {
                if (!_isDisposed) UpdateBinding(m.Value);
            }));
        });

        // 監聽 UI 拖曳狀態變更
        _messenger.Register<EditModeChangedMessage>(this, (r, m) =>
        {
            IsEditMode = m.Value;
        });

        // 監聯連動開關變更
        if (RegisterView != null)
        {
            RegisterView.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(IRegisterViewViewModel.IsLinkageEnabled))
                {
                    if (RegisterView?.IsLinkageEnabled == true)
                    {
                        _logger.Information("[M8322CA] 欄位連動已重新開啟，執行同步刷新...");
                        Application.Current?.Dispatcher?.BeginInvoke(new Action(async () =>
                        {
                            if (_isDisposed) return;
                            
                            await InitializeDynamicBindingsAsync();
                            
                            // 關鍵：將連動後的最終 UI 數值設為新基準，消除非硬體錯誤導致的紅字
                            RegisterView?.SyncAllReferences();
                        }));
                    }
                    else
                    {
                        _logger.Information("[M8322CA] 欄位連動已暫時禁用");
                    }
                }
            };
        }

        // Check if chip is already loaded
        var currentSelectedChip = RegisterView?.SelectedChip;
        if (currentSelectedChip != null)
        {
            // 提高優先權，確保視窗開啟時欄位立即載入
            Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
            {
                if (!_isDisposed) 
                    UpdateBinding(currentSelectedChip.Name);
            }), System.Windows.Threading.DispatcherPriority.DataBind);
        }
    }

    /// <summary>
    /// 根據 Web 欄位 ID 取得對應的 RegisterItemViewModel
    /// </summary>
    private RegisterItemViewModel? GetFieldByWebId(string fieldId)
    {
        return fieldId switch
        {
            "Field0800" => Field0800,
            "Field0A00" => Field0A00,
            "Field0700" => Field0700,
            "Field0900" => Field0900,
            "Field0604" => Field0604,
            "Field0806" => Field0806,
            "Field0502" => Field0502,
            "Field0600" => Field0600,
            "Field0500" => Field0500,
            "Field0400" => Field0400,
            "RpmSettingOpenLoopSelectedIndex" => null, // Special case
            "IsShowCursor" => null, // Special case
            _ => null
        };
    }

    // 防抖字典: 記錄每個欄位的最後更新時間與值
    private readonly Dictionary<string, (DateTime timestamp, object? value)> _fieldUpdateDebounce = new();
    private readonly object _fieldUpdateLock = new object();
    private const int FIELD_UPDATE_DEBOUNCE_MS = 100; // 100ms 防抖時間

    /// <summary>
    /// 處理從 HTML 頁面傳來的欄位更新 (擴充版 + 防抖)
    /// </summary>
    private void OnWebFieldUpdateReceived(string fieldId, object? value)
    {
        if (_isDisposed) return;
        
        // 防抖檢查: 如果 100ms 內收到相同欄位的相同值,則忽略
        lock (_fieldUpdateLock)
        {
            var now = DateTime.UtcNow;
            if (_fieldUpdateDebounce.TryGetValue(fieldId, out var lastUpdate))
            {
                var elapsed = (now - lastUpdate.timestamp).TotalMilliseconds;
                if (elapsed < FIELD_UPDATE_DEBOUNCE_MS && 
                    Equals(lastUpdate.value, value))
                {
                    // 重複更新,忽略
                    return;
                }
            }
            
            // 記錄本次更新
            _fieldUpdateDebounce[fieldId] = (now, value);
        }
        
        // 非同步處理更新 (避免阻塞 SignalR 線程)
        _ = Task.Run(async () =>
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    _logger.Information($"[M8322CA] 收到 Web 欄位更新: {fieldId} = {value}");
                    
                    // 處理特殊屬性
                    if (fieldId == "IsShowCursor")
                    {
                        if (bool.TryParse(value?.ToString(), out bool boolValue))
                        {
                            IsShowCursor = boolValue;
                        }
                        return;
                    }
                    
                    if (fieldId == "RpmSettingOpenLoopSelectedIndex")
                    {
                        if (uint.TryParse(value?.ToString(), out uint idx))
                        {
                            RpmSettingOpenLoopSelectedIndex = (int)idx;
                        }
                        return;
                    }

                    // 處理標準欄位
                    var field = GetFieldByWebId(fieldId);
                    if (field?.Field != null && value != null)
                    {
                        if (uint.TryParse(value.ToString(), out uint numericValue))
                        {
                            field.Field.NumericValue = numericValue;
                            _logger.Debug($"[M8322CA] 已更新欄位 {fieldId} = {numericValue}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error($"[M8322CA] 處理 Web 欄位更新失敗: {ex.Message}");
                }
            }, System.Windows.Threading.DispatcherPriority.Normal);
        });
    }

    /// <summary>
    /// 廣播欄位變更到 HTML 頁面 (WPF → Web)
    /// </summary>
    private void BroadcastFieldToWeb(string fieldId, object? value)
    {
        if (_isDisposed || _speedCurveWebService == null) return;
        
        try
        {
            _speedCurveWebService.BroadcastFieldUpdate(fieldId, value);
        }
        catch (Exception ex)
        {
            _logger.Error($"[M8322CA] 廣播欄位到 Web 失敗: {ex.Message}");
        }
    }

    private Dictionary<string, object?>? _lastBroadcastState;
    private DateTime _lastBroadcastTime = DateTime.MinValue;
    private const int BROADCAST_CACHE_MS = 100; // 100ms 內不重複廣播相同內容

    /// <summary>
    /// 廣播當前所有欄位狀態到 HTML 頁面 (優化版 + 快取)
    /// </summary>
    private bool AreDictionariesEqual(Dictionary<string, object?>? d1, Dictionary<string, object?>? d2)
    {
        if (d1 == null || d2 == null) return d1 == d2;
        if (d1.Count != d2.Count) return false;
        foreach (var key in d1.Keys)
        {
            if (!d2.ContainsKey(key)) return false;
            if (!Equals(d1[key], d2[key])) return false;
        }
        return true;
    }

    private object? GetChartPoints()
    {
        try
        {
            uint mode = Field0500?.Field?.NumericValue ?? 0;
            double xp1 = (Field0502?.Field?.NumericValue ?? 0) * 1.564;
            double xp2 = (Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;
            double yp1 = (Field0700?.Field?.NumericValue ?? 0) * 0.782;
            double yp2 = (Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734;
            double rp1 = (Field0900?.Field?.NumericValue ?? 0) * 0.782;
            double rp2 = (Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

            bool isMinMode = Field0604?.Field?.NumericValue == 1;
            double xp1ModeVal = (Field0806?.Field?.NumericValue ?? 0) * 3.125;

            var points = new List<object>();

            // 基礎座標計算 (與 WPF 各 Control 同步)
            if (mode == 2) // OOO
            {
                double oooXp2 = 75.0 - (15.0 - (Field0600?.Field?.NumericValue ?? 0)) * 3.128;
                double oooXp3 = 100.0 - (63.0 - (Field0900?.Field?.NumericValue ?? 0)) * 0.782;
                double oooYp2 = 75.0 - (63.0 - (Field0800?.Field?.NumericValue ?? 0)) * 0.782;
                double oooYp3 = (Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

                if (isMinMode) { points.Add(new { x = 0, y = yp1 }); points.Add(new { x = xp1, y = yp1 }); }
                else { points.Add(new { x = 0, y = 0 }); if (xp1ModeVal > 0) { points.Add(new { x = xp1ModeVal, y = 0 }); points.Add(new { x = xp1ModeVal, y = yp1 }); } points.Add(new { x = xp1, y = yp1 }); }
                points.Add(new { x = oooXp2, y = oooYp2 });
                points.Add(new { x = oooXp3, y = oooYp3 });
            }
            else // COO, CCO, COP
            {
                if (isMinMode) { points.Add(new { x = 0, y = rp1 }); points.Add(new { x = xp1, y = rp1 }); }
                else { points.Add(new { x = 0, y = 0 }); if (xp1ModeVal > 0) { points.Add(new { x = xp1ModeVal, y = 0 }); points.Add(new { x = xp1ModeVal, y = rp1 }); } points.Add(new { x = xp1, y = rp1 }); }

                if (mode == 1) { points.Add(new { x = xp2, y = rp2 }); points.Add(new { x = xp2, y = yp2 }); }
                else { points.Add(new { x = xp1, y = yp1 }); points.Add(new { x = xp2, y = yp2 }); }
            }

            points.Add(new { x = 100, y = 100 });
            return points;
        }
        catch { return null; }
    }

    public void BroadcastFullStateToWeb()
    {
        if (_isDisposed || _speedCurveWebService == null || !_speedCurveWebService.HasClients) return;

        try
        {
            var now = DateTime.UtcNow;

            var closeLoopList = RpmSettingCloseLoop?.Select(x => new { index = x.Index, value = x.Value }).ToList();
            // Speed Curve field lists
            var field0806List = Field0806?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0800List = Field0800?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0A00List = Field0A00?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0900List = Field0900?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0700List = Field0700?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0502List = Field0502?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0600List = Field0600?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();

            // Output Driver field lists
            var field0205List = Field0205?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0D06List = Field0D06?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0405List = Field0405?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0403List = Field0403?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0207List = Field0207?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            var field0201List = Field0201?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList();
            
            // FloatingPhase composite options (7.5°, 10°, 15°, 22.5°)
            var floatingPhaseList = new List<object> 
            { 
                new { index = 0, value = "7.5°" },
                new { index = 1, value = "10°" },
                new { index = 2, value = "15°" },
                new { index = 3, value = "22.5°" }
            };

            var state = new Dictionary<string, object?>
            {
                ["Field0800"] = Field0800?.Field?.NumericValue,
                ["Field0A00"] = Field0A00?.Field?.NumericValue,
                ["Field0700"] = Field0700?.Field?.NumericValue,
                ["Field0900"] = Field0900?.Field?.NumericValue,
                ["Field0604"] = Field0604?.Field?.NumericValue,
                ["Field0806"] = Field0806?.Field?.NumericValue,
                ["Field0502"] = Field0502?.Field?.NumericValue,
                ["Field0600"] = Field0600?.Field?.NumericValue,
                ["Field0500"] = Field0500?.Field?.NumericValue,
                ["Field0400"] = Field0400?.Field?.NumericValue,

                // Output Driver field values
                ["Field0205"] = Field0205?.Field?.NumericValue,  // Floating option [1]
                ["Field0D06"] = Field0D06?.Field?.NumericValue,  // 驅動模式
                ["Field0405"] = Field0405?.Field?.NumericValue,  // 轉向設置
                ["Field0403"] = Field0403?.Field?.NumericValue,  // 續流模式
                ["Field0207"] = Field0207?.Field?.NumericValue,  // Option Off
                ["Field0201"] = Field0201?.Field?.NumericValue,  // 運轉開窗模式

                ["Rpm1Setting"] = Rpm1Setting,
                ["Rpm2Setting"] = Rpm2Setting,
                ["Xp1Setting"] = Xp1Setting,
                ["Xp2Setting"] = Xp2Setting,
                ["Yp1Setting"] = Yp1Setting,
                ["Yp2Setting"] = Yp2Setting,
                ["IsShowCursor"] = IsShowCursor,
                ["RpmSettingOpenLoopSelectedIndex"] = RpmSettingOpenLoopSelectedIndex,
                ["RpmSettingCloseLoopSelectedIndex"] = Field0B02?.Field?.NumericValue,

                // 計算狀態欄位
                ["RunStartPoint"] = RunStartPoint,
                ["RunStopPoint"] = RunStopPoint,
                ["Close2OpenPoint"] = Close2OpenPoint,
                ["Open2ClosePoint"] = Open2ClosePoint,
                ["FloatingPhase"] = FloatingPhase,
                ["PwmFrequency"] = PwmFrequency,

                ["RpmSettingCloseLoopList"] = closeLoopList,
                ["RpmSettingOpenLoopList"] = RpmSettingOpenLoop?.Select(x => new { index = x.Index, value = x.Value }).ToList(),
                ["Field0806List"] = field0806List,
                ["Field0800List"] = field0800List,
                ["Field0A00List"] = field0A00List,
                ["Field0900List"] = field0900List,
                ["Field0700List"] = field0700List,
                ["Field0502List"] = field0502List,
                ["Field0600List"] = field0600List,
                ["Field0500List"] = Field0500?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList(),
                ["Field0400List"] = Field0400?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList(),

                // Output Driver field lists
                ["Field0205List"] = field0205List,
                ["Field0D06List"] = field0D06List,
                ["Field0405List"] = field0405List,
                ["Field0403List"] = field0403List,
                ["Field0207List"] = field0207List,
                ["Field0201List"] = field0201List,
                ["FloatingPhaseList"] = floatingPhaseList,

                ["ChartPoints"] = GetChartPoints()
            };

            if ((now - _lastBroadcastTime).TotalMilliseconds < BROADCAST_CACHE_MS && AreDictionariesEqual(_lastBroadcastState, state))
            {
                return;
            }

            _lastBroadcastState = state;
            _lastBroadcastTime = now;

            _speedCurveWebService.BroadcastFullState(state);
            _logger.Debug($"[M8322CA] Broadcast full state to Web ({state.Count} items)");
        }
        catch (Exception ex) { _logger.Error($"[M8322CA] Broadcast error: {ex.Message}"); }
    }

    private void OnOperationModeServicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
        {
            OnPropertyChanged(nameof(IsUserMode));
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _logger.Information("[M8322CA] 正在釋放 ViewModel 資源...");

        // 1. 取消背景任務
        _bindingCts?.Cancel();
        _bindingCts?.Dispose();
        _bindingCts = null;

        // 2. 清理防抖計時器
        lock (_broadcastLock)
        {
            _broadcastDebounceTimer?.Dispose();
            _broadcastDebounceTimer = null;
        }

        // 3. 取消 Messenger 註冊
        _messenger.UnregisterAll(this);

        // 4. 取消 Service 事件訂閱 (重要：防止強引用導致的記憶體洩漏)
        _operationModeService.PropertyChanged -= OnOperationModeServicePropertyChanged;
        _speedCurveWebService.OnFieldUpdateReceived -= OnWebFieldUpdateReceived;
        _speedCurveWebService.OnFullStateRequested -= BroadcastFullStateToWeb;

        // 5. 解綁所有欄位日誌
        DetachAllLoggers();

        // 6. 清空 Action 引用
        RequestPlotUpdate = null;

        _logger.Information("[M8322CA] ViewModel 資源釋放完成。");
        GC.SuppressFinalize(this);
    }


    public async void UpdateBinding(string? chipName = null)
    {
        if (RegisterView == null) return;

        // 0. 取消先前的任務並建立新的
        _bindingCts?.Cancel();
        _bindingCts?.Dispose();
        _bindingCts = new System.Threading.CancellationTokenSource();
        var token = _bindingCts.Token;

        _isInitialLoading = true; // 啟動保護傘
        try 
        {
            // 1. 清除舊的監聽器
            DetachAllLoggers();

            string selectedChip = chipName ?? RegisterView.SelectedChip?.Name ?? string.Empty;
            _lastBoundChip = selectedChip; // 記錄最後綁定的晶片名稱
            
            // 重試機制：最多嘗試 3 次，每次間隔 200ms
            int retryCount = 0;
            int found = 0;
            
            while (retryCount < 3)
            {
                if (token.IsCancellationRequested || _isDisposed) return;

                var tree = RegisterView.RegisterTree;

                // 2. 晶片型號檢查 (放寬匹配邏輯)
                bool isM8322ca = !string.IsNullOrEmpty(selectedChip) && 
                                 (selectedChip.Contains("m8322", StringComparison.OrdinalIgnoreCase));

                _logger.Information($"[M8322CA] 嘗試綁定 (第 {retryCount + 1} 次): Chip={selectedChip}, 節點數={tree?.Count ?? 0}");

                if (!isM8322ca || tree == null || !tree.Any())
                {
                    if (retryCount < 2) 
                    {
                        retryCount++;
                        await Task.Delay(200, token);
                        continue;
                    }
                    _logger.Warning($"[M8322CA] 綁定終止: Match={isM8322ca}, TreeEmpty={tree?.Count == 0}");
                    ClearAllFields();
                    HasFields = false;
                    return;
                }

                // 3. 執行綁定
                try {
                    DoBinding(tree);
                    found = CountActiveFields();
                    if (found > 0) break; // 成功找到欄位，跳出循環
                } catch (Exception ex) {
                    _logger.Error($"[M8322CA] 綁定異常: {ex.Message}");
                }

                retryCount++;
                if (retryCount < 3) await Task.Delay(200, token);
            }

            if (token.IsCancellationRequested || _isDisposed) return;

            HasFields = found > 0;
            _logger.Information($"[M8322CA] 最終綁定結果: 找到 {found} 個欄位");

            if (found > 0)
            {
                AttachAllLoggers();
                await InitializeDynamicBindingsAsync();
                
                // 4. 關鍵：解除載入狀態並執行一次最終更新
                _isInitialLoading = false; 
                _logger.Information("[M8322CA] 初始化完成，執行一次性繪圖刷新");
                UpdateSpeedCurvePoints(); // 執行最終的繪圖計算
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.Error($"[M8322CA] UpdateBinding 錯誤: {ex.Message}");
        }
        finally
        {
            _isInitialLoading = false;
        }
    }

    private void DoBinding(ObservableCollection<RegisterItemViewModel> tree)
    {
        Field0006 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 6);
        Field0104 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 4);

        Field0107 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 7);
        Field0200 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 0);
        Field0201 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 1);
        Field0202 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 2);
        Field0203 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 3);
        Field0205 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 5);
        Field0206 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 6);
        Field0207 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 7);
        Field0300 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x03, 0);
        Field0303 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x03, 3);
        Field0400 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 0);
        Field0403 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 3);
        Field0404 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 4);
        Field0405 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 5);
        Field0406 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 6);
        Field0407 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 7);
        Field0500 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 0);
        Field0502 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 2);
        Field0507 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 7);
        Field0600 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 0);
        Field0604 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 4);
        Field0607 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 7);
        Field0700 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 0);
        Field0706 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 6);
        Field0800 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 0);
        Field0806 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 6);
        Field0900 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x09, 0);
        Field0A00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 0);
        Field0A07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 7);
        Field0B00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 0);
        Field0B01 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 1);
        Field0B02 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 2);
        Field0C00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0C, 0);
        Field0C04 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0C, 4);
        Field0C07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0C, 7);
        Field0D03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0D, 3);
        Field0D06 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0D, 6);
        Field0D07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0D, 7);
        Field0F02 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 2);
        Field0F03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 3);
        Field0F05 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 5);
        Field8204 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x82, 4);

        // Set up watchers for Output Driver fields to broadcast changes to HTML
        SetupOutputDriverFieldWatchers();
    }

    private void SetupOutputDriverFieldWatchers()
    {
        // List of Output Driver fields that need to sync to HTML
        var outputDriverFields = new[] 
        { 
            Field0205, Field0D06, Field0405, Field0403, Field0207, Field0201 
        };

        foreach (var field in outputDriverFields)
        {
            if (field?.Field != null)
            {
                // Subscribe to Field.NumericValue changes
                field.Field.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(FieldModel.NumericValue))
                    {
                        ThrottleBroadcastFullStateToWeb();
                    }
                };
            }
        }

        _logger.Debug("[M8322CA] Output Driver field watchers initialized for Web sync");
    }

    private async Task InitializeDynamicBindingsAsync()
    {
        _logger.Debug("[M8322CA] 非同步初始化動態合成屬性與列表...");

        await Task.Yield(); // 讓出 CPU，優先讓 UI 渲染樹狀結構

        // 手動設置 Align cycle 列表
        if (Field0F05?.Field != null)
        {
            Field0F05.Field.ItemList = new List<object?> { 8, 12, 16, 20, 24, 28, 32, 4 };
            Field0F05.Field.Refresh();
        }

        // Kp (Bit1=0x04[7], Bit0=0x0A[7])
        _isUpdatingKp = true;
        try
        {
            bool bit1 = Field0407?.Field?.NumericValue == 1;
            bool bit0 = Field0A07?.Field?.NumericValue == 1;
            Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingKp = false; }

        // PwmFrequency (Bit1=0x04[6], Bit0=0x01[7])
        _isUpdatingPwmFreq = true;
        try
        {
            bool bit1 = Field0406?.Field?.NumericValue == 1;
            bool bit0 = Field0107?.Field?.NumericValue == 1;
            PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingPwmFreq = false; }

        // IpdDetectionCurrent (Bit1=0x0D[3], Bit0=0x0C[0])
        _isUpdatingIpdCurrent = true;
        try
        {
            bool bit1 = Field0D03?.Field?.NumericValue == 1;
            bool bit0 = Field0C00?.Field?.NumericValue == 1;
            IpdDetectionCurrent = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingIpdCurrent = false; }

        // FloatingPhase (Bit1=0x02[5], Bit0=0x0B[1])
        _isUpdatingFloatingPhase = true;
        try
        {
            bool bit1 = Field0205?.Field?.NumericValue == 1;
            bool bit0 = Field0B01?.Field?.NumericValue == 1;
            FloatingPhase = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingFloatingPhase = false; }

        // AccelerationStability (Bit1=0x0F[3], Bit0=0x05[7])
        _isUpdatingAccelStability = true;
        try
        {
            bool bit1 = Field0F03?.Field?.NumericValue == 1;
            bool bit0 = Field0507?.Field?.NumericValue == 1;
            AccelerationStability = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingAccelStability = false; }

        // IpdClLevelValue (Bit1=0x0F[2], Bit0=0x0D[3])
        _isUpdatingIpdClLevel = true;
        try
        {
            bool bit1 = Field0F02?.Field?.NumericValue == 1;
            bool bit0 = Field0D03?.Field?.NumericValue == 1;
            IpdClLevelValue = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingIpdClLevel = false; }

        // StartupMode (0x0C[6] and 0x0D[7])
        _isUpdatingStartupMode = true;
        try
        {
            bool oneCycle = Field0C06?.Field?.NumericValue == 1;
            bool fullDuty = Field0D07?.Field?.NumericValue == 1;
            if (oneCycle) StartupMode = 1;
            else if (fullDuty) StartupMode = 2;
            else StartupMode = 0;
        }
        finally { _isUpdatingStartupMode = false; }

        // 手動設置 Align cycle 列表
        UpdateAlignSpeedList();
        UpdateOutputDutyChangeTimeList();
        UpdateIpdSpeedList();
        UpdateRpmSettings();
        UpdateSpeedCurveLists();
        
        // 延遲更新繪圖，確保 UI 先響應其他配置
        await Task.Delay(100); 
        UpdateSpeedCurvePoints();
        UpdateFgRatioList();
    }

    #region Dynamic List Updates

    private void UpdateAlignSpeedList()
    {
        if (_isUpdatingAlignSpeed || Field0F05?.Field == null || Field0303?.Field == null) return;
        _isUpdatingAlignSpeed = true;
        try
        {
            // Flow: AlignCycleVar.Value => cycle (Selected Item) => TargetRpmSpeedList => AlignSpeed.ItemList
            var alignCycleVar = Field0F05.Field;
            var itemList = alignCycleVar.ItemList;
            uint cycle = (itemList != null && (int)alignCycleVar.NumericValue < itemList.Count) 
                ? Convert.ToUInt32(itemList[(int)alignCycleVar.NumericValue]) 
                : 0;

            TargetRpmSpeedList = new List<object?> {
                cycle * 6 * 4,  cycle * 6 * 8,  cycle * 6 * 12, cycle * 6 * 16,
                cycle * 6 * 20, cycle * 6 * 24, cycle * 6 * 28, cycle * 6 * 32,
            };

            // Update AlignSpeed ItemList
            if (Field0303.Field != null)
            {
                Field0303.Field.ItemList = TargetRpmSpeedList;
                Field0303.Field.Refresh();
            }
            
            _logger.Debug($"[M8322CA] AlignSpeed List updated: cycle={cycle}, first={TargetRpmSpeedList[0]}");
        }
        catch (Exception ex) { _logger.Error($"UpdateAlignSpeedList Error: {ex.Message}"); }
        finally 
        { 
            _isUpdatingAlignSpeed = false;
            ThrottleBroadcastFullStateToWeb(); // Sync list changes to HTML
        }
    }

    private void UpdateOutputDutyChangeTimeList()
    {
        if (_isUpdatingOutputDuty || Field0206?.Field == null || Field0300?.Field == null) return;
        _isUpdatingOutputDuty = true;
        try
        {
            // OptionSsDouble = Field0206 [0x02, bit 6]
            bool isDouble = Field0206.Field.NumericValue == 1;

            // 更新 SS Time = Field0300 [0x03, bit 0-2]
            List<object?> newList;
            if (isDouble)
                newList = new List<object?> { 1, 2, 4, 6, 8, 12, 16, 20 };
            else
                newList = new List<object?> { 0.5, 1, 2, 3, 4, 6, 8, 10 };

            Field0300.Field.ItemList = newList;
            Field0300.Field.Refresh();
            _logger.Debug($"[M8322CA] SS Time List updated (isDouble={isDouble})");
        }
        catch (Exception ex) { _logger.Error($"UpdateOutputDutyChangeTimeList Error: {ex.Message}"); }
        finally 
        { 
            _isUpdatingOutputDuty = false;
            ThrottleBroadcastFullStateToWeb(); // Sync list changes to HTML
        }
    }

    private void UpdateIpdSpeedList()
    {
        if (_isUpdatingIpdSpeed || Field0303?.Field == null || Field0C04?.Field == null) return;
        _isUpdatingIpdSpeed = true;
        try
        {
            // 當前 AlignSpeed 選中的值 (RPM)
            if (Field0303.Field.ItemList == null) return;
            int index = (int)Field0303.Field.NumericValue;
            if (index >= Field0303.Field.ItemList.Count) return;

            decimal baseValue = Convert.ToDecimal(Field0303.Field.ItemList[index]);
            
            // 計算新列表: base / [4, 8, 16, 32]
            var newList = new List<object?> {
                Math.Round(baseValue / 4, 1),
                Math.Round(baseValue / 8, 1),
                Math.Round(baseValue / 16, 1),
                Math.Round(baseValue / 32, 1)
            };

            Field0C04.Field.ItemList = newList;
            Field0C04.Field.Refresh();
            _logger.Debug($"[M8322CA] IpdSpeed List updated (base={baseValue})");
        }
        catch (Exception ex) { _logger.Error($"UpdateIpdSpeedList Error: {ex.Message}"); }
        finally 
        { 
            _isUpdatingIpdSpeed = false;
            ThrottleBroadcastFullStateToWeb(); // Sync list changes to HTML
        }
    }

    private bool _isRpmUpdatePending = false;

    /// <summary>
    /// 節流後的 RPM 數據更新
    /// </summary>
    private void ThrottleUpdateRpmSettings()
    {
        if (_isDisposed || _isRpmUpdatePending) return;

        _isRpmUpdatePending = true;
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isRpmUpdatePending = false;
            if (!_isDisposed)
            {
                UpdateRpmSettings();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private void UpdateRpmSettings()
    {
        if (_isInitialLoading || _isDisposed) return;
        // 根據公式計算 RPM 顯示文字
        try
        {
            uint rp1 = Field0900?.Field?.NumericValue ?? 0;
            uint rp2 = Field0A00?.Field?.NumericValue ?? 0;
            
            // Get Close Loop RPM Value
            decimal closeLoopRpm = 0;
            if (RpmSettingCloseLoop != null && Field0B02?.Field?.NumericValue < RpmSettingCloseLoop.Count)
            {
                var item = RpmSettingCloseLoop[(int)(Field0B02.Field.NumericValue)]; // Use FG Ratio index
                if (item != null && item.Value != null)
                {
                    closeLoopRpm = Convert.ToDecimal(item.Value);
                }
            }

            // Calculation: Duty% * CloseLoopRPM / 100
            // RP1 Duty = rp1 * 0.782
            decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
            Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);
            
            // RP2 Duty = rp2 * 0.782 + 50.734
            decimal val2 = ((rp2 * 0.782m + 50.734m) * closeLoopRpm / 100m);
            Rpm2Setting = Math.Round(val2, 1).ToString("F1", CultureInfo.InvariantCulture);

            _logger.Debug($"[M8322CA] RPM Settings Calculated (Throttled): RP1={Rpm1Setting}, RP2={Rpm2Setting}");
        }
        catch { }
    }

    private bool _isSpeedCurveUpdatePending = false;

    /// <summary>
    /// 節流後的 Speed Curve 數據更新 (合併多次欄位變更導致的重複計算)
    /// </summary>
    private void ThrottleUpdateSpeedCurvePoints()
    {
        if (_isDisposed || _isSpeedCurveUpdatePending) return;

        _isSpeedCurveUpdatePending = true;
        // 使用較高的優先權 (DataBind) 確保計算在視窗顯示前完成，但延遲一個週期以合併變更
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isSpeedCurveUpdatePending = false;
            if (!_isDisposed)
            {
                UpdateSpeedCurvePoints();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private void UpdateSpeedCurvePoints()
    {
        if (_isInitialLoading || _isDisposed) return;
        
        try
        {
            uint xp1 = Field0502?.Field?.NumericValue ?? 0;
            uint xp2 = Field0600?.Field?.NumericValue ?? 0;
            uint yp1 = Field0700?.Field?.NumericValue ?? 0;
            uint yp2 = Field0800?.Field?.NumericValue ?? 0;

            Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F1}%");
            Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F1}%");
            Yp1Setting = FormattableString.Invariant($"{yp1 * 0.782:F1}%");
            Yp2Setting = FormattableString.Invariant($"{yp2 * 0.782 + 50.734:F1}%");

            // Update Start/Stop info
            UpdateSpeedCurveStartStopInfo();

            _logger.Debug($"[M8322CA] Speed Curve Points updated (Throttled): XP1={Xp1Setting}, XP2={Xp2Setting}, YP1={Yp1Setting}, YP2={Yp2Setting}");

            // Trigger Plot Update
            ThrottleRequestPlotUpdate();

            // 同步到 Web 頁面 (WPF → HTML)
            ThrottleBroadcastFullStateToWeb();
        }
        catch { }
    }

    private void UpdateSpeedCurveStartStopInfo()
    {
        try
        {
            // Parse base values
            double xp1 = 0, xp1Mode = 0, xp2 = 0;
            if (!string.IsNullOrEmpty(Xp1Setting) && double.TryParse(Xp1Setting.Replace("%", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double dx1)) xp1 = dx1;
            if (!string.IsNullOrEmpty(Xp2Setting) && double.TryParse(Xp2Setting.Replace("%", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double dx2)) xp2 = dx2;

            // Dynamic XP1 Mode Calculation
            if (Field0806?.Field?.ItemList != null && 
                Field0806.Field.NumericValue < Field0806.Field.ItemList.Count)
            {
                string? valStr = Field0806.Field.ItemList[(int)Field0806.Field.NumericValue]?.ToString();
                if (!double.TryParse(valStr, NumberStyles.Any, CultureInfo.InvariantCulture, out xp1Mode))
                {
                    xp1Mode = (Field0806.Field.NumericValue) * 3.125;
                }
            }
            else
            {
                xp1Mode = (Field0806?.Field?.NumericValue ?? 0) * 3.125; 
            }

            bool isMinMode = Field0604?.Field?.NumericValue == 1;
            uint fanCurveMode = Field0500?.Field?.NumericValue ?? 0;

            // Default
            RunStartPoint = 0;
            RunStopPoint = null;
            Close2OpenPoint = null;
            Open2ClosePoint = null;

            if (xp1 >= 0)
            {
                if (!isMinMode && xp1Mode >= 0)
                {
                    RunStartPoint = (decimal?)Math.Round(xp1Mode + 1.2, 3);
                    RunStopPoint = (decimal?)Math.Round(xp1Mode, 3);
                }

                switch (fanCurveMode)
                {
                    case 0: // COO
                    case 3: // COP
                        Close2OpenPoint = (decimal?)(xp1 + 1.2);
                        Open2ClosePoint = (decimal?)xp1;
                        break;
                    case 1: // CCO
                        Close2OpenPoint = (decimal?)(xp2 + 1.2);
                        Open2ClosePoint = (decimal?)xp2;
                        break;
                }
            }
            else // xp1 == 0
            {
                if (fanCurveMode == 1) // CCO
                {
                    Close2OpenPoint = (decimal?)(xp2 + 1.2);
                    Open2ClosePoint = (decimal?)xp2;
                }
                else
                {
                    Close2OpenPoint = 0;
                }
            }
        }
        catch { }
    }

    private void UpdateSpeedCurveLists()
    {
        if (_isUpdatingSpeedCurveLists || Field0500?.Field == null) return;
        _isUpdatingSpeedCurveLists = true;
        try
        {
            // Initialize fixed lists for XP1, XP2, YP1 ONLY IF THEY ARE NULL
            // (Avoid overwriting Python-generated or JSON-defined lists)
            if (Field0502?.Field != null && (Field0502.Field.ItemList == null || !Field0502.Field.ItemList.Any())) {
                Field0502.Field.ItemList = Enumerable.Range(0, 32).Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F3}")).ToList();
                Field0502.Field.Refresh();
            }
            if (Field0600?.Field != null && (Field0600.Field.ItemList == null || !Field0600.Field.ItemList.Any())) {
                Field0600.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 53.08:F3}")).ToList();
                Field0600.Field.Refresh();
            }
            if (Field0700?.Field != null && (Field0700.Field.ItemList == null || !Field0700.Field.ItemList.Any())) {
                Field0700.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782:F3}")).ToList();
                Field0700.Field.Refresh();
            }

            uint mode = Field0500.Field.NumericValue;
            // OOO Mode = 2, and check if it's M8322C
            bool isM8322C = RegisterView?.SelectedChip?.Name?.Contains("m8322c", StringComparison.OrdinalIgnoreCase) ?? false;
            bool isOOO = (mode == 2) && isM8322C;
            bool isCooCop = (mode == 0 || mode == 3);

            if (isOOO)
            {
                _logger.Information("[M8322CA] Switching to OOO Mode: Updating XP3/YP3 labels and Inverted Formulas");
                
                // RP1 -> XP3(%)
                if (Field0900?.Field != null) {
                    Field0900.Field.Name = "XP3(%)";
                    Field0900.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{100 - (63 - i) * 0.782:F3}")).ToList();
                    Field0900.Field.Refresh();
                }
                // RP2 -> YP3(%)
                if (Field0A00?.Field != null) {
                    Field0A00.Field.Name = "YP3(%)";
                    Field0A00.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + 50.734:F3}")).ToList();
                    Field0A00.Field.Refresh();
                }

                // YP2 formula change for OOO
                if (Field0800?.Field != null) {
                    Field0800.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{75 - (63 - i) * 0.782:F3}")).ToList();
                    Field0800.Field.Refresh();
                }

                // XP2 formula change for OOO (Base 75, Step 3.128)
                if (Field0600?.Field != null) {
                    Field0600.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{75 - (15 - i) * 3.128:F3}")).ToList();
                    Field0600.Field.Refresh();
                }

                // XP1 Shutdown mode(%) change for OOO: {7.82, 4.695, 1.57, 0}
                if (Field0806?.Field != null) {
                    Field0806.Field.ItemList = new List<object?> { "7.82", "4.695", "1.57", "0" };
                    Field0806.Field.Refresh();
                }

                if (Field0700?.Field != null) {
                    Field0700.Field.Name = "YP1(%)";
                }
            }
            else
            {
                // Restore Standard Mode
                if (Field0900?.Field != null) {
                    Field0900.Field.Name = "RP1(%)";
                    Field0900.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782:F3}")).ToList();
                    Field0900.Field.Refresh();
                }
                if (Field0A00?.Field != null) {
                    Field0A00.Field.Name = "RP2(%)";
                    Field0A00.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + 50.734:F3}")).ToList();
                    Field0A00.Field.Refresh();
                }

                if (Field0800?.Field != null) {
                    Field0800.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + 50.734:F3}")).ToList();
                    Field0800.Field.Refresh();
                }

                // XP2 formula restore for COO/CCO/COP (Base 53.08, Step 3.128)
                if (Field0600?.Field != null) {
                    Field0600.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 53.08:F3}")).ToList();
                    Field0600.Field.Refresh();
                }

                if (Field0700?.Field != null) {
                    Field0700.Field.Name = isCooCop ? "Min. Duty(%)" : "YP1(%)";
                }
            }
        }
        catch (Exception ex) { _logger.Error($"UpdateSpeedCurveLists Error: {ex.Message}"); }
        finally 
        { 
            _isUpdatingSpeedCurveLists = false;
            ThrottleBroadcastFullStateToWeb(); // Sync list changes to HTML
        }
    }

    private void UpdateFgRatioList()
    {
        if (_isUpdatingFgRatio || Field0400?.Field == null || Field0B02?.Field == null) return;
        _isUpdatingFgRatio = true;
        try
        {
            // Get soValue based on SO Type (REG04[0:2])
            uint soIndex = Field0400.Field.NumericValue;
            decimal soValue = 4; // Default for "FG"
            if (soIndex >= 1 && soIndex <= 6)
            {
                soValue = 4 + (soIndex * 2); // 1:6, 2:8, 3:10, 4:12, 5:14, 6:16
            }
            else if (soIndex == 7) // RD
            {
                soValue = 4; 
            }

            // Create ComboBoxList
            var comboList = new List<ComboBoxDataModel>();
            for (uint i = 0; i < 64; i++)
            {
                decimal val = Math.Round(30690m * i * 4 / 31m / soValue, 1);
                comboList.Add(new ComboBoxDataModel(i, val));
            }

            // Update Field0B02
            Field0B02.Field.ComboBoxList = comboList;
            Field0B02.Field.Refresh();

            // Sync to other RPM setting lists
            RpmSettingOpenLoop = new List<ComboBoxDataModel>(comboList);
            RpmSettingCloseLoop = new List<ComboBoxDataModel>(comboList);

            _logger.Debug($"[M8322CA] FG Ratio List and RPM Setting Lists updated (soValue={soValue})");
        }
        catch (Exception ex) { _logger.Error($"UpdateFgRatioList Error: {ex.Message}"); }
        finally 
        { 
            _isUpdatingFgRatio = false;
            ThrottleBroadcastFullStateToWeb(); // Sync list changes to HTML
        }
    }

    #endregion



    #region Property Change Handlers (UI -> Bits)

    partial void OnKpChanged(int? value)
    {
        if (_isUpdatingKp || value == null) return;
        _isUpdatingKp = true;
        try
        {
            if (Field0407?.Field != null) Field0407.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0A07?.Field != null) Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingKp = false; }
    }

    partial void OnPwmFrequencyChanged(int? value)
    {
        if (_isUpdatingPwmFreq || value == null) return;
        _isUpdatingPwmFreq = true;
        try
        {
            if (Field0406?.Field != null) Field0406.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0107?.Field != null) Field0107.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally 
        { 
            _isUpdatingPwmFreq = false;
            ThrottleBroadcastFullStateToWeb(); // Sync to HTML
        }
    }

    partial void OnIpdDetectionCurrentChanged(int? value)
    {
        if (_isUpdatingIpdCurrent || value == null) return;
        _isUpdatingIpdCurrent = true;
        try
        {
            if (Field0D03?.Field != null) Field0D03.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0C00?.Field != null) Field0C00.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingIpdCurrent = false; }
    }

    partial void OnFloatingPhaseChanged(int? value)
    {
        if (_isUpdatingFloatingPhase || value == null) return;
        _isUpdatingFloatingPhase = true;
        try
        {
            if (Field0205?.Field != null) Field0205.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0B01?.Field != null) Field0B01.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally 
        { 
            _isUpdatingFloatingPhase = false;
            ThrottleBroadcastFullStateToWeb(); // Sync to HTML
        }
    }

    partial void OnAccelerationStabilityChanged(int? value)
    {
        if (_isUpdatingAccelStability || value == null) return;
        _isUpdatingAccelStability = true;
        try
        {
            if (Field0F03?.Field != null) Field0F03.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0507?.Field != null) Field0507.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingAccelStability = false; }
    }

    partial void OnIpdClLevelValueChanged(int? value)
    {
        if (_isUpdatingIpdClLevel || value == null) return;
        _isUpdatingIpdClLevel = true;
        try
        {
            if (Field0F02?.Field != null) Field0F02.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0D03?.Field != null) Field0D03.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingIpdClLevel = false; }
    }

    partial void OnStartupModeChanged(int? value)
    {
        if (_isUpdatingStartupMode || value == null) return;
        _isUpdatingStartupMode = true;
        try
        {
            if (value == 1) // One Cycle Startup
            {
                if (Field0C06?.Field != null) Field0C06.Field.NumericValue = 1;
                if (Field0D07?.Field != null) Field0D07.Field.NumericValue = 0;
            }
            else if (value == 2) // Full Duty Startup
            {
                if (Field0C06?.Field != null) Field0C06.Field.NumericValue = 0;
                if (Field0D07?.Field != null) Field0D07.Field.NumericValue = 1;
            }
            else // Normal
            {
                if (Field0C06?.Field != null) Field0C06.Field.NumericValue = 0;
                if (Field0D07?.Field != null) Field0D07.Field.NumericValue = 0;
            }
        }
        finally { _isUpdatingStartupMode = false; }
    }

    #endregion

    private void DetachAllLoggers()
    {
        foreach (var field in _monitoredFieldModels)
        {
            field.PropertyChanged -= OnFieldPropertyChanged;
        }
        _monitoredFieldModels.Clear();
    }

    private void AttachAllLoggers()
    {
        var props = this.GetType().GetProperties()
            .Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel));

        foreach (var p in props)
        {
            if (p.GetValue(this) is RegisterItemViewModel item && item.Field != null)
            {
                // 避免重複訂閱
                if (!_monitoredFieldModels.Contains(item.Field))
                {
                    item.Field.PropertyChanged += OnFieldPropertyChanged;
                    _monitoredFieldModels.Add(item.Field);
                }
            }
        }
    }

    private void OnFieldPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not FieldModel field) return;

        // 0. 攔截機制：
        // - 若全域連動開關關閉，跳過所有邏輯
        // - 若正在初始化載入中 (_isInitialLoading)，跳過（初始化最後會呼叫一次全域更新）
        // - 若正在批次操作中 (IsBatchOperating)，跳過（批次結束後會呼叫 OnPostLoadActionAsync）
        if (_isInitialLoading || 
            RegisterView?.IsLinkageEnabled != true || 
            RegisterView?.IsBatchOperating == true) 
            return;

        // 1. Logging
        if (e.PropertyName == nameof(FieldModel.Value) || e.PropertyName == nameof(FieldModel.NumericValue))
        {
            _logger.Debug($"[M8322CA] Field '{field.Name}' PropertyChanged: {e.PropertyName}={field.FormattedValue}");

            // Special logging for Speed Curve Fields
            if (sender == Field0500?.Field)
            {
                string modeName = field.NumericValue switch { 0 => "COO", 1 => "CCO", 2 => "OOO", 3 => "COP", _ => "Unknown" };
                _logger.Information($"[M8322CA] Speed Curve Mode Changed: {modeName} ({field.NumericValue})");
            }
            else if (sender == Field0502?.Field || sender == Field0600?.Field || sender == Field0700?.Field || 
                     sender == Field0800?.Field || sender == Field0900?.Field || sender == Field0A00?.Field)
            {
                _logger.Information($"[M8322CA] Curve Parameter Changed: {field.Name} = {field.FormattedValue} (Raw: {field.NumericValue})");
            }
            else if (sender == Field0604?.Field || sender == Field0806?.Field)
            {
                _logger.Information($"[M8322CA] Start Logic Component Changed: {field.Name} = {field.FormattedValue}");
            }
            else
            {
                _logger.Information($"[M8322CA] Field Changed: {field.Name}, {e.PropertyName}={field.FormattedValue} (Tag={field.Tag})");
            }
        }

        // 2. Bidirectional Bindings (Bits -> UI)
        if (e.PropertyName == nameof(FieldModel.NumericValue))
        {
            // Kp (Bit1=0x04[7], Bit0=0x0A[7])
            if (!_isUpdatingKp && (sender == Field0407?.Field || sender == Field0A07?.Field))
            {
                _isUpdatingKp = true;
                try {
                    bool bit1 = Field0407?.Field?.NumericValue == 1;
                    bool bit0 = Field0A07?.Field?.NumericValue == 1;
                    Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> Kp: {Kp}");
                }
                finally { _isUpdatingKp = false; }
            }

            // PwmFrequency (Bit1=0x04[6], Bit0=0x01[7])
            if (!_isUpdatingPwmFreq && (sender == Field0406?.Field || sender == Field0107?.Field))
            {
                _isUpdatingPwmFreq = true;
                try {
                    bool bit1 = Field0406?.Field?.NumericValue == 1;
                    bool bit0 = Field0107?.Field?.NumericValue == 1;
                    PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> PwmFrequency: {PwmFrequency}");
                }
                finally { _isUpdatingPwmFreq = false; }
            }

            // IpdDetectionCurrent (Bit1=0x0D[3], Bit0=0x0C[0])
            if (!_isUpdatingIpdCurrent && (sender == Field0D03?.Field || sender == Field0C00?.Field))
            {
                _isUpdatingIpdCurrent = true;
                try {
                    bool bit1 = Field0D03?.Field?.NumericValue == 1;
                    bool bit0 = Field0C00?.Field?.NumericValue == 1;
                    IpdDetectionCurrent = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> IpdDetectionCurrent: {IpdDetectionCurrent}");
                }
                finally { _isUpdatingIpdCurrent = false; }
            }

            // FloatingPhase (Bit1=0x02[5], Bit0=0x0B[1])
            if (!_isUpdatingFloatingPhase && (sender == Field0205?.Field || sender == Field0B01?.Field))
            {
                _isUpdatingFloatingPhase = true;
                try {
                    bool bit1 = Field0205?.Field?.NumericValue == 1;
                    bool bit0 = Field0B01?.Field?.NumericValue == 1;
                    FloatingPhase = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> FloatingPhase: {FloatingPhase}");
                }
                finally { _isUpdatingFloatingPhase = false; }
            }

            // AccelerationStability (Bit1=0x0F[3], Bit0=0x05[7])
            if (!_isUpdatingAccelStability && (sender == Field0F03?.Field || sender == Field0507?.Field))
            {
                _isUpdatingAccelStability = true;
                try {
                    bool bit1 = Field0F03?.Field?.NumericValue == 1;
                    bool bit0 = Field0507?.Field?.NumericValue == 1;
                    AccelerationStability = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> AccelerationStability: {AccelerationStability}");
                }
                finally { _isUpdatingAccelStability = false; }
            }

            // IpdClLevelValue (Bit1=0x0F[2], Bit0=0x0D[3])
            if (!_isUpdatingIpdClLevel && (sender == Field0F02?.Field || sender == Field0D03?.Field))
            {
                _isUpdatingIpdClLevel = true;
                try {
                    bool bit1 = Field0F02?.Field?.NumericValue == 1;
                    bool bit0 = Field0D03?.Field?.NumericValue == 1;
                    IpdClLevelValue = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> IpdClLevelValue: {IpdClLevelValue}");
                }
                finally { _isUpdatingIpdClLevel = false; }
            }

            // StartupMode (0x0C[6] and 0x0D[7])
            if (!_isUpdatingStartupMode && (sender == Field0C06?.Field || sender == Field0D07?.Field))
            {
                _isUpdatingStartupMode = true;
                try
                {
                    bool oneCycle = Field0C06?.Field?.NumericValue == 1;
                    bool fullDuty = Field0D07?.Field?.NumericValue == 1;
                    if (oneCycle) StartupMode = 1;
                    else if (fullDuty) StartupMode = 2;
                    else StartupMode = 0;
                    _logger.Debug($"[M8322CA] Bits changed -> StartupMode: {StartupMode}");
                }
                finally { _isUpdatingStartupMode = false; }
            }

            // === 第二階段：動態列表更新觸發 ===
            // AlignCycle 變更時更新 AlignSpeed 列表
            if (!_isUpdatingAlignSpeed && sender == Field0F05?.Field)
            {
                UpdateAlignSpeedList();
                UpdateIpdSpeedList(); // 連鎖更新
            }

            // AlignSpeed 變更時更新 IPD Speed 列表
            if (!_isUpdatingIpdSpeed && sender == Field0303?.Field)
            {
                UpdateIpdSpeedList();
            }

            // OptionSsDouble 變更時更新 SS Time 列表
            if (!_isUpdatingOutputDuty && sender == Field0206?.Field)
            {
                UpdateOutputDutyChangeTimeList();
            }

            // === 第三階段：計算屬性更新 ===
            if (sender == Field0900?.Field || sender == Field0A00?.Field || sender == Field0B02?.Field)
            {
                ThrottleUpdateRpmSettings();
            }

            if (sender == Field0502?.Field || sender == Field0600?.Field || 
                sender == Field0700?.Field || sender == Field0800?.Field ||
                sender == Field0900?.Field || sender == Field0A00?.Field ||
                sender == Field0604?.Field || sender == Field0806?.Field)
            {
                ThrottleUpdateSpeedCurvePoints();
            }

            // Speed Curve 列表與標籤更新
            if (!_isUpdatingSpeedCurveLists && sender == Field0500?.Field)
            {
                UpdateSpeedCurveLists();
                // 模式切換時，立即強制廣播到 Web，不使用防抖
                BroadcastFullStateToWeb();
                ThrottleRequestPlotUpdate();
            }

            // FG Ratio 列表更新
            if (!_isUpdatingFgRatio && sender == Field0400?.Field)
            {
                UpdateFgRatioList();
            }

            // [FIX] Ensure ALL field changes eventually trigger a web broadcast
            // This covers "standard" logic fields (Output Driver attributes) that are not covered
            // by specific blocks above. The throttling mechanism prevents network flooding.
            ThrottleBroadcastFullStateToWeb();
        }

        // 3. Force Refresh on List Change
        // 當 ComboBoxList 或 ItemList 變更時，強制刷新數值以更新 UI Binding
        if (e.PropertyName == nameof(FieldModel.ComboBoxList) || e.PropertyName == nameof(FieldModel.ItemList))
        {
            _logger.Debug($"[M8322CA] List updated for {field.Name}, forcing value refresh...");
            
            // 暫存當前數值
            var oldValue = field.NumericValue;
            
            // 強制觸發變更通知
            // 由於 WPF ComboBox 在 ItemsSource 更新時有時不會重新抓取 SelectedValue，
            // 這裡我們先設為一個不太可能的值 (-1)，再設回原值，強迫 UI 更新
            // 注意：需確保 -1 不會觸發非預期的硬體寫入 (通常 FieldModel.NumericValue 變更會觸發 Register 更新)
            
            // 策略變更：僅發送 PropertyChanged 事件通常不足以解決 ComboBox 綁定問題
            // 安全起見，我們只再次通知 NumericValue 改變，讓 UI 重新讀取
            field.Refresh();
        }
    }

    private void LogMissingFields()
    {
        var props = this.GetType().GetProperties()
            .Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel));
        
        foreach (var p in props)
        {
            if (p.GetValue(this) == null)
            {
                _logger.Debug($"  - 遺失欄位: {p.Name}");
            }
        }
    }

    private void ClearAllFields()
    {
        Field0006 = null; Field0104 = null; Field0107 = null;
        Field0200 = null; Field0201 = null; Field0202 = null; Field0203 = null; 
        Field0205 = null; Field0206 = null; Field0207 = null;
        Field0300 = null; Field0303 = null;
        Field0400 = null; Field0403 = null; Field0404 = null; Field0405 = null; Field0406 = null; Field0407 = null;
        Field0500 = null; Field0502 = null; Field0507 = null;
        Field0600 = null; Field0604 = null; Field0607 = null;
        Field0700 = null; Field0706 = null;
        Field0800 = null; Field0806 = null;
        Field0900 = null; 
        Field0A00 = null; Field0A07 = null; 
        Field0B00 = null; Field0B01 = null; Field0B02 = null;
        Field0C00 = null; Field0C07 = null; 
        Field0D03 = null; Field0D06 = null; Field0D07 = null; 
        Field0F02 = null; Field0F03 = null; Field0F05 = null;
        Field8204 = null;
    }

    private int CountActiveFields()
    {
        var props = this.GetType().GetProperties().Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel));
        int count = 0;
        foreach (var p in props)
        {
            if (p.GetValue(this) != null) count++;
        }
        return count;
    }
}