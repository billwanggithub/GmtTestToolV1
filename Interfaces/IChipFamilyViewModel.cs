namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Represents the ViewModel for a specific chip family (e.g., M8322, M8421).
    /// This acts as a container/controller for the specific chip models within that family.
    /// </summary>
    public interface IChipFamilyViewModel : System.IDisposable
    {
        /// <summary>
        /// Gets the name of the chip family (e.g., "M8322").
        /// </summary>
        string FamilyName { get; }

        /// <summary>
        /// Gets the current specific chip ViewModel.
        /// </summary>
        ISpecificChipViewModel? CurrentChip { get; }

        /// <summary>
        /// Selects a specific chip within the family asynchronously.
        /// </summary>
        /// <param name="chipName">The name of the chip to select (e.g., "M8322CA").</param>
        System.Threading.Tasks.Task SelectChipAsync(string chipName);
    }
}
