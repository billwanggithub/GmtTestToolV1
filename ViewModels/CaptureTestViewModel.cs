using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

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

    // --- Init params ---
    [ObservableProperty]
    private int _prescaler = 95;

    [ObservableProperty]
    private int _period = 999999;

    [ObservableProperty]
    private int _edge = -1;

    // --- Run params ---
    [ObservableProperty]
    private int _mode;

    [ObservableProperty]
    private float _duty;

    [ObservableProperty]
    private int _delayMs;

    [ObservableProperty]
    private float _vth = 1.0f;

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
    private async Task Run()
    {
        try
        {
            await _captureService.RunAsync(Channel, Prescaler, Period, Edge, Poles, Mode, Duty, DelayMs, Vth);
            IsSubscribed = _captureService.IsSubscribed;
            PwmViewModel.Duty = Duty;
            StatusMessage = $"Run Capture {Channel} OK";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Run failed: {ex.Message}";
            _logger.Error($"[CaptureTest] Run failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task Stop()
    {
        try
        {
            await _captureService.StopAndUnsubscribeAsync(Channel);
            IsSubscribed = _captureService.IsSubscribed;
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
            await _captureService.SetPoleAsync(Channel, Poles);
            StatusMessage = $"pole = {Poles}";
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
            CurrentRpm = 0;
            return;
        }

        // RPM = 60 * 1_000_000 / period (at 1 us tick resolution with default prescaler)
        double rpm = 60.0 * 1_000_000 / data.Period;
        CurrentRpm = Math.Round(rpm, 1);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _captureService.MeasurementDataReceived -= OnMeasurementDataReceived;
        _captureService.Dispose();
    }
}
