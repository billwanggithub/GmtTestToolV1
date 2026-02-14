using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using ScottPlot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Data
{
    public class PlotService : IPlotService
    {
        private readonly IMessenger _messenger;

        public event EventHandler? PlotWindowClosed;

        public PlotService(IMessenger messenger)
        {
            _messenger = messenger;
        }

        /// <summary>
        /// 觸發 PlotWindowClosed 事件（由 MainViewModel 在視窗關閉時呼叫）
        /// </summary>
        public void RaisePlotWindowClosed()
        {
            PlotWindowClosed?.Invoke(this, EventArgs.Empty);
        }

        public Task AddSignalAsync(string name, bool useRightAxis = false, string? logFilePath = null)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.AddSignal, new AddSignalPayload(name, useRightAxis, logFilePath)));
            return Task.CompletedTask;
        }

        public Task DeleteSignalAsync(string name)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.DeleteSignal, name));
            return Task.CompletedTask;
        }

        public Task AddDataPointAsync(string signalName, double x, double y)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.AddDataPoint, new AddDataPointPayload(signalName, x, y)));
            return Task.CompletedTask;
        }

        public Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.UpdateSignalData, new UpdateSignalDataPayload(signalName, data)));
            return Task.CompletedTask;
        }

        public Task ClearAllDataAsync()
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ClearAllData));
            return Task.CompletedTask;
        }

        public Task ClearSignalDataAsync(string signalName)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ClearSignalData, signalName));
            return Task.CompletedTask;
        }

        public Task ResetZoomAsync()
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ResetZoom));
            return Task.CompletedTask;
        }

        public Task SetAutoAxisAsync(bool autoY = true)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetAutoAxis, new SetAutoAxisPayload(autoY)));
            return Task.CompletedTask;
        }

        public Task SetYAxisLimitsAsync(double? leftMin = null, double? leftMax = null, double? rightMin = null, double? rightMax = null)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetYAxisLimits, new SetYAxisLimitsPayload(leftMin, leftMax, rightMin, rightMax)));
            return Task.CompletedTask;
        }

        public Task ExportImageAsync(string filePath, int width = 800, int height = 600)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ExportImage, new ExportPayload(filePath, width, height)));
            return Task.CompletedTask;
        }

        public Task ExportCsvAsync(string filePath)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ExportCsv, new ExportPayload(filePath)));
            return Task.CompletedTask;
        }

        public Task SetCursorPositionAsync(double x, int cursorIndex = 0)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetCursorPosition, new SetCursorPositionPayload(x, cursorIndex)));
            return Task.CompletedTask;
        }

        public Task SetCursorVisibilityAsync(bool isVisible)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetCursorVisibility, isVisible));
            return Task.CompletedTask;
        }

        public Task SetPrecisionAsync(int axisX = -1, int axisY = -1, int cursorX = -1, int cursorY = -1)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetPrecision, new SetPrecisionPayload(axisX, axisY, cursorX, cursorY)));
            return Task.CompletedTask;
        }

        public Task SetSignalVisibilityAsync(string signalName, bool isVisible)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetSignalVisibility, new SetSignalPropertyPayload(signalName, isVisible)));
            return Task.CompletedTask;
        }

        public Task SetSignalColorAsync(string signalName, string hexColor)
        {
            _messenger.Send(new PlotMessage(PlotCommandType.SetSignalColor, new SetSignalPropertyPayload(signalName, hexColor)));
            return Task.CompletedTask;
        }

        public Task ShowPlotWindowAsync()
        {
            _messenger.Send(new PlotMessage(PlotCommandType.ShowPlotWindow));
            return Task.CompletedTask;
        }
    }
}