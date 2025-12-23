using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WpfApp1.Models;
using WpfApp1.Services;

namespace WpfApp1.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private IHardwareInterface? _hardwareService;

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

    public MainViewModel()
    {
        // 初始化硬體服務（使用模擬服務）
        _hardwareService = new MockHardwareService();

        // 載入可用的 Chip 清單
        LoadAvailableChips();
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
    /// 載入可用的 Chip 清單
    /// </summary>
    private void LoadAvailableChips()
    {
        try
        {
            string svdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "M8322.xml");

            if (!File.Exists(svdPath))
            {
                StatusMessage = $"錯誤: 找不到檔案: {svdPath}";
                return;
            }

            // 取得所有 Chip
            var chips = SvdParser.GetAvailableChips(svdPath);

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

            StatusMessage = $"找到 {chips.Count} 個 Chip 版本";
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

            StatusMessage = $"正在載入 {SelectedChip.Name} 暫存器定義...";

            // 暫存器定義檔案路徑（在專案根目錄）
            string svdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "M8322.xml");

            if (!File.Exists(svdPath))
            {
                StatusMessage = $"錯誤: 找不到檔案: {svdPath}";
                return;
            }

            // 解析指定 Chip 的檔案
            var peripherals = SvdParser.ParseSvdFile(svdPath, SelectedChip.Name);

            // 清空現有項目
            RegisterTree.Clear();

            // 建立 TreeView 項目
            foreach (var peripheral in peripherals)
            {
                RegisterTree.Add(RegisterItemViewModel.FromPeripheral(peripheral));
            }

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
}
