namespace GmtTestTool.Models;

/// <summary>
/// Typed record for MCU capture measurement data.
/// Replaces raw tuple from HidReportParser.MeasurementDataReceived.
/// </summary>
/// <param name="Period">FG period in timer ticks (1 us @ prescaler=95)</param>
/// <param name="Width">FG pulse width in timer ticks</param>
/// <param name="BusVoltage">Supply voltage in millivolts</param>
/// <param name="ShuntVoltage">Current in milliamps</param>
/// <param name="TimeMs">Timestamp with channel tag in upper nibble</param>
public record CaptureData(uint Period, uint Width, ushort BusVoltage, short ShuntVoltage, uint TimeMs)
{
    /// <summary>
    /// Channel number decoded from upper nibble of TimeMs.
    /// 0xA = CH0, 0xB = CH1, otherwise -1 (unknown).
    /// </summary>
    public int Channel => ((int)(TimeMs >> 28)) switch { 0xA => 0, 0xB => 1, _ => -1 };

    /// <summary>
    /// Timestamp in milliseconds (lower 28 bits of TimeMs).
    /// </summary>
    public uint TimestampMs => TimeMs & 0x0FFFFFFF;

    /// <summary>
    /// True if the period indicates no signal (timeout or very low RPM).
    /// </summary>
    public bool IsNoSignal => Period == 0xFFFFFFFF || Period >= 1_000_000;
}
