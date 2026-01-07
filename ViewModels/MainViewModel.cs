using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Windows;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views;
using GmtTestTool.Helpers;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// 負責應用程式級別的協調和視窗管理
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly RegisterViewViewModel _registerViewViewModel;
    private readonly UsbConnectionViewModel _usbConnectionViewModel;
    private readonly IOperationModeService _operationModeService;
    private readonly GmtTestTool.Services.Interfaces.IPlotService _plotService;
    private readonly IHardwareInitializationService _hardwareInitializationService;
    private readonly GmtTestTool.Services.Interfaces.ISnapshotService _snapshotService;
    private readonly CommunityToolkit.Mvvm.Messaging.IMessenger _messenger;
    
    [ObservableProperty]
    private PlotViewModel _plotVM;

    private ConsoleWindow? _consoleWindow;
    private ChipsEditorWindow? _chipsEditorWindow;
    private UsbConnectionWindow? _usbConnectionWindow;
    private I2cTestWindow? _i2cTestWindow;
    private HidTestWindow? _hidTestWindow;
        private UartTestWindow? _uartTestWindow;
        private PwmTestWindow? _pwmTestWindow;
        private GpioTestWindow? _gpioTestWindow;
        private FirmwareUpdateWindow? _firmwareUpdateWindow;
        private RegisterViewWindow? _registerViewWindow;
        private PlotTestWindow? _plotTestWindow;
        private M8322caTestWindow? _m8322caTestWindow;

    private bool _isCheckingFirmware = false;

    [ObservableProperty]
    private string _windowTitle = "GMT Test Tool";

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public MainViewModel(ILogger logger, 
                        IServiceProvider serviceProvider, 
                        RegisterViewViewModel registerViewViewModel, 
                        UsbConnectionViewModel usbConnectionViewModel,
                        IOperationModeService operationModeService,
                        GmtTestTool.Services.Interfaces.IPlotService plotService,
                        IHardwareInitializationService hardwareInitializationService,
                        GmtTestTool.Services.Interfaces.ISnapshotService snapshotService,
                        PlotViewModel plotVM,
                        CommunityToolkit.Mvvm.Messaging.IMessenger messenger)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _registerViewViewModel = registerViewViewModel;
        _usbConnectionViewModel = usbConnectionViewModel;  // 注入後立即初始化，觸發 USB 自動掃描
        _operationModeService = operationModeService;
        _plotService = plotService;
        _hardwareInitializationService = hardwareInitializationService;
        _snapshotService = snapshotService;
        _plotVM = plotVM;
        _messenger = messenger;

        UpdateEncryptionUiState();
    }

    /// <summary>
    /// 是否啟用快照加密 (AES)
    /// </summary>
    [ObservableProperty]
    private bool _isSnapshotEncryptionEnabled = true;

    /// <summary>
    /// 加密 CheckBox 的顯示狀態 (UserMode 下隱藏)
    /// </summary>
    [ObservableProperty]
    private Visibility _encryptionCheckBoxVisibility = Visibility.Collapsed;

    /// <summary>
    /// 更新加密 UI 狀態 (UserMode 強制加密且隱藏 CheckBox)
    /// </summary>
    private void UpdateEncryptionUiState()
    {
        if (_operationModeService.CurrentMode == OperationMode.UserMode)
        {
            // UserMode: 強制加密，隱藏 CheckBox
            IsSnapshotEncryptionEnabled = true;
            EncryptionCheckBoxVisibility = Visibility.Collapsed;
        }
        else
        {
            // 非 UserMode: 顯示 CheckBox，保留當前選擇 (或預設)
            EncryptionCheckBoxVisibility = Visibility.Visible;
        }
    }

    /// <summary>
    /// 執行啟動流程：USB 自動偵測 -> 檢查韌體版本 -> 硬體初始化 -> 載入 Chip JSON 檔案
    /// </summary>
    public async Task PerformStartupFlowAsync()
    {
        _logger.Debug("開始執行啟動流程...");

        // 步驟 1: USB 自動偵測 (等待 UsbConnectionViewModel 的初始偵測完成)
        _logger.Information("步驟 1: 正在執行 USB 自動偵測...");
        await _usbConnectionViewModel.InitialDetectionTask;
        
        // 步驟 2: 檢查韌體版本 (如果已連接)
        if (UsbIsConnected)
        {
            _logger.Information("步驟 2: 正在檢查韌體版本...");
            
            // 等待韌體版本號 (最多等待 2 秒)
            int waitCount = 0;
            while (string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion) && waitCount < 20)
            {
                await Task.Delay(100);
                waitCount++;
            }

            if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
            {
                await CheckForFirmwareUpdateAsync();
            }
            else
            {
                _logger.Warning("步驟 2: 無法獲取韌體版本號，跳過檢查");
            }
        }
        else
        {
            _logger.Information("步驟 2: 跳過韌體版本檢查 (未連接裝置)");
        }

        // 步驟 3: 硬體初始化 (僅在 Normal 模式連線下執行)
        if (UsbIsConnected)
        {
            _logger.Information("步驟 3: 正在執行硬體初始化序列...");
            try
            {
                await _hardwareInitializationService.InitializeHardwareAsync();
                _logger.Notice("步驟 3: 硬體初始化序列執行成功");
            }
            catch (Exception ex)
            {
                _logger.Error($"步驟 3: 硬體初始化失敗: {ex.Message}");
            }
        }
        else
        {
            _logger.Information("步驟 3: 跳過硬體初始化 (未連接裝置)");
        }

        // 步驟 4: 載入 Chip JSON 檔案
        _logger.Debug("步驟 4: 正在載入 Chip JSON 檔案...");
        await InitializeRegisterViewAsync();

        _logger.Information("啟動流程完成。");
    }

    #region Snapshot Commands

    [RelayCommand]
    public async Task SaveSnapshotAsync()
    {
        try
        {
            var snapshot = _registerViewViewModel.GetSnapshotData();
            if (snapshot.Registers.Count == 0)
            {
                MessageBox.Show("目前沒有暫存器數據可供儲存。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 計算 CRC
            snapshot.RegisterCrc = _snapshotService.CalculateCrc(snapshot.Registers);

            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = GlobalConstants.SNAPSHOT_FILE_FILTER,
                FileName = $"Snapshot_{snapshot.ChipTag}_{DateTime.Now:yyyyMMdd_HHmmss}"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                // 依據 IsSnapshotEncryptionEnabled 決定儲存方式
                // UserMode 下已強制設為 true，且 CheckBox 隱藏
                if (IsSnapshotEncryptionEnabled)
                {
                    await _snapshotService.SaveToEncryptedAsync(saveFileDialog.FileName, snapshot);
                }
                else
                {
                    await _snapshotService.SaveToPlainJsonAsync(saveFileDialog.FileName, snapshot);
                }

                _logger.Information($"暫存器快照已儲存至：{saveFileDialog.FileName}");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"儲存快照失敗：{ex.Message}");
            MessageBox.Show($"儲存失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    public async Task LoadSnapshotAsync()
    {
        try
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = GlobalConstants.SNAPSHOT_FILE_FILTER
            };

            if (openFileDialog.ShowDialog() == true)
            {
                var snapshot = await _snapshotService.LoadSnapshotAsync(openFileDialog.FileName);
                if (snapshot == null)
                {
                    MessageBox.Show("無法載入快照檔案，格式不正確或解密失敗。", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 安全檢查
                bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;
                bool isEncrypted = !openFileDialog.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

                if (isUserMode && !isEncrypted)
                {
                    MessageBox.Show(GlobalConstants.ERR_SNAPSHOT_USER_MODE_ENCRYPTED_REQUIRED, "安全警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Chip Tag 比對
                if (snapshot.ChipTag != _registerViewViewModel.SelectedChip?.Name)
                {
                    if (isUserMode)
                    {
                        MessageBox.Show(GlobalConstants.ERR_SNAPSHOT_MODE_MISMATCH, "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    else
                    {
                        // Engineering/Backdoor Mode: 自動切換
                        _logger.Information(string.Format(GlobalConstants.MSG_SNAPSHOT_AUTO_SWITCHING, snapshot.ChipName));
                        
                        // 尋找晶片
                        var targetChip = _registerViewViewModel.AvailableChips.FirstOrDefault(c => c.Name == snapshot.ChipTag);
                        if (targetChip != null)
                        {
                            _registerViewViewModel.SelectedChip = targetChip;
                            // 等待一小段時間讓 UI 樹建立
                            await _registerViewViewModel.WaitForLoadAsync();
                        }
                        else
                        {
                            MessageBox.Show($"找不到對應的晶片定義：{snapshot.ChipTag}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }
                    }
                }

                // 套用數值
                _registerViewViewModel.ApplySnapshotData(snapshot);

                // CRC 驗證
                uint currentCrc = _snapshotService.CalculateCrc(snapshot.Registers);
                if (currentCrc != snapshot.RegisterCrc)
                {
                    MessageBox.Show(GlobalConstants.ERR_SNAPSHOT_CRC_MISMATCH, "校驗警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    _logger.Information("快照載入成功，CRC 校驗通過。");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"載入快照失敗：{ex.Message}");
            MessageBox.Show($"載入失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion


    /// <summary>
    /// 初始化暫存器檢視器 (由 MainWindow 載入後呼叫)
    /// </summary>
    public async Task InitializeRegisterViewAsync()
    {
        _registerViewViewModel.MainViewModel = this;
        await _registerViewViewModel.InitializeAsync();
    }

    private void UpdateWindowTitle()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string appVersionStr = $"v{version?.Major}.{version?.Minor}.{version?.Build}.{version?.Revision}";
        string baseTitle = $"GMT Test Tool {appVersionStr}";
        
        if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
        {
            WindowTitle = $"{baseTitle} - FW: {_usbConnectionViewModel.FirmwareVersion}";
        }
        else
        {
            WindowTitle = baseTitle;
        }
    }

    [RelayCommand]
    private void ToggleBackDoorMode()
    {
        if (_operationModeService.CurrentMode == OperationMode.BackDoorMode)
        {
            _operationModeService.CurrentMode = OperationMode.UserMode;
        }
        else
        {
            _operationModeService.CurrentMode = OperationMode.BackDoorMode;
        }
        UpdateEncryptionUiState();
    }

    [RelayCommand]
    private void ToggleEngineeringMode()
    {
        if (_operationModeService.CurrentMode == OperationMode.EngineeringMode)
        {
            _operationModeService.CurrentMode = OperationMode.UserMode;
        }
        else
        {
            _operationModeService.CurrentMode = OperationMode.EngineeringMode;
        }
        UpdateEncryptionUiState();
    }

    private EncryptionMethod _selectedEncryptionMethod = EncryptionMethod.XOR;

    /// <summary>
    /// 目前選用的加密模式 (僅存於記憶體，重啟後恢復預設)
    /// </summary>
    public EncryptionMethod SelectedEncryptionMethod
    {
        get => _selectedEncryptionMethod;
        set
        {
            if (_selectedEncryptionMethod != value)
            {
                _selectedEncryptionMethod = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsAesMethodSelected));
                OnPropertyChanged(nameof(IsXorMethodSelected));
                _logger.Information($"加密模式已切換為: {value}");
            }
        }
    }

    public bool IsAesMethodSelected
    {
        get => SelectedEncryptionMethod == EncryptionMethod.AES;
        set { if (value) SelectedEncryptionMethod = EncryptionMethod.AES; }
    }

    public bool IsXorMethodSelected
    {
        get => SelectedEncryptionMethod == EncryptionMethod.XOR;
        set { if (value) SelectedEncryptionMethod = EncryptionMethod.XOR; }
    }

    /// <summary>
    /// 是否啟用日誌加密 (綁定至 Registry)
    /// </summary>
    public bool IsLogEncryptionEnabled
    {
        get
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                var val = key?.GetValue(GlobalConstants.Security.RegValue_EnableLogEncryption);
                return val == null || (int)val != 0;
            }
            catch
            {
                return true;
            }
        }
        set
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue(GlobalConstants.Security.RegValue_EnableLogEncryption, value ? 1 : 0);
                
                // 同步更新 LoggerService 快取
                _logger.IsEncryptionEnabled = value;
                OnPropertyChanged();
                _logger.Information($"日誌加密狀態已變更為: {(value ? "啟用" : "停用")}");
            }
            catch (Exception ex)
            {
                _logger.Error($"無法儲存日誌加密設定: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 手動加密檔案命令
    /// </summary>
    [RelayCommand]
    private async Task EncryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("log", $"選擇要加密的原始檔案 ({SelectedEncryptionMethod})");
        if (string.IsNullOrEmpty(inputFile)) return;

        string? outputFile = FileHelper.ShowSaveFileDialog("enc", "選擇加密後的儲存路徑", Path.GetFileNameWithoutExtension(inputFile) + ".enc");
        if (string.IsNullOrEmpty(outputFile)) return;

        try
        {
            if (SelectedEncryptionMethod == EncryptionMethod.XOR)
            {
                byte[] data = await Task.Run(() => File.ReadAllBytes(inputFile));
                byte[] encrypted = FileHelper.Xor(data);
                await File.WriteAllBytesAsync(outputFile, encrypted);
            }
            else
            {
                await Task.Run(() => FileHelper.EncryptFile(inputFile, outputFile));
            }

            CustomMessageBox.Show($"{SelectedEncryptionMethod} 加密成功！", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
            _logger.Information($"{SelectedEncryptionMethod} 檔案加密成功: {inputFile} -> {outputFile}");
        }
        catch (Exception ex)
        {
            _logger.Error($"加密失敗: {ex.Message}");
            CustomMessageBox.Show($"加密失敗: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 手動解密檔案命令
    /// </summary>
    [RelayCommand]
    private async Task DecryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("log", $"選擇要解密的檔案 ({SelectedEncryptionMethod})");
        if (string.IsNullOrEmpty(inputFile)) return;

        string? outputFile = FileHelper.ShowSaveFileDialog("log", "選擇解密後的儲存路徑", Path.GetFileNameWithoutExtension(inputFile) + "_dec.log");
        if (string.IsNullOrEmpty(outputFile)) return;

        try
        {
            bool success = false;

            if (SelectedEncryptionMethod == EncryptionMethod.XOR)
            {
                byte[] encryptedData = await Task.Run(() => File.ReadAllBytes(inputFile));
                byte[] decryptedData = FileHelper.Xor(encryptedData);
                await File.WriteAllBytesAsync(outputFile, decryptedData);
                success = true;
            }
            else
            {
                success = await Task.Run(() => FileHelper.DecryptFile(inputFile, outputFile));
            }

            if (success)
            {
                CustomMessageBox.Show($"{SelectedEncryptionMethod} 解密成功！", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
                _logger.Information($"{SelectedEncryptionMethod} 檔案解密成功: {inputFile} -> {outputFile}");
            }
            else
            {
                CustomMessageBox.Show("解密失敗，請檢查模式選擇、金鑰或檔案格式。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"解密錯誤: {ex.Message}");
            CustomMessageBox.Show($"解密錯誤: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    public string OperationModeStatusText => _operationModeService.ModeStatusText;

    /// <summary>
    /// 載入檔案（轉發到 RegisterViewViewModel）
    /// </summary>
    [RelayCommand]
    private void LoadFile()
    {
        _registerViewViewModel.LoadFileCommand.Execute(null);
    }

    #region 命令

    /// <summary>
    /// 打開暫存器檢視器窗口
    /// </summary>
    [RelayCommand]
    private void OpenRegisterView()
    {
        if (_registerViewWindow == null || !_registerViewWindow.IsLoaded)
        {
            _registerViewWindow = _serviceProvider.GetRequiredService<RegisterViewWindow>();
            _registerViewWindow.Show();
            _logger.Information("暫存器檢視器窗口已開啟");
        }
        else
        {
            _registerViewWindow.Activate();
            if (_registerViewWindow.WindowState == WindowState.Minimized)
                _registerViewWindow.WindowState = WindowState.Normal;
        }
    }

    /// <summary>
    /// 打開控制台窗口
    /// </summary>
    [RelayCommand]
    private void OpenConsole()
    {
        if (_consoleWindow == null || !_consoleWindow.IsLoaded)
        {
            // 從 DI 容器獲取 ConsoleWindow
            _consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();

            _consoleWindow.Closed += (s, e) =>
            {
                _logger.Information("控制台窗口已關閉");
                _consoleWindow = null;
            };
            _consoleWindow.Show();

            // 測試訊息
            _logger.Notice("控制台已啟動");
            _logger.Debug("日誌系統已就緒，所有除錯訊息將顯示在此");
        }
        else
        {
            _consoleWindow.Activate();
        }
    }

    /// <summary>
    /// 取得控制台窗口（供其他地方使用）
    /// </summary>
    public ConsoleWindow? GetConsoleWindow() => _consoleWindow;

    /// <summary>
    /// 關閉所有子視窗（主視窗關閉時呼叫）
    /// </summary>
    public void CloseAllChildWindows()
    {
        _consoleWindow?.Close();
        _chipsEditorWindow?.Close();
        _usbConnectionWindow?.Close();
        _i2cTestWindow?.Close();
                    _hidTestWindow?.Close();
                    _uartTestWindow?.Close();
                    _pwmTestWindow?.Close();
                    _gpioTestWindow?.Close();
                    _firmwareUpdateWindow?.Close();
                    _plotTestWindow?.Close();
                    _m8322caTestWindow?.Close();
                    _registerViewWindow?.Close();
                }

    /// <summary>
    /// 打開 M8322CA 專用測試視窗
    /// </summary>
                [RelayCommand]
                private void OpenM8322caTest()
                {
                    if (_m8322caTestWindow == null || !_m8322caTestWindow.IsLoaded)
                    {
                        var viewModel = _serviceProvider.GetRequiredService<M8322caViewModel>();
            
                        // 強制執行一次初始綁定
                        viewModel.UpdateBinding();
            
                        _m8322caTestWindow = new M8322caTestWindow(viewModel);            _m8322caTestWindow.Closed += (s, e) =>
            {
                _logger.Information("M8322CA 測試窗口已關閉");
                _m8322caTestWindow = null;
            };
            _m8322caTestWindow.Show();
            _logger.Information("M8322CA 測試窗口已開啟");
        }
        else
        {
            _m8322caTestWindow.Activate();
        }
    }
            /// <summary>
    /// 打開晶片編輯器窗口
    /// </summary>
    [RelayCommand]
    private void OpenChipsEditor()
    {
        if (_chipsEditorWindow == null || !_chipsEditorWindow.IsLoaded)
        {
            // 從 DI 容器獲取 ChipsEditorWindow
            _chipsEditorWindow = _serviceProvider.GetRequiredService<ChipsEditorWindow>();

            _chipsEditorWindow.Closed += (s, e) =>
            {
                _logger.Information("晶片編輯器窗口已關閉");
                _chipsEditorWindow = null;
            };
            _chipsEditorWindow.Show();

            _logger.Information("晶片編輯器已開啟");
        }
        else
        {
            _chipsEditorWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 USB 連接管理窗口
    /// </summary>
    [RelayCommand]
    private void OpenUsbConnection()
    {
        if (_usbConnectionWindow == null || !_usbConnectionWindow.IsLoaded)
        {
            // 從 DI 容器獲取 UsbConnectionWindow
            _usbConnectionWindow = _serviceProvider.GetRequiredService<UsbConnectionWindow>();

            _usbConnectionWindow.Closed += (s, e) =>
            {
                _logger.Information("USB 連接管理窗口已關閉");
                _usbConnectionWindow = null;
            };
            _usbConnectionWindow.Show();

            _logger.Information("USB 連接管理窗口已開啟");
        }
        else
        {
            _usbConnectionWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 I2C 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenI2cTest()
    {
        if (_i2cTestWindow == null || !_i2cTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 I2cTestWindow
            _i2cTestWindow = _serviceProvider.GetRequiredService<I2cTestWindow>();

            _i2cTestWindow.Closed += (s, e) =>
            {
                _logger.Information("I2C 測試窗口已關閉");
                _i2cTestWindow = null;
            };
            _i2cTestWindow.Show();

            _logger.Information("I2C 測試窗口已開啟");
        }
        else
        {
            _i2cTestWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 HID 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenHidTest()
    {
        if (_hidTestWindow == null || !_hidTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 HidTestWindow
            _hidTestWindow = _serviceProvider.GetRequiredService<HidTestWindow>();

            _hidTestWindow.Closed += (s, e) =>
            {
                _logger.Information("HID 測試窗口已關閉");
                _hidTestWindow = null;
            };
            _hidTestWindow.Show();

            _logger.Information("HID 測試窗口已開啟");
        }
        else
        {
            _hidTestWindow.Activate();
        }
    }

        /// <summary>

        /// 打開 UART 測試窗口

        /// </summary>

        [RelayCommand]

        private void OpenUartTest()

        {

            if (_uartTestWindow == null || !_uartTestWindow.IsLoaded)

            {

                // 從 DI 容器獲取 UartTestWindow

                _uartTestWindow = _serviceProvider.GetRequiredService<UartTestWindow>();

    

                _uartTestWindow.Closed += (s, e) =>

                {

                    _logger.Information("UART 測試窗口已關閉");

                    _uartTestWindow = null;

                };

                _uartTestWindow.Show();

    

                _logger.Information("UART 測試窗口已開啟");

            }

            else

            {

                _uartTestWindow.Activate();

            }

        }

            /// <summary>
            /// 打開 PWM 測試窗口
            /// </summary>
            [RelayCommand]
            private void OpenPwmTest()
            {
                if (_pwmTestWindow == null || !_pwmTestWindow.IsLoaded)
                {
                    // 從 DI 容器獲取 PwmTestWindow
                    _pwmTestWindow = _serviceProvider.GetRequiredService<PwmTestWindow>();
    
                    _pwmTestWindow.Closed += (s, e) =>
                    {
                        _logger.Information("PWM 測試窗口已關閉");
                        _pwmTestWindow = null;
                    };
                    _pwmTestWindow.Show();
    
                    _logger.Information("PWM 測試窗口已開啟");
                }
                else
                {
                    _pwmTestWindow.Activate();
                }
            }
    
            /// <summary>
            /// 打開 GPIO 測試窗口
            /// </summary>
            [RelayCommand]
            private void OpenGpioTest()
            {
                if (_gpioTestWindow == null || !_gpioTestWindow.IsLoaded)
                {
                    // 從 DI 容器獲取 GpioTestWindow
                    _gpioTestWindow = _serviceProvider.GetRequiredService<GpioTestWindow>();
    
                    _gpioTestWindow.Closed += (s, e) =>
                    {
                        _logger.Information("GPIO 測試窗口已關閉");
                        _gpioTestWindow = null;
                    };
                    _gpioTestWindow.Show();
    
                    _logger.Information("GPIO 測試窗口已開啟");
                }
                else
                {
                    _gpioTestWindow.Activate();
                }
            }
    

        /// <summary>

        /// 打開韌體更新視窗

        /// </summary>
    [RelayCommand]
    private void OpenFirmwareUpdate()
    {
        if (_firmwareUpdateWindow == null || !_firmwareUpdateWindow.IsLoaded)
        {
            _firmwareUpdateWindow = _serviceProvider.GetRequiredService<FirmwareUpdateWindow>();
            _firmwareUpdateWindow.Closed += (s, e) =>
            {
                _logger.Information("韌體更新窗口已關閉");
                _firmwareUpdateWindow = null;
            };
            _firmwareUpdateWindow.Show();
            _logger.Information("韌體更新窗口已開啟");
        }
        else
        {
            _firmwareUpdateWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 Plot 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenPlotTest()
    {
        if (_plotTestWindow == null || !_plotTestWindow.IsLoaded)
        {
            _plotTestWindow = _serviceProvider.GetRequiredService<PlotTestWindow>();
            _plotTestWindow.Closed += (s, e) =>
            {
                _logger.Information("Plot 測試窗口已關閉");
                _plotTestWindow = null;
            };
            _plotTestWindow.Show();
            _logger.Information("Plot 測試窗口已開啟");
        }
        else
        {
            _plotTestWindow.Activate();
        }
    }

    /// <summary>
    /// 提供對 RegisterViewViewModel 的訪問（供需要時使用）
    /// </summary>
    public RegisterViewViewModel RegisterView => _registerViewViewModel;

    /// <summary>
    /// USB 裝置是否已連接
    /// </summary>
    public bool UsbIsConnected => _usbConnectionViewModel.IsConnected;

    /// <summary>
    /// USB 連接狀態文字（供狀態列顯示）
    /// </summary>
    public string UsbConnectionStatusText => _usbConnectionViewModel.IsConnected
        ? (_usbConnectionViewModel.ConnectedDeviceName ?? "Normal")
        : "Removed";

    /// <summary>
    /// USB 連接詳細狀態（供狀態列工具提示顯示）
    /// </summary>
    public string UsbConnectionDetails => _usbConnectionViewModel.ConnectionStatus;

    /// <summary>
    /// 檢查韌體更新
    /// </summary>
    private async Task CheckForFirmwareUpdateAsync()
    {
        if (_isCheckingFirmware) return;
        _isCheckingFirmware = true;

        try
        {
            string currentFw = _usbConnectionViewModel.FirmwareVersion ?? string.Empty;
            if (string.IsNullOrEmpty(currentFw)) return;

            // 1. 載入系統設定
            var settings = SystemSettings.Load();
            string targetFw = settings.FirmwareVersion;

            // 2. 比對版本
            if (currentFw != targetFw)
            {
                _logger.Notice($"偵測到韌體版本不匹配: 當前={currentFw}, 目標={targetFw}");

                var result = CustomMessageBox.Show(
                    $"偵測到韌體版本與系統設定不符。\n\n當前裝置版本: {currentFw}\n系統目標版本: {targetFw}\n\n是否現在更新韌體？",
                    "韌體更新建議",
                    MsgBoxButton.YesNo,
                    MsgBoxImage.Question);

                if (result == MsgBoxResult.Yes)
                {
                    // 3. 搜尋對應的韌體檔案
                    string firmwareFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "firmware");
                    if (!Directory.Exists(firmwareFolder))
                    {
                        CustomMessageBox.Show("找不到 firmware 資料夾", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                        return;
                    }

                    // 搜尋包含版本號的 .bin 檔案 (排除 _org.bin)
                    string[] files = Directory.GetFiles(firmwareFolder, $"GMT_FW_{targetFw}.bin");
                    
                    if (files.Length == 0)
                    {
                        // 嘗試模糊搜尋
                        files = Directory.GetFiles(firmwareFolder, $"*{targetFw}*.bin");
                        // 過濾掉帶有 _org 的原始檔案
                        files = Array.FindAll(files, f => !f.Contains("_org"));
                    }

                    if (files.Length > 0)
                    {
                        string firmwarePath = files[0];
                        _logger.Information($"已找到韌體檔案: {firmwarePath}");

                        // 4. 開啟韌體更新視窗
                        OpenFirmwareUpdate();

                        // 5. 設定檔案路徑 (透過 DataContext)
                        if (_firmwareUpdateWindow?.DataContext is FirmwareUpdateViewModel fwVm)
                        {
                            fwVm.FirmwarePath = firmwarePath;
                            _logger.Information("已將韌體路徑載入更新視窗");
                        }
                    }
                    else
                    {
                        _logger.Error($"找不到版本 {targetFw} 的韌體檔案");
                        CustomMessageBox.Show($"在 firmware 資料夾中找不到版本 {targetFw} 的韌體檔案 (*.bin)。", "檔案缺失", MsgBoxButton.OK, MsgBoxImage.Warning);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"檢查韌體更新時發生錯誤: {ex.Message}");
        }
        finally
        {
            _isCheckingFirmware = false;
        }
    }

    #endregion
}
