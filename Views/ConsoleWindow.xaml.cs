using System;
using System.Windows;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// ConsoleWindow.xaml 的互動邏輯
/// </summary>
public partial class ConsoleWindow : Window
{
    public ConsoleViewModel ViewModel { get; }
    private readonly UserPreferencesService _preferencesService;
    private bool _hasRestoredPosition = false;  // 標記是否已從配置恢復位置

    /// <summary>
    /// 建構函式：使用 DI 注入 ConsoleViewModel 和 UserPreferencesService
    /// </summary>
    public ConsoleWindow(ConsoleViewModel viewModel, UserPreferencesService preferencesService)
    {
        InitializeComponent();
        ViewModel = viewModel;
        _preferencesService = preferencesService;

        // 將 ViewModel 傳遞給 UserControl
        ConsoleControl.ViewModel = viewModel;

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    /// <summary>
    /// OPT-5: 視窗載入時優先恢復配置位置，否則使用自動計算
    /// </summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var settings = await _preferencesService.GetSettingsAsync();
            var pos = settings.WindowLayout.ConsoleWindow;

            // 檢查是否有有效的保存位置
            if (!double.IsNaN(pos.Left) && !double.IsNaN(pos.Top))
            {
                // 邊界檢查
                var screenWidth = SystemParameters.VirtualScreenWidth;
                var screenHeight = SystemParameters.VirtualScreenHeight;

                if (pos.Left >= 0 && pos.Left < screenWidth && pos.Top >= 0 && pos.Top < screenHeight)
                {
                    Left = pos.Left;
                    Top = pos.Top;
                    _hasRestoredPosition = true;
                }
            }

            if (pos.Width > 0 && pos.Height > 0)
            {
                Width = pos.Width;
                Height = pos.Height;
            }

            if (pos.WindowState >= 0 && pos.WindowState <= 2)
            {
                WindowState = (WindowState)pos.WindowState;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ConsoleWindow] 恢復視窗位置失敗: {ex.Message}");
        }

        // 如果沒有從配置恢復位置，則使用自動計算定位
        if (!_hasRestoredPosition)
        {
            PositionWindowToLeftOfMainWindow();
        }
    }

    /// <summary>
    /// OPT-5: 視窗關閉時保存位置
    /// </summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            var position = new WindowPosition
            {
                Left = WindowState == WindowState.Normal ? Left : RestoreBounds.Left,
                Top = WindowState == WindowState.Normal ? Top : RestoreBounds.Top,
                Width = WindowState == WindowState.Normal ? Width : RestoreBounds.Width,
                Height = WindowState == WindowState.Normal ? Height : RestoreBounds.Height,
                WindowState = (int)WindowState
            };

            // 非同步保存（不等待完成）
            _ = _preferencesService.SaveWindowPositionAsync("ConsoleWindow", position, sender: this);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ConsoleWindow] 保存視窗位置失敗: {ex.Message}");
        }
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
