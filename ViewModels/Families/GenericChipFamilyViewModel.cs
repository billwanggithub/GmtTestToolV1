using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;
using GmtTestTool.ViewModels.Chips;
using System.Collections.ObjectModel;

namespace GmtTestTool.ViewModels.Families
{
    public partial class GenericChipFamilyViewModel : ObservableObject, IChipFamilyViewModel
    {
        [ObservableProperty]
        private string _familyName = string.Empty;

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        public ObservableCollection<string> NavigationItems { get; } = new ObservableCollection<string>();

        public async System.Threading.Tasks.Task SelectChipAsync(string chipName)
        {
            // Dispose previous chip
            if (CurrentChip is System.IDisposable disposableChip)
            {
                disposableChip.Dispose();
            }

            // For generic/testing purposes, we simply create a new generic chip VM
            CurrentChip = new GenericSpecificChipViewModel(chipName);
            
            await System.Threading.Tasks.Task.Yield();
        }

        public void SelectChip(string chipName) => _ = SelectChipAsync(chipName);

        public void Dispose()
        {
            if (CurrentChip is System.IDisposable disposableChip)
            {
                disposableChip.Dispose();
            }
        }
    }
}
