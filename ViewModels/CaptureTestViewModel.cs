using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Dropdown item for edge polarity selection.
/// </summary>
public record EdgeOption(string Label, int Value)
{
    public override string ToString() => Label;
}

/// <summary>
/// Test GUI ViewModel for standalone capture service testing.
/// Provides UI for all CAP commands + live measurement display.
/// </summary>
public partial class CaptureTestViewModel : ObservableObject, IDisposable
{
    private readonly ICaptureService _captureService;
    private readonly ILogger _logger;
    private bool _disposed;

    /// <summary>
    /// Shared PWM control ViewModel (Singleton, synced with standalone PWM Test window).
    /// </summary>
    public PwmTestViewModel PwmViewModel { get; }

    // --- Common params ---
    [ObservableProperty]
    private int _channel;

    [ObservableProperty]
    private int _poles = 4;

    /// <summary>
    /// Predefined pole counts for dropdown selection (same as MXXXX view).
    /// </summary>
    public int[] AvailablePoles { get; } = [1, 2, 4, 6, 8, 10, 12, 180, 360, 720, 1440];

    // --- Init params ---
    [ObservableProperty]
    private int _prescaler = 95;

    [ObservableProperty]
    private int _period = 999999;

    [ObservableProperty]
    private int _selectedEdgeIndex;

    /// <summary>
    /// Edge dropdown items: Rising (0) / Falling (-1).
    /// </summary>
    public List<EdgeOption> EdgeOptions { get; } =
    [
        new("Rising", 0),
        new("Falling", -1),
    ];

    /// <summary>
    /// The actual edge value derived from the selected dropdown item.
    /// </summary>
    public int Edge => EdgeOptions[SelectedEdgeIndex].Value;

    // --- Run params (with include checkboxes for optional params) ---
    [ObservableProperty]
    private int _mode;

    [ObservableProperty]
    private bool _includeDuty;

    [ObservableProperty]
    private float _duty;

    [ObservableProperty]
    private bool _includeDelay;

    [ObservableProperty]
    private int _delayMs;

    [ObservableProperty]
    private bool _includeVth;

    [ObservableProperty]
    private float _vth = 1.0f;

    // --- Moving average ---
    [ObservableProperty]
    private int _movingAverageSize = 16;

    private readonly Queue<double> _rpmBuffer = new();

    partial void OnMovingAverageSizeChanged(int value)
    {
        if (value < 1) MovingAverageSize = 1;
        // Trim buffer to new size
        while (_rpmBuffer.Count > value)
            _rpmBuffer.Dequeue();
    }

    // --- Live data ---
    [ObservableProperty]
    private double _currentRpm;

    [ObservableProperty]
    private double _voltage;

    [ObservableProperty]
    private double _current;

    [ObservableProperty]
    private uint _lastPeriod;

    [ObservableProperty]
    private uint _lastWidth;

    [ObservableProperty]
    private int _lastChannel = -1;

    [ObservableProperty]
    private int _measurementCount;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private bool _isSubscribed;

    public CaptureTestViewModel(ICaptureService captureService, ILogger logger, PwmTestViewModel pwmViewModel)
    {
        _captureService = captureService ?? throw new ArgumentNullException(nameof(captureService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        PwmViewModel = pwmViewModel ?? throw new ArgumentNullException(nameof(pwmViewModel));
        _captureService.MeasurementDataReceived += OnMeasurementDataReceived;
    }

    [RelayCommand]
    private async Task Start()
    {
        try
        {
            await _captureService.InitAsync(Channel, Prescaler, Period, Edge);
            await Task.Delay(100);
            await _captureService.SetPoleAsync(Channel, GetCapturePoles(Poles));
            await Task.Delay(100);
            var cmd = BuildRunCommand();
            await _captureService.RunAsync(cmd);
            IsSubscribed = _captureService.IsSubscribed;
            StatusMessage = $"Start Capture ch{Channel} OK";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Start failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Start failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task Run()
    {
        try
        {
            var cmd = BuildRunCommand();
            await _captureService.RunAsync(cmd);
            IsSubscribed = _captureService.IsSubscribed;
            StatusMessage = $"Sent: {cmd}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Run failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Run failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Convert UI pole selection to hardware pole value.
    /// Values &gt;= 180 represent encoder resolution (PPR) and are divided by 180.
    /// </summary>
    private int GetCapturePoles(int selectedPoles)
        => selectedPoles >= 180 ? selectedPoles / 180 : selectedPoles;

    /// <summary>
    /// Build CAP:run command string based on checked parameters.
    /// Format: CAP:run[:mode[:ch[:duty[:delay[:vth]]]]]
    /// Channel always comes from Common params. Other params are positional —
    /// stops appending at the first unchecked parameter.
    /// </summary>
    private string BuildRunCommand()
    {
        // Mode and Channel are always included
        var cmd = $"CAP:run:{Mode}:{Channel}";
        if (!IncludeDuty) return cmd;
        cmd += $":{Duty}";
        if (!IncludeDelay) return cmd;
        cmd += $":{DelayMs}";
        if (!IncludeVth) return cmd;
        cmd += $":{Vth}";
        return cmd;
    }

    [RelayCommand]
    private async Task Stop()
    {
        try
        {
            await _captureService.StopAndUnsubscribeAsync(Channel);
            IsSubscribed = _captureService.IsSubscribed;
            _rpmBuffer.Clear();
            CurrentRpm = 0;
            StatusMessage = $"Stop Capture {Channel}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Stop failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Stop failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task Init()
    {
        try
        {
            await _captureService.InitAsync(Channel, Prescaler, Period, Edge);
            StatusMessage = $"Init Capture {Channel} OK";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Init failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Init failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task SetPole()
    {
        try
        {
            var hwPoles = GetCapturePoles(Poles);
            await _captureService.SetPoleAsync(Channel, hwPoles);
            StatusMessage = $"pole = {hwPoles} (selected: {Poles})";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Set pole failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Set pole failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task SetEdge()
    {
        try
        {
            await _captureService.SetEdgeAsync(Channel, Edge);
            StatusMessage = $"Set ch {Channel} edge = {Edge}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Set edge failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Set edge failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task StartSelfTest()
    {
        try
        {
            await _captureService.StartSelfTestAsync();
            IsSubscribed = _captureService.IsSubscribed;
            StatusMessage = "Self-test started";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Self-test start failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Self-test start failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task StopSelfTest()
    {
        try
        {
            await _captureService.StopSelfTestAsync();
            IsSubscribed = _captureService.IsSubscribed;
            _rpmBuffer.Clear();
            CurrentRpm = 0;
            StatusMessage = "Self-test stopped";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Self-test stop failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Self-test stop failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ToggleSubscribe()
    {
        if (_captureService.IsSubscribed)
        {
            _captureService.UnsubscribeMeasurementData();
            StatusMessage = "Unsubscribed";
        }
        else
        {
            var success = _captureService.SubscribeMeasurementData();
            StatusMessage = success ? "Subscribed" : "Subscribe failed (HID unavailable)";
        }
        IsSubscribed = _captureService.IsSubscribed;
    }

    private void OnMeasurementDataReceived(object? sender, CaptureData data)
    {
        MeasurementCount++;
        LastPeriod = data.Period;
        LastWidth = data.Width;
        LastChannel = data.Channel;
        Voltage = data.BusVoltage / 1000.0;
        Current = data.ShuntVoltage / 1000.0;

        if (data.IsNoSignal)
        {
            _rpmBuffer.Clear();
            CurrentRpm = 0;
            return;
        }

        // RPM = 60 * 1_000_000 / period (at 1 us tick resolution with default prescaler)
        double rpm = 60.0 * 1_000_000 / data.Period;

        _rpmBuffer.Enqueue(rpm);
        while (_rpmBuffer.Count > MovingAverageSize)
            _rpmBuffer.Dequeue();

        double avg = 0;
        foreach (var v in _rpmBuffer) avg += v;
        avg /= _rpmBuffer.Count;
        CurrentRpm = Math.Round(avg, 1);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _captureService.MeasurementDataReceived -= OnMeasurementDataReceived;
        _captureService.Dispose();
    }
}
