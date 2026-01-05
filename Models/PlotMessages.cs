using System.Collections.Generic;
using ScottPlot;

namespace GmtTestTool.Models
{
    public enum PlotCommandType
    {
        AddSignal,
        DeleteSignal,
        AddDataPoint,
        UpdateSignalData,
        ClearAllData,
        ClearSignalData,
        ResetZoom,
        SetAutoAxis,
        SetYAxisLimits,
        ExportImage,
        ExportCsv
    }

    public class PlotMessage
    {
        public PlotCommandType Command { get; }
        public object? Payload { get; }

        public PlotMessage(PlotCommandType command, object? payload = null)
        {
            Command = command;
            Payload = payload;
        }
    }

    public record AddSignalPayload(string Name, bool UseRightAxis, string? LogFilePath);
    public record AddDataPointPayload(string SignalName, double X, double Y);
    public record UpdateSignalDataPayload(string SignalName, IEnumerable<Coordinates> Data);
    public record SetAutoAxisPayload(bool LeftY, bool RightY);
    public record SetYAxisLimitsPayload(double? LeftMin, double? LeftMax, double? RightMin, double? RightMax);
    public record ExportPayload(string FilePath, int Width = 800, int Height = 600);
}
