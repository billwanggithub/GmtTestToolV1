using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GmtTestTool.ViewModels;

public partial class M8322caViewModel : ObservableObject
{
    private readonly Services.ILogger _logger;
    private readonly RegisterViewViewModel _registerViewViewModel;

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
    [ObservableProperty] private RegisterItemViewModel? _field0400;
    [ObservableProperty] private RegisterItemViewModel? _field0404;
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
    [ObservableProperty] private RegisterItemViewModel? _field0C07;
    [ObservableProperty] private RegisterItemViewModel? _field0D03;
    [ObservableProperty] private RegisterItemViewModel? _field0F02;
    [ObservableProperty] private RegisterItemViewModel? _field0F03;
    [ObservableProperty] private RegisterItemViewModel? _field0F04;
    [ObservableProperty] private RegisterItemViewModel? _field8204;

    /// <summary>
    /// 是否已成功綁定欄位
    /// </summary>
    [ObservableProperty]
    private bool _hasFields = false;

    #region UI Synthesis Properties (Bidirectional Bindings)

    /// <summary>
    /// M8322Kp (Synthetic 2-bit value from 0x04[7] and 0x0A[7])
    /// </summary>
    [ObservableProperty] private int? _m8322Kp;

    /// <summary>
    /// M8322PwmFrequency (Synthetic 2-bit value from 0x04[6] and 0x01[7])
    /// </summary>
    [ObservableProperty] private int? _m8322PwmFrequency;

    /// <summary>
    /// M8322IpdDetectionCurrent (Synthetic 2-bit value from 0x0D[3] and 0x0C[0])
    /// </summary>
    [ObservableProperty] private int? _m8322IpdDetectionCurrent;

    /// <summary>
    /// M8322FloatingPhase (Synthetic 2-bit value from 0x02[5] and 0x0B[1])
    /// </summary>
    [ObservableProperty] private int? _m8322FloatingPhase;

    /// <summary>
    /// M8322AccelerationStability (Synthetic 2-bit logic from 0x0F[3] and 0x05[7])
    /// </summary>
    [ObservableProperty] private int? _m8322AccelerationStability;

    #endregion

    #region Guard Flags
    private bool _isUpdatingKp = false;
    private bool _isUpdatingPwmFreq = false;
    private bool _isUpdatingIpdCurrent = false;
    private bool _isUpdatingFloatingPhase = false;
    private bool _isUpdatingAccelStability = false;
    #endregion

    // 用於追蹤已訂閱的 FieldModel，以便解綁
    private readonly List<FieldModel> _monitoredFieldModels = new();

    public M8322caViewModel(Services.ILogger logger, 
                           RegisterViewViewModel registerViewViewModel,
                           CommunityToolkit.Mvvm.Messaging.IMessenger messenger)
    {
        _logger = logger;
        _registerViewViewModel = registerViewViewModel;

        // 監聽載入完成訊息
        messenger.Register<ChipLoadedMessage>(this, (r, m) =>
        {
            _logger.Debug($"[M8322CA] 收到訊息: {m.Value}，執行同步綁定");
            
            // 確保在 UI 執行緒執行，且稍微延後以確保 Tree 已完全反映在 UI 上
            Application.Current?.Dispatcher?.BeginInvoke(new Action(() => 
            {
                UpdateBinding(m.Value);
            }));
        });
    }

    public void UpdateBinding(string? chipName = null)
    {
        // 0. 清除舊的監聽器
        DetachAllLoggers();

        string selectedChip = chipName ?? _registerViewViewModel.SelectedChip?.Name ?? string.Empty;
        var tree = _registerViewViewModel.RegisterTree;

        // 1. 晶片型號檢查 (必須包含 m8322c)
        bool isM8322ca = !string.IsNullOrEmpty(selectedChip) && 
                         selectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase);

        _logger.Information($"[M8322CA] 嘗試綁定: Chip={selectedChip} (Matched={isM8322ca}), 樹狀模組數={tree.Count}");

        if (!isM8322ca)
        {
            _logger.Information("[M8322CA] 晶片型號不匹配或為空，清空欄位");
            ClearAllFields();
            HasFields = false;
            return;
        }

        // 2. 執行綁定
        if (tree != null && tree.Any())
        {
            _logger.Debug($"[M8322CA] 開始從樹狀結構中檢索 34 個欄位...");
            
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
            Field0400 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 0);
            Field0404 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 4);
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
            Field0C07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0C, 7);
            Field0D03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0D, 3);
            Field0F02 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 2);
            Field0F03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 3);
            Field0F04 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0F, 4);
            Field8204 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x82, 4);

            int found = CountActiveFields();
            HasFields = found > 0;
            
            if (found < 34)
            {
                _logger.Warning($"[M8322CA] 綁定不完整！僅找到 {found}/34 個欄位。這通常是因為 RegisterTree 的內容與選中的晶片 M8322CA 不符。");
                LogMissingFields();
            }
            else
            {
                _logger.Information($"[M8322CA] 成功綁定所有 34 個欄位。");
            }

            // 3. 重新掛載監聽器
            AttachAllLoggers();

            // 4. 初始化動態合成屬性
            if (HasFields)
            {
                InitializeDynamicBindings();
            }
        }
        else
        {
            _logger.Warning("[M8322CA] 暫存器樹狀結構完全為空，無法執行綁定");
            ClearAllFields();
            HasFields = false;
        }
    }

    private void InitializeDynamicBindings()
    {
        _logger.Debug("[M8322CA] 初始化動態合成屬性...");

        // M8322Kp (Bit1=0x04[7], Bit0=0x0A[7])
        _isUpdatingKp = true;
        try
        {
            bool bit1 = Field0407?.Field?.NumericValue == 1;
            bool bit0 = Field0A07?.Field?.NumericValue == 1;
            M8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingKp = false; }

        // M8322PwmFrequency (Bit1=0x04[6], Bit0=0x01[7])
        _isUpdatingPwmFreq = true;
        try
        {
            bool bit1 = Field0404?.Field?.NumericValue == 1;
            bool bit0 = Field0107?.Field?.NumericValue == 1;
            M8322PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingPwmFreq = false; }

        // M8322IpdDetectionCurrent (Bit1=0x0D[3], Bit0=0x0C[0])
        _isUpdatingIpdCurrent = true;
        try
        {
            bool bit1 = Field0D03?.Field?.NumericValue == 1;
            bool bit0 = Field0C00?.Field?.NumericValue == 1;
            M8322IpdDetectionCurrent = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingIpdCurrent = false; }

        // M8322FloatingPhase (Bit1=0x02[5], Bit0=0x0B[1])
        _isUpdatingFloatingPhase = true;
        try
        {
            bool bit1 = Field0205?.Field?.NumericValue == 1;
            bool bit0 = Field0B01?.Field?.NumericValue == 1;
            M8322FloatingPhase = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingFloatingPhase = false; }

        // M8322AccelerationStability (Bit1=0x0F[3], Bit0=0x05[7])
        _isUpdatingAccelStability = true;
        try
        {
            bool bit1 = Field0F03?.Field?.NumericValue == 1;
            bool bit0 = Field0507?.Field?.NumericValue == 1;
            M8322AccelerationStability = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingAccelStability = false; }
    }

    #region Property Change Handlers (UI -> Bits)

    partial void OnM8322KpChanged(int? value)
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

    partial void OnM8322PwmFrequencyChanged(int? value)
    {
        if (_isUpdatingPwmFreq || value == null) return;
        _isUpdatingPwmFreq = true;
        try
        {
            if (Field0404?.Field != null) Field0404.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0107?.Field != null) Field0107.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingPwmFreq = false; }
    }

    partial void OnM8322IpdDetectionCurrentChanged(int? value)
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

    partial void OnM8322FloatingPhaseChanged(int? value)
    {
        if (_isUpdatingFloatingPhase || value == null) return;
        _isUpdatingFloatingPhase = true;
        try
        {
            if (Field0205?.Field != null) Field0205.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0B01?.Field != null) Field0B01.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingFloatingPhase = false; }
    }

    partial void OnM8322AccelerationStabilityChanged(int? value)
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

        // 1. Logging
        if (e.PropertyName == nameof(FieldModel.Value) || e.PropertyName == nameof(FieldModel.NumericValue))
        {
            _logger.Information($"[M8322CA] Field Changed: {field.Name}, {e.PropertyName}={field.FormattedValue} (Tag={field.Tag})");
        }

        // 2. Bidirectional Bindings (Bits -> UI)
        if (e.PropertyName == nameof(FieldModel.NumericValue))
        {
            // M8322Kp (Bit1=0x04[7], Bit0=0x0A[7])
            if (!_isUpdatingKp && (sender == Field0407?.Field || sender == Field0A07?.Field))
            {
                _isUpdatingKp = true;
                try {
                    bool bit1 = Field0407?.Field?.NumericValue == 1;
                    bool bit0 = Field0A07?.Field?.NumericValue == 1;
                    M8322Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> M8322Kp: {M8322Kp}");
                }
                finally { _isUpdatingKp = false; }
            }

            // M8322PwmFrequency (Bit1=0x04[6], Bit0=0x01[7])
            if (!_isUpdatingPwmFreq && (sender == Field0404?.Field || sender == Field0107?.Field))
            {
                _isUpdatingPwmFreq = true;
                try {
                    bool bit1 = Field0404?.Field?.NumericValue == 1;
                    bool bit0 = Field0107?.Field?.NumericValue == 1;
                    M8322PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> M8322PwmFrequency: {M8322PwmFrequency}");
                }
                finally { _isUpdatingPwmFreq = false; }
            }

            // M8322IpdDetectionCurrent (Bit1=0x0D[3], Bit0=0x0C[0])
            if (!_isUpdatingIpdCurrent && (sender == Field0D03?.Field || sender == Field0C00?.Field))
            {
                _isUpdatingIpdCurrent = true;
                try {
                    bool bit1 = Field0D03?.Field?.NumericValue == 1;
                    bool bit0 = Field0C00?.Field?.NumericValue == 1;
                    M8322IpdDetectionCurrent = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> M8322IpdDetectionCurrent: {M8322IpdDetectionCurrent}");
                }
                finally { _isUpdatingIpdCurrent = false; }
            }

            // M8322FloatingPhase (Bit1=0x02[5], Bit0=0x0B[1])
            if (!_isUpdatingFloatingPhase && (sender == Field0205?.Field || sender == Field0B01?.Field))
            {
                _isUpdatingFloatingPhase = true;
                try {
                    bool bit1 = Field0205?.Field?.NumericValue == 1;
                    bool bit0 = Field0B01?.Field?.NumericValue == 1;
                    M8322FloatingPhase = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> M8322FloatingPhase: {M8322FloatingPhase}");
                }
                finally { _isUpdatingFloatingPhase = false; }
            }

            // M8322AccelerationStability (Bit1=0x0F[3], Bit0=0x05[7])
            if (!_isUpdatingAccelStability && (sender == Field0F03?.Field || sender == Field0507?.Field))
            {
                _isUpdatingAccelStability = true;
                try {
                    bool bit1 = Field0F03?.Field?.NumericValue == 1;
                    bool bit0 = Field0507?.Field?.NumericValue == 1;
                    M8322AccelerationStability = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
                    _logger.Debug($"[M8322CA] Bits changed -> M8322AccelerationStability: {M8322AccelerationStability}");
                }
                finally { _isUpdatingAccelStability = false; }
            }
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
        Field0400 = null; Field0404 = null; Field0407 = null;
        Field0500 = null; Field0502 = null; Field0507 = null;
        Field0600 = null; Field0604 = null; Field0607 = null;
        Field0700 = null; Field0706 = null;
        Field0800 = null; Field0806 = null;
        Field0900 = null; 
        Field0A00 = null; Field0A07 = null; 
        Field0B00 = null; Field0B01 = null; Field0B02 = null;
        Field0C00 = null; Field0C07 = null; 
        Field0D03 = null; 
        Field0F02 = null; Field0F03 = null; Field0F04 = null; 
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
