using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GmtTestTool.Helpers
{
    public static class TextBoxBehavior
    {
        // =========================================================================================
        // LoseFocusOnEnter Property
        // =========================================================================================

        public static readonly DependencyProperty LoseFocusOnEnterProperty =
            DependencyProperty.RegisterAttached(
                "LoseFocusOnEnter",
                typeof(bool),
                typeof(TextBoxBehavior),
                new PropertyMetadata(false, OnLoseFocusOnEnterChanged));

        public static bool GetLoseFocusOnEnter(DependencyObject obj)
        {
            return (bool)obj.GetValue(LoseFocusOnEnterProperty);
        }

        public static void SetLoseFocusOnEnter(DependencyObject obj, bool value)
        {
            obj.SetValue(LoseFocusOnEnterProperty, value);
        }

        private static void OnLoseFocusOnEnterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox textBox) return;

            if ((bool)e.NewValue)
            {
                textBox.KeyDown += TextBox_KeyDown;
            }
            else
            {
                textBox.KeyDown -= TextBox_KeyDown;
            }
        }

        private static void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                // Remove focus from the TextBox to trigger LostFocus binding update
                Keyboard.ClearFocus();
                
                // Or move to the next focusable element (optional, but ClearFocus is often enough for "Submit")
                // var uiElement = sender as UIElement;
                // uiElement?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            }
        }

        // =========================================================================================
        // SelectAllOnFocus Property
        // =========================================================================================

        public static readonly DependencyProperty SelectAllOnFocusProperty =
            DependencyProperty.RegisterAttached(
                "SelectAllOnFocus",
                typeof(bool),
                typeof(TextBoxBehavior),
                new PropertyMetadata(false, OnSelectAllOnFocusChanged));

        public static bool GetSelectAllOnFocus(DependencyObject obj)
        {
            return (bool)obj.GetValue(SelectAllOnFocusProperty);
        }

        public static void SetSelectAllOnFocus(DependencyObject obj, bool value)
        {
            obj.SetValue(SelectAllOnFocusProperty, value);
        }

        private static void OnSelectAllOnFocusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox textBox) return;

            if ((bool)e.NewValue)
            {
                textBox.GotKeyboardFocus += TextBox_GotKeyboardFocus;
                textBox.PreviewMouseLeftButtonDown += TextBox_PreviewMouseLeftButtonDown;
            }
            else
            {
                textBox.GotKeyboardFocus -= TextBox_GotKeyboardFocus;
                textBox.PreviewMouseLeftButtonDown -= TextBox_PreviewMouseLeftButtonDown;
            }
        }

        private static void TextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                textBox.SelectAll();
            }
        }

        private static void TextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox textBox && !textBox.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                textBox.Focus();
            }
        }
    }
}
