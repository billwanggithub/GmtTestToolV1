using GmtTestTool.Models;

namespace GmtTestTool.Interfaces;

/// <summary>
/// Standalone capture service for MCU CAP:xxx text commands and measurement data events.
/// Provides a clean API for FG signal measurement (RPM), injectable anywhere via DI.
/// </summary>
public interface ICaptureService : IDisposable
{
    /// <summary>
    /// Fired when a measurement data block is received from the MCU.
    /// </summary>
    event EventHandler<CaptureData>? MeasurementDataReceived;

    /// <summary>
    /// Whether measurement data events are currently subscribed.
    /// </summary>
    bool IsSubscribed { get; }

    /// <summary>
    /// Subscribe to HID measurement data from the transport layer.
    /// Returns true if subscription succeeded, false if transport/parser unavailable.
    /// </summary>
    bool SubscribeMeasurementData();

    /// <summary>
    /// Unsubscribe from HID measurement data.
    /// </summary>
    void UnsubscribeMeasurementData();

    /// <summary>
    /// CAP:init - Initialize capture timer.
    /// </summary>
    /// <param name="channel">0 = TIM2 (PA15), 1 = TIM5 (PA1)</param>
    /// <param name="prescaler">Timer prescaler (default 95 → 1 MHz = 1 us resolution)</param>
    /// <param name="period">Timer auto-reload value / timeout in us (default 999999)</param>
    /// <param name="edge">-1 = falling edge, 0 = rising edge</param>
    Task InitAsync(int channel, int prescaler = 95, int period = 999999, int edge = -1, CancellationToken ct = default);

    /// <summary>
    /// CAP:pole - Set pole number for a channel.
    /// </summary>
    /// <param name="channel">0 or 1</param>
    /// <param name="poleNumber">Number of FG poles per mechanical revolution</param>
    Task SetPoleAsync(int channel, int poleNumber, CancellationToken ct = default);

    /// <summary>
    /// CAP:edge - Set capture edge polarity (live change without re-init).
    /// </summary>
    /// <param name="channel">0 or 1</param>
    /// <param name="edge">0 = rising, -1 = falling</param>
    Task SetEdgeAsync(int channel, int edge, CancellationToken ct = default);

    /// <summary>
    /// Subscribe + send a CAP:run command string (caller builds the parameter list).
    /// </summary>
    Task RunAsync(string runCommand, CancellationToken ct = default);

    /// <summary>
    /// CAP:stop - Stop capture on a channel.
    /// </summary>
    Task StopAsync(int channel, CancellationToken ct = default);

    /// <summary>
    /// CAP:debug - Enable/disable debug trigger pin toggle.
    /// </summary>
    Task SetDebugAsync(int channel, bool enabled, CancellationToken ct = default);

    /// <summary>
    /// CAP:test:start - Start built-in self-test (PWM loopback).
    /// </summary>
    Task StartSelfTestAsync(CancellationToken ct = default);

    /// <summary>
    /// CAP:test:stop - Stop built-in self-test.
    /// </summary>
    Task StopSelfTestAsync(CancellationToken ct = default);

    /// <summary>
    /// Compound: Stop capture on a channel and unsubscribe from measurement data.
    /// </summary>
    Task StopAndUnsubscribeAsync(int channel, CancellationToken ct = default);

    /// <summary>
    /// Compound: Init capture + set pole + subscribe + run.
    /// Convenience API that combines InitAsync, SetPoleAsync, SubscribeMeasurementData, and RunAsync
    /// into a single call with appropriate delays between steps.
    /// </summary>
    /// <param name="channel">0 = TIM2 (PA15), 1 = TIM5 (PA1)</param>
    /// <param name="poles">Number of FG poles per mechanical revolution (already converted)</param>
    /// <param name="edge">0 = rising, -1 = falling</param>
    /// <param name="prescaler">Timer prescaler (default 95 → 1 MHz)</param>
    /// <param name="period">Timer auto-reload / timeout in us (default 999999)</param>
    Task StartCaptureAsync(int channel, int poles, int edge = 0,
        int prescaler = 95, int period = 999999, CancellationToken ct = default);
}
