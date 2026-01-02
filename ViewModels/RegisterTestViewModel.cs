using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class RegisterTestViewModel : ObservableObject
    {
        private readonly ILogger _logger;

        public ObservableCollection<RegisterItemViewModel> TestItems { get; } = new();

        [ObservableProperty]
        private RegisterItemViewModel? _selectedItem;

        public RegisterTestViewModel(ILogger logger)
        {
            _logger = logger;
            _logger.Information($"RegisterTestViewModel created. Hash: {this.GetHashCode()}");
        }

        [RelayCommand]
        private void RemoveItem(RegisterItemViewModel? item)
        {
            var itemToRemove = item ?? SelectedItem;
            if (itemToRemove != null && TestItems.Contains(itemToRemove))
            {
                TestItems.Remove(itemToRemove);
                _logger.Information($"Removed item from TestItems: {itemToRemove.DisplayName}. Count: {TestItems.Count}");
            }
        }

        [RelayCommand]
        private async Task ReadRegister(RegisterItemViewModel item)
        {
            if (item?.ReadRegisterCommand != null && item.ReadRegisterCommand.CanExecute(null))
            {
                await item.ReadRegisterCommand.ExecuteAsync(null);
            }
        }

        [RelayCommand]
        private async Task WriteRegister(RegisterItemViewModel item)
        {
            if (item?.WriteRegisterCommand != null && item.WriteRegisterCommand.CanExecute(null))
            {
                await item.WriteRegisterCommand.ExecuteAsync(null);
            }
        }

        public void AddTestItem(RegisterItemViewModel item)
        {
            if (item != null && !TestItems.Contains(item))
            {
                TestItems.Add(item);
                _logger.Information($"Added item to TestItems: {item.DisplayName}. Count: {TestItems.Count}");
            }
        }

        public void AddTestItemByAddress(IEnumerable<RegisterItemViewModel> registerTree, uint address)
        {
            var item = RegisterLookupHelper.FindRegisterViewModelByAddress(registerTree, address);
            if (item != null)
            {
                AddTestItem(item);
            }
            else
            {
                _logger.Warning($"AddTestItemByAddress: Register not found at address 0x{address:X8}");
            }
        }

        public void AddTestFieldByAddressAndName(IEnumerable<RegisterItemViewModel> registerTree, uint address, string fieldName)
        {
            var item = RegisterLookupHelper.FindFieldViewModelByAddressAndName(registerTree, address, fieldName);
            if (item != null)
            {
                AddTestItem(item);
            }
            else
            {
                _logger.Warning($"AddTestFieldByAddressAndName: Field '{fieldName}' not found in register at address 0x{address:X8}");
            }
        }
    }
}
