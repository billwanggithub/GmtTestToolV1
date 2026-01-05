using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class PlotTestViewModel : ObservableObject, IDisposable
    {
        private readonly IPlotService _plotService;

        [ObservableProperty]
        private PlotViewModel _plotVM;

        private bool _isRunning;
        private Task? _dataTask;
        private Random _rand = new Random();
        private double _phase = 0;

        public PlotTestViewModel(PlotViewModel plotVM, IPlotService plotService)
        {
            _plotVM = plotVM;
            _plotService = plotService;
            // SetupDemo() will be called by the View when ready
        }

        public async void SetupDemo()
        {
            // Add some initial signals via API
            await _plotService.AddSignalAsync("Sine Wave", false);
            await _plotService.AddSignalAsync("Cosine Wave", false);
            await _plotService.AddSignalAsync("Random Noise", true); // Right axis

            StartSimulation();
        }

        [RelayCommand]
        public void StartSimulation()
        {
            if (_isRunning) return;
            _isRunning = true;
            _dataTask = Task.Run(DataLoop);
        }

        [RelayCommand]
        public void StopSimulation()
        {
            _isRunning = false;
        }

        private async Task DataLoop()
        {
            while (_isRunning)
            {
                // Simulate acquiring data
                double val1 = Math.Sin(_phase) * 10;
                double val2 = Math.Cos(_phase) * 8;
                double val3 = (_rand.NextDouble() - 0.5) * 50;

                // Use API to push data points
                await _plotService.AddDataPointAsync("Sine Wave", _phase, val1);
                await _plotService.AddDataPointAsync("Cosine Wave", _phase, val2);
                await _plotService.AddDataPointAsync("Random Noise", _phase, val3);

                _phase += 0.1;
                
                await Task.Delay(10); // 100 Hz
            }
        }

        public void Dispose()
        {
            _isRunning = false;
        }
    }
}