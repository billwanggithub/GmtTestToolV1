# MXXXX Chip Operation Mode Design Plan

## Goal
Design a robust State Machine to manage the operational modes of MXXXX family chips (e.g., M8322, M8421). The system provides three distinct modes controllable via the UI: **Offline** (Idle), **Programming**, and **Online**.

## Architecture

To ensure separation of concerns and testability, the implementation uses a **Service-Strategy** pattern:

- **`IMxxxxOperationService`**: Manages the State Machine and common background tasks (Watchdog, Polling, Plotting).
- **`IMxxxxSpecificStrategy`**: Handles chip-specific hardware variations (Entry Patterns, RPM Formulas).
- **`IMxxxxProtocolService`**: Provides access to the specific `M8XXX:` API and composite hardware control methods.

## MXXXX API & Service Reference

The system uses a combination of high-level `M8XXX:` firmware commands and standard **UART over HID** commands (A-series) for low-level register access.

### 1. Restricted M8XXX API (Firmware Commands)
The following high-level commands are used for system control and configuration:

| Category | API / Method | Implementation Detail | Description |
| :--- | :--- | :--- | :--- |
| **PGM Control** | `EnterProgrammingModeAsync` | `M8XXX:pgm:<...>` | Enters PGM mode (legacy/modern/cascade). |
| | **`ExitModeAndInitPwmAsync`** | `UART:setb:1`, `A5`, `PWM:init` | **Safety Exit**: Exits PGM and forces PWM to 0%. |
| **Config** | `GetConfigAsync` | `M8XXX:get?:config` | Reads the current config struct from flash. |
| | `SaveConfigAsync` | `M8XXX:set:config` | Saves the current config to flash. |
| **Tasks** | `CreateTaskAsync` / `DeleteTaskAsync` | `M8XXX:task:<action>` | Manages the M8XXX background task in MCU. |
| | `InitializeTaskAsync` / `InitializeGpioAsync` | `M8XXX:init:<target>` | Initializes task or GPIO components. |

### 2. Register & Low-Level Control (UART over HID)
All register and live data operations are wrapped using standard UART commands sent via HID:

| Command | Name | Description |
| :--- | :--- | :--- |
| **`A0`** | Write Single | Writes 1 byte to a specific register address (e.g., `A00905`). |
| **`A1`** | Write Multiple | Writes multiple bytes starting from an address. |
| **`A2`** | Read Single | Reads 1 byte from a specific register address (e.g., `A28E`). |
| **`A3`** | Read Multiple | Reads multiple bytes starting from an address (e.g., `A30010`). |
| **`A4`** | Watchdog | Resets the chip's internal watchdog timer. |
| **`A5`** | Exit PGM | Standalone command to exit programming mode. |

## Operation Modes & Tasks

### Lifecycle Logging
Every background task (Watchdog, Polling, RPM, Logging) must explicitly log its **Start** and **Stop/Cancellation** events to the system console for debugging and traceability.

### 1. Programming Mode
Focused on Register Configuration.
- **Hardware Status**: Chip is in Test/PGM Mode.
- **Active Tasks**:
    - **Watchdog Task**: Periodically sends **`A4`** (via UART over HID) to prevent chip reset.
    - **Register Polling Task**: Periodically reads registers (e.g., `0x00-0x0F`) using **`A30010`** to keep the UI synchronized.

### 2. Online Mode
Focused on Real-time Monitoring and Plotting.
- **Hardware Status**: Chip is in Test/PGM Mode (same as Programming).
- **Active Tasks**:
    - **RPM Polling Task**:
        1.  **Timing Control**: Respects a configurable `ReadInterval` (e.g., 50ms).
        2.  **Data Reading**: Continuously reads RPM data using **`A38802`** (Read 0x88 [Low] and 0x89 [High]).
        3.  **Timestamping**: Starts a timer when entering Online Mode (First point = **Timestamp 0**).
        4.  **Conversion**: Converts raw 16-bit data (High << 8 | Low) to RPM value using `Strategy.CalculateRpm(raw)`.
        5.  **Data Feed**:
            -   Feeds `(Timestamp, RPM)` pair to **Plotting Task**.
            -   Feeds `(Timestamp, Raw, RPM)` to **Data Logging Task**.
    - **Plotting Task**: Updates live chart with `(Timestamp, RPM)` pairs.
    - **Data Logging Task (Save to File)**: 
        -   **Initialization**: Creates a new `.csv` log file in the `logs/` directory upon entering Online Mode.
        -   **Persistence**: Continuously saves timestamped operational data (Time, Raw, RPM) to the file.
        -   **Termination**: Automatically flushes and closes the file when exiting Online Mode.
- **UI Behavior**: Automatically opens the **Plot Window** upon entry.

### 3. Offline Mode
Idle state.
- **Hardware Status**: Chip is in Normal Operation.
- **Action**: Call **`ExitModeAndInitPwmAsync`** to ensure safety (PWM 0%) and exit PGM mode.
- **Active Tasks**: None. All background loops are cancelled.

## Operation Scenarios (State Transitions)

### Offline -> Programming
1.  **Hardware**: Call `EnterProgrammingModeAsync` (sends `M8XXX:pgm`).
2.  **Tasks**: Start **Watchdog** (`A4`) & **Register Polling** (`A3`).

### Offline -> Online
1.  **Hardware**: Call `EnterProgrammingModeAsync`.
2.  **Tasks**: Start **RPM Polling**, **Plotting**, and **Data Logging (Save to File)**.
3.  **UI**: Pop up **RPM Plot Window**.

### Programming -> Online (Direct Switch)
1.  **Tasks**: 
    -   **Stop**: Watchdog & Register Polling.
    -   **Start**: **RPM Polling**, **Plotting**, and **Data Logging (Save to File)**.
2.  **UI**: Pop up **RPM Plot Window** (if not already open).

### Online -> Programming (Direct Switch)
1.  **Tasks**: 
    -   **Stop**: **RPM Polling**, **Plotting**, and **Data Logging (Save to File)**.
    -   **Start**: Watchdog & Register Polling.

### Programming / Online -> Offline
1.  **Tasks**: **Stop ALL Tasks** (including Data Logging) immediately.
2.  **Hardware**: Call **`ExitModeAndInitPwmAsync`**.

## Error Handling & Safety

### Communication Loss Protection
- **Detection**: If a task fails to get a valid response (from A-series commands) for **3 consecutive attempts**.
- **Action**: Stop all tasks, force transition to **Offline Mode**, and notify the user.

## UI/UX Rules
- **Mode Status Display**: A status label showing "Offline", "Programming", or "Online".
- **Dynamic Visibility**: Buttons for the **currently active mode** are **HIDDEN** from the UI. Only valid transition buttons are displayed.
- **Plot Window**: Auto-opens on entering Online. Stays open until manually closed by the user.
