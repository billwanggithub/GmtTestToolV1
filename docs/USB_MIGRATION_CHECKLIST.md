# USB Architecture Migration Checklist

> 📚 **Documentation Index**: See [USB_DOCUMENTATION_INDEX.md](USB_DOCUMENTATION_INDEX.md) for all USB-related documentation.

This document provides a step-by-step guide for migrating from the original USB architecture to the simplified version.

## Pre-Migration Checklist

- [ ] **Review**: Read `USB_ARCHITECTURE_SIMPLIFICATION.md`
- [ ] **Backup**: Ensure all code is committed to version control
- [ ] **Tests**: Run existing tests to establish baseline
- [ ] **Dependencies**: Verify all USB-dependent code locations

## Migration Options

### Option A: Immediate Full Migration (Recommended for new projects)
### Option B: Gradual Migration (Recommended for existing projects)
### Option C: Parallel Running (For testing/validation)

---

## Option A: Immediate Full Migration

### Step 1: Replace Original Files

```bash
# Backup originals (already done)
# UsbDeviceManager.cs.backup
# UsbHidTransport.cs.backup
# UsbCdcTransport.cs.backup
# HidDeviceInstance.cs (keep for now)

# Rename simplified versions to original names
mv Services/Infrastructure/UsbDeviceManager.Simplified.cs Services/Infrastructure/UsbDeviceManager.cs
mv Services/Infrastructure/HidDeviceInstance.Simplified.cs Services/Infrastructure/HidDeviceInstance.cs
mv Services/Hardware/UsbHidTransport.Simplified.cs Services/Hardware/UsbHidTransport.cs
mv Services/Hardware/UsbCdcTransport.Simplified.cs Services/Hardware/UsbCdcTransport.cs
```

### Step 2: Update Class Names

Search and replace in all simplified files:
- `HidDeviceInstanceSimplified` → `HidDeviceInstance`
- `UsbDeviceManagerSimplified` → `UsbDeviceManager`
- `UsbHidTransportSimplified` → `UsbHidTransport`
- `UsbCdcTransportSimplified` → `UsbCdcTransport`

### Step 3: Update DI Registrations

No changes needed - class names are the same after rename.

### Step 4: Build and Test

```bash
dotnet build
dotnet test
```

### Step 5: Cleanup

```bash
# Remove backup files after verification
rm Services/Infrastructure/UsbDeviceManager.cs.backup
rm Services/Hardware/UsbHidTransport.cs.backup
rm Services/Hardware/UsbCdcTransport.cs.backup
```

---

## Option B: Gradual Migration

### Phase 1: Add New Infrastructure (Week 1)

- [ ] Register new services in DI:
  ```csharp
  // In ServiceCollectionExtensions.cs
  services.AddSingleton<HidAuthenticator>();
  services.AddTransient<HidReportReader>();
  services.AddSingleton<UsbConnectionManager>();
  services.AddSingleton<UsbDeviceMonitor>();
  ```

- [ ] Build to ensure no compilation errors
- [ ] Run tests to ensure nothing broken

### Phase 2: Migrate UsbHidTransport (Week 2)

- [ ] Update DI registration:
  ```csharp
  services.AddTransient<ITransportLayer, UsbHidTransportSimplified>();
  ```

- [ ] Update services that inject `ITransportLayer`:
  - No code changes needed (interface unchanged)

- [ ] Test HID communication:
  - [ ] I2C over HID
  - [ ] UART over HID
  - [ ] Firmware update

### Phase 3: Migrate UsbCdcTransport (Week 3)

- [ ] Update DI registration:
  ```csharp
  services.AddTransient<UsbCdcTransportSimplified>();
  ```

- [ ] Update services that inject `UsbCdcTransport`:
  ```csharp
  // Old
  public UartOverCdcService(UsbCdcTransport transport, ...)

  // New
  public UartOverCdcService(UsbCdcTransportSimplified transport, ...)
  ```

- [ ] Test CDC communication:
  - [ ] UART over CDC
  - [ ] Serial port operations

### Phase 4: Migrate UsbDeviceManager (Week 4)

- [ ] Update DI registration:
  ```csharp
  services.AddSingleton<UsbDeviceManagerSimplified>();
  ```

- [ ] Update all services that inject `UsbDeviceManager`:
  ```csharp
  // Old
  public MyService(UsbDeviceManager manager, ...)

  // New
  public MyService(UsbDeviceManagerSimplified manager, ...)
  ```

- [ ] Files to update:
  - [ ] `ViewModels/UsbConnectionViewModel.cs`
  - [ ] `Services/Hardware/HardwareControlService.cs`
  - [ ] `Services/Hardware/UartOverHidService.cs`
  - [ ] `Services/Hardware/I2cOverHidService.cs`
  - [ ] `Services/Infrastructure/HardwareInitializationService.cs`
  - [ ] Any test files

- [ ] Test full USB workflow:
  - [ ] Device scanning
  - [ ] Connection/disconnection
  - [ ] Auto-detection
  - [ ] Global monitoring

### Phase 5: Cleanup (Week 5)

- [ ] Remove `.backup` files
- [ ] Remove original simplified files (`.Simplified.cs`)
- [ ] Rename simplified classes to original names
- [ ] Update documentation
- [ ] Run full test suite
- [ ] Performance testing

---

## Option C: Parallel Running

### Setup

Keep both implementations:

```csharp
// In ServiceCollectionExtensions.cs

// Original (for comparison/fallback)
services.AddSingleton<UsbDeviceManager>();
services.AddTransient<ITransportLayer, UsbHidTransport>();

// Simplified (for testing)
services.AddSingleton<UsbDeviceManagerSimplified>();
services.AddTransient<UsbHidTransportSimplified>();
```

### Testing Strategy

1. **A/B Testing**:
   - Use feature flag to switch between implementations
   - Compare performance metrics
   - Validate functionality parity

2. **Gradual Rollout**:
   - Start with 10% traffic to simplified
   - Monitor for issues
   - Gradually increase to 100%

---

## Verification Checklist

### Functionality Tests

- [ ] **USB Scanning**
  - [ ] Scan finds all devices
  - [ ] Filter list works correctly
  - [ ] UI updates properly

- [ ] **Connection**
  - [ ] Manual connect succeeds
  - [ ] Authentication works
  - [ ] Boot mode protection active
  - [ ] Logging toggle works

- [ ] **Auto-Detection**
  - [ ] Detects device plug-in
  - [ ] Progress window appears
  - [ ] Auto-connect succeeds
  - [ ] Multiple device handling

- [ ] **Disconnection**
  - [ ] Manual disconnect works
  - [ ] Device removal detected
  - [ ] Resources cleaned up
  - [ ] No memory leaks

- [ ] **Communication**
  - [ ] I2C read/write
  - [ ] UART send/receive
  - [ ] Flash data transfer
  - [ ] Mixed data packets

- [ ] **Background Reading**
  - [ ] HID reports parsed correctly
  - [ ] Queues function properly
  - [ ] No CPU spinning
  - [ ] Clean shutdown

- [ ] **Monitoring**
  - [ ] Plug detection works
  - [ ] Unplug detection works
  - [ ] Multiple device monitoring
  - [ ] No false positives

### Performance Tests

- [ ] **Memory**
  - [ ] Connection memory usage acceptable
  - [ ] No memory leaks over time
  - [ ] Proper disposal of resources

- [ ] **CPU**
  - [ ] Idle CPU usage low
  - [ ] No polling loops
  - [ ] Event-driven operation

- [ ] **Latency**
  - [ ] Command response time unchanged
  - [ ] No added overhead
  - [ ] Timeout handling correct

### Integration Tests

- [ ] **Register Operations**
  - [ ] Read single register
  - [ ] Write single register
  - [ ] Batch operations
  - [ ] Auto-verify

- [ ] **Firmware Update**
  - [ ] Flash data transfer
  - [ ] Boot mode handling
  - [ ] Progress reporting
  - [ ] Error recovery

- [ ] **Multi-Window**
  - [ ] Multiple register views
  - [ ] Shared connection
  - [ ] Event synchronization

## Rollback Plan

If issues are discovered:

### Immediate Rollback (< 1 hour)

```bash
# Restore backups
cp Services/Infrastructure/UsbDeviceManager.cs.backup Services/Infrastructure/UsbDeviceManager.cs
cp Services/Hardware/UsbHidTransport.cs.backup Services/Hardware/UsbHidTransport.cs
cp Services/Hardware/UsbCdcTransport.cs.backup Services/Hardware/UsbCdcTransport.cs

# Rebuild
dotnet build

# Restore service registrations
# (revert ServiceCollectionExtensions.cs changes)
```

### Partial Rollback

Revert individual components while keeping others:
- Rollback only transport layer
- Rollback only device manager
- Keep new helper services

## Post-Migration Tasks

- [ ] Update CLAUDE.md with new architecture
- [ ] Update PROJECT_STATUS.md
- [ ] Update CHANGELOG.md
- [ ] Create architecture diagram
- [ ] Update developer onboarding docs
- [ ] Share knowledge with team

## Common Issues and Solutions

### Issue: Compilation Errors

**Solution**: Ensure all type name updates are complete. Use IDE's "Find All References" to locate all usages.

### Issue: Runtime NullReferenceException

**Solution**: Check DI registrations. Ensure all new services are registered with correct lifetime.

### Issue: Background Reading Not Working

**Solution**: Verify `StartBackgroundReading()` is called after connection. Check `EnableBackgroundReading` config.

### Issue: Device Not Detected

**Solution**: Ensure `UsbDeviceMonitor` is started. Check filter device list in `usbconfig.json`.

### Issue: Timeout Exceptions

**Solution**: Verify `DefaultTimeoutMs` in `BaseTransport`. Adjust if hardware requires longer timeouts.

## Support

For issues during migration:
1. Check this checklist
2. Review `USB_ARCHITECTURE_SIMPLIFICATION.md`
3. Examine backup files for comparison
4. Check git history for recent changes

---

**Migration Status**: ☐ Not Started | ☐ In Progress | ☐ Complete | ☐ Verified

**Date Started**: ____________

**Date Completed**: ____________

**Verified By**: ____________
