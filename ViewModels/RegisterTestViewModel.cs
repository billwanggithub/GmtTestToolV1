using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace GmtTestTool.ViewModels
{
    public partial class RegisterTestViewModel : ObservableObject
    {
        private readonly ILogger _logger;
        private readonly IMessenger _messenger;

        public ObservableCollection<RegisterItemViewModel> TestItems { get; } = new();

        [ObservableProperty]
        private RegisterItemViewModel? _selectedItem;

        public RegisterTestViewModel(ILogger logger, IMessenger messenger)
        {
            _logger = logger;
            _messenger = messenger;
            _logger.Information($"RegisterTestViewModel created. Hash: {this.GetHashCode()}");

            // 訂閱訊息，將暫存器加入測試列表
            _messenger.Register<AddRegisterToTestMessage>(this, (r, m) =>
            {
                AddTestItem(m.Value);
            });
        }

        [RelayCommand]
        private void PasteImage()
        {
            if (System.Windows.Clipboard.ContainsImage())
            {
                var bitmap = System.Windows.Clipboard.GetImage();
                // We'll save it to a temp file since we use ImagePath
                string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pasted_image_{System.Guid.NewGuid()}.png");
                
                using (var fileStream = new System.IO.FileStream(tempPath, System.IO.FileMode.Create))
                {
                    BitmapEncoder encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    encoder.Save(fileStream);
                }

                var newItem = new RegisterItemViewModel
                {
                    Type = RegisterItemViewModel.ItemType.Image,
                    DisplayName = "Pasted Image",
                    ImagePath = tempPath,
                    X = 100,
                    Y = 100,
                    Width = bitmap.Width,
                    Height = bitmap.Height
                };
                TestItems.Add(newItem);
                SelectedItem = newItem;
                _logger.Information($"Pasted image from clipboard saved to: {tempPath}");
            }
        }

        [RelayCommand]
        private void AddImage()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Title = "Select an Image"
            };

            if (dialog.ShowDialog() == true)
            {
                var newItem = new RegisterItemViewModel
                {
                    Type = RegisterItemViewModel.ItemType.Image,
                    DisplayName = System.IO.Path.GetFileName(dialog.FileName),
                    ImagePath = dialog.FileName,
                    X = 50,
                    Y = 50,
                    Width = 200,
                    Height = 150
                };
                TestItems.Add(newItem);
                SelectedItem = newItem;
                _logger.Information($"Added image: {dialog.FileName}");
            }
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
                // If position is not set (0,0), give it a default/random position
                if (item.X == 0 && item.Y == 0)
                {
                    item.X = 10 + (TestItems.Count * 20) % 200;
                    item.Y = 10 + (TestItems.Count * 20) % 200;
                }

                // Set default sizes if not already set
                if (double.IsNaN(item.Width) || item.Width == 0)
                {
                    item.Width = (item.Type == RegisterItemViewModel.ItemType.Image) ? 200 : 250;
                }
                if (double.IsNaN(item.Height) || item.Height == 0)
                {
                    item.Height = (item.Type == RegisterItemViewModel.ItemType.Image) ? 150 : 50;
                }

                TestItems.Add(item);
                SelectedItem = item;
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
