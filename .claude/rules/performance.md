# Performance & Optimization

## Speed Curve Switching

**Problem**: DataTrigger dynamically creates UserControl → 2-5 second freeze
**Solution**: Pre-create all controls + Visibility toggle (switch time <100ms)
**Reference**: `docs/M8322CA_SPEED_CURVE_GUIDE.md`

## Async Rendering 3 Principles

1. `Refresh()` uses `DispatcherPriority.Background`
2. `OnDataContextChanged` uses `DispatcherPriority.Loaded`
3. Guard flag: `if (!_isInitialized || _isDrawing) return;`

## ScottPlot 5 Module

- **30 FPS throttle** + **Min-Max data decimation**: supports 100K+ points
- **ConcurrentQueue**: thread-safe batch data processing
- **Interaction**: cursor ON → left-click snap (200px), right-click pan; cursor OFF → left-click pan, right-click box zoom
- **Zoom**: scroll = horizontal zoom, Ctrl+scroll = vertical zoom, manual zoom auto-disables Y-axis auto-fit
- **Speed curves**: piece-wise linear (polyline) display, not smooth curves

## I2C Parameter Sync

Cross-view sync: Register View ↔ `I2cConfigService` ↔ I2C Test View
- Subscribe `ConfigChanged` event, use `sender` param + `_isUpdatingFromService` flag to prevent circular notifications
- I2C device address: prefer Peripheral-defined `Address`, else default `0x90`/`0x91`
