# HTML SpeedCurveCcoControl with SignalR Bidirectional Sync

Create an HTML version of the Speed Curve control that runs in an external browser, with real-time bidirectional synchronization to the WPF `RegisterTreeView` via SignalR WebSocket.

## User Review Required

> [!IMPORTANT]
> **Port Selection**: The SignalR server will run on `http://localhost:5050`. Please confirm this port is available, or suggest an alternative.

> [!WARNING]
> **Security Consideration**: The local SignalR server will accept connections from `localhost` only. If you need remote access (e.g., from another machine), additional CORS and authentication configuration is required.

---

## Architecture Overview

```mermaid
graph LR
    subgraph WPF Application
        A[RegisterTreeView] <--> B[M8322caViewModel]
        B <--> C[SpeedCurveWebService]
        C <--> D["SignalR Hub (Kestrel)"]
    end
    
    subgraph External Browser
        E["HTML Page (JS Client)"] <--> D
    end
    
    D -- "WebSocket" --> E
```

**Data Flow**:
1. **WPF → HTML**: Field value changes in `M8322caViewModel` → `SpeedCurveWebService.BroadcastFieldUpdate()` → SignalR Hub → JavaScript `FieldUpdated` event
2. **HTML → WPF**: User edits in HTML → JavaScript `UpdateField()` → SignalR Hub → `SpeedCurveWebService.OnFieldUpdateReceived()` → `M8322caViewModel` → `RegisterTreeView`

---

## Proposed Changes

### 1. Project Dependencies

#### [MODIFY] GmtTestTool.csproj

Add ASP.NET Core SignalR packages:

```xml
<PackageReference Include="Microsoft.AspNetCore.SignalR.Core" Version="1.2.0" />
<PackageReference Include="Microsoft.AspNetCore.Owin" Version="9.0.1" />
```

Add static file hosting for HTML/CSS/JS:

```xml
<ItemGroup>
  <None Update="wwwroot\**">
    <CopyToOutputDirectory>Always</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

---

### 2. SignalR Hub Service

#### [NEW] Services/Infrastructure/SpeedCurveHub.cs

SignalR Hub for bidirectional field synchronization:

```csharp
public class SpeedCurveHub : Hub
{
    // Client → Server: Update field value
    public async Task UpdateField(string fieldId, object value);
    
    // Server → Client: Broadcast field update
    public async Task BroadcastFieldUpdate(string fieldId, object value);
    
    // Server → Client: Broadcast full state
    public async Task BroadcastFullState(Dictionary<string, object> fields);
}
```

---

#### [NEW] Services/Infrastructure/SpeedCurveWebService.cs

Service to manage SignalR server lifecycle and field synchronization:

```csharp
public interface ISpeedCurveWebService : IDisposable
{
    Task StartAsync(int port = 5050);
    Task StopAsync();
    bool IsRunning { get; }
    string ServerUrl { get; }
    
    // WPF → HTML sync
    void BroadcastFieldUpdate(string fieldId, object value);
    void BroadcastFullState(IDictionary<string, object> fields);
    
    // HTML → WPF sync
    event Action<string, object>? OnFieldUpdateReceived;
}
```

---

### 3. HTML Frontend

#### [NEW] wwwroot/speedcurve.html

Main HTML page replicating SpeedCurveCcoControl UI layout.

---

#### [NEW] wwwroot/speedcurve.css

CSS styling matching the WPF control aesthetics (purple labels, yellow readonly fields).

---

#### [NEW] wwwroot/speedcurve.js

JavaScript SignalR client with:
- Connection management (auto-reconnect)
- Field binding to HTML inputs
- Chart rendering using Chart.js (piece-wise linear)

---

### 4. ViewModel Integration

#### [MODIFY] ViewModels/M8322caViewModel.cs

- Inject `ISpeedCurveWebService`
- Subscribe to `OnFieldUpdateReceived` for HTML → WPF sync
- Call `BroadcastFieldUpdate()` when field values change

---

### 5. DI Registration

#### [MODIFY] Helpers/ServiceCollectionExtensions.cs

Register `ISpeedCurveWebService` as Singleton.

---

### 6. UI Integration

#### [MODIFY] Views/MxxxxView.xaml

Add toolbar button "Open Web View" to start server and launch browser.

---

## Field Mapping

| XAML Binding | Field ID | HTML Element |
|--------------|----------|--------------|
| `Field0800` (YP2) | `Field0800` | `<input id="yp2">` |
| `Field0A00` (RP2) | `Field0A00` | `<input id="rp2-field">` |
| `Rpm2Setting` | `Rpm2Setting` | `<span id="rp2-rpm">` (readonly) |
| `RpmSettingCloseLoop` | `RpmSettingCloseLoop` | `<select id="close-loop-rpm">` |
| `Field0700` (Min Duty) | `Field0700` | `<input id="min-duty">` |
| `Field0900` (RP1) | `Field0900` | `<input id="rp1-field">` |
| `Rpm1Setting` | `Rpm1Setting` | `<span id="rp1-rpm">` (readonly) |
| `Field0604` (Shutdown Min) | `Field0604` | `<input id="shutdown-min">` |
| `Field0806` (Shutdown Mode) | `Field0806` | `<select id="shutdown-mode">` |
| `Field0502` (XP1) | `Field0502` | `<input id="xp1">` |
| `Field0600` (XP2) | `Field0600` | `<input id="xp2">` |
| `RunStartPoint` | `RunStartPoint` | `<span id="run-start">` (readonly) |
| `RunStopPoint` | `RunStopPoint` | `<span id="run-stop">` (readonly) |
| `Close2OpenPoint` | `Close2OpenPoint` | `<span id="c2o">` (readonly) |
| `Open2ClosePoint` | `Open2ClosePoint` | `<span id="o2c">` (readonly) |

---

## Verification Plan

### Manual Verification (Recommended)

Since this feature involves UI interaction and external browser, manual testing is most practical:

1. **Start WPF App**: Run `dotnet run` from project directory
2. **Connect Hardware**: Ensure USB device is connected (or use mock mode)
3. **Navigate to M8322CA**: Select M8322CA chip in RegisterTreeView
4. **Launch Web View**: Click "Open Web View" button in toolbar
5. **Verify Connection**:
   - Browser opens `http://localhost:5050/speedcurve.html`
   - Green "Connected" indicator appears
6. **Test WPF → HTML Sync**:
   - Change `YP2 (Field 0x08)` value in RegisterTreeView
   - Verify HTML `yp2` input updates automatically
7. **Test HTML → WPF Sync**:
   - Edit `XP1` field in browser
   - Press Enter or blur input
   - Verify RegisterTreeView `Field 0x05` updates

> [!TIP]
> **Quick Test**: If hardware is unavailable, manually load a chip definition and modify field values directly in the tree.

---

*Document Created: 2026-01-16*
