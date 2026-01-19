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
        
        // 在視窗載入後選擇晶片
        Loaded += RegisterViewWindow_Loaded;
    }

    private async void RegisterViewWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= RegisterViewWindow_Loaded; // 只執行一次
        
        if (!string.IsNullOrEmpty(_chipName) && !string.IsNullOrEmpty(_familyName))
        {
            // 載入指定的晶片
            await _viewModel.SelectChipByNameAsync(_chipName, _familyName);
        }
    }
}
