using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// ConsoleWindow.xaml 的互動邏輯
/// </summary>
public partial class ConsoleWindow : Window
{
    public ConsoleViewModel ViewModel { get; }

    /// <summary>
    /// 建構函式：使用 DI 注入 ConsoleViewModel
    /// </summary>
    public ConsoleWindow(ConsoleViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;

        // 將 ViewModel 傳遞給 UserControl
        ConsoleControl.ViewModel = viewModel;

        Loaded += OnLoaded;
    }

    /// <summary>
    /// 視窗載入時設定固定位置 (MainWindow 右側)
    /// </summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 使用 Dispatcher 確保佈局完成後再定位
        Dispatcher.BeginInvoke(new Action(() =>
        {
            PositionWindowToRightOfMainWindow();
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>
    /// 將窗口定位到主窗口右側，不重疊
    /// 策略：優先定位在 MainWindow 右側，如果空間不夠則定位在左側
    /// </summary>
    private void PositionWindowToRightOfMainWindow()
    {
        var mainWindow = Application.Current.MainWindow;
        if (mainWindow == null || mainWindow == this)
            return;

        const int spacing = 10; // 窗口間距
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenTop = SystemParameters.VirtualScreenTop;
        var screenWidth = SystemParameters.VirtualScreenWidth;
        var screenHeight = SystemParameters.VirtualScreenHeight;

        // 使用 Width/Height 而不是 ActualWidth/ActualHeight（後者可能為 0）
        double consoleWidth = Width > 0 ? Width : 900;
        double consoleHeight = Height > 0 ? Height : 600;
        double mainWidth = mainWindow.ActualWidth > 0 ? mainWindow.ActualWidth : mainWindow.Width;

        // 計算 MainWindow 右側位置
        double rightSideLeft = mainWindow.Left + mainWidth + spacing;
        double rightSideRight = rightSideLeft + consoleWidth;

        // 計算 MainWindow 左側位置
        double leftSideLeft = mainWindow.Left - consoleWidth - spacing;

        // 優先嘗試右側定位
        if (rightSideRight <= screenLeft + screenWidth)
        {
            // 右側有足夠空間，定位在右側
            Left = rightSideLeft;
            Top = mainWindow.Top;
        }
        else if (leftSideLeft >= screenLeft)
        {
            // 右側空間不夠，但左側有空間，定位在左側
            Left = leftSideLeft;
            Top = mainWindow.Top;
        }
        else
        {
            // 左右都沒空間，強制定位在右側但緊貼螢幕右邊緣
            Left = screenLeft + screenWidth - consoleWidth - spacing;
            Top = mainWindow.Top;
        }

        // 確保垂直方向在螢幕範圍內
        if (Top + consoleHeight > screenTop + screenHeight)
        {
            Top = screenTop + screenHeight - consoleHeight - spacing;
        }

        if (Top < screenTop)
        {
            Top = screenTop + spacing;
        }
    }

    /// <summary>
    /// 寫入一行訊息
    /// </summary>
    public void WriteLine(string text, Models.LogLevel level = Models.LogLevel.Information)
    {
        ViewModel.WriteLine(text, level);
    }

    /// <summary>
    /// 寫入訊息（不換行）
    /// </summary>
    public void Write(string text, Models.LogLevel level = Models.LogLevel.Information)
    {
        ViewModel.Write(text, level);
    }

    /// <summary>
    /// 寫入錯誤訊息
    /// </summary>
    public void WriteError(string text) => ViewModel.WriteError(text);

    /// <summary>
    /// 寫入警告訊息
    /// </summary>
    public void WriteWarning(string text) => ViewModel.WriteWarning(text);

    /// <summary>
    /// 寫入通知訊息
    /// </summary>
    public void WriteNotice(string text) => ViewModel.WriteNotice(text);

    /// <summary>
    /// 寫入資訊訊息
    /// </summary>
    public void WriteInformation(string text) => ViewModel.WriteInformation(text);
}

