using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;

namespace GmtTestTool.ViewModels.Chips
{
    public partial class GenericSpecificChipViewModel : ObservableObject, ISpecificChipViewModel
    {
        [ObservableProperty]
        private string _chipName = string.Empty;

        [ObservableProperty]
        private RegisterViewViewModel? _registerView;

        public GenericSpecificChipViewModel(string chipName, RegisterViewViewModel registerView)
        {
            ChipName = chipName;
            RegisterView = registerView;
        }
        
        // Default constructor for design time
        public GenericSpecificChipViewModel() 
        {
            // Note: In real app, this should be resolved via DI
        }
    }
}
