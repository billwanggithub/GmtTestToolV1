using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ScottPlot;

namespace GmtTestTool.Services.Interfaces
{
    public interface IPlotService
    {
        /// <summary>
        /// 繪圖視窗被關閉時觸發
        /// </summary>
        event EventHandler? PlotWindowClosed;
        Task AddSignalAsync(string name, bool useRightAxis = false, string? logFilePath = null);
        Task DeleteSignalAsync(string name);
        Task AddDataPointAsync(string signalName, double x, double y);
        Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data);
        Task ClearAllDataAsync();
        Task ClearSignalDataAsync(string signalName);
        Task ResetZoomAsync();
        Task SetAutoAxisAsync(bool autoY = true);
        Task SetYAxisLimitsAsync(double? leftMin = null, double? leftMax = null, double? rightMin = null, double? rightMax = null);
        Task ExportImageAsync(string filePath, int width = 800, int height = 600);
        Task ExportCsvAsync(string filePath);
        
        // New Features
        Task SetCursorPositionAsync(double x, int cursorIndex = 0);
        Task SetCursorVisibilityAsync(bool isVisible);
        Task SetPrecisionAsync(int axisX = -1, int axisY = -1, int cursorX = -1, int cursorY = -1);
        Task SetSignalVisibilityAsync(string signalName, bool isVisible);
        Task SetSignalColorAsync(string signalName, string hexColor);
        Task ShowPlotWindowAsync();
    }
}