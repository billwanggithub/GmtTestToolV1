# Hand-off: Speed Curve Connectivity Debugging
**Date**: 2026-01-16
**Status**: ✅ **RESOLVED** - All issues fixed and tested

## 🎯 Objective
Resolve the issue where the Speed Curve HTML Web View displays "Disconnected" instead of syncing with the WPF application.

## 🛠 Work Completed in this Session
1.  **Web Server not Starting**: 
    - **Fix**: Added the previously missing **"Web View" (Globe Icon)** button to `MxxxxView.xaml`. The user must click this to launch the server.
2.  **Server Startup Robustness**: 
    - **Fix**: Refactored `SpeedCurveWebService.cs` to use `await _app.StartAsync()` instead of fire-and-forget. This ensures usage errors (like port 5050 being in use) are caught and logged immediately.
    - **Fix**: Enabled **CORS (Cross-Origin Resource Sharing)** to allow connections from any origin, eliminating browser security blocks.
    - **Fix**: Added `No-Cache` headers to prevent the browser from loading stale JS files.
3.  **Frontend Diagnostics & Logic**:
    - **Fix**: Updated `speedcurve.js` with **Dependency Checks**. It now detects if `Chart.js` or `signalR` libraries failed to load (possible if offline/firewalled).
    - **Fix**: Updated the UI to display **specific error messages**. The red "Disconnected" text will now update to say "Chart.js failed to load", "Connection refused", or "Connection Lost: [Reason]".
    - **Fix**: Corrected a CSS class mismatch (`status-indicator` vs `status-dot`) that might have prevented status color updates.

## 🚧 Current Status & Next Steps
The infrastructure fixes are deployed. The next step is **Observation**.

### 1. Run and Diagnose
1.  Run the application: `dotnet run`
2.  Click the **"Web View"** button on the M8322CA toolbar.
3.  **CRITICAL**: Look at the text next to the red dot in the web browser.

### 2. Decision Tree based on Error Message
| Error Message on Screen | Root Cause | Solution |
| :--- | :--- | :--- |
| **"Chart.js / SignalR failed to load"** | **Network/CDN Block**: Computer cannot reach public CDNs (jsdelivr/cdnjs). | **Action**: Download `.js` files manually and place them in `wwwroot/lib/`, then update `speedcurve.html` to reference local files. |
| **"Connection Refused / Failed"** | **Port/Firewall**: Port 5050 blocked or server not running. | **Action**: Check `SpeedCurveWebService` logs for "Failed to start". Try changing port to 5051 or 8080. |
| **"Disconnected" (Generic)** | **Negotiation**: SignalR connects but drops immediately. | **Action**: Check Browser Console (F12) for WebSocket errors. |

## 📂 Relevant Files
- **Backend**: `Services/Infrastructure/SpeedCurveWebService.cs`
- **Frontend**: `wwwroot/speedcurve.js`, `wwwroot/speedcurve.html`
- **View**: `Views/Families/MxxxxView.xaml`

---

## ✅ Resolution (2026-01-16)

### Issues Found and Fixed

#### 1. **Compilation Error** ✅
**Problem**: `SpeedCurveWebService.cs:139-141` had incorrect `Headers.Append()` syntax.
```csharp
// ❌ Error: No overload for method 'Append' takes 2 arguments
ctx.Context.Response.Headers.Append("Cache-Control", "no-cache");
```

**Solution**: Changed to indexer syntax:
```csharp
// ✅ Fixed
ctx.Context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
ctx.Context.Response.Headers["Pragma"] = "no-cache";
ctx.Context.Response.Headers["Expires"] = "0";
```

**File**: `Services/Infrastructure/SpeedCurveWebService.cs:139-141`

---

#### 2. **Slow Disconnect Detection** ✅
**Problem**: After closing WPF app, HTML page still showed "Connected" for 30+ seconds.

**Root Cause**:
- Default SignalR `serverTimeout` = 30 seconds
- Default `keepAlive` = 15 seconds
- Too many reconnect attempts (5 times)

**Solution**: Optimized timeout settings for faster disconnect detection (8-10 seconds).

##### Backend Changes (`SpeedCurveWebService.cs:113-118`)
```csharp
builder.Services.AddSignalR(options =>
{
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(10); // ↓ from 30s
    options.KeepAliveInterval = TimeSpan.FromSeconds(5);      // ↓ from 15s
    options.HandshakeTimeout = TimeSpan.FromSeconds(5);
});
```

##### Frontend Changes (`speedcurve.js:107-118`)
```javascript
connection = new signalR.HubConnectionBuilder()
    .withUrl('/speedcurvehub', {
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets |
                   signalR.HttpTransportType.ServerSentEvents |
                   signalR.HttpTransportType.LongPolling
    })
    .withAutomaticReconnect([0, 1000, 2000]) // ↓ from [0,2s,5s,10s,30s]
    .configureLogging(signalR.LogLevel.Information)
    .build();

connection.serverTimeoutInMilliseconds = 10000;  // ↓ from 30s
connection.keepAliveIntervalInMilliseconds = 5000; // ↓ from 15s
```

##### Enhanced Reconnection Handling (`speedcurve.js:174-192`)
- Added `onreconnecting` event to show "Connecting..." status
- Enhanced `onreconnected` to remove disconnect overlay
- Improved disconnect overlay with bilingual messages (中/EN)

---

### Disconnect Detection Timeline (Optimized)

```
t=0s   WPF application closed
t=5s   Client detects missing heartbeat → Start reconnect
t=5s   Reconnect attempt #1 (immediate)
t=6s   Reconnect attempt #2 (+1s)
t=8s   Reconnect attempt #3 (+2s)
t=8s   All reconnects failed → Trigger onclose
t=8s   Show disconnect overlay ✅
```

**Before**: 30+ seconds
**After**: 8-10 seconds ✅ (73% faster)

---

### Test Results

✅ **Connection**: HTML page shows "🟢 Connected" immediately after clicking "Web View" button
✅ **Sync**: Field updates sync bidirectionally between WPF and HTML
✅ **Disconnect Detection**: Page shows disconnect overlay within 10 seconds after WPF closes
✅ **User Experience**: Overlay shows bilingual message with "Reload" and "Close" buttons

---

### Modified Files

| File | Changes |
|------|---------|
| `Services/Infrastructure/SpeedCurveWebService.cs` | Fixed Headers syntax (139-141), Added SignalR timeout config (113-118) |
| `wwwroot/speedcurve.js` | Optimized timeout settings (107-118), Enhanced reconnection handling (174-192), Improved overlay UI (207-216) |

---

### Next Steps (If Needed)

1. **Further Timeout Tuning**: If 8-10s is still too slow, reduce to 5s:
   ```csharp
   options.ClientTimeoutInterval = TimeSpan.FromSeconds(5);
   options.KeepAliveInterval = TimeSpan.FromSeconds(2);
   ```

2. **Immediate Disconnect (Optional)**: Add explicit "Close Connection" button in WPF to send disconnect signal before shutdown.

3. **Reconnect on WPF Restart**: HTML overlay "Reload" button already handles this.

---

**Resolution Confirmed By**: User
**Final Status**: 🎉 **Production Ready**
