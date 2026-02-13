# MXXXX Mode Buttons Explanation

## Overview

The MXXXX interface has three mode control buttons at the top toolbar that control the operational state of MXXXX series chips. Each button triggers different hardware behaviors and background tasks.

![MXXXX Interface](../screenshots/mxxxx_mode_buttons.png)
*Location: Top toolbar with status indicator (Offline/Online/Programming buttons)*

---

## Mode Buttons

### 1. Offline Button (Red)

**Location**: `MxxxxView.xaml:70`
**Command**: `OfflineMxxxxModeCommand`
**Color**: Red background, White text, Bold
**Status Bar Color**: Default (varies)

#### What Happens

When you press the **Offline** button:

1. **Stops All Background Tasks**
   - Cancels watchdog loop (if in Programming mode)
   - Cancels register polling loop (if in Programming mode)
   - Cancels RPM polling loop (if in Online mode)
   - Stops CSV logging
   - Closes RPM plot window

2. **Sends Hardware Exit Command**
   - Calls `_protocol.ExitModeAndInitPwmAsync()`
   - Returns chip to normal PWM operation mode

3. **Updates UI State**
   - Mode changes to `MxxxxOperationMode.Offline`
   - Status bar updates to show "Offline" mode
   - RPM Plot button becomes hidden in left sidebar

#### Use Case

- **Purpose**: Return chip to normal operation mode (閒置/正常運轉模式)
- **When to use**: After finishing programming or monitoring, return to idle state
- **Safe state**: This is the default safe state for the chip

#### Implementation

```csharp
// MxxxxViewModel.cs:201-202
[RelayCommand(CanExecute = nameof(CanOfflineMxxxxMode))]
private Task OfflineMxxxxMode() => HandleModeSwitchAsync(MxxxxOperationMode.Offline);

// MxxxxOperationService.cs:69-72
if (targetMode == MxxxxOperationMode.Offline)
{
    await _protocol.ExitModeAndInitPwmAsync();
}
```

---

### 2. Programming Button

**Location**: `MxxxxView.xaml:69`
**Command**: `EnterMxxxxProgrammingCommand`
**Color**: Default button style
**Status Bar Color**: Gold (`#FFD700`)

#### What Happens

When you press the **Programming** button:

1. **Entry Sequence**
   - If coming from Offline mode, sends chip-specific programming pattern
   - Example: M8322CA requires specific UART command sequence
   - Waits for chip to acknowledge and enter programming mode

2. **Starts Background Tasks**
   - **Watchdog Loop** (`MxxxxOperationService.cs:139-165`)
     - Runs continuously in background thread
     - Sends `0xA4` command every interval (default 500ms)
     - Prevents chip from resetting due to watchdog timeout
     - Monitors failure count and auto-exits on repeated failures

   - **Register Polling Loop** (`MxxxxOperationService.cs:167-205`)
     - Continuously monitors register values
     - Updates UI with current register states
     - Provides real-time feedback for register changes

3. **Updates UI State**
   - Mode changes to `MxxxxOperationMode.Programming`
   - Status bar turns **Gold** color
   - Programming interface becomes fully functional

#### Use Case

- **Purpose**: Enable register read/write operations (編程模式)
- **When to use**:
  - Configure chip parameters via registers
  - Debug register values in real-time
  - Perform batch read/write operations
- **Important**: Watchdog must be continuously fed or chip will reset

#### Technical Details

```csharp
// MxxxxOperationService.cs:109-112
case MxxxxOperationMode.Programming:
    _ = Task.Run(() => WatchdogLoop(token), token);
    _ = Task.Run(() => RegisterPollingLoop(token), token);
    break;

// Watchdog Loop (simplified)
private async Task WatchdogLoop(CancellationToken token)
{
    while (!token.IsCancellationRequested)
    {
        await _protocol.SendRawUartByteAsync(0xA4, token);
        await Task.Delay(_readInterval, token); // Default 500ms
    }
}
```

**Watchdog Behavior**:
- Default interval: 500ms (configurable via `ReadInterval`)
- Command: `0xA4` (MXXXX UART protocol)
- Failure handling: After 3 consecutive failures, auto-exits to safe state

---

### 3. Online Button

**Location**: `MxxxxView.xaml:68`
**Command**: `EnterMxxxxOnlineCommand`
**Color**: Default button style
**Status Bar Color**: Green (`#00FF00`)

#### What Happens

When you press the **Online** button:

1. **Entry Sequence**
   - If coming from Offline mode, sends programming pattern first
   - Transitions chip to online monitoring state

2. **Initializes Logging**
   - Creates CSV log file with timestamp
   - Format: `MXXXX_RPM_Log_yyyyMMdd_HHmmss.csv`
   - Starts recording timestamp and RPM values

3. **Opens RPM Plot Window**
   - Automatically shows plot window via `_plotService.ShowPlotWindowAsync()`
   - Clears any existing data
   - Adds "RPM" signal to plot

4. **Starts RPM Monitoring**
   - **RPM Polling Loop** (`MxxxxOperationService.cs:207-251`)
     - Reads RPM value from chip continuously
     - Updates plot window in real-time
     - Logs data to CSV file
     - Monitors for communication failures

5. **Updates UI State**
   - Mode changes to `MxxxxOperationMode.Online`
   - Status bar turns **Green** color
   - **RPM Plot** button becomes visible in left sidebar (`MxxxxView.xaml:104-121`)

#### Use Case

- **Purpose**: Real-time motor RPM monitoring with plotting and logging (在線監測模式)
- **When to use**:
  - Monitor motor speed during operation
  - Collect RPM data for analysis
  - Debug motor control performance
  - Generate time-series RPM logs
- **Output**:
  - Live plot window showing RPM vs Time
  - CSV file with timestamp and RPM columns

#### Technical Details

```csharp
// MxxxxOperationService.cs:114-122
case MxxxxOperationMode.Online:
    InitializeLogging();                              // Start CSV logging
    _onlineStopwatch.Restart();                       // Start timer
    _ = _plotService.ShowPlotWindowAsync();           // Open plot window
    _ = _plotService.ClearAllDataAsync();             // Clear old data
    _ = _plotService.AddSignalAsync("RPM", false);    // Add RPM signal
    _ = Task.Run(() => RpmPollingLoop(token), token); // Start monitoring
    break;

// RPM Polling Loop (simplified)
private async Task RpmPollingLoop(CancellationToken token)
{
    while (!token.IsCancellationRequested)
    {
        uint rpmValue = await _protocol.ReadRpmAsync(token);
        double timestamp = _onlineStopwatch.Elapsed.TotalSeconds;

        await _plotService.AppendDataAsync("RPM", timestamp, rpmValue);
        LogRpmValue(timestamp, rpmValue); // Write to CSV

        await Task.Delay(_readInterval, token);
    }
}
```

**RPM Monitoring Features**:
- Default interval: Configurable via `ReadInterval` property
- Plot update: Real-time via `ScottPlot` integration
- CSV format: `Timestamp(s), RPM`
- Auto-save: Data written continuously to log file

---

## Button Enable Logic

### Enable/Disable Rules

Buttons are controlled by these conditions (`MxxxxViewModel.cs:194-204`):

```csharp
private bool CanEnterMxxxxProgramming() =>
    !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Programming;

private bool CanEnterMxxxxOnline() =>
    !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Online;

private bool CanOfflineMxxxxMode() =>
    !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Offline;
```

**Visibility Behavior** (`MxxxxView.xaml:61-65`):
- Disabled buttons are **collapsed** (hidden)
- Only available mode buttons are visible
- Creates clean UI with only valid transitions shown

### Mode Transition Matrix

| Current Mode | Available Buttons | Hidden Buttons |
|--------------|-------------------|----------------|
| **Offline** | Programming, Online | Offline |
| **Programming** | Online, Offline | Programming |
| **Online** | Programming, Offline | Online |
| **Switching...** | *(all disabled)* | *(all visible but grayed)* |

---

## Mode Transition Flow

### State Diagram

```
┌─────────────┐
│   Offline   │ ◄─── Default/Safe State
│   (Idle)    │
└──────┬──────┘
       │ Press Programming/Online
       │ └─→ Send Programming Pattern
       ↓
┌─────────────────────────────────────┐
│                                     │
│  ┌─────────────┐    ┌─────────────┐│
│  │ Programming │◄──►│   Online    ││
│  │   (Gold)    │    │   (Green)   ││
│  └─────────────┘    └─────────────┘│
│   • Watchdog Loop     • RPM Polling │
│   • Register Poll     • CSV Logging │
│                       • Plot Window │
└─────────────────────────────────────┘
       │ Press Offline
       │ └─→ ExitModeAndInitPwmAsync()
       ↓
┌─────────────┐
│   Offline   │
│   (Idle)    │
└─────────────┘
```

### Transition Safety Mechanisms

1. **Prevents Concurrent Switches**
   ```csharp
   // MxxxxOperationService.cs:58
   if (_currentMode == targetMode || _isSwitching) return false;
   ```

2. **Stops Tasks Before Switching**
   ```csharp
   // MxxxxOperationService.cs:66
   StopAllTasks(); // Cancel all background threads
   ```

3. **Exception Handling**
   ```csharp
   // MxxxxOperationService.cs:90-94
   catch (Exception ex)
   {
       _logger.Error($"Failed to switch MXXXX mode: {ex.Message}");
       await ForceExitAsync("Hardware communication failure");
       return false;
   }
   ```

4. **Forced Exit on Failure**
   - If hardware communication fails during mode switch
   - Automatically returns to Offline mode (safe state)
   - Logs error and notifies user

---

## Programming Pattern Requirement

### Why is it needed?

MXXXX chips require a specific command sequence to enter Programming or Online modes from Offline mode.

### Implementation

```csharp
// MxxxxOperationService.cs:73-78
else if (_currentMode == MxxxxOperationMode.Offline)
{
    // From Offline → PGM/Online requires pattern
    if (_strategy == null)
        throw new InvalidOperationException("Strategy not set.");
    await _strategy.ExecuteProgrammingPatternAsync();
}
```

### Chip-Specific Strategies

Each chip model has its own strategy:
- **M8322CA**: `M8322SpecificStrategy.cs`
- **M8421AA**: `M8421SpecificStrategy.cs`
- **M8314AA**: `M8314SpecificStrategy.cs`

Strategy is set when chip is selected:
```csharp
// RegisterViewViewModel.cs (when loading chip)
_mxxxOpService.SetStrategy(new M8322SpecificStrategy(...));
```

---

## Background Task Details

### Watchdog Loop (Programming Mode)

**Purpose**: Prevent chip reset due to watchdog timeout

**Location**: `MxxxxOperationService.cs:139-165`

**Behavior**:
- Sends `0xA4` command every `_readInterval` ms (default 500ms)
- Monitors communication failures
- After 3 consecutive failures → Force exit to safe state
- Logs each successful ping at Debug level

**Configuration**:
```csharp
public int ReadInterval { get; set; } = 500; // milliseconds
```

---

### Register Polling Loop (Programming Mode)

**Purpose**: Monitor register values in real-time

**Location**: `MxxxxOperationService.cs:167-205`

**Behavior**:
- Continuously reads specified registers
- Updates ViewModel properties
- Provides real-time UI feedback
- Used for debugging and monitoring

---

### RPM Polling Loop (Online Mode)

**Purpose**: Continuous motor speed monitoring

**Location**: `MxxxxOperationService.cs:207-251`

**Behavior**:
- Reads RPM from chip via UART command
- Updates plot window with new data point
- Writes timestamp + RPM to CSV log
- Monitors for communication failures

**Data Flow**:
```
Chip (via UART) → RPM Value
    ↓
Plot Service → Real-time Graph
    ↓
CSV Logger → File System
```

---

## UI Integration

### Status Bar Indicator

**Location**: `MxxxxView.xaml:53-55`

```xml
<Border Background="{Binding MxxxxOpStatusColor}"
        Padding="10,2" CornerRadius="4">
    <TextBlock Text="{Binding MxxxxOpMode}"
               Foreground="Black" FontWeight="Bold"/>
</Border>
```

**Colors**:
- Offline: Default
- Programming: Gold (`#FFD700`)
- Online: Green (`#00FF00`)

---

### Conditional Visibility

**RPM Plot Button** (only visible in Online mode):

```xml
<!-- MxxxxView.xaml:104-121 -->
<Button Command="{Binding OpenRpmPlotCommand}">
    <Button.Style>
        <Style TargetType="Button">
            <Setter Property="Visibility" Value="Collapsed"/>
            <Style.Triggers>
                <DataTrigger Binding="{Binding MxxxxOpMode}" Value="Online">
                    <Setter Property="Visibility" Value="Visible"/>
                </DataTrigger>
            </Style.Triggers>
        </Style>
    </Button.Style>
</Button>
```

---

## Error Handling

### Communication Failure

**Automatic Recovery** (`MxxxxOperationService.cs:298-319`):

1. Detects consecutive failures in background loops
2. Increments `_failureCount`
3. After threshold (default 3), calls `ForceExitAsync()`
4. Logs error message
5. Raises `ErrorOccurred` event
6. Returns chip to safe Offline mode

### User Notification

```csharp
ErrorOccurred?.Invoke(this,
    "Hardware communication lost. Returning to Offline mode for safety.");
```

Subscribers (typically MainViewModel) can show error dialog or status bar message.

---

## Key Files Reference

| Component | File Path | Description |
|-----------|-----------|-------------|
| UI View | `Views/Families/MxxxxView.xaml` | Button definitions (lines 68-70) |
| ViewModel | `ViewModels/Families/MxxxxViewModel.cs` | Command handlers (lines 191-225) |
| Service | `Services/Hardware/MxxxxOperationService.cs` | Mode switching logic (lines 56-137) |
| Model | `Models/MxxxxOperationMode.cs` | Enum definitions (lines 6-22) |
| Interface | `Services/Interfaces/IMxxxxOperationService.cs` | Service contract (lines 30-40) |
| Strategy | `Services/Hardware/MxxxxSpecificStrategy.cs` | Chip-specific patterns |

---

## Common Usage Scenarios

### Scenario 1: Register Configuration

1. Connect to chip (via USB/HID or USB/CDC)
2. Press **Programming** button
3. Wait for gold status indicator
4. Open Register View
5. Read/Write registers as needed
6. Press **Offline** when done

---

### Scenario 2: Motor Speed Monitoring

1. Connect to chip
2. Press **Online** button
3. Wait for green status indicator
4. RPM Plot window opens automatically
5. Observe real-time RPM graph
6. Data logs to CSV automatically
7. Press **Offline** when done
8. Find CSV log in application directory

---

### Scenario 3: Switching Between Modes

**Programming → Online**:
- No re-entry pattern needed
- Direct transition
- Watchdog stops, RPM monitoring starts

**Online → Programming**:
- No re-entry pattern needed
- Direct transition
- RPM monitoring stops, watchdog starts

**Any Mode → Offline**:
- Always safe
- Sends exit command to chip
- All background tasks stop

---

## Troubleshooting

### Button Not Responding

**Symptom**: Clicking button does nothing

**Causes**:
1. Already in that mode → Button is hidden
2. Mode switching in progress → Wait for completion
3. Hardware not connected → Check USB connection

**Solution**: Check status bar for current mode, ensure USB is connected

---

### Stuck in "Switching..." State

**Symptom**: Status bar shows "Switching..." indefinitely

**Causes**:
1. Hardware communication timeout
2. USB disconnected during switch
3. Invalid programming pattern

**Solution**:
- Disconnect and reconnect USB
- Restart application
- Check logs for error details

---

### Watchdog Failures in Programming Mode

**Symptom**: Mode auto-exits to Offline after entering Programming

**Causes**:
1. Chip not responding to `0xA4` watchdog command
2. USB communication issues
3. Chip in wrong state

**Solution**:
- Check UART protocol settings (baud rate, etc.)
- Verify chip is properly powered
- Try disconnecting/reconnecting USB

---

### RPM Plot Not Showing Data

**Symptom**: Plot window opens but no data appears

**Causes**:
1. Chip not sending valid RPM data
2. UART communication error
3. RPM register address incorrect

**Solution**:
- Check Console window for error logs
- Verify UART configuration matches chip
- Check chip datasheet for correct RPM register address

---

## Best Practices

1. **Always Exit Cleanly**
   - Press Offline button before disconnecting USB
   - Ensures chip returns to safe state

2. **Monitor Status Bar**
   - Color indicates current mode
   - Text shows mode name
   - Provides quick visual feedback

3. **Check Logs**
   - Open Console window for detailed operation logs
   - Watchdog pings logged at Debug level
   - Errors logged at Error level

4. **RPM Logging**
   - Close plot window before pressing Offline to ensure CSV is flushed
   - Log files named with timestamp for easy tracking

5. **Mode Switching**
   - Wait for status bar to update before interacting
   - Don't spam-click buttons during transition

---

## Related Documentation

- [MXXXX API Reference](MXXXX_API_REFERENCE.md) - Complete UART command set (A0-A9)
- [UART Over HID Command Flow](UART_OVER_HID_COMMAND_FLOW.md) - Communication protocol
- [MXXXX User Mode Logging Privacy](MXXXX_USER_MODE_LOGGING_PRIVACY.md) - Log filtering rules
- [OPT-2 Testing Guide](OPT2_TESTING_GUIDE.md) - Testing mode switching functionality

---

**Last Updated**: 2026-02-05
**Maintainer**: Development Team
