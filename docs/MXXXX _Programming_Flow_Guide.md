# MXXXX Chip Operation Mode Programming Flow Guide

This document serves as the implementation and operational guide for managing MXXXX family chip modes (**Offline**, **Programming**, **Online**) using the `IMxxxxOperationService`.

## 1. System Architecture

The mode management is built on a **Service-Strategy** pattern to isolate common logic from chip-specific hardware details.

- **`MxxxxOperationService`**: The core state machine and task manager.
- **`IMxxxxSpecificStrategy`**: Implemented per chip (e.g., `M8322MockStrategy`) to handle entry patterns and RPM formulas.
- **`IMxxxxProtocolService`**: The gateway for sending `M8XXX:` firmware commands and `A-series` UART commands.

---

## 2. Operation Modes Reference

### **Offline Mode (Default)**
*   **Purpose**: Safe idle state.
*   **Hardware Action**:
    -   `ExitModeAndInitPwmAsync` is called.
    -   Sets UART to Byte mode, sends `A5` (Exit PGM), and forces **PWM 0%**.
*   **Tasks**: All background loops are stopped.

### **Programming Mode**
*   **Purpose**: Read and Write chip registers.
*   **Hardware Status**: Chip is in PGM/Test mode.
*   **Tasks**:
    -   **Watchdog Task**: Periodically sends `A4` every 500ms to keep the chip in PGM mode.
    -   **Register Polling Task**: Periodically reads registers (e.g., `A30010`) to sync the UI.
*   **Logging**: Logs "Watchdog Task: STARTED" and "Register Polling Task: STARTED".

### **Online Mode**
*   **Purpose**: Real-time RPM monitoring and plotting.
*   **Hardware Status**: Chip is in PGM/Test mode.
*   **Tasks**:
    -   **RPM Polling Task**: Reads `0x88-0x89` (using `A38802`) at a configurable interval (default 50ms).
    -   **Plotting Task**: Feeds `(Timestamp, RPM)` pairs to the ScottPlot module.
    -   **Data Logging Task**: Saves `(Timestamp, Raw, RPM)` to a `.csv` file in the `logs/` directory.
*   **Logging**: Logs "RPM Polling Task: STARTED".
*   **UI Behavior**: **Auto-opens the Plot Window** upon entry.

---

## 3. Programming Flow & Transitions

| Transition Path | Hardware Pattern Sent? | Task Swap Logic |
| :--- | :--- | :--- |
| **Offline → Programming** | **Yes** (`pgm` command) | Start Watchdog, Polling |
| **Offline → Online** | **Yes** (`pgm` command) | Start RPM, Plot, CSV Log |
| **Programming → Online** | **No** (Direct switch) | Stop Watchdog/Poll → Start RPM/Plot/Log |
| **Online → Programming** | **No** (Direct switch) | Stop RPM/Plot/Log → Start Watchdog/Poll |
| **Any → Offline** | **Yes** (`pgmexit` + PWM init) | Stop ALL Tasks |

---

## 4. Safety & Error Handling

### **Communication Loss (3-Attempts Rule)**
If any background task (Register Polling or RPM Reading) fails to receive a valid response from the hardware for **3 consecutive attempts**:
1.  All background tasks are immediately cancelled.
2.  The system performs a **Force Exit** to the **Offline Mode**.
3.  A **CustomMessageBox** alert is shown to the user: *"Communication lost. Returning to Offline Mode."*

### **Task Lifecycle Logging**
All task starts and stops are logged to the console for traceability:
- `[INFO] Watchdog Task: STARTED`
- `[INFO] Watchdog Task: STOPPED`

---

## 5. UI/UX Implementation Details

### **Button Visibility Logic**
In `MxxxxView.xaml`, buttons are bound to specific mode commands. To reduce UI clutter and prevent invalid transitions:
- The button for the **Current Mode** is automatically **HIDDEN** (`Visibility="Collapsed"`).
- Only buttons for modes you can switch *to* are visible.

### **Plot Window Management**
- **Auto-Open**: The Plot window pops up automatically when clicking **"Online"**.
- **Manual-Close**: The user is responsible for closing the plot window. Switching modes away from Online stops the data feed but does not force-close the window.

---

## 6. Command Reference (Firmware vs. Low-Level)

### **System Commands (M8XXX)**
- `M8XXX:pgm:<...>`: Entry pattern.
- `M8XXX:get?:config`: Flash read.
- `M8XXX:set:config`: Flash write.

### **Low-Level Commands (A-Series)**
- **`A0` / `A1`**: Write register(s).
- **`A2` / `A3`**: Read register(s).
- **`A4`**: Watchdog Reset.
- **`A5`**: Exit PGM.