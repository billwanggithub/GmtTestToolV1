using CommunityToolkit.Mvvm.Messaging.Messages;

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
