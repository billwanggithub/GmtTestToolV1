using System;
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

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 定位窗口到主窗口左側
        PositionWindowToLeftOfMainWindow();
    }

    /// <summary>
    /// 將窗口定位到主窗口左側，不重疊
    /// </summary>
    private void PositionWindowToLeftOfMainWindow()
    {
        var mainWindow = Application.Current.MainWindow;
        if (mainWindow == null || mainWindow == this)
            return;

        // 計算位置：主窗口左邊界 - 本窗口寬度 - 間距
        const int spacing = 10; // 窗口間距

        // 左側定位
        Left = mainWindow.Left - ActualWidth - spacing;
        Top = mainWindow.Top;

        // 確保不超出螢幕邊界
        var screenLeft = SystemParameters.VirtualScreenLeft;
        if (Left < screenLeft)
        {
            // 如果左側空間不夠，放在主窗口右側
            Left = mainWindow.Left + mainWindow.ActualWidth + spacing;
        }

        // 確保在螢幕範圍內
        var screenWidth = SystemParameters.VirtualScreenWidth;
        var screenHeight = SystemParameters.VirtualScreenHeight;

        if (Left + ActualWidth > screenWidth)
        {
            Left = screenWidth - ActualWidth - spacing;
        }

        if (Top + ActualHeight > screenHeight)
        {
            Top = screenHeight - ActualHeight - spacing;
        }

        if (Top < SystemParameters.VirtualScreenTop)
        {
            Top = SystemParameters.VirtualScreenTop + spacing;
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
