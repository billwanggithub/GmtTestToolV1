using System;
using System.Windows;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗包含工具列和應用程式入口
/// </summary>
public partial class MainWindow : Window
{
    private readonly UserPreferencesService _preferencesService;

    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel 和 UserPreferencesService
    /// </summary>
    public MainWindow(MainViewModel mainViewModel, UserPreferencesService preferencesService)
    {
        InitializeComponent();

        // MainWindow 使用 MainViewModel
        DataContext = mainViewModel;
        _preferencesService = preferencesService;

        // OPT-5: 訂閱視窗事件以實作位置持久化
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    /// <summary>
    /// OPT-5: 視窗載入時恢復位置
    /// </summary>
    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var settings = await _preferencesService.GetSettingsAsync();
            var pos = settings.WindowLayout.MainWindow;

            // 只有在配置中有有效值時才恢復（NaN 表示使用預設值）
            if (!double.IsNaN(pos.Left) && !double.IsNaN(pos.Top))
            {
                // 邊界檢查：確保視窗不會超出螢幕範圍
                var screenWidth = SystemParameters.VirtualScreenWidth;
                var screenHeight = SystemParameters.VirtualScreenHeight;

                if (pos.Left >= 0 && pos.Left < screenWidth && pos.Top >= 0 && pos.Top < screenHeight)
                {
                    Left = pos.Left;
                    Top = pos.Top;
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
            // 恢復失敗不影響應用程式啟動，使用預設位置
            System.Diagnostics.Debug.WriteLine($"[MainWindow] 恢復視窗位置失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// OPT-5: 視窗關閉時保存位置
    /// </summary>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            // 儲存視窗位置（只在 Normal 狀態時儲存位置，避免儲存最大化/最小化時的位置）
            var position = new WindowPosition
            {
                Left = WindowState == WindowState.Normal ? Left : RestoreBounds.Left,
                Top = WindowState == WindowState.Normal ? Top : RestoreBounds.Top,
                Width = WindowState == WindowState.Normal ? Width : RestoreBounds.Width,
                Height = WindowState == WindowState.Normal ? Height : RestoreBounds.Height,
                WindowState = (int)WindowState
            };

            // 非同步保存（不等待完成以避免阻塞關閉流程）
            _ = _preferencesService.SaveWindowPositionAsync("MainWindow", position, sender: this);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MainWindow] 保存視窗位置失敗: {ex.Message}");
        }

        // 調用原有的 CleanupCommand（透過 ViewModel）
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CloseAllChildWindows();
        }
    }
}