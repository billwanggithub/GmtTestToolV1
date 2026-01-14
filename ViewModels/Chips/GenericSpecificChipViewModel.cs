using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.ViewModels.Base;

namespace GmtTestTool.ViewModels.Chips
{
    public partial class GenericSpecificChipViewModel : SpecificChipViewModelBase
    {
        [ObservableProperty]
        private string _internalChipName = string.Empty;

        [ObservableProperty]
        private RegisterViewViewModel? _registerView;

        public override string ChipName => InternalChipName;

        public GenericSpecificChipViewModel(string chipName, RegisterViewViewModel registerView)
        {
            InternalChipName = chipName;
            RegisterView = registerView;
        }
        
        // Default constructor for design time
        public GenericSpecificChipViewModel() 
        {
            // Note: In real app, this should be resolved via DI
        }
    }
}
