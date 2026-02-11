using System;
using System.Globalization;

namespace GmtTestTool.Helpers;

/// <summary>
/// Parses chip name entries that may contain an I2C address override.
/// Format: "ChipName" or "ChipName:0xAddress" where address is 7-bit hex.
/// </summary>
public static class ChipNameParser
{
    /// <summary>
    /// Parses a chip name entry like "G8202P:0x48" into chip name and optional 7-bit address override.
    /// </summary>
    /// <param name="entry">Chip name entry, e.g. "G8202P" or "G8202P:0x48"</param>
    /// <returns>Tuple of (chipName, addressOverride7Bit). addressOverride7Bit is null if not specified or invalid.</returns>
    public static (string ChipName, byte? AddressOverride7Bit) Parse(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return (entry, null);

        var colonIndex = entry.IndexOf(':');
        if (colonIndex < 0)
            return (entry, null);

        var chipName = entry[..colonIndex];
        var addressPart = entry[(colonIndex + 1)..].Trim();

        if (string.IsNullOrEmpty(chipName) || string.IsNullOrEmpty(addressPart))
            return (chipName.Length > 0 ? chipName : entry, null);

        try
        {
            // Support "0x48" or "0X48" prefix
            if (addressPart.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                addressPart = addressPart[2..];

            if (byte.TryParse(addressPart, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address))
            {
                // Validate 7-bit address range (0x00 - 0x7F)
                if (address <= 0x7F)
                    return (chipName, address);
            }
        }
        catch
        {
            // Gracefully fall back to no override
        }

        return (chipName, null);
    }
}
