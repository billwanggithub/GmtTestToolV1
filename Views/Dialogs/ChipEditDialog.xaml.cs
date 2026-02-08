using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;

namespace GmtTestTool.Views.Dialogs;

/// <summary>
/// Chip 編輯對話框
/// </summary>
public partial class ChipEditDialog : Window
{
    public ChipEditDialogViewModel ViewModel { get; }

    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="viewModel">ViewModel</param>
    public ChipEditDialog(ChipEditDialogViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;

        // 設定標題
        TitleText.Text = viewModel.IsEditMode ? "編輯 Chip" : "新增 Chip";

        // 綁定屬性
        NameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Name)));
        TagTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Tag)));
        ProtocolTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Protocol)));
        AddressTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Address)));
        HardwareVersionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.HardwareVersion)));
        RegisterVersionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.RegisterVersion)));
        AddressSizeTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.AddressSize)));
        ValueSizeTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.ValueSize)));
        DescriptionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Description)));

        // IsUartPolarityLatched 綁定
        var uartPolarityBinding = new Binding(nameof(ViewModel.IsUartPolarityLatched))
        {
            Source = ViewModel,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        };
        IsUartPolarityLatchedCheckBox.SetBinding(CheckBox.IsCheckedProperty, uartPolarityBinding);

        // PGM Options 綁定
        var pgmPatternBinding = new Binding(nameof(ViewModel.PgmPattern))
        {
            Source = ViewModel,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        };
        PgmPatternComboBox.SelectedValuePath = "Content";
        PgmPatternComboBox.SetBinding(ComboBox.SelectedValueProperty, pgmPatternBinding);

        var pgmCascadableBinding = new Binding(nameof(ViewModel.PgmCascadable))
        {
            Source = ViewModel,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        };
        PgmCascadableCheckBox.SetBinding(CheckBox.IsCheckedProperty, pgmCascadableBinding);

        // 綁定 Cascade 選項的顯示/隱藏
        CascadeItem.SetBinding(ComboBoxItem.VisibilityProperty, new Binding(nameof(ViewModel.PgmCascadable))
        {
            Source = ViewModel,
            Mode = BindingMode.OneWay,
            Converter = new BooleanToVisibilityConverter()
        });
    }

    /// <summary>
    /// 建立綁定
    /// </summary>
    private Binding CreateBinding(string propertyName)
    {
        return new Binding(propertyName)
        {
            Source = ViewModel,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.LostFocus
        };
    }

    private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            if (sender is System.Windows.FrameworkElement element)
            {
                element.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
            }
        }
    }

    /// <summary>
    /// 儲存按鈕點擊事件
    /// </summary>
    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.IsValid)
        {
            CustomMessageBox.Show("請填寫所有必填欄位！", "驗證錯誤", MsgBoxButton.OK, MsgBoxImage.Warning);
            return;
        }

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
