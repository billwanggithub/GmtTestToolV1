using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GmtTestTool.Helpers;

/// <summary>
/// 提供 TextBox 的附加行為
/// </summary>
public static class TextBoxBehavior
{
    public static readonly DependencyProperty LoseFocusOnEnterProperty =
        DependencyProperty.RegisterAttached(
            "LoseFocusOnEnter",
            typeof(bool),
            typeof(TextBoxBehavior),
            new PropertyMetadata(false, OnLoseFocusOnEnterChanged));

    public static bool GetLoseFocusOnEnter(DependencyObject obj) => (bool)obj.GetValue(LoseFocusOnEnterProperty);
    public static void SetLoseFocusOnEnter(DependencyObject obj, bool value) => obj.SetValue(LoseFocusOnEnterProperty, value);

    private static void OnLoseFocusOnEnterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox textBox)
        {
            if ((bool)e.NewValue)
            {
                textBox.KeyDown += TextBox_KeyDown;
            }
            else
            {
                textBox.KeyDown -= TextBox_KeyDown;
            }
        }
    }

    /// <summary>
    /// 當按下 Enter 或 Tab 時更新 Source 並保持焦點
    /// </summary>
    public static readonly DependencyProperty UpdateSourceOnEnterOrTabProperty =
        DependencyProperty.RegisterAttached(
            "UpdateSourceOnEnterOrTab",
            typeof(bool),
            typeof(TextBoxBehavior),
            new PropertyMetadata(false, OnUpdateSourceOnEnterOrTabChanged));

    public static bool GetUpdateSourceOnEnterOrTab(DependencyObject obj) => (bool)obj.GetValue(UpdateSourceOnEnterOrTabProperty);
    public static void SetUpdateSourceOnEnterOrTab(DependencyObject obj, bool value) => obj.SetValue(UpdateSourceOnEnterOrTabProperty, value);

    private static void OnUpdateSourceOnEnterOrTabChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox textBox)
        {
            if ((bool)e.NewValue)
            {
                textBox.PreviewKeyDown += TextBox_PreviewKeyDown;
            }
            else
            {
                textBox.PreviewKeyDown -= TextBox_PreviewKeyDown;
            }
        }
    }

    private static void TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Tab)
        {
            if (sender is TextBox textBox)
            {
                if (textBox.AcceptsReturn && e.Key == Key.Enter) return;

                // 強制更新資料來源
                var binding = textBox.GetBindingExpression(TextBox.TextProperty);
                binding?.UpdateSource();

                if (GetUpdateSourceOnEnterOrTab(textBox))
                {
                    // 攔截事件，防止焦點移動
                    e.Handled = true;
                    
                    // 全選文字方便下次輸入
                    textBox.SelectAll();
                }
            }
        }
    }

    private static void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (sender is TextBox textBox)
            {
                if (textBox.AcceptsReturn) return;

                // 只有在未設定 UpdateSourceOnEnterOrTab 時才執行舊的 MoveFocus 邏輯
                if (!GetUpdateSourceOnEnterOrTab(textBox))
                {
                    textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    e.Handled = true;
                }
            }
        }
    }

    #region SyncIsEditing Property

    public static readonly DependencyProperty SyncIsEditingProperty =
        DependencyProperty.RegisterAttached(
            "SyncIsEditing",
            typeof(bool),
            typeof(TextBoxBehavior),
            new PropertyMetadata(false, OnSyncIsEditingChanged));

    public static bool GetSyncIsEditing(DependencyObject obj) => (bool)obj.GetValue(SyncIsEditingProperty);
    public static void SetSyncIsEditing(DependencyObject obj, bool value) => obj.SetValue(SyncIsEditingProperty, value);

    private static void OnSyncIsEditingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox textBox)
        {
            if ((bool)e.NewValue)
            {
                textBox.GotFocus += TextBox_GotFocus;
                textBox.LostFocus += TextBox_LostFocus;
            }
            else
            {
                textBox.GotFocus -= TextBox_GotFocus;
                textBox.LostFocus -= TextBox_LostFocus;
            }
        }
    }

    private static void TextBox_GotFocus(object sender, RoutedEventArgs e)
    {
        SetIsEditing(sender, true);
    }

    private static void TextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        SetIsEditing(sender, false);
    }

    private static void SetIsEditing(object sender, bool value)
    {
        if (sender is FrameworkElement fe)
        {
            // 嘗試從 DataContext 中尋找 Field 屬性
            if (fe.DataContext is ViewModels.RegisterItemViewModel vm && vm.Field != null)
            {
                vm.Field.IsEditing = value;
            }
            // 或者直接是 FieldModel
            else if (fe.DataContext is Models.FieldModel field)
            {
                field.IsEditing = value;
            }
        }
    }

    #endregion

    #region AutoScrollToEnd Property

    public static readonly DependencyProperty AutoScrollToEndProperty =
        DependencyProperty.RegisterAttached(
            "AutoScrollToEnd",
            typeof(bool),
            typeof(TextBoxBehavior),
            new PropertyMetadata(false, OnAutoScrollToEndChanged));

    public static bool GetAutoScrollToEnd(DependencyObject obj) => (bool)obj.GetValue(AutoScrollToEndProperty);
    public static void SetAutoScrollToEnd(DependencyObject obj, bool value) => obj.SetValue(AutoScrollToEndProperty, value);

    private static void OnAutoScrollToEndChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox textBox)
        {
            if ((bool)e.NewValue)
            {
                textBox.TextChanged += TextBox_TextChanged;
            }
            else
            {
                textBox.TextChanged -= TextBox_TextChanged;
            }
        }
    }

    private static void TextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            textBox.ScrollToEnd();
        }
    }

    #endregion
}
