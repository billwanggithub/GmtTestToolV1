# WPF <=> HTML Synchronization Design Guide

> [!IMPORTANT]
> This guide serves as the standard for implementing bidirectional synchronization between WPF ViewModels and HTML Interfaces in the GmtTestTool. Follow these patterns strictly to avoid common issues like infinite loops, data desync, and performance bottlenecks.

## 1. Architecture Overview

 The synchronization system uses **SignalR** (running on an embedded Kestrel server) to establish a real-time WebSocket connection between the WPF application (Server) and the HTML/JS interface (Client).

### Low-Level: `SpeedCurveWebService`
- **Role**: Manages the SignalR Hub (`/speedcurvehub`), handles HTTP serving of static files from `wwwroot`, and manages the WebSocket lifecycle.
- **Key Methods**: `BroadcastFullState`, `BroadcastFieldUpdate`.
- **Events**: `OnFieldUpdateReceived` (from HTML), `OnFullStateRequested` (from HTML).

### High-Level: `ViewModel` (e.g., `M8322caViewModel`)
- **Role**: Maintains the "Source of Truth".
- **Responsibilities**:
    1.  **Outbound**: Listens for property changes in WPF -> Broadcasts to HTML.
    2.  **Inbound**: Listens for updates from HTML -> Updates WPF properties.
    3.  **Calculation**: Pre-calculates complex data (like Chart Points) for the lightweight HTML client.

---

## 2. The Golden Rules of Synchronization

To ensure stability, you must implement the following four patterns:

### Rule #1: The `isSyncing` Lock (JavaScript)
**Problem**: When WPF updates a value in HTML (e.g., `<select>`), it triggers the `change` event. The JS listener then sends this "change" back to WPF, causing an infinite loop or "bouncing" data.
**Solution**: Use a global `isSyncing` flag to ignore events triggered by code.

```javascript
let isSyncing = false;

function updateFieldValue(fieldId, value) {
    isSyncing = true; // LOCK
    try {
        const element = document.getElementById(fieldId);
        if (element) {
            if (element.tagName === 'SELECT') {
                // Ensure type consistency for comparison
                if (String(element.value) !== String(value)) {
                    element.value = value;
                    // Trigger change if necessary for UI logic (e.g., Mode Switch)
                    // element.dispatchEvent(new Event('change')); 
                }
            } else if (element.type === 'checkbox') {
                element.checked = !!value;
            } else {
                element.value = value;
            }
        }
    } finally {
        isSyncing = false; // UNLOCK
    }
}

function onUserInputChange(htmlId, value) {
    if (isSyncing) return; // IGNORE if locked
    // ... send to WPF
}
```

### Rule #2: Direct ID Matching
**Principle**: To minimize maintenance, HTML element IDs must match WPF Property Names exactly (PascalCase).
**Old Way**:
```javascript
const map = { 'field0800': 'Field0800' }; // Manual mapping
```
**New Way**:
```html
<!-- HTML ID matches WPF Property Name -->
<select id="Field0800"></select> 
```
```javascript
// JS uses ID directly
function onUserInputChange(id, value) { connection.invoke('UpdateField', id, value); }
```

### Rule #3: Deep Content Comparison (WPF)
**Problem**: Sending the full state object (Dictionary) blindly causes massive SignalR traffic, especially during rapid UI updates (like dragging a slider), choking the connection.
**Solution**: Only broadcast if the *content* has actually changed.

```csharp
private bool AreDictionariesEqual(Dictionary<string, object?> d1, Dictionary<string, object?> d2)
{
    if (d1 == null || d2 == null) return d1 == d2;
    if (d1.Count != d2.Count) return false;
    foreach (var key in d1.Keys)
    {
        if (!d2.ContainsKey(key)) return false;
        if (!Equals(d1[key], d2[key])) return false;
    }
    return true;
}
```

### Rule #4: Throttled Broadcasting with Instant Mode-Switching (WPF)
**Problem**:
1.  Sending every single field change individually floods the network.
2.  Waiting for a debounce timer causes lag when switching global modes.
**Solution**:
-   **General**: Debounce broadcasts by 100-200ms using a `Timer`.
-   **Critical**: For mode switches (e.g., `Field0500` ConfigMode), bypass the timer and broadcast **immediately**.

```csharp
if (isModeSwitch)
{
    BroadcastFullStateToWeb(); // Immediate
}
else
{
    ThrottleBroadcastFullStateToWeb(); // Debounced
}
```

### Rule #5: Field Watchers for RegisterItemViewModel (WPF) 🆕
**Problem**: `RegisterItemViewModel` fields (e.g., `Field0205`, `Field0D06`) are object properties. When a user changes the ComboBox value in WPF, it updates `Field.NumericValue`, not the field object itself. HTML doesn't receive the change.

**Solution**: Subscribe to `Field.PropertyChanged` events during initialization and trigger broadcasts.

```csharp
private void SetupOutputDriverFieldWatchers()
{
    // List of fields that need to sync to HTML
    var outputDriverFields = new[] { Field0205, Field0D06, Field0405, Field0403, Field0207, Field0201 };

    foreach (var field in outputDriverFields)
    {
        if (field?.Field != null)
        {
            // Subscribe to Field.NumericValue changes
            field.Field.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(FieldModel.NumericValue))
                {
                    ThrottleBroadcastFullStateToWeb();
                }
            };
        }
    }
}

// Call in DoBinding() after field assignment
private void DoBinding(ObservableCollection<RegisterItemViewModel> tree)
{
    Field0205 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 5);
    // ... assign other fields ...
    
    SetupOutputDriverFieldWatchers(); // ⚠️ Important!
}
```

### Rule #6: Composite Properties with Index Mapping (JavaScript) 🆕
**Problem**: Composite properties like `PwmFrequency` and `FloatingPhase` use integer indices (0-3) in WPF, but HTML dropdowns use text values ("64k / 32k", "7.5°", etc.).

**Solution**: Check for composite properties and use `selectedIndex` instead of `value`.

```javascript
if (element.tagName === 'SELECT') {
    // Special handling for composite properties that use index
    if (fieldId === 'PwmFrequency' || fieldId === 'FloatingPhase') {
        if (element.selectedIndex !== value) {
            element.selectedIndex = value;
        }
    } else {
        // Normal select: match by value
        if (String(element.value) !== String(value)) {
            element.value = value;
        }
    }
}
```

---

## 3. Data Protocol

The synchronization relies on a standard data packet structure suitable for SignalR.

### Full State Packet (`Dictionary<string, object?>`)
Broadcasted on connection or refresh. Must include:

1.  **Scalar Values**: `["Field0800"] = 12.5`
2.  **Lists (for Dropdowns)**:
    -   Key suffix: `...List`
    -   Value: `List<object> { { index: 0, value: "Option A" }, ... }`
3.  **Calculated Data**:
    -   `ChartPoints`: `List<object> { { x: 0, y: 0 }, ... }`
    -   `RunStartPoint`, `PwmFrequency`, etc.

### Chart Synchronization
**Do not calculate charts in JavaScript.**
-   **WPF**: Calculate the exact `{x, y}` points based on current register values.
-   **HTML**: Receive the points array and simply render the lines. This ensures 100% consistency between the desktop and web views.

---

## 4. Implementation Checklist for New Chips

When adding an HTML interface for a new chip (e.g., `M8322`):

### Step 1: Create the HTML/JS
1.  Create `wwwroot/m8322_interface.html` and `wwwroot/m8322_interface.js`.
2.  Include `signalr.min.js`.
3.  Define the `fieldMappings` object in JS with One-to-Many support.

### Step 2: Implement web service in ViewModel
1.  Inject `ISpeedCurveWebService`.
2.  Implement `OnWebFieldUpdateReceived` to handle inbound changes.
3.  Implement `BroadcastFullStateToWeb` to handle outbound updates.

### Step 3: Wire up Property Changed Events
1.  **For `[ObservableProperty]` fields**: Add `partial void On<Property>Changed()` methods that call `ThrottleBroadcastFullStateToWeb()`.
2.  **For `RegisterItemViewModel` fields**: Create a field watcher method (see Rule #5) and call it after field assignment in `DoBinding()`.
3.  **For dynamic lists**: Add `ThrottleBroadcastFullStateToWeb()` to the `finally` block of all `Update*List()` methods.
4.  Add specific checks for critical fields (Mode, Lists) to trigger list updates or immediate broadcasts.

### Step 4: Verify
1.  Start the app.
2.  Open the web view.
3.  **Bi-directional test**: Change value in WPF -> Check Web. Change value in Web -> Check WPF.
4.  **Mode Switch test**: Switch modes rapidly. Ensure UI updates instantly and data remains synced.

---

## 5. Troubleshooting Common Issues

| Symptom | Probable Cause | Fix |
| :--- | :--- | :--- |
| **Infinite Loop / UI Flickering** | Missing `isSyncing` check in JS. | Add `if (isSyncing) return;` to `onUserInputChange`. |
| **Dropdowns Empty** | `...List` data missing in broadcast. | Ensure `UpdateLists()` is called before broadcast. |
| **Values stuck at 0** | Field name mismatch or missing map. | Check `fieldMappings` in JS vs ViewModel keys. |
| **"Disconnected" button** | Port conflict or firewall. | Check `usbconfig.json` port or Windows Firewall. |
| **Mode Switch Lag** | Network throttling. | Bypass debounce timer for Mode fields (`BroadcastFullStateToWeb()`). |
| **UI stuck on one mode** | JS `updateFieldValue` mapping issue. | Ensure JS updates *all* HTML IDs for a given WPF ID (Rule #2). |
| **WPF changes don't sync to HTML** | Field watchers not set up. | Add `PropertyChanged` subscribers for `RegisterItemViewModel` fields (Rule #5). |
| **Composite property shows wrong value** | Using `value` instead of `selectedIndex`. | Check if field uses index mapping and use `element.selectedIndex` (Rule #6). |

---

## 6. Recent Improvements (2026-01-16)

### Dynamic Dropdown Synchronization
**Problem**: HTML dropdowns had hardcoded options, causing maintenance issues when chip definitions changed.

**Solution**: 
1. Broadcast `ItemList` metadata from WPF to HTML
2. Use JavaScript `populateDropdown()` to dynamically create `<option>` elements
3. Remove all hardcoded options from HTML

**Example**:
```csharp
// WPF: Include ItemList in broadcast
var state = new Dictionary<string, object?>
{
    ["Field0D06"] = Field0D06?.Field?.NumericValue,
    ["Field0D06List"] = Field0D06?.Field?.ItemList?.Select((item, idx) => new { index = idx, value = item?.ToString() }).ToList()
};
```

```javascript
// JavaScript: Populate dropdown on state update
if (fields.Field0D06List) {
    populateDropdown('modulation-bit', fields.Field0D06List);
}
```

### Bidirectional Synchronization Fix
**Issue**: Only HTML → WPF worked. WPF → HTML didn't sync because field value changes weren't detected.

**Fix**: Implemented field watchers (Rule #5) to subscribe to `Field.PropertyChanged` events.

**Impact**: Full bidirectional sync now working for all Output Driver fields.

---

## 7. Simplification & Automation (2026-01-17)

### Data-Driven Synchronization
**Problem**: Manual `switch` statements and dictionary mapping in C# and JS were brittle and redundant.
**Solution**:
1. **Generic JS**: `speedcurve.js` does NOT contain field names. It iterates over whatever the server sends.
2. **Registry Pattern**: `M8322caViewModel` uses `_webFieldMap` to register fields once.
3. **Convention over Configuration**: Matching IDs (PascalCase) eliminates 90% of glue code.

**New Workflow**:
1. Add property to ViewModel: `[ObservableProperty] public int MyField;`
2. Register in C#: `RegisterSync(nameof(MyField), () => MyField);`
3. Add to HTML: `<input id="MyField" />`
4. **Done.** No other changes needed.

## 7. Reference Implementation: M8322CA Output Driver

For a complete working example, see:
- **Backend**: `ViewModels/M8322caViewModel.cs` (lines 893-918, 643-690)
- **Frontend**: `wwwroot/m8322ca_interface_new.js` (lines 94-101, 509-549)
- **HTML**: `wwwroot/m8322ca_interface_new.html` (Output Driver tab)

**Key Files**:
- `docs/M8322CA_SPEED_CURVE_GUIDE.md` - Section 5: Documents runtime behavior of all M8322 dynamic properties
