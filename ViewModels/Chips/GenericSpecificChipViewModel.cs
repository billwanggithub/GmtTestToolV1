using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;

namespace GmtTestTool.ViewModels.Chips
{
    public partial class GenericSpecificChipViewModel : ObservableObject, ISpecificChipViewModel
    {
        [ObservableProperty]
        private string _chipName = string.Empty;

        public GenericSpecificChipViewModel(string chipName)
        {
            ChipName = chipName;
        }
        
        // Default constructor for DI/Design time if needed, though we prefer parameterized
        public GenericSpecificChipViewModel() { }
    }
}
