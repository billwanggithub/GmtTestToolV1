using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels
{
    public partial class FirmwareUpdateViewModel : ObservableObject
    {
        private readonly IFirmwareUpdateService _firmwareUpdateService;
        private readonly ILogger _logger;
        private readonly IOperationModeService _operationModeService;
        private readonly UsbConnectionViewModel _usbConnectionViewModel;
        private CancellationTokenSource? _updateCts;

        [ObservableProperty]
        private string _firmwarePath = string.Empty;

        [ObservableProperty]
        private int _progress = 0;

        [ObservableProperty]
        private string _statusMessage = "準備就緒";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartUpdateCommand))]
        private bool _isUpdating = false;

        [ObservableProperty]
        private bool _isUpdateSuccess = false;

        [ObservableProperty]
        private bool _isProtect = false;

        [ObservableProperty]
        private bool _isEncoded = true;

        public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;

        public FirmwareUpdateViewModel(
            IFirmwareUpdateService firmwareUpdateService, 
            ILogger logger, 
            IOperationModeService operationModeService,
            UsbConnectionViewModel usbConnectionViewModel)
        {
            _firmwareUpdateService = firmwareUpdateService ?? throw new ArgumentNullException(nameof(firmwareUpdateService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _operationModeService = operationModeService ?? throw new ArgumentNullException(nameof(operationModeService));
            _usbConnectionViewModel = usbConnectionViewModel ?? throw new ArgumentNullException(nameof(usbConnectionViewModel));

            _firmwareUpdateService.ProgressChanged += OnProgressChanged;
            _firmwareUpdateService.StatusChanged += OnStatusChanged;
            
            _operationModeService.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
                {
                    OnPropertyChanged(nameof(IsEngineeringMode));
                }
            };
        }

        private void OnStatusChanged(object? sender, string status)
        {
            // 確保在 UI 執行緒更新
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                StatusMessage = status;
            });
        }

        private void OnProgressChanged(object? sender, int progress)
        {
            // 確保在 UI 執行緒更新
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                Progress = progress;
            });
        }

        [RelayCommand]
        private void BrowseFile()
        {
            string firmwareFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "firmware");
            if (!Directory.Exists(firmwareFolder))
            {
                Directory.CreateDirectory(firmwareFolder);
            }

            var dialog = new OpenFileDialog
            {
                Filter = "Firmware Files (*.bin;*.hex)|*.bin;*.hex|All files (*.*)|*.*",
                Title = "Select Firmware File",
                InitialDirectory = firmwareFolder
            };

            if (dialog.ShowDialog() == true)
            {
                FirmwarePath = dialog.FileName;
                StatusMessage = "已選擇檔案: " + System.IO.Path.GetFileName(FirmwarePath);
            }
        }

        [RelayCommand(CanExecute = nameof(CanStartUpdate))]
        private async Task StartUpdate()
        {
            if (string.IsNullOrEmpty(FirmwarePath))
            {
                StatusMessage = "請先選擇韌體檔案";
                return;
            }

            IsUpdating = true;
            IsUpdateSuccess = false;
            Progress = 0;
            _updateCts = new CancellationTokenSource();

            // 檢查當前是否已經在 Bootloader 模式
            bool isBootMode = _usbConnectionViewModel.ConnectedDeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true;

            try
            {
                // 使用 Task.Run 確保在背景執行緒執行，避免密集運算或同步 IO 導致 UI 卡頓
                await Task.Run(async () => 
                {
                    await _firmwareUpdateService.StartUpdateAsync(FirmwarePath, isBootMode, _updateCts.Token);
                }, _updateCts.Token);

                IsUpdateSuccess = true;
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "更新已取消";
            }
            catch (Exception ex)
            {
                StatusMessage = $"更新失敗: {ex.Message}";
            }
            finally
            {
                IsUpdating = false;
                _updateCts.Dispose();
                _updateCts = null;
            }
        }

        [RelayCommand]
        private async Task EnterBootloader()
        {
            try
            {
                await _firmwareUpdateService.EnterBootloaderAsync();
                StatusMessage = "進入 Bootloader 指令已發送";
            }
            catch (Exception ex)
            {
                StatusMessage = $"操作失敗: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ResetMcuonBootloader()
        {
            try
            {
                await _firmwareUpdateService.ResetMcuAsync();
                StatusMessage = "MCU 重啟指令已發送";
            }
            catch (Exception ex)
            {
                StatusMessage = $"操作失敗: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task EncodeFirmware()
        {
            try
            {
                string firmwareFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "firmware");
                if (!Directory.Exists(firmwareFolder))
                {
                    Directory.CreateDirectory(firmwareFolder);
                }

                var openDialog = new OpenFileDialog
                {
                    Filter = "Firmware Files (*.bin)|*.bin|All files (*.*)|*.*",
                    Title = "選擇要編碼的韌體檔案",
                    InitialDirectory = firmwareFolder
                };

                if (openDialog.ShowDialog() != true)
                    return;

                string sourcePath = openDialog.FileName;
                string sourceDir = Path.GetDirectoryName(sourcePath) ?? firmwareFolder;
                string sourceNameWithoutExt = Path.GetFileNameWithoutExtension(sourcePath);
                string sourceExt = Path.GetExtension(sourcePath);

                var saveDialog = new SaveFileDialog
                {
                    Filter = "Firmware Files (*.bin)|*.bin|All files (*.*)|*.*",
                    Title = "儲存編碼後的韌體檔案",
                    InitialDirectory = sourceDir,
                    FileName = $"{sourceNameWithoutExt}_encoded{sourceExt}"
                };

                if (saveDialog.ShowDialog() != true)
                    return;

                byte[] data = await Task.Run(() => File.ReadAllBytes(sourcePath));

                // XOR 0xFF 編碼（與 FirmwareUpdateService.ApplyXorEncryption 相同邏輯）
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] ^= 0xFF;
                }

                await Task.Run(() => File.WriteAllBytes(saveDialog.FileName, data));

                StatusMessage = $"編碼完成: {Path.GetFileName(saveDialog.FileName)}";
                _logger.Information($"韌體編碼完成: {Path.GetFileName(sourcePath)} → {Path.GetFileName(saveDialog.FileName)}");
            }
            catch (Exception ex)
            {
                StatusMessage = $"編碼失敗: {ex.Message}";
                _logger.Exception("韌體編碼時發生錯誤", ex);
            }
        }

        private bool CanStartUpdate()
        {
            return !IsUpdating && !string.IsNullOrEmpty(FirmwarePath);
        }

        partial void OnFirmwarePathChanged(string value)
        {
            StartUpdateCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand]
        private void CancelUpdate()
        {
            if (IsUpdating && _updateCts != null)
            {
                _updateCts.Cancel();
                StatusMessage = "正在取消...";
            }
        }
    }
}
