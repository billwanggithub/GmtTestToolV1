using System;
using System.Windows;
using System.Windows.Media;

namespace GmtTestTool.Services;

/// <summary>
/// 自定義訊息方塊按鈕列舉
/// </summary>
public enum MsgBoxButton
{
    OK,
    OKCancel,
    YesNo,
    YesNoCancel
}

/// <summary>
/// 自定義訊息方塊結果列舉
/// </summary>
public enum MsgBoxResult
{
    None,
    OK,
    Cancel,
    Yes,
    No
}

/// <summary>
/// 自定義訊息方塊圖示列舉
/// </summary>
public enum MsgBoxImage
{
    None,
    Information,
    Question,
    Warning,
    Error
}

/// <summary>
/// 自定義訊息方塊靜態服務
/// </summary>
public static class CustomMessageBox
{
    // 全域預設樣式設定
    public static double DefaultFontSize { get; set; } = 14;
    public static double DefaultTitleFontSize { get; set; } = 16;
    public static Brush DefaultBackground { get; set; } = new SolidColorBrush(Color.FromRgb(255, 255, 255));
    public static Brush DefaultForeground { get; set; } = new SolidColorBrush(Color.FromRgb(33, 33, 33));
    public static Brush DefaultBorderBrush { get; set; } = new SolidColorBrush(Color.FromRgb(200, 200, 200));

    /// <summary>
    /// 顯示自定義訊息方塊 (預設為強制回應視窗)
    /// </summary>
    public static MsgBoxResult Show(
        string message, 
        string title = "提示", 
        MsgBoxButton buttons = MsgBoxButton.OK, 
        MsgBoxImage image = MsgBoxImage.None,
        bool alwaysOnTop = true,
        bool modal = true)
    {
        return ShowInternal(message, title, buttons, image, alwaysOnTop, modal);
    }

    private static MsgBoxResult ShowInternal(
        string message, 
        string title, 
        MsgBoxButton buttons, 
        MsgBoxImage image,
        bool alwaysOnTop,
        bool modal)
    {
        MsgBoxResult result = MsgBoxResult.None;

        // 在 UI 執行緒上執行
        if (Application.Current.Dispatcher.CheckAccess())
        {
            result = ExecuteShow(message, title, buttons, image, alwaysOnTop, modal);
        }
        else
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                result = ExecuteShow(message, title, buttons, image, alwaysOnTop, modal);
            });
        }

        return result;
    }

    private static MsgBoxResult ExecuteShow(
        string message, 
        string title, 
        MsgBoxButton buttons, 
        MsgBoxImage image,
        bool alwaysOnTop,
        bool modal)
    {
        var window = new GmtTestTool.Views.CustomMessageBoxWindow(message, title, buttons, image)
        {
            Topmost = alwaysOnTop,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        // 如果目前有主視窗，則設定 Owner 以便置中
        if (Application.Current != null && 
            Application.Current.MainWindow != null && 
            Application.Current.MainWindow != window &&
            Application.Current.MainWindow.IsVisible &&
            Application.Current.MainWindow.WindowState != WindowState.Minimized)
        {
            window.Owner = Application.Current.MainWindow;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        if (modal)
        {
            window.ShowDialog();
            return window.Result;
        }
        else
        {
            window.Show();
            return MsgBoxResult.None;
        }
    }
}
