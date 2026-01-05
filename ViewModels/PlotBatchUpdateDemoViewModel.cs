using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Interfaces;
using ScottPlot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// 展示如何使用 UpdateSignalDataAsync API 在即時數據應用中進行批次更新。
    /// 模擬從 DMA 或高速 Buffer 一次性讀取多個點的情境。
    /// </summary>
    public partial class PlotBatchUpdateDemoViewModel : ObservableObject, IDisposable
    {
        private readonly IPlotService _plotService;
        private readonly ILogger _logger;
        private System.Timers.Timer? _timer;
        private double _phase = 0;
        private readonly List<Coordinates> _localBuffer = new();
        private readonly Random _rand = new();

        [ObservableProperty]
        private bool _isSimulating;

        [ObservableProperty]
        private int _bufferCount;

        public PlotBatchUpdateDemoViewModel(IPlotService plotService, ILogger logger)
        {
            _plotService = plotService;
            _logger = logger;
        }

        [RelayCommand]
        public async Task StartBatchSimulationAsync()
        {
            if (IsSimulating) return;
            
            _logger.Information("批次更新示範：正在啟動...");
            // 1. 初始化訊號
            await _plotService.AddSignalAsync(PlotConstants.BatchUpdateDemoSignal, useRightAxis: false);
            
            lock (_localBuffer)
            {
                _localBuffer.Clear();
                _phase = 0;
            }
            
            IsSimulating = true;

            // 2. 啟動定時器，模擬每 100ms 進來一批數據
            _timer?.Stop();
            _timer?.Dispose();
            _timer = new System.Timers.Timer(PlotConstants.BatchDemoUpdateIntervalMs);
            _timer.Elapsed += OnTimerTick;
            _timer.AutoReset = true;
            _timer.Start();
        }

        [RelayCommand]
        public void StopBatchSimulation()
        {
            IsSimulating = false;
            _timer?.Stop();
        }

        private async void OnTimerTick(object? sender, ElapsedEventArgs e)
        {
            if (!IsSimulating) return;

            List<Coordinates> dataSnapshot;
            
            // 3. 模擬產生一批數據 (例如 250 個點)
            lock (_localBuffer)
            {
                for (int i = 0; i < PlotConstants.BatchDemoPointsPerTick; i++)
                {
                    double x = _phase;
                    double y = Math.Sin(_phase) * 5 + (_rand.NextDouble() - 0.5) * 2;
                    _localBuffer.Add(new Coordinates(x, y));
                    _phase += 0.01;
                }

                // 4. 更新本地緩衝區 (模擬滑動視窗)
                if (_localBuffer.Count > 20000)
                {
                    _localBuffer.RemoveRange(0, PlotConstants.BatchDemoPointsPerTick);
                }

                // 建立快照以安全傳遞給 API
                dataSnapshot = _localBuffer.ToList();
                BufferCount = dataSnapshot.Count;
            }

            // 5. 呼叫批次更新 API (傳遞快照)
            _logger.Information($"批次更新示範：推送 {dataSnapshot.Count} 個點");
            await _plotService.UpdateSignalDataAsync(PlotConstants.BatchUpdateDemoSignal, dataSnapshot);
        }

        [RelayCommand]
        public async Task ClearAllDataAsync()
        {
            _logger.Information("批次更新示範：透過 API 清空所有數據");
            await _plotService.ClearAllDataAsync();
            
            lock (_localBuffer)
            {
                _localBuffer.Clear();
                BufferCount = 0;
            }
        }

        public void Dispose()
        {
            _timer?.Stop();
            _timer?.Dispose();
        }
    }
}
