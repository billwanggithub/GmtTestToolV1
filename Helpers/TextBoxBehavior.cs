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

    private static void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (sender is TextBox textBox)
            {
                // 如果是多行模式，按 Enter 應該是換行而非失去焦點
                if (textBox.AcceptsReturn) return;

                // 移動焦點到下一個元素以觸發 UpdateSourceTrigger=LostFocus
                textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                
                // 標記事件已處理，防止冒泡
                e.Handled = true;
            }
        }
    }
}
