namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Represents the ViewModel for a specific chip model (e.g., M8322CA, M8421BA).
    /// This corresponds to the actual functional content (Registers, Plots, etc.).
    /// </summary>
    public interface ISpecificChipViewModel
    {
        /// <summary>
        /// Gets the full name of the specific chip (e.g., "M8322CA").
        /// </summary>
        string ChipName { get; }
    }
}
