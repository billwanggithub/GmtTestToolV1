using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private IHardwareInterface? _hardwareService;
    private string _currentFilePath = string.Empty;
    private ConsoleWindow? _consoleWindow;

    /// <summary>搜尋文字</summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>狀態訊息</summary>
    [ObservableProperty]
    private string _statusMessage = "就緒";

    /// <summary>是否已連線硬體</summary>
    [ObservableProperty]
    private bool _isConnected;

    /// <summary>可用的 Chip 清單</summary>
    public ObservableCollection<ChipInfo> AvailableChips { get; set; } = new();

    /// <summary>選中的 Chip</summary>
    [ObservableProperty]
    private ChipInfo? _selectedChip;

    /// <summary>暫存器樹狀結構的根項目</summary>
    public ObservableCollection<RegisterItemViewModel> RegisterTree { get; set; } = new();

    /// <summary>連線狀態文字</summary>
    public string ConnectionStatus => IsConnected ? "已連線" : "未連線";

    /// <summary>目前載入的檔案名稱</summary>
    [ObservableProperty]
    private string _currentFileName = "未載入檔案";

    /// <summary>全域數值顯示格式</summary>
    [ObservableProperty]
    private NumericFormat _globalFormat = NumericFormat.Hex;

    /// <summary>允許編輯唯讀暫存器（測試模式）</summary>
    [ObservableProperty]
    private bool _allowEditReadOnly = false;

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public MainViewModel(ILogger logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;

        // 初始化硬體服務（使用模擬服務）
        _hardwareService = new MockHardwareService(_logger);

        // 設定初始狀態訊息
        StatusMessage = "就緒";

        _logger.Information("應用程式已啟動");
        _logger.Debug($"使用硬體服務: {_hardwareService.GetType().Name}");
    }

    /// <summary>
    /// 當全域格式改變時，更新所有欄位的格式
    /// </summary>
    partial void OnGlobalFormatChanged(NumericFormat value)
    {
        UpdateAllFieldsFormat(value);
    }

    /// <summary>
    /// 遞迴更新所有欄位的格式
    /// </summary>
    private void UpdateAllFieldsFormat(NumericFormat format)
    {
        foreach (var peripheral in RegisterTree)
        {
            UpdateItemFormat(peripheral, format);
        }
    }

    /// <summary>
    /// 遞迴更新單一項目及其子項目的格式
    /// </summary>
    private void UpdateItemFormat(RegisterItemViewModel item, NumericFormat format)
    {
        // 如果是 Register，更新格式
        if (item.Type == RegisterItemViewModel.ItemType.Register && item.Register != null)
        {
            item.Register.Format = format;
        }

        // 如果是 Field 且 BitWidth > 1，更新格式
        if (item.Type == RegisterItemViewModel.ItemType.Field &&
            item.Field != null &&
            item.Field.BitWidth > 1)
        {
            item.Field.Format = format;
        }

        // 遞迴處理子項目
        foreach (var child in item.Children)
        {
            UpdateItemFormat(child, format);
        }
    }

    /// <summary>
    /// 設定默認展開狀態：Peripheral 展開，Register 折疊（不顯示 Field）
    /// </summary>
    private void SetDefaultExpandState()
    {
        foreach (var peripheral in RegisterTree)
        {
            peripheral.IsExpanded = true; // Peripheral 展開
            peripheral.IsFieldsExpanded = false; // Peripheral 的折疊控制默認未勾選

            foreach (var register in peripheral.Children)
            {
                register.IsExpanded = false; // Register 折疊，不顯示 Field
            }
        }
    }

    /// <summary>
    /// 展開到指定層級
    /// </summary>
    private void ExpandToLevel(ExpandLevel level)
    {
        foreach (var peripheral in RegisterTree)
        {
            ExpandItemToLevel(peripheral, level, 1);
        }
    }

    /// <summary>
    /// 遞迴展開項目到指定層級
    /// </summary>
    /// <param name="item">當前項目</param>
    /// <param name="targetLevel">目標層級</param>
    /// <param name="currentLevel">當前層級（1=Peripheral, 2=Register, 3=Field）</param>
    private void ExpandItemToLevel(RegisterItemViewModel item, ExpandLevel targetLevel, int currentLevel)
    {
        // 根據當前層級和目標層級決定是否展開
        if (currentLevel <= (int)targetLevel)
        {
            item.IsExpanded = true;

            // 遞迴處理子項目
            foreach (var child in item.Children)
            {
                ExpandItemToLevel(child, targetLevel, currentLevel + 1);
            }
        }
        else
        {
            item.IsExpanded = false;

            // 折疊所有子項目
            foreach (var child in item.Children)
            {
                SetItemExpanded(child, false);
            }
        }
    }

    /// <summary>
    /// 設定所有節點的展開狀態
    /// </summary>
    private void SetAllExpanded(bool isExpanded)
    {
        foreach (var peripheral in RegisterTree)
        {
            SetItemExpanded(peripheral, isExpanded);
        }
    }

    /// <summary>
    /// 遞迴設定單一項目及其子項目的展開狀態
    /// </summary>
    private void SetItemExpanded(RegisterItemViewModel item, bool isExpanded)
    {
        item.IsExpanded = isExpanded;

        // 遞迴處理所有子項目
        foreach (var child in item.Children)
        {
            SetItemExpanded(child, isExpanded);
        }
    }

    /// <summary>
    /// 當 IsConnected 改變時觸發
    /// </summary>
    partial void OnIsConnectedChanged(bool value)
    {
        OnPropertyChanged(nameof(ConnectionStatus));
    }

    /// <summary>
    /// 當 SelectedChip 改變時觸發
    /// </summary>
    partial void OnSelectedChipChanged(ChipInfo? value)
    {
        if (value != null)
        {
            LoadSvdFile();
        }
    }

    /// <summary>
    /// 當 SearchText 改變時觸發
    /// </summary>
    partial void OnSearchTextChanged(string value)
    {
        FilterRegisters();
    }

    /// <summary>
    /// 載入檔案（支援 JSON 和 XML）
    /// </summary>
    [RelayCommand]
    private void LoadFile()
    {
        var openFileDialog = new OpenFileDialog
        {
            Title = "選擇暫存器定義檔案",
            Filter = "所有支援格式|*.json;*.xml|JSON 檔案 (*.json)|*.json|XML 檔案 (*.xml)|*.xml|所有檔案 (*.*)|*.*",
            FilterIndex = 1
        };

        // 如果有先前的路徑，設定為預設目錄
        if (!string.IsNullOrEmpty(_currentFilePath))
        {
            openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentFilePath);
            openFileDialog.FileName = Path.GetFileName(_currentFilePath);
        }
        else
        {
            openFileDialog.InitialDirectory = AppDomain.CurrentDomain.BaseDirectory;
        }

        if (openFileDialog.ShowDialog() == true)
        {
            _currentFilePath = openFileDialog.FileName;
            CurrentFileName = Path.GetFileName(_currentFilePath);
            LoadAvailableChips();
        }
    }

    /// <summary>
    /// 載入可用的 Chip 清單
    /// </summary>
    private void LoadAvailableChips()
    {
        try
        {
            if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
            {
                StatusMessage = "請先選擇檔案";
                _logger.Warning("未選擇檔案或檔案不存在");
                return;
            }

            _logger.Information($"正在載入檔案: {_currentFilePath}");

            // 取得所有 Chip
            var chips = SvdParser.GetAvailableChips(_currentFilePath);

            AvailableChips.Clear();
            foreach (var chip in chips)
            {
                AvailableChips.Add(chip);
                _logger.Debug($"找到晶片: {chip.Name} ({chip.HardwareVersion})");
            }

            // 預設選擇第一個 Chip
            if (AvailableChips.Count > 0)
            {
                SelectedChip = AvailableChips[0];
            }

            StatusMessage = $"從 {CurrentFileName} 找到 {chips.Count} 個 Chip 版本";
            _logger.Notice($"成功載入 {chips.Count} 個晶片版本");
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入 Chip 清單失敗: {ex.Message}";
            _logger.Exception("載入晶片清單失敗", ex);
        }
    }

    /// <summary>
    /// 載入檔案（根據選定的 Chip）
    /// </summary>
    [RelayCommand]
    private void LoadSvdFile()
    {
        try
        {
            if (SelectedChip == null)
            {
                StatusMessage = "請先選擇 Chip 版本";
                _logger.Warning("未選擇晶片版本");
                return;
            }

            if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
            {
                StatusMessage = "請先選擇檔案";
                _logger.Warning("未選擇檔案或檔案不存在");
                return;
            }

            StatusMessage = $"正在載入 {SelectedChip.Name} 暫存器定義...";
            _logger.Information($"正在解析晶片 {SelectedChip.Name} 的暫存器定義");

            // 解析指定 Chip 的檔案
            var peripherals = SvdParser.ParseSvdFile(_currentFilePath, SelectedChip.Name);

            _logger.Debug($"解析完成，找到 {peripherals.Count} 個周邊模組");

            // 清空現有項目
            RegisterTree.Clear();

            // 建立 TreeView 項目
            foreach (var peripheral in peripherals)
            {
                RegisterTree.Add(RegisterItemViewModel.FromPeripheral(peripheral, _logger));
                _logger.Debug($"載入周邊: {peripheral.Name} ({peripheral.Registers.Count} 個暫存器)");
            }

            // 套用全域格式到所有欄位
            UpdateAllFieldsFormat(GlobalFormat);

            // 設定默認展開狀態：展開 Peripheral 和 Register，但折疊 Field
            SetDefaultExpandState();

            var totalRegisters = peripherals.Sum(p => p.Registers.Count);
            StatusMessage = $"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊模組，共 {totalRegisters} 個暫存器";
            _logger.Notice($"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊，共 {totalRegisters} 個暫存器");
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入失敗: {ex.Message}";
            _logger.Exception("載入暫存器定義失敗", ex);
        }
    }

    /// <summary>
    /// 過濾暫存器（依搜尋文字）
    /// </summary>
    private void FilterRegisters()
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            // 顯示全部
            foreach (var item in RegisterTree)
            {
                SetVisibility(item, true);
            }
        }
        else
        {
            // 過濾搜尋
            string searchLower = SearchText.ToLower();
            foreach (var item in RegisterTree)
            {
                FilterItem(item, searchLower);
            }
        }
    }

    /// <summary>
    /// 遞迴過濾項目
    /// </summary>
    private bool FilterItem(RegisterItemViewModel item, string searchText)
    {
        bool isVisible = false;

        // 檢查當前項目是否符合搜尋條件
        if (item.DisplayName.ToLower().Contains(searchText) ||
            item.Description.ToLower().Contains(searchText))
        {
            isVisible = true;
        }

        // 遞迴檢查子項目
        foreach (var child in item.Children)
        {
            if (FilterItem(child, searchText))
            {
                isVisible = true;
                item.IsExpanded = true; // 展開包含搜尋結果的項目
            }
        }

        return isVisible;
    }

    /// <summary>
    /// 設定項目及其子項目的可見性
    /// </summary>
    private void SetVisibility(RegisterItemViewModel item, bool isVisible)
    {
        foreach (var child in item.Children)
        {
            SetVisibility(child, isVisible);
        }
    }

    /// <summary>
    /// 重新整理暫存器值
    /// </summary>
    [RelayCommand]
    private void Refresh()
    {
        if (_hardwareService == null)
            return;

        try
        {
            StatusMessage = "正在重新整理...";
            _logger.Information("開始讀取所有暫存器值");

            int count = 0;
            foreach (var peripheralItem in RegisterTree)
            {
                if (peripheralItem.Peripheral == null)
                    continue;

                foreach (var registerItem in peripheralItem.Children)
                {
                    if (registerItem.Register == null)
                        continue;

                    uint address = peripheralItem.Peripheral.BaseAddress + registerItem.Register.AddressOffset;
                    uint value = _hardwareService.ReadRegister(address);
                    registerItem.Register.Value = value;
                    _logger.Debug($"讀取 0x{address:X8} = 0x{value:X8}");
                    count++;
                }
            }

            StatusMessage = $"已重新整理 {count} 個暫存器";
            _logger.Notice($"成功讀取 {count} 個暫存器");
        }
        catch (Exception ex)
        {
            StatusMessage = $"重新整理失敗: {ex.Message}";
            _logger.Exception("讀取暫存器失敗", ex);
        }
    }

    /// <summary>
    /// 切換連線狀態
    /// </summary>
    [RelayCommand]
    private void ToggleConnection()
    {
        IsConnected = !IsConnected;
        StatusMessage = IsConnected ? "已連線到硬體（模擬）" : "已斷線";

        if (IsConnected)
        {
            _logger.Notice("已連線到硬體（模擬模式）");
        }
        else
        {
            _logger.Information("已斷開硬體連線");
        }
    }

    /// <summary>
    /// 讀取所有暫存器
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
    private void ReadAll()
    {
        Refresh();
    }

    /// <summary>
    /// 寫入所有暫存器
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
    private void WriteAll()
    {
        if (_hardwareService == null)
            return;

        try
        {
            StatusMessage = "正在寫入暫存器...";
            _logger.Information("開始寫入所有暫存器值");

            int count = 0;
            foreach (var peripheralItem in RegisterTree)
            {
                if (peripheralItem.Peripheral == null)
                    continue;

                foreach (var registerItem in peripheralItem.Children)
                {
                    if (registerItem.Register == null || registerItem.Register.IsReadOnly)
                        continue;

                    uint address = peripheralItem.Peripheral.BaseAddress + registerItem.Register.AddressOffset;
                    _hardwareService.WriteRegister(address, registerItem.Register.Value);
                    _logger.Debug($"寫入 0x{address:X8} = 0x{registerItem.Register.Value:X8}");
                    count++;
                }
            }

            StatusMessage = $"已寫入 {count} 個暫存器";
            _logger.Notice($"成功寫入 {count} 個暫存器");
        }
        catch (Exception ex)
        {
            StatusMessage = $"寫入失敗: {ex.Message}";
            _logger.Exception("寫入暫存器失敗", ex);
        }
    }

    /// <summary>
    /// 判斷硬體命令是否可執行
    /// </summary>
    private bool CanExecuteHardwareCommands() => IsConnected;

    /// <summary>
    /// 匯出為 JSON 格式
    /// </summary>
    [RelayCommand]
    private void ExportToJson()
    {
        try
        {
            // 先讓使用者選擇要轉換的 XML 檔案
            var openFileDialog = new OpenFileDialog
            {
                Title = "選擇要轉換的 XML 檔案",
                Filter = "XML 檔案 (*.xml)|*.xml|所有檔案 (*.*)|*.*",
                FilterIndex = 1
            };

            // 如果已載入檔案，設定為預設
            if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
            {
                openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentFilePath);
                openFileDialog.FileName = Path.GetFileName(_currentFilePath);
            }

            if (openFileDialog.ShowDialog() != true)
                return;

            string xmlPath = openFileDialog.FileName;

            // 選擇輸出的 JSON 檔案
            var saveFileDialog = new SaveFileDialog
            {
                Title = "匯出為 JSON",
                Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = Path.GetDirectoryName(xmlPath),
                FileName = Path.GetFileNameWithoutExtension(xmlPath) + ".json"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                StatusMessage = "正在匯出 JSON...";

                // ExportToJson 直接匯出所有晶片，不詢問
                System.Diagnostics.Debug.WriteLine($"[ExportToJson] 匯出所有晶片");

                FormatConverter.ConvertXmlToJson(xmlPath, saveFileDialog.FileName, null);

                StatusMessage = $"成功匯出所有晶片至 {Path.GetFileName(saveFileDialog.FileName)}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"匯出 JSON 失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 匯入 JSON 格式並轉換為 XML
    /// </summary>
    [RelayCommand]
    private void ImportFromJson()
    {
        try
        {
            // 選擇要轉換的 JSON 檔案
            var openFileDialog = new OpenFileDialog
            {
                Title = "選擇要轉換的 JSON 檔案",
                Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
                FilterIndex = 1
            };

            // 如果有當前目錄，設定為預設
            if (!string.IsNullOrEmpty(_currentFilePath))
            {
                openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentFilePath);
            }

            if (openFileDialog.ShowDialog() != true)
                return;

            string jsonPath = openFileDialog.FileName;

            // 選擇輸出的 XML 檔案
            var saveFileDialog = new SaveFileDialog
            {
                Title = "儲存為 XML",
                Filter = "XML 檔案 (*.xml)|*.xml|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = Path.GetDirectoryName(jsonPath),
                FileName = Path.GetFileNameWithoutExtension(jsonPath) + ".xml"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                StatusMessage = "正在轉換 JSON 至 XML...";

                FormatConverter.ConvertJsonToXml(jsonPath, saveFileDialog.FileName);

                StatusMessage = $"成功轉換並儲存至 {Path.GetFileName(saveFileDialog.FileName)}";

                // 詢問使用者是否要載入新建立的 XML 檔案
                var result = System.Windows.MessageBox.Show(
                    "轉換完成！是否要載入新建立的 XML 檔案？",
                    "載入 XML",
                    System.Windows.MessageBoxButton.YesNo,
                    System.Windows.MessageBoxImage.Question);

                if (result == System.Windows.MessageBoxResult.Yes)
                {
                    _currentFilePath = saveFileDialog.FileName;
                    CurrentFileName = Path.GetFileName(_currentFilePath);
                    LoadAvailableChips();
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"匯入 JSON 失敗: {ex.Message}";
            System.Windows.MessageBox.Show(
                $"轉換失敗：{ex.Message}",
                "錯誤",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 儲存目前的 devices 為 JSON 檔案
    /// </summary>
    [RelayCommand]
    private void SaveToJson()
    {
        try
        {
            if (string.IsNullOrEmpty(_currentFilePath))
            {
                StatusMessage = "請先載入檔案";
                return;
            }

            if (RegisterTree.Count == 0)
            {
                StatusMessage = "沒有可儲存的資料";
                return;
            }

            // 選擇輸出的 JSON 檔案
            var saveFileDialog = new SaveFileDialog
            {
                Title = "儲存為 JSON",
                Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = Path.GetDirectoryName(_currentFilePath),
                FileName = Path.GetFileNameWithoutExtension(_currentFilePath) + ".json"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                // 詢問要儲存所有晶片還是只儲存當前晶片
                bool saveAllChips = false;
                if (SelectedChip != null)
                {
                    var saveChoice = System.Windows.MessageBox.Show(
                        $"要儲存所有晶片還是只儲存當前選中的晶片 '{SelectedChip.Name}'？\n\n" +
                        "點擊「是」儲存所有晶片\n" +
                        "點擊「否」只儲存當前晶片",
                        "選擇儲存範圍",
                        System.Windows.MessageBoxButton.YesNo,
                        System.Windows.MessageBoxImage.Question);

                    saveAllChips = (saveChoice == System.Windows.MessageBoxResult.Yes);
                }

                StatusMessage = "正在儲存 JSON...";

                if (saveAllChips)
                {
                    // 儲存所有晶片（使用轉換器）
                    System.Diagnostics.Debug.WriteLine($"[SaveToJson] 儲存所有晶片");
                    FormatConverter.ConvertXmlToJson(_currentFilePath, saveFileDialog.FileName, null);
                    StatusMessage = $"成功儲存所有晶片至 {Path.GetFileName(saveFileDialog.FileName)}";
                }
                else
                {
                    // 只儲存當前晶片
                    System.Diagnostics.Debug.WriteLine($"[SaveToJson] 只儲存晶片: {SelectedChip?.Name}");

                    // 收集目前的 peripherals 資料
                    var peripherals = new List<PeripheralModel>();
                    foreach (var item in RegisterTree)
                    {
                        if (item.Peripheral != null)
                        {
                            peripherals.Add(item.Peripheral);
                        }
                    }

                    // 建立 ChipData
                    var chipData = new ChipData
                    {
                        Name = SelectedChip?.Name ?? "Unknown",
                        Protocol = SelectedChip?.Protocol ?? "",
                        Address = SelectedChip?.Address ?? "",
                        HardwareVersion = SelectedChip?.HardwareVersion ?? "",
                        RegisterVersion = SelectedChip?.RegisterVersion ?? "0",
                        Description = SelectedChip?.Description ?? ""
                    };

                    // 轉換 peripherals 為 PeripheralData
                    chipData.Peripherals = ConvertPeripheralsToData(peripherals);

                    // 序列化為 JSON
                    var jsonSettings = new Newtonsoft.Json.JsonSerializerSettings
                    {
                        Formatting = Newtonsoft.Json.Formatting.Indented,
                        ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver()
                    };
                    string json = Newtonsoft.Json.JsonConvert.SerializeObject(chipData, jsonSettings);

                    File.WriteAllText(saveFileDialog.FileName, json);

                    StatusMessage = $"成功儲存晶片 {SelectedChip?.Name} 至 {Path.GetFileName(saveFileDialog.FileName)}";
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"儲存 JSON 失敗: {ex.Message}";
            System.Windows.MessageBox.Show(
                $"儲存失敗：{ex.Message}",
                "錯誤",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 將 PeripheralModel 列表轉換為 PeripheralData 列表
    /// </summary>
    private List<PeripheralData> ConvertPeripheralsToData(List<PeripheralModel> peripherals)
    {
        var result = new List<PeripheralData>();

        foreach (var p in peripherals)
        {
            var pData = new PeripheralData
            {
                Name = p.Name,
                Tag = p.Tag,
                Description = p.Description,
                GroupName = p.GroupName,
                BaseAddress = p.BaseAddress,
                Registers = new List<RegisterData>()
            };

            foreach (var r in p.Registers)
            {
                var rData = new RegisterData
                {
                    Name = r.Name,
                    Tag = r.Tag,
                    DisplayName = r.DisplayName,
                    Description = r.Description,
                    AddressOffset = r.AddressOffset,
                    Size = r.Size,
                    Access = r.Access,
                    ResetValue = r.ResetValue,
                    Fields = new List<FieldData>()
                };

                foreach (var f in r.Fields)
                {
                    rData.Fields.Add(new FieldData
                    {
                        Name = f.Name,
                        Tag = f.Tag,
                        Description = f.Description,
                        BitOffset = f.BitOffset,
                        BitWidth = f.BitWidth
                    });
                }

                pData.Registers.Add(rData);
            }

            result.Add(pData);
        }

        return result;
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

            // 設置主窗口為 Owner，這樣主窗口關閉時會自動關閉控制台窗口
            _consoleWindow.Owner = System.Windows.Application.Current.MainWindow;

            _consoleWindow.Closed += (s, e) =>
            {
                _logger.UnregisterConsole();
                _logger.Information("控制台窗口已關閉");
                _consoleWindow = null;
            };
            _consoleWindow.Show();

            // 註冊日誌服務
            _logger.RegisterConsole(_consoleWindow.ViewModel);

            // 測試訊息
            _logger.Notice("控制台已啟動");
            _logger.Information("日誌系統已就緒，所有除錯訊息將顯示在此");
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
}
