# Main Window Layout Refactoring Plan

## 1. System Architecture & DI Strategy

The goal is to decentralize chip selection and navigation from the global `MainWindow` to family-specific ViewModels (e.g., `MxxxxViewModel`).

### MainViewModel (Shell Router)
*   **Responsibility**: Application shell (Menu, Status Bar) and high-level routing.
*   **Data Source**: Reads `appsettings.json`.
*   **Routing Logic**:
    *   `chipFamily == "MXXXX"` -> Resolves `MxxxxViewModel`.
    *   `chipFamily == "GXXXX"` -> Resolves `GxxxxViewModel` (or Generic).
    *   Others -> Resolves `GenericChipFamilyViewModel`.
*   **Changes**: Remove `AllChips`, `AvailableDevices`, `SelectedAllChip` global collections.

### MxxxxViewModel (Family Controller)
*   **Responsibility**: Manages the "MXXXX" family context (Toolbars, Navigation, Chip Switching).
*   **Data Source**: `chips/MXXXX.json` (Parsed via `ChipDefinitionLoader`).
*   **Selection Priority**:
    1.  **System Config**: `appsettings.json` -> `ChipName`.
    2.  **Registry Memory**: If Config is empty AND `!UserMode` -> `Registry["LastSelectedChip"]`.
    3.  **Default**: `null` (Wait for user selection).
*   **State Management**:
    *   Syncs with `RegisterViewViewModel` on change.
    *   Updates Registry (`LastSelectedChip`) if `!UserMode`.

## 2. MVVM Design Details

### MxxxxViewModel.cs
*   **Properties**:
    *   `[ObservableProperty] ObservableCollection<ChipData> AvailableChips`: Loaded from `MXXXX.json`.
    *   `[ObservableProperty] ChipData SelectedChip`: The active chip.
    *   `[ObservableProperty] ISpecificChipViewModel CurrentChip`: The content view (e.g., `M8322caViewModel`).
*   **Commands**:
    *   `SaveSnapshotCommand`: Proxy to `RegisterView`.
    *   `LoadSnapshotCommand`: Proxy to `RegisterView`.
    *   `OpenRegisterViewCommand`: Proxy to `MainVM`.

### MainViewModel.cs
*   **Refactor**: Remove side-bar logic. Implement `InitializeAsync` for routing.

## 3. UI Structure (XAML)

### MainWindow.xaml
*   **Layout**: `DockPanel`.
*   **Top**: Global Menu + Logo.
*   **Center**: `ContentControl` bound to `CurrentFamilyViewModel`.
*   **Bottom**: Status Bar.
*   **Removed**: Global ComboBox sidebar.

### MxxxxView.xaml
*   **Layout**: `DockPanel`.
*   **Top (Toolbar)**:
    *   `ComboBox`: Bound to `AvailableChips`.
    *   Buttons: Save/Load Snapshot, Tools.
*   **Left (Sidebar)**: MXXXX specific navigation icons.
*   **Center**: `ContentControl` bound to `CurrentChip`.

## 4. Execution Steps

1.  **Cleanup**: Remove obsolete `M8322ViewModel.cs` and `M8322View.xaml`.
2.  **Create**: `ViewModels/Families/MxxxxViewModel.cs`.
3.  **Create**: `Views/Families/MxxxxView.xaml`.
4.  **Modify**: `ViewModels/MainViewModel.cs` (Routing logic).
5.  **Modify**: `Views/MainWindow.xaml` (Layout cleanup).
6.  **Update**: `ServiceCollectionExtensions.cs` (DI Registration).
