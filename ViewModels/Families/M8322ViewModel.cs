using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;
using GmtTestTool.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.ObjectModel;

namespace GmtTestTool.ViewModels.Families
{
    public partial class M8322ViewModel : ObservableObject, IChipFamilyViewModel
    {
        private readonly IServiceProvider _serviceProvider;

        public string FamilyName => "M8322";

        [ObservableProperty]
        private ISpecificChipViewModel? _currentChip;

        /// <summary>
        /// Navigation items for the family sidebar (e.g., Registers, Plots, Output).
        /// Currently simplified to load the main M8322CA view.
        /// </summary>
        public ObservableCollection<string> NavigationItems { get; } = new ObservableCollection<string>();

        public M8322ViewModel(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
            
            // Initialize with the default chip (M8322CA)
            SelectChip("M8322CA");
        }

        private void LoadDefaultChip()
        {
            SelectChip("M8322CA");
        }

        public void SelectChip(string chipName)
        {
            // Dispose previous chip if needed to prevent resource leaks and deadlocks
            if (CurrentChip is IDisposable disposableChip)
            {
                disposableChip.Dispose();
            }

            if (chipName.Equals("M8322CA", StringComparison.OrdinalIgnoreCase))
            {
                // Resolve the specific chip ViewModel from DI
                CurrentChip = _serviceProvider.GetRequiredService<M8322caViewModel>();
            }
            else
            {
                // For other chips in this family (e.g. BB), use generic view for now
                CurrentChip = new Chips.GenericSpecificChipViewModel(chipName);
            }
        }

        public void Dispose()
        {
            // Dispose the current chip when the family VM is disposed
            if (CurrentChip is IDisposable disposableChip)
            {
                disposableChip.Dispose();
            }
        }
    }
}
