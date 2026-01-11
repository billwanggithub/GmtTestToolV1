using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// 繪圖模組測試工作台的 ViewModel
    /// 負責產生模擬數據並透過 API 驅動繪圖顯示
    /// </summary>
    public partial class PlotTestViewModel : ObservableObject, IDisposable
    {
        private readonly IPlotService _plotService;
        private readonly Random _rand = new();
        
        private bool _isRunning;
        private Task? _dataTask;
        private double _phase = 0;

        [ObservableProperty]
        private PlotViewModel _plotVM;

        [ObservableProperty]
        private PlotBatchUpdateDemoViewModel _batchDemo;

        /// <summary>
        /// 建構函式：注入所需 VM 與服務
        /// </summary>
        public PlotTestViewModel(PlotViewModel plotVM, IPlotService plotService, PlotBatchUpdateDemoViewModel batchDemo)
        {
            _plotVM = plotVM;
            _plotService = plotService;
            _batchDemo = batchDemo;
            // SetupDemo() will be called by the View when ready
        }

        /// <summary>
        /// 初始化示範環境 (由 View 載入後觸發)
        /// </summary>
        public async void SetupDemo()
        {
            // 透過 API 初始化訊號配置
            await _plotService.AddSignalAsync(PlotConstants.SignalSine, useRightAxis: false);
            await _plotService.AddSignalAsync(PlotConstants.SignalCosine, useRightAxis: false);
            await _plotService.AddSignalAsync(PlotConstants.SignalNoise, useRightAxis: true);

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

        // =========================================================
        // New API Test Commands
        // =========================================================

        [RelayCommand]
        public async Task TestCursorApi()
        {
            // Toggle Visibility
            await _plotService.SetCursorVisibilityAsync(true);
            
            // Move Cursor 0 to specific X (e.g., current phase - 1.0)
            await _plotService.SetCursorPositionAsync(_phase - 1.0, 0);
            
            // Move Cursor 1 to specific X
            await _plotService.SetCursorPositionAsync(_phase - 0.5, 1);
        }

        [RelayCommand]
        public async Task TestPrecisionApi()
        {
            // Set high precision
            await _plotService.SetPrecisionAsync(axisX: 4, axisY: 4, cursorX: 5, cursorY: 5);
        }

        [RelayCommand]
        public async Task TestResetPrecision()
        {
            // Reset to defaults
            await _plotService.SetPrecisionAsync(axisX: 1, axisY: 1, cursorX: 2, cursorY: 2);
        }

        [RelayCommand]
        public async Task TestSignalApi()
        {
            // Toggle Noise Visibility
            await _plotService.SetSignalVisibilityAsync(PlotConstants.SignalNoise, false);
            
            // Change Sine Color to Red
            await _plotService.SetSignalColorAsync(PlotConstants.SignalSine, "#FF0000");
        }

        [RelayCommand]
        public async Task TestSignalApiReset()
        {
             // Restore
             await _plotService.SetSignalVisibilityAsync(PlotConstants.SignalNoise, true);
             // Restore Sine Color (Standard Blue-ish or let it cycle? Hard to know original, just setting to Green)
             await _plotService.SetSignalColorAsync(PlotConstants.SignalSine, "#1F77B4");
        }

        /// <summary>
        /// 數據產生主循環 (完全解耦，僅與 API 通訊)
        /// </summary>
        private async Task DataLoop()
        {
            while (_isRunning)
            {
                // 1. 根據常數計算模擬數值
                double valSine = Math.Sin(_phase) * PlotConstants.SineAmplitude;
                double valCosine = Math.Cos(_phase) * PlotConstants.CosineAmplitude;
                double valNoise = (_rand.NextDouble() - 0.5) * PlotConstants.NoiseScale;

                // 2. 直接透過全域 API 推送數據，不需 InvokeAsync (Service 內部已處理)
                await _plotService.AddDataPointAsync(PlotConstants.SignalSine, _phase, valSine);
                await _plotService.AddDataPointAsync(PlotConstants.SignalCosine, _phase, valCosine);
                await _plotService.AddDataPointAsync(PlotConstants.SignalNoise, _phase, valNoise);

                // 3. 更新相位並等待
                _phase += PlotConstants.DefaultPhaseStep;
                await Task.Delay(PlotConstants.DefaultSimulationIntervalMs);
            }
        }

        public void Dispose()
        {
            _isRunning = false;
            BatchDemo.StopBatchSimulation(); // 明確停止批次模擬
            BatchDemo.Dispose();
            
            // 結束時徹底清除所有訊號與數據
            _plotService.ClearAllDataAsync();
        }
    }
}