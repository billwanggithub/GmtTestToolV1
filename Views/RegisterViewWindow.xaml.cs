using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// RegisterViewWindow.xaml 的互動邏輯
/// 可獨立彈出的暫存器檢視器窗口
/// </summary>
public partial class RegisterViewWindow : Window
{
    private readonly RegisterViewViewModel _viewModel;
    private readonly string? _chipName;
    private readonly string? _familyName;

    /// <summary>
    /// 建構函式：使用 DI 注入 RegisterViewViewModel
    /// </summary>
    public RegisterViewWindow(RegisterViewViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;

        // 設置 DataContext
        DataContext = viewModel;

        // 將 ViewModel 傳遞給 RegisterViewUserControl
        RegisterView.ViewModel = viewModel;

        // 在視窗載入後初始化 ViewModel
        Loaded += RegisterViewWindow_Loaded;
    }

    /// <summary>
    /// 建構函式：支援指定晶片名稱（用於多晶片模式）
    /// </summary>
    public RegisterViewWindow(RegisterViewViewModel viewModel, string chipName, string familyName) : this(viewModel)
    {
        _chipName = chipName;
        _familyName = familyName;

        // 設定視窗標題
        Title = $"Register View - {chipName}";
    }

    private async void RegisterViewWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= RegisterViewWindow_Loaded; // 只執行一次

        // 檢查 ViewModel 是否已經初始化過（避免重複載入）
        bool needsInitialization = _viewModel.AvailableChips.Count == 0;

        if (needsInitialization)
        {
            // 初始化 ViewModel（載入晶片定義檔案）
            await _viewModel.InitializeAsync();
        }

        // 如果有指定晶片名稱，則選擇該晶片
        if (!string.IsNullOrEmpty(_chipName) && !string.IsNullOrEmpty(_familyName))
        {
            // 載入指定的晶片
            await _viewModel.SelectChipByNameAsync(_chipName, _familyName);
        }
    }
}
