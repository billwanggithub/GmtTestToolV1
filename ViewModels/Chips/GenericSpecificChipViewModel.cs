using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;

namespace GmtTestTool.ViewModels.Chips
{
    public partial class GenericSpecificChipViewModel : SpecificChipViewModelBase
    {
        [ObservableProperty]
        private string _internalChipName = string.Empty;

        public override string ChipName => InternalChipName;

        public GenericSpecificChipViewModel(string chipName, IRegisterViewViewModel registerView)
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
