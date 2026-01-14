using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Defines an interface for chip ViewModels to extend the snapshot save/load process
    /// with their own specific attributes and post-load actions.
    /// </summary>
    public interface IChipSnapshotExtender
    {
        /// <summary>
        /// Gets the chip-specific attributes to be saved in the snapshot.
        /// </summary>
        /// <returns>A dictionary of attribute keys and values.</returns>
        IDictionary<string, object?> GetExtendedAttributes();

        /// <summary>
        /// Applies the loaded chip-specific attributes to the ViewModel.
        /// </summary>
        /// <param name="attributes">The dictionary of attributes loaded from the snapshot.</param>
        void ApplyExtendedAttributes(IDictionary<string, object?> attributes);

        /// <summary>
        /// Performs actions after the register values and extended attributes have been applied.
        /// This is often used for UI updates or hardware synchronization.
        /// </summary>
        Task OnPostLoadActionAsync();
    }
}
