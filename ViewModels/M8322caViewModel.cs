using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Helpers;
using System;
using System.Collections.Generic;

namespace GmtTestTool.ViewModels;

/// <summary>
/// ViewModel for M8322CA-specific register fields testing.
/// Provides direct binding properties for 18 specific fields using regXXYYZZ naming.
/// </summary>
public partial class M8322caViewModel : ObservableObject
{
    // Properties for M8322CA fields (Hex Address + Bit Offset + Bit Width)
    [ObservableProperty] private RegisterItemViewModel? _reg000601; // OLT Mode
    [ObservableProperty] private RegisterItemViewModel? _reg020001; // AD function Enable
    [ObservableProperty] private RegisterItemViewModel? _reg020101; // option_6_floating
    [ObservableProperty] private RegisterItemViewModel? _reg020201; // LA fix before auto
    [ObservableProperty] private RegisterItemViewModel? _reg020302; // LA_sel
    [ObservableProperty] private RegisterItemViewModel? _reg020501; // Floating option [1]
    [ObservableProperty] private RegisterItemViewModel? _reg020601; // Option_ss_double
    [ObservableProperty] private RegisterItemViewModel? _reg020701; // Option_channel_off
    [ObservableProperty] private RegisterItemViewModel? _reg040701; // Update Time Option
    [ObservableProperty] private RegisterItemViewModel? _reg060701; // option_start_duty
    [ObservableProperty] private RegisterItemViewModel? _reg0A0701; // Steady zone option
    [ObservableProperty] private RegisterItemViewModel? _reg0B0101; // Floating option [0]
    [ObservableProperty] private RegisterItemViewModel? _reg0C0001; // IPD option[0]
    [ObservableProperty] private RegisterItemViewModel? _reg0C0701; // Decrease start-up time
    [ObservableProperty] private RegisterItemViewModel? _reg0D0301; // IPD option[1]
    [ObservableProperty] private RegisterItemViewModel? _reg0F0201; // LS mode with AD pin
    [ObservableProperty] private RegisterItemViewModel? _reg0F0401; // FG follow sine pattern
    [ObservableProperty] private RegisterItemViewModel? _reg820401; // IPD Test Mode

    public M8322caViewModel()
    {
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
            Reg000601 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x00, 6);
            Reg020001 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 0);
            Reg020101 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 1);
            Reg020201 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 2);
            Reg020302 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 3);
            Reg020501 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 5);
            Reg020601 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 6);
            Reg020701 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x02, 7);
            Reg040701 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x04, 7);
            Reg060701 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x06, 7);
            Reg0A0701 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0A, 7);
            Reg0B0101 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0B, 1);
            Reg0C0001 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0C, 0);
            Reg0C0701 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0C, 7);
            Reg0D0301 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0D, 3);
            Reg0F0201 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0F, 2);
            Reg0F0401 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x0F, 4);
            Reg820401 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(registerTree, 0x82, 4);
        }
        else
        {
            Reg000601 = null;
            Reg020001 = null;
            Reg020101 = null;
            Reg020201 = null;
            Reg020302 = null;
            Reg020501 = null;
            Reg020601 = null;
            Reg020701 = null;
            Reg040701 = null;
            Reg060701 = null;
            Reg0A0701 = null;
            Reg0B0101 = null;
            Reg0C0001 = null;
            Reg0C0701 = null;
            Reg0D0301 = null;
            Reg0F0201 = null;
            Reg0F0401 = null;
            Reg820401 = null;
        }
    }
}