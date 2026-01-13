using System.Collections.Generic;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Interfaces
{
    /// <summary>
    /// Service for saving and loading register snapshots with optional encryption.
    /// </summary>
    public interface ISnapshotService
    {
        /// <summary>
        /// Saves the snapshot to a plain JSON file.
        /// </summary>
        Task SaveToPlainJsonAsync(string filePath, ChipSnapshotModel snapshot);

        /// <summary>
        /// Saves the snapshot to an encrypted file using AES.
        /// </summary>
        Task SaveToEncryptedAsync(string filePath, ChipSnapshotModel snapshot);

        /// <summary>
        /// Loads the snapshot from a file, automatically detecting if it's encrypted.
        /// Returns both the model and a flag indicating if the file was encrypted.
        /// </summary>
        Task<(ChipSnapshotModel? Model, bool IsEncrypted)> LoadSnapshotAsync(string filePath);

        /// <summary>
        /// Calculates the CRC32 for a list of register entries.
        /// </summary>
        uint CalculateCrc(IEnumerable<RegisterValueEntry> entries);
    }
}
