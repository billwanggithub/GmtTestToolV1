using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class PlotTestViewModel : ObservableObject, IDisposable
    {
        [ObservableProperty]
        private PlotViewModel _plotVM;

        private bool _isRunning;
        private Task? _dataTask;
        private Random _rand = new Random();
        private double _phase = 0;

        public PlotTestViewModel(PlotViewModel plotVM)
        {
            PlotVM = plotVM;
            // SetupDemo() will be called by the View when ready
        }

        public void SetupDemo()
        {
            // Add some initial signals
            PlotVM.AddSignal("Sine Wave", false);
            PlotVM.AddSignal("Cosine Wave", false);
            PlotVM.AddSignal("Random Noise", true); // Right axis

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

                // Update PlotVM on UI Thread
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    PlotVM.AddDataPoint("Sine Wave", _phase, val1);
                    PlotVM.AddDataPoint("Cosine Wave", _phase, val2);
                    PlotVM.AddDataPoint("Random Noise", _phase, val3);
                });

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