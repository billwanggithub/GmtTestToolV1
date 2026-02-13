using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.Services;

/// <summary>
/// Standalone capture service for MCU CAP:xxx text commands.
/// Sends plain text commands (no UART:setb wrapping) terminated with \n.
/// Uses shared UartChannelLock to prevent command interleaving.
/// </summary>
public class CaptureService : ICaptureService
{
    private readonly ITransportLayer _transport;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _lock;
    private HidReportParser? _subscribedParser;
    private bool _disposed;

    public bool IsSubscribed => _subscribedParser != null;

    public event EventHandler<CaptureData>? MeasurementDataReceived;

    public CaptureService(ITransportLayer transport, ILogger logger, UartChannelLock uartChannelLock)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _lock = (uartChannelLock ?? throw new ArgumentNullException(nameof(uartChannelLock))).Lock;
    }

    public bool SubscribeMeasurementData()
    {
        var hidTransport = _transport as UsbHidTransport;
        var parser = hidTransport?.CurrentDevice?.ReportParser;
        if (parser == null)
        {
            _logger.Warning("[Capture] Cannot subscribe: HID parser unavailable");
            return false;
        }

        // Unsubscribe from any previous parser (Snapshot pattern)
        var oldParser = _subscribedParser;
        if (oldParser != null)
            oldParser.MeasurementDataReceived -= OnRawMeasurementData;

        parser.MeasurementDataReceived += OnRawMeasurementData;
        _subscribedParser = parser;
        _logger.Debug("[Capture] Subscribed to measurement data");
        return true;
    }

    public void UnsubscribeMeasurementData()
    {
        var parser = _subscribedParser; // Snapshot pattern
        if (parser != null)
        {
            parser.MeasurementDataReceived -= OnRawMeasurementData;
            _subscribedParser = null;
            _logger.Debug("[Capture] Unsubscribed from measurement data");
        }
    }

    public async Task InitAsync(int channel, int prescaler = 95, int period = 999999, int edge = -1, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await InitAsyncCore(channel, prescaler, period, edge, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task InitAsyncCore(int channel, int prescaler, int period, int edge, CancellationToken ct)
    {
        var cmd = $"CAP:init:{channel}:{prescaler}:{period}:{edge}\n";
        await _transport.SendCommandAsync(cmd, false, ct);
        _logger.Information($"[Capture] Init ch{channel} prescaler={prescaler} period={period} edge={edge}");
    }

    public async Task SetPoleAsync(int channel, int poleNumber, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await SetPoleAsyncCore(channel, poleNumber, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SetPoleAsyncCore(int channel, int poleNumber, CancellationToken ct)
    {
        var cmd = $"CAP:pole:{channel}:{poleNumber}\n";
        await _transport.SendCommandAsync(cmd, false, ct);
        _logger.Information($"[Capture] Set pole ch{channel} = {poleNumber}");
    }

    public async Task SetEdgeAsync(int channel, int edge, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var cmd = $"CAP:edge:{channel}:{edge}\n";
            await _transport.SendCommandAsync(cmd, false, ct);
            _logger.Information($"[Capture] Set edge ch{channel} = {edge}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task RunAsync(string runCommand, CancellationToken ct = default)
    {
        // Subscribe first (outside lock - no transport command)
        SubscribeMeasurementData();

        await _lock.WaitAsync(ct);
        try
        {
            var cmd = runCommand.EndsWith('\n') ? runCommand : runCommand + "\n";
            await _transport.SendCommandAsync(cmd, false, ct);
            _logger.Information($"[Capture] {cmd.TrimEnd()}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task StopAsync(int channel, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var cmd = $"CAP:stop:{channel}\n";
            await _transport.SendCommandAsync(cmd, false, ct);
            _logger.Information($"[Capture] Stop ch{channel}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task SetDebugAsync(int channel, bool enabled, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var cmd = $"CAP:debug:{channel}:{(enabled ? 1 : 0)}\n";
            await _transport.SendCommandAsync(cmd, false, ct);
            _logger.Information($"[Capture] Debug ch{channel} = {enabled}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task StartSelfTestAsync(CancellationToken ct = default)
    {
        SubscribeMeasurementData();

        await _lock.WaitAsync(ct);
        try
        {
            await _transport.SendCommandAsync("CAP:test:start\n", false, ct);
            _logger.Information("[Capture] Self-test started");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task StopSelfTestAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await _transport.SendCommandAsync("CAP:test:stop\n", false, ct);
            _logger.Information("[Capture] Self-test stopped");
        }
        finally
        {
            _lock.Release();
        }

        UnsubscribeMeasurementData();
    }

    public async Task StopAndUnsubscribeAsync(int channel, CancellationToken ct = default)
    {
        await StopAsync(channel, ct);
        UnsubscribeMeasurementData();
    }

    public async Task StartCaptureAsync(int channel, int poles, int edge = 0,
        int prescaler = 95, int period = 999999, CancellationToken ct = default)
    {
        // Init + SetPole under a single lock acquisition
        await _lock.WaitAsync(ct);
        try
        {
            await InitAsyncCore(channel, prescaler, period, edge, ct);
            await Task.Delay(100, ct);
            await SetPoleAsyncCore(channel, poles, ct);
        }
        finally
        {
            _lock.Release();
        }

        await Task.Delay(100, ct);

        // Subscribe + Run (RunAsync acquires its own lock)
        await RunAsync($"CAP:run:0:{channel}", ct);
    }

    private void OnRawMeasurementData(object? sender, (uint Period, uint Width, ushort BusVoltage, short ShuntVoltage, uint TimeMs) data)
    {
        var captureData = new CaptureData(data.Period, data.Width, data.BusVoltage, data.ShuntVoltage, data.TimeMs);
        MeasurementDataReceived?.Invoke(this, captureData);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnsubscribeMeasurementData();
    }
}
