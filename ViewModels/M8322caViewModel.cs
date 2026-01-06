using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Helpers;
using System;
using System.Collections.Generic;

namespace GmtTestTool.ViewModels;

/// <summary>
/// ViewModel for M8322CA-specific register fields testing.
/// Provides direct binding properties for 18 specific fields using fieldXXYY naming.
/// </summary>
public partial class M8322caViewModel : ObservableObject
{
    private readonly Services.ILogger _logger;

    // Properties for M8322CA fields (Hex Address + Bit Offset)
    [ObservableProperty] private RegisterItemViewModel? _field0006; // OLT Mode
    [ObservableProperty] private RegisterItemViewModel? _field0200; // AD function Enable
    [ObservableProperty] private RegisterItemViewModel? _field0201; // option_6_floating
    [ObservableProperty] private RegisterItemViewModel? _field0202; // LA fix before auto
    [ObservableProperty] private RegisterItemViewModel? _field0203; // LA_sel
    [ObservableProperty] private RegisterItemViewModel? _field0205; // Floating option [1]
    [ObservableProperty] private RegisterItemViewModel? _field0206; // Option_ss_double
    [ObservableProperty] private RegisterItemViewModel? _field0207; // Option_channel_off
    [ObservableProperty] private RegisterItemViewModel? _field0407; // Update Time Option
    [ObservableProperty] private RegisterItemViewModel? _field0607; // option_start_duty
    [ObservableProperty] private RegisterItemViewModel? _field0A07; // Steady zone option
    [ObservableProperty] private RegisterItemViewModel? _field0B01; // Floating option [0]
    [ObservableProperty] private RegisterItemViewModel? _field0C00; // IPD option[0]
    [ObservableProperty] private RegisterItemViewModel? _field0C07; // Decrease start-up time
    [ObservableProperty] private RegisterItemViewModel? _field0D03; // IPD option[1]
    [ObservableProperty] private RegisterItemViewModel? _field0F02; // LS mode with AD pin
    [ObservableProperty] private RegisterItemViewModel? _field0F04; // FG follow sine pattern
    [ObservableProperty] private RegisterItemViewModel? _field8204; // IPD Test Mode

    public M8322caViewModel(Services.ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Binds the properties to the actual register tree if the selected chip is "m8322ca".
    /// Otherwise, sets all properties to null.
    /// </summary>
    public void BindFields(IEnumerable<RegisterItemViewModel> registerTree, string selectedChip)
    {
        bool isM8322ca = !string.IsNullOrEmpty(selectedChip) && 
                         selectedChip.Contains("m8322c", StringComparison.OrdinalIgnoreCase);

        if (isM8322ca && registerTree != null)
        {
            _logger.Information($"M8322CA 正在從 {registerTree.Count()} 個周邊模組中綁定欄位...");

            Field0006 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x00, 6);
            Field0200 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 0);
            Field0201 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 1);
            Field0202 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 2);
            Field0203 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 3);
            Field0205 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 5);
            Field0206 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 6);
            Field0207 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 7);
            Field0407 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x04, 7);
            Field0607 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x06, 7);
            Field0A07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0A, 7);
            Field0B01 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0B, 1);
            Field0C00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0C, 0);
            Field0C07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0C, 7);
            Field0D03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0D, 3);
            Field0F02 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0F, 2);
            Field0F04 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0F, 4);
            Field8204 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x82, 4);

            LogBindingResults();
        }
        else
        {
            Field0006 = null;
            Field0200 = null;
            Field0201 = null;
            Field0202 = null;
            Field0203 = null;
            Field0205 = null;
            Field0206 = null;
            Field0207 = null;
            Field0407 = null;
            Field0607 = null;
            Field0A07 = null;
            Field0B01 = null;
            Field0C00 = null;
            Field0C07 = null;
            Field0D03 = null;
            Field0F02 = null;
            Field0F04 = null;
            Field8204 = null;
        }
    }

    private void LogBindingResults()
    {
        var properties = this.GetType().GetProperties()
            .Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel));

        int found = 0;
        int missing = 0;

        foreach (var prop in properties)
        {
            if (prop.GetValue(this) != null) found++;
            else
            {
                missing++;
                _logger.Warning($"M8322CA 綁定警告：找不到欄位 {prop.Name}");
            }
        }

        _logger.Information($"M8322CA 綁定完成。找到: {found}, 遺失: {missing}");
    }
}