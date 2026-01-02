using System.Windows;
using System.Text;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 控制台 ViewModel
/// </summary>
public partial class ConsoleViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableCollection<ConsoleMessage> _messages = new();

    [ObservableProperty]
    private bool _autoScroll = true;

    [ObservableProperty]
    private bool _showTimestamp = true;

    [ObservableProperty]
    private bool _autoRefresh = true;

    [ObservableProperty]
    private double _defaultFontSize = 12;

    [ObservableProperty]
    private string _defaultFontFamily = "Consolas";

    /// <summary>
    /// 最大行數限制，預設為 1000 行
    /// </summary>
    [ObservableProperty]
    private int _maxLineCount = 1000;

    /// <summary>
    /// 需要滾動到底部的事件
    /// </summary>
    public event EventHandler? ScrollToEndRequested;

    /// <summary>
    /// 寫入一行訊息
    /// </summary>
    public void WriteLine(string text, LogLevel level = LogLevel.Information)
    {
        // 如果自動刷新被關閉，則不添加新訊息
        if (!AutoRefresh)
            return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            var message = new ConsoleMessage(text, level, ShowTimestamp, DefaultFontSize, DefaultFontFamily);
            Messages.Add(message);

            // 如果超過最大行數限制，移除最舊的訊息
            while (Messages.Count > MaxLineCount && MaxLineCount > 0)
            {
                Messages.RemoveAt(0);
            }

            if (AutoScroll)
            {
                ScrollToEndRequested?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    /// <summary>
    /// 寫入訊息（不換行，追加到最後一行）
    /// </summary>
    public void Write(string text, LogLevel level = LogLevel.Information)
    {
        // 如果自動刷新被關閉，則不添加新訊息
        if (!AutoRefresh)
            return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            if (Messages.Count > 0)
            {
                var lastMessage = Messages[Messages.Count - 1];
                lastMessage.Text += text;
            }
            else
            {
                WriteLine(text, level);
            }
        });
    }

    /// <summary>
    /// 寫入錯誤訊息
    /// </summary>
    public void WriteError(string text) => WriteLine(text, LogLevel.Error);

    /// <summary>
    /// 寫入警告訊息
    /// </summary>
    public void WriteWarning(string text) => WriteLine(text, LogLevel.Warning);

    /// <summary>
    /// 寫入通知訊息
    /// </summary>
    public void WriteNotice(string text) => WriteLine(text, LogLevel.Notice);

    /// <summary>
    /// 寫入資訊訊息
    /// </summary>
    public void WriteInformation(string text) => WriteLine(text, LogLevel.Information);

    /// <summary>
    /// 清除所有訊息
    /// </summary>
    [RelayCommand]
    private void Clear()
    {
        Messages.Clear();
    }

    /// <summary>
    /// 複製所有訊息到剪貼簿
    /// </summary>
    [RelayCommand]
    private void CopyAll()
    {
        if (Messages.Count == 0)
        {
            CustomMessageBox.Show("沒有訊息可複製", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
            return;
        }

        var sb = new StringBuilder();
        foreach (var message in Messages)
        {
            sb.AppendLine(message.DisplayText);
        }

        Clipboard.SetText(sb.ToString());
        CustomMessageBox.Show($"已複製 {Messages.Count} 行訊息到剪貼簿", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
    }

    /// <summary>
    /// 儲存所有訊息到檔案
    /// </summary>
    [RelayCommand]
    private void SaveLog()
    {
        if (Messages.Count == 0)
        {
            CustomMessageBox.Show("沒有訊息可儲存", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Log Files (*.log)|*.log|Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            DefaultExt = ".log",
            FileName = $"ConsoleLog_{DateTime.Now:yyyyMMdd_HHmmss}.log",
            Title = "儲存控制台日誌"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var message in Messages)
                {
                    sb.AppendLine(message.DisplayText);
                }

                System.IO.File.WriteAllText(dialog.FileName, sb.ToString());
                CustomMessageBox.Show($"已將 {Messages.Count} 行訊息儲存至：\n{dialog.FileName}", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"儲存檔案失敗：{ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }
    }

    /// <summary>
    /// 當顯示時間戳設定改變時，更新所有訊息
    /// </summary>
    partial void OnShowTimestampChanged(bool value)
    {
        foreach (var message in Messages)
        {
            message.ShowTimestamp = value;
        }
    }

    /// <summary>
    /// 當預設字體大小改變時，應用到所有訊息
    /// </summary>
    partial void OnDefaultFontSizeChanged(double value)
    {
        foreach (var message in Messages)
        {
            message.FontSize = value;
        }
    }

    /// <summary>
    /// 當預設字體改變時，應用到所有訊息
    /// </summary>
    partial void OnDefaultFontFamilyChanged(string value)
    {
        foreach (var message in Messages)
        {
            message.FontFamily = value;
        }
    }
}
