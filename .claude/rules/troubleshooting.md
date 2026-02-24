# Troubleshooting Guide

Full troubleshooting: [TROUBLESHOOTING_GUIDE.md](../../docs/TROUBLESHOOTING_GUIDE.md)

| Symptom | Quick Fix | Docs |
|---------|-----------|------|
| Operation mode not persistent | Registry cache not initialized → Initialize before getting any service | See coding-standards.md |
| Startup hang (RegistryCache) | Logger circular dependency → lazy init + Debug.WriteLine | CHANGELOG.md 2026-02-04 |
| Startup hang (LoggerService) | OperationModeService circular dependency → InitializeModeSubscription() deferred | CHANGELOG.md 2026-02-04 |
| Startup hang (legacy) | Logger + Task.WaitAll → use Debug.WriteLine | [OPT-4 Fix](../../docs/OPT4_DEADLOCK_FIX.md) |
| **PGM loop stuck at A4** | SendRawUartByteAsync re-lock → use SendRawUartByteAsyncCore | [Deadlock Fix](../../docs/MXXXX_DEADLOCK_FIX_SENDRAWUARTBYTEASYNC.md) |
| 30+ duplicate log lines | Standalone mode disable cache: `_chipModelCacheService = null` | [LOG-VERBOSITY-FIX](../../docs/LOG_VERBOSITY_FIX_2026-01-29.md) |
| Crash on disconnect | TOCTOU error → use Snapshot Pattern | [Thread Safety](../../docs/archive/THREAD_SAFETY_FIX_USBDEVICEMANAGER.md) |
| AutoVerify failure | Add 10ms delay: `await Task.Delay(10, token)` | Line ~3150 |
| Progress dialog overlap | SemaphoreSlim re-lock → use "Core" pattern | [OPT-6 Fix](../../docs/OPT6_CONFIGURATION_ARCHITECTURE.md) |
| UI freeze 2-5s | DataTrigger dynamic creation → pre-create + Visibility | [Perf Fix](../../docs/M8322CA_SPEED_CURVE_GUIDE.md) |
| I2C address out of sync | Not using config service → inject I2cConfigService | [OPT-6 Guide](../../docs/OPT6_CONFIGURATION_ARCHITECTURE.md) |
| GXXXX multi-chip wrong I2C addr | `SyncSettingsToHardwareService()` overwrites → standalone mode skip DeviceAddress sync | CHANGELOG.md 2026-02-04 |
| Decrypt File can't decrypt Save Config | AES key length mismatch (128 vs 256) → unify to `PadRight(16).Substring(0, 16)` | CHANGELOG.md 2026-02-24 |
