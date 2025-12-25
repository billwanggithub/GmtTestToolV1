using System.Windows;

namespace GmtTestTool.Views.Dialogs;

/// <summary>
/// 刪除確認對話框
/// </summary>
public partial class DeleteConfirmationDialog : Window
{
    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="itemType">項目類型</param>
    /// <param name="itemName">項目名稱</param>
    /// <param name="itemDescription">項目描述（可選）</param>
    public DeleteConfirmationDialog(string itemType, string itemName, string? itemDescription = null)
    {
        InitializeComponent();

        ItemTypeText.Text = itemType;
        ItemNameText.Text = itemName;

        if (!string.IsNullOrWhiteSpace(itemDescription))
        {
            ItemDescriptionText.Text = itemDescription;
            ItemDescriptionTextBlock.Visibility = Visibility.Visible;
        }
    }

    /// <summary>
    /// 刪除按鈕點擊事件
    /// </summary>
    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    /// <summary>
    /// 取消按鈕點擊事件
    /// </summary>
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
