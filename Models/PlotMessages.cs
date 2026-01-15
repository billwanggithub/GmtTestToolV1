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
        ExportCsv,
        SetCursorPosition,
        SetCursorVisibility,
        SetPrecision,
        SetSignalVisibility,
        SetSignalColor,
        ShowPlotWindow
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
    public record SetAutoAxisPayload(bool AutoY);
    public record SetYAxisLimitsPayload(double? LeftMin, double? LeftMax, double? RightMin, double? RightMax);
    public record ExportPayload(string FilePath, int Width = 800, int Height = 600);
    public record SetCursorPositionPayload(double X, int CursorIndex);
    public record SetPrecisionPayload(int AxisX, int AxisY, int CursorX, int CursorY);
    public record SetSignalPropertyPayload(string SignalName, object Value);

    public static class CursorFormatStrings
    {
        public const string CoordinatesFormat = "{0:N4}, {1:N1}"; // X, Y
        public const string CrossLineLabelFormat = "C{0}"; // C0, C1
        public const string AnnotationFormat = "{0:N4}, {1:N1}\nC0: {2:N4}, {3:N1}\nC1: {4:N4}, {5:N1}\n\u0394X: {6:N4}\n\u0394Y: {7:N1}"; // \u0394 is Delta
    }
}
