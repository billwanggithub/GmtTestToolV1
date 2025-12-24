using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using WpfApp1.Models;
using WpfApp1.Services;

namespace WpfApp1.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private IHardwareInterface? _hardwareService;
    private string _currentXmlPath = string.Empty;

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

    /// <summary>目前載入的 XML 檔案名稱</summary>
    [ObservableProperty]
    private string _currentXmlFileName = "未載入檔案";

    /// <summary>全域數值顯示格式</summary>
    [ObservableProperty]
    private NumericFormat _globalFormat = NumericFormat.Hex;

    /// <summary>允許編輯唯讀暫存器（測試模式）</summary>
    [ObservableProperty]
    private bool _allowEditReadOnly = false;

    public MainViewModel()
    {
        // 初始化硬體服務（使用模擬服務）
        _hardwareService = new MockHardwareService();

        // 啟動時提示使用者選擇 XML 檔案
        StatusMessage = "請選擇 XML 檔案以開始";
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
    /// 選擇 XML 檔案
    /// </summary>
    [RelayCommand]
    private void SelectXmlFile()
    {
        var openFileDialog = new OpenFileDialog
        {
            Title = "選擇暫存器定義檔案",
            Filter = "XML 檔案 (*.xml)|*.xml|所有檔案 (*.*)|*.*",
            FilterIndex = 1
        };

        // 如果有先前的路徑，設定為預設目錄
        if (!string.IsNullOrEmpty(_currentXmlPath))
        {
            openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentXmlPath);
            openFileDialog.FileName = Path.GetFileName(_currentXmlPath);
        }
        else
        {
            openFileDialog.InitialDirectory = AppDomain.CurrentDomain.BaseDirectory;
        }

        if (openFileDialog.ShowDialog() == true)
        {
            _currentXmlPath = openFileDialog.FileName;
            CurrentXmlFileName = Path.GetFileName(_currentXmlPath);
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
            if (string.IsNullOrEmpty(_currentXmlPath) || !File.Exists(_currentXmlPath))
            {
                StatusMessage = "請先選擇 XML 檔案";
                return;
            }

            // 取得所有 Chip
            var chips = SvdParser.GetAvailableChips(_currentXmlPath);

            AvailableChips.Clear();
            foreach (var chip in chips)
            {
                AvailableChips.Add(chip);
            }

            // 預設選擇第一個 Chip
            if (AvailableChips.Count > 0)
            {
                SelectedChip = AvailableChips[0];
            }

            StatusMessage = $"從 {CurrentXmlFileName} 找到 {chips.Count} 個 Chip 版本";
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入 Chip 清單失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 載入 SVD/XML 檔案（根據選定的 Chip）
    /// </summary>
    [RelayCommand]
    private void LoadSvdFile()
    {
        try
        {
            if (SelectedChip == null)
            {
                StatusMessage = "請先選擇 Chip 版本";
                return;
            }

            if (string.IsNullOrEmpty(_currentXmlPath) || !File.Exists(_currentXmlPath))
            {
                StatusMessage = "請先選擇 XML 檔案";
                return;
            }

            StatusMessage = $"正在載入 {SelectedChip.Name} 暫存器定義...";

            // 解析指定 Chip 的檔案
            var peripherals = SvdParser.ParseSvdFile(_currentXmlPath, SelectedChip.Name);

            // 清空現有項目
            RegisterTree.Clear();

            // 建立 TreeView 項目
            foreach (var peripheral in peripherals)
            {
                RegisterTree.Add(RegisterItemViewModel.FromPeripheral(peripheral));
            }

            // 套用全域格式到所有欄位
            UpdateAllFieldsFormat(GlobalFormat);

            StatusMessage = $"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊模組，共 {peripherals.Sum(p => p.Registers.Count)} 個暫存器";
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入失敗: {ex.Message}";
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
                    count++;
                }
            }

            StatusMessage = $"已重新整理 {count} 個暫存器";
        }
        catch (Exception ex)
        {
            StatusMessage = $"重新整理失敗: {ex.Message}";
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
                    count++;
                }
            }

            StatusMessage = $"已寫入 {count} 個暫存器";
        }
        catch (Exception ex)
        {
            StatusMessage = $"寫入失敗: {ex.Message}";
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
            if (!string.IsNullOrEmpty(_currentXmlPath) && File.Exists(_currentXmlPath))
            {
                openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentXmlPath);
                openFileDialog.FileName = Path.GetFileName(_currentXmlPath);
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

                // 如果選擇的檔案與當前載入的相同，且有選擇特定晶片，只匯出該晶片
                string? chipName = null;
                if (xmlPath == _currentXmlPath && SelectedChip != null)
                {
                    chipName = SelectedChip.Name;
                }

                FormatConverter.ConvertXmlToJson(xmlPath, saveFileDialog.FileName, chipName);

                StatusMessage = $"成功匯出至 {Path.GetFileName(saveFileDialog.FileName)}";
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
            if (!string.IsNullOrEmpty(_currentXmlPath))
            {
                openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentXmlPath);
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
                    _currentXmlPath = saveFileDialog.FileName;
                    CurrentXmlFileName = Path.GetFileName(_currentXmlPath);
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
}
