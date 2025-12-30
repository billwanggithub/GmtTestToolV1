using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class RegisterTestViewModel : ObservableObject
    {
        private readonly ILogger _logger;

        public ObservableCollection<RegisterItemViewModel> TestItems { get; } = new();

        public RegisterTestViewModel(ILogger logger)
        {
            _logger = logger;
            _logger.Information($"RegisterTestViewModel created. Hash: {this.GetHashCode()}");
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
    }
}
