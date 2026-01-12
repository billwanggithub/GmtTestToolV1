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
            _ = SelectChipAsync("M8322CA");
        }

        public async System.Threading.Tasks.Task SelectChipAsync(string chipName)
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
                
                // 這裡可以加入 M8322caViewModel 的額外初始化等待
                await System.Threading.Tasks.Task.Delay(10);
            }
            else
            {
                // For other chips in this family (e.g. BB), use generic view for now
                CurrentChip = new Chips.GenericSpecificChipViewModel(chipName);
            }
        }

        // 保持同步版本以相容舊代碼 (如果有的話)，但內部導向非同步
        public void SelectChip(string chipName) => _ = SelectChipAsync(chipName);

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
