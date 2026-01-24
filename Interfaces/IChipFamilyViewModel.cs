using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;
using System.Collections.ObjectModel;

namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Represents the ViewModel for a specific chip family (e.g., M8322, M8421).
    /// This acts as a container/controller for the specific chip models within that family.
    /// </summary>
    public interface IChipFamilyViewModel : System.IDisposable, System.ComponentModel.INotifyPropertyChanged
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
        /// Gets the collection of available chips in this family.
        /// </summary>
        ObservableCollection<ChipData> AvailableChips { get; }

        /// <summary>
        /// Gets or sets the currently selected chip.
        /// </summary>
        ChipData? SelectedChip { get; set; }

        /// <summary>
        /// Gets the RegisterViewViewModel for accessing CRC and other register states.
        /// </summary>
        RegisterViewViewModel RegisterView { get; }

        /// <summary>
        /// Gets whether the operation mode is BackDoor or Engineering (non-UserMode).
        /// </summary>
        bool IsBackDoorOrEngineeringMode { get; }

        /// <summary>
        /// Command to save register configuration snapshot.
        /// </summary>
        IAsyncRelayCommand SaveSnapshotCommand { get; }

        /// <summary>
        /// Command to load register configuration snapshot.
        /// </summary>
        IAsyncRelayCommand LoadSnapshotCommand { get; }

        /// <summary>
        /// Command to open the Register View window.
        /// </summary>
        IRelayCommand OpenRegisterViewCommand { get; }

        /// <summary>
        /// 初始化晶片家族:載入晶片定義並執行自動選擇
        /// </summary>
        System.Threading.Tasks.Task InitializeAsync();

        /// <summary>
        /// Selects a specific chip within the family asynchronously.
        /// </summary>
        /// <param name="chipName">The name of the chip to select (e.g., "M8322CA").</param>
        System.Threading.Tasks.Task SelectChipAsync(string chipName);
    }
}
