# Adding a Field to Register Test View Flow

This document outlines the data flow and logic execution when a user adds a specific Field object from the main register tree to the test view.

```mermaid
graph TD
    subgraph UI_RegisterView ["User Interface (RegisterViewUserControl.xaml)"]
        A[User Right-Clicks on a Field Node] --> B[ContextMenu Opens]
        B --> C[User Clicks 'Add to Test View']
    end

    subgraph VM_RegisterView ["RegisterViewViewModel.cs"]
        C -->|Command: AddToTestViewCommand| D["AddToTestView(item)"]
        D -->|Check Item Type| E{"Is Item a Field?"}
        E -- Yes --> F[Find Parent Peripheral & Register]
        F --> G["Calculate Absolute Address<br/>(BaseAddress + Offset)"]
        G --> H["Call _registerTestViewModel.<br/>AddTestFieldByAddressAndName(...)"]
    end

    subgraph VM_RegisterTest ["RegisterTestViewModel.cs"]
        H --> I["AddTestFieldByAddressAndName<br/>(tree, address, fieldName)"]
        I --> J["Call RegisterLookupHelper.<br/>FindFieldViewModelByAddressAndName"]
    end

    subgraph Helper ["RegisterLookupHelper.cs"]
        J --> K[Search RegisterTree for Address]
        K --> L[Find Register]
        L --> M[Find Field by Name in Register]
        M --> N{Found Field?}
    end

    subgraph VM_RegisterTest_Update ["RegisterTestViewModel.cs (Update)"]
        N -- Yes --> O["Return RegisterItemViewModel (Field)"]
        O --> P["AddTestItem(item)"]
        P --> Q["Add to 'TestItems' ObservableCollection"]
    end

    subgraph UI_RegisterTest ["User Interface (RegisterTestView.xaml)"]
        Q -->|CollectionChanged Event| R[ItemsControl Updates]
        R --> S["Apply DataTemplate: 'FieldTemplate'"]
        S --> T["Render Field Controls<br/>(CheckBox/TextBox/ComboBox)"]
    end
```

## detailed Steps

1.  **User Action**: The user interacts with the `TreeView` in `RegisterViewUserControl.xaml`, right-clicks a Field node, and selects "Add to Test View".
2.  **Command Execution**: The `AddToTestViewCommand` in `RegisterViewViewModel` is triggered, passing the selected `RegisterItemViewModel` as a parameter.
3.  **Address Resolution**:
    *   The ViewModel identifies the item as a **Field**.
    *   It traverses up the tree to find the parent **Register** and **Peripheral**.
    *   It calculates the absolute address: `Peripheral.BaseAddress + Register.AddressOffset`.
4.  **Cross-ViewModel Communication**: `RegisterViewViewModel` calls the `AddTestFieldByAddressAndName` method on the injected `RegisterTestViewModel`.
5.  **Lookup**: `RegisterTestViewModel` uses the static `RegisterLookupHelper` to locate the exact ViewModel instance within the data structure using the address and field name. This ensures the Test View references the *same* instance as the Main View (keeping values synchronized).
6.  **Collection Update**: The found item is added to the `TestItems` ObservableCollection.
7.  **UI Rendering**: `RegisterTestView.xaml` detects the collection change and renders the new item using the `FieldTemplate` defined in its resources.
