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
    /// 最大行數限制,預設從 appsettings.json 讀取 (預設為 5000 行)
    /// </summary>
    [ObservableProperty]
    private int _maxLineCount;

    public ConsoleViewModel()
    {
        // 從 appsettings.json 載入最大行數設定
        try
        {
            var settings = SystemSettings.Load();
            MaxLineCount = settings.Console?.MaxLineCount ?? 5000;
        }
        catch
        {
            // 如果載入失敗,使用預設值
            MaxLineCount = 5000;
        }
    }

    /// <summary>
    /// 過濾文字
    /// </summary>
    [ObservableProperty]
    private string _filterText = string.Empty;

    /// <summary>
    /// 過濾後的訊息數量
    /// </summary>
    [ObservableProperty]
    private int _filteredCount;

    /// <summary>
    /// 需要滾動到底部的事件
    /// </summary>
    public event EventHandler? ScrollToEndRequested;

    /// <summary>
    /// 判斷訊息是否符合過濾條件
    /// </summary>
    public bool IsMatchFilter(ConsoleMessage message)
    {
        if (string.IsNullOrWhiteSpace(FilterText))
            return true;

        return message.Text.Contains(FilterText, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 更新過濾後的數量
    /// </summary>
    private void UpdateFilteredCount()
    {
        FilteredCount = Messages.Count(IsMatchFilter);
    }

    /// <summary>
    /// 寫入一行訊息
    /// </summary>
    public void WriteLine(string text, LogLevel level = LogLevel.Information)
    {
        // 如果自動刷新被關閉，則不添加新訊息
        if (!AutoRefresh)
            return;

        // 防止 Application.Current 為 null（在背景執行緒或應用程式關閉時）
        if (Application.Current?.Dispatcher == null)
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

            UpdateFilteredCount();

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
                UpdateFilteredCount();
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
        UpdateFilteredCount();
    }

    /// <summary>
    /// 複製所有訊息（符合過濾條件）到剪貼簿
    /// </summary>
    [RelayCommand]
    private void CopyAll()
    {
        var filteredMessages = Messages.Where(IsMatchFilter).ToList();
        if (filteredMessages.Count == 0)
        {
            CustomMessageBox.Show("沒有符合條件的訊息可複製", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
            return;
        }

        var sb = new StringBuilder();
        foreach (var message in filteredMessages)
        {
            sb.AppendLine(message.DisplayText);
        }

        Clipboard.SetText(sb.ToString());
        string msg = string.IsNullOrWhiteSpace(FilterText)
            ? $"已複製全部 {filteredMessages.Count} 行訊息到剪貼簿"
            : $"已複製過濾後共 {filteredMessages.Count} 行訊息到剪貼簿";
        CustomMessageBox.Show(msg, "成功", MsgBoxButton.OK, MsgBoxImage.Information);
    }

    /// <summary>
    /// 儲存所有訊息（符合過濾條件）到檔案
    /// </summary>
    [RelayCommand]
    private void SaveLog()
    {
        var filteredMessages = Messages.Where(IsMatchFilter).ToList();
        if (filteredMessages.Count == 0)
        {
            CustomMessageBox.Show("沒有符合條件的訊息可儲存", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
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
                foreach (var message in filteredMessages)
                {
                    sb.AppendLine(message.DisplayText);
                }

                System.IO.File.WriteAllText(dialog.FileName, sb.ToString());
                CustomMessageBox.Show($"已將 {filteredMessages.Count} 行訊息儲存至：\n{dialog.FileName}", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"儲存檔案失敗：{ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }
    }

    /// <summary>
    /// 當過濾文字改變時，更新數量
    /// </summary>
    partial void OnFilterTextChanged(string value)
    {
        UpdateFilteredCount();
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
