# Project Model Architecture (Model-First Design)

This document outlines the **Model-First** architecture of the GmtTestTool project. In this architecture, the data models (located in the `Models/` directory) serve as the **Single Source of Truth** for the hardware definition, application configuration, and runtime state. The UI (ViewModels/Views) is a projection of these underlying models.

## 1. Core Hardware Domain Models

The heart of the application is the digital representation of the MCU hardware, which is deserialized from JSON definition files (e.g., `MXXXX.json`).

### Hierarchy Structure
The models follow a strict hierarchy that mirrors the physical hardware layout:

```mermaid
graph TD
    Device[DeviceModel] -->|Contains| Chips[List<ChipModel>]
    Chips -->|Contains| Peripherals[List<PeripheralModel>]
    Peripherals -->|Contains| Registers[List<RegisterModel>]
    Registers -->|Contains| Fields[List<VariableModel>]
```

### Key Classes

*   **`DeviceModel`**: The root container representing a family or a board.
*   **`ChipModel`**: Represents a specific chip variant (e.g., "M8322CA"). It contains metadata like `ChipName` and the list of peripherals.
*   **`PeripheralModel`**: Represents a functional block (e.g., "GPIO", "PWM_Top").
    *   **Key Property**: `BaseAddress` (offsets registers).
    *   **Key Property**: `Tag` (used for "Backdoor" filtering).
*   **`RegisterModel`**: Represents a physical register.
    *   **Key Properties**: `Address`, `Length`, `Value` (Cached), `DefaultValue`.
    *   **Role**: The atomic unit of hardware interaction (Read/Write).
*   **`VariableModel` (Field)**: Represents a bit-field within a register.
    *   **Key Properties**: `BitOffset`, `BitLength`, `Name`.
    *   **Role**: Defines how to interpret bits within the raw register value.

### Runtime Wrapper (`ChipInfo`)
*   **`ChipInfo`**: A runtime wrapper that holds the `ChipModel` along with parsed metadata. It acts as the session object for the currently selected chip.

---

## 2. Configuration & State Models

These models define how the application behaves and persists its state. They are typically serialized to JSON in the `configuration/` folder.

*   **`SystemConfig` / `SystemSettings`**: Global application settings (firmware versions, last opened paths).
*   **`UsbConfig`**: USB connection parameters (VID, PID, Auto-Connect settings).
*   **`I2cConfig`**: Protocol settings for I2C communication (Clock speed, Retries).
*   **`UartConfig`**: Serial port configuration (Baud rate, Parity).
*   **`PwmConfig`**: Configuration for PWM generation testing.

---

## 3. Data Transfer & Feature Models

Models designed for specific application features or data exchange.

*   **`ChipSnapshotModel`**:
    *   Used for **Save/Load** functionality.
    *   Captures the state of all registers at a specific point in time.
    *   Includes metadata: `ChipTag`, `RegisterCrc`, `Timestamp`.
*   **`PlotSignal`**:
    *   Represents a single trace in the plotting module (ScottPlot).
    *   Defines source register, color, name, and Y-axis scaling.
*   **`CommandLog` / `ConsoleMessage`**:
    *   Structured logging models for the Console Window.
    *   Captures timestamp, log level, and message content.

---

## 4. Model-to-ViewModel Projection

The application uses the **MVVM** pattern, where ViewModels wrap Models to add behavior and change notification (`INotifyPropertyChanged`).

| Domain Model (Data) | ViewModel (Behavior & UI State) | Relationship |
| :--- | :--- | :--- |
| `PeripheralModel` | `ChipTreeItemViewModel` | The ViewModel wraps the Model to provide `IsExpanded`, `IsSelected` state for the TreeView. |
| `RegisterModel` | `RegisterItemViewModel` | The ViewModel adds `ReadCommand`, `WriteCommand`, and sync logic. It observes the Model's value. |
| `VariableModel` | `RegisterItemViewModel` | Fields are often flattened or represented as child ViewModels depending on the editor context. |
| `ChipModel` | `IChipFamilyViewModel` | The Family ViewModel manages the collection of specific chip models available for selection. |

### The "Single Source of Truth" Principle

1.  **Loading**: `JsonParser` reads JSON -> instantiates `Models`.
2.  **Binding**: `RegisterViewViewModel` iterates over `Models` to create the UI tree.
3.  **Hardware Sync**:
    *   **Read**: Hardware -> `RegisterModel.Value` -> `RegisterItemViewModel` -> UI.
    *   **Write**: UI -> `RegisterItemViewModel` -> `RegisterModel.Value` (Tentative) -> Hardware.
4.  **Snapshots**: Loading a snapshot updates the `RegisterModel.Value` directly, which then propagates to the UI via the ViewModels.
