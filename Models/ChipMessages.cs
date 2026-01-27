using CommunityToolkit.Mvvm.Messaging.Messages;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Models;

/// <summary>
/// Message sent when a chip's register definition is fully loaded and the RegisterTree is built.
/// </summary>
public class ChipLoadedMessage : ValueChangedMessage<string>
{
    public ChipLoadedMessage(string chipName) : base(chipName)
    {
    }
}

/// <summary>
/// Message sent when the Edit Mode state is toggled in the Main Window.
/// </summary>
public class EditModeChangedMessage : ValueChangedMessage<bool>
{
    public EditModeChangedMessage(bool isEnabled) : base(isEnabled)
    {
    }
}

/// <summary>
/// Message sent when a register or field needs to be added to the RegisterTestView.
/// </summary>
public class AddRegisterToTestMessage : ValueChangedMessage<RegisterItemViewModel>
{
    public AddRegisterToTestMessage(RegisterItemViewModel item) : base(item)
    {
    }
}

/// <summary>
/// Message sent when the firmware version has been queried and needs to be checked against appsettings.json.
/// </summary>
public class FirmwareVersionChangedMessage : ValueChangedMessage<string>
{
    public FirmwareVersionChangedMessage(string firmwareVersion) : base(firmwareVersion)
    {
    }
}
