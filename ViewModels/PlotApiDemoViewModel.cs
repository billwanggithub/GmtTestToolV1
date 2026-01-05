using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services.Interfaces;
using System;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class PlotApiDemoViewModel : ObservableObject, IDisposable
    {
        private readonly IPlotService _plotService;
        private System.Timers.Timer? _timer;
        private double _time;

        [ObservableProperty]
        private bool _isGenerating;

        public PlotApiDemoViewModel(IPlotService plotService)
        {
            _plotService = plotService;
        }

        [RelayCommand]
        public async Task SetupPlotAsync()
        {
            await _plotService.ClearAllDataAsync();
            await _plotService.AddSignalAsync("API Sine", false);
            await _plotService.AddSignalAsync("API Cosine", true); // Right axis
            await _plotService.SetAutoAxisAsync(true, true);
        }

        [RelayCommand]
        public void StartGeneration()
        {
            if (IsGenerating) return;
            IsGenerating = true;

            _timer = new System.Timers.Timer(50); // 20Hz
            _timer.Elapsed += async (s, e) =>
            {
                double sine = Math.Sin(_time);
                double cosine = Math.Cos(_time) * 1.5;
                
                await _plotService.AddDataPointAsync("API Sine", _time, sine);
                await _plotService.AddDataPointAsync("API Cosine", _time, cosine);
                
                _time += 0.1;
            };
            _timer.Start();
        }

        [RelayCommand]
        public void StopGeneration()
        {
            _timer?.Stop();
            IsGenerating = false;
        }

        [RelayCommand]
        public async Task ClearDataAsync()
        {
            await _plotService.ClearAllDataAsync();
            _time = 0;
        }

        public void Dispose()
        {
            _timer?.Dispose();
        }
    }
}