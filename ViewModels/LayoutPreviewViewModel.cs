using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels
{
    public partial class LayoutPreviewViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _xamlContent = string.Empty;

        [ObservableProperty]
        private string _statusMessage = string.Empty;

        public LayoutPreviewViewModel()
        {
        }

        [RelayCommand]
        private void CopyToClipboard()
        {
            if (!string.IsNullOrEmpty(XamlContent))
            {
                Clipboard.SetText(XamlContent);
            }
        }

        [RelayCommand]
        private async Task SaveToFileAsync()
        {
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "XAML Files (*.xaml)|*.xaml|Text Files (*.txt)|*.txt|All Files (*.*)|*.*";
            sfd.FileName = "ExportedLayout.xaml";
            sfd.Title = "儲存佈局 XAML";

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    await File.WriteAllTextAsync(sfd.FileName, XamlContent);
                    MessageBox.Show("檔案已成功儲存至:\n" + sfd.FileName, "儲存成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("儲存檔案時發生錯誤:\n" + ex.Message, "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
