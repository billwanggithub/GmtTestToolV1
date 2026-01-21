using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// PEN (Power Enable) Control ViewModel
    /// Handles IO1/IO2 pin control with configurable timing delays
    /// </summary>
    public partial class PenControlViewModel : ObservableObject
    {
        private readonly GpioPinViewModel _io1Pin;
        private readonly GpioPinViewModel _io2Pin;
        private readonly ILogger? _logger;
        private CancellationTokenSource? _cts;

        public PenControlViewModel(GpioPinViewModel io1Pin, GpioPinViewModel io2Pin, ILogger? logger = null)
        {
            _io1Pin = io1Pin ?? throw new ArgumentNullException(nameof(io1Pin));
            _io2Pin = io2Pin ?? throw new ArgumentNullException(nameof(io2Pin));
            _logger = logger;
        }

        [ObservableProperty]
        private uint _td1Duration = 0u;

        [ObservableProperty]
        private uint _td2Duration = 0u;

        [RelayCommand]
        public async Task SetEnabledAsync(bool value, CancellationToken ct = default)
        {
            // Cancel any existing operation
            _cts?.Cancel();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var operationCt = _cts.Token;

            await ExecutePenOperationAsync(value, operationCt);
        }

        private async Task ExecutePenOperationAsync(bool value, CancellationToken operationCt)
        {
            _logger?.Information($"PEN control: {(value ? "Enabling" : "Disabling")} (Td1: {Td1Duration}ms, Td2: {Td2Duration}ms)");

            try
            {
                if (value)
                {
                    // Enable sequence: IO1 HIGH -> delay(Td1) -> IO2 HIGH
                    _io1Pin.Value = true;
                    await Task.Delay((int)Td1Duration, operationCt);
                    _io2Pin.Value = true;
                }
                else
                {
                    // Disable sequence: IO2 LOW -> delay(Td2) -> IO1 LOW
                    _io2Pin.Value = false;
                    await Task.Delay((int)Td2Duration, operationCt);
                    _io1Pin.Value = false;
                }

                _logger?.Information($"PEN control completed successfully");
            }
            catch (OperationCanceledException)
            {
                _logger?.Information("PEN control operation was cancelled");

                // Rollback to safe state on cancellation
                await RollbackToSafeStateAsync();

                throw; // Re-throw to indicate cancellation to caller
            }
            catch (Exception ex)
            {
                _logger?.Error($"PEN control operation failed: {ex.Message}");

                // Rollback to safe state on error
                await RollbackToSafeStateAsync();

                throw; // Re-throw to allow caller to handle
            }
        }

        private async Task RollbackToSafeStateAsync()
        {
            try
            {
                // Set both pins to LOW (safe state)
                _io2Pin.Value = false;
                _io1Pin.Value = false;

                // Small delay to ensure hardware stability
                await Task.Delay(10);

                _logger?.Information("PEN control rolled back to safe state");
            }
            catch (Exception rollbackEx)
            {
                _logger?.Error($"PEN control rollback failed: {rollbackEx.Message}");
            }
        }

        public void CancelOperation()
        {
            _cts?.Cancel();
        }
    }
}