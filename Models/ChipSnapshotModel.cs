using System;
using System.Collections.Generic;

namespace GmtTestTool.Models
{
    /// <summary>
    /// Represents a data model for register configuration snapshots.
    /// </summary>
    public class ChipSnapshotModel
    {
        // Unique identification tag for the chip
        public string ChipTag { get; set; } = string.Empty;

        // Display name of the chip at the time of saving
        public string ChipName { get; set; } = string.Empty;

        // Operation mode at the time of saving
        public OperationMode SavedMode { get; set; }

        // Timestamp when the snapshot was created
        public DateTime Timestamp { get; set; } = DateTime.Now;

        // CRC32 checksum for the register values (excluding backdoor registers)
        public uint RegisterCrc { get; set; }

        // APP version at the time of saving
        public string AppVersion { get; set; } = string.Empty;

        // Firmware version at the time of saving
        public string FirmwareVersion { get; set; } = string.Empty;

        // Chip-specific attributes (e.g., version, status)
        public Dictionary<string, string> Attributes { get; set; } = new();

        // Extended attributes for specific chip families (dynamic types)
        public Dictionary<string, object?> ExtendedAttributes { get; set; } = new();

        // List of register values
        public List<RegisterValueEntry> Registers { get; set; } = new();
    }

    /// <summary>
    /// Represents a single register value entry.
    /// </summary>
    public class RegisterValueEntry
    {
        public string Name { get; set; } = string.Empty;
        public uint Address { get; set; }
        public uint Value { get; set; }
        public uint Size { get; set; } = 8; // Default to 8 bits

        /// <summary>Trim 遮罩（用於 CRC 計算時遮蔽出廠校準位元，null 表示不遮罩）</summary>
        public uint? TrimMask { get; set; }
    }
}
