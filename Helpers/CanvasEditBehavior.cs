using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GmtTestTool.Helpers;

public static class CanvasEditBehavior
{
    public static readonly DependencyProperty EnableDeleteKeyProperty =
        DependencyProperty.RegisterAttached(
            "EnableDeleteKey",
            typeof(bool),
            typeof(CanvasEditBehavior),
            new PropertyMetadata(false, OnEnableDeleteKeyChanged));

    public static bool GetEnableDeleteKey(DependencyObject obj) => (bool)obj.GetValue(EnableDeleteKeyProperty);
    public static void SetEnableDeleteKey(DependencyObject obj, bool value) => obj.SetValue(EnableDeleteKeyProperty, value);

    private static void OnEnableDeleteKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ListBox listBox)
        {
            if ((bool)e.NewValue)
                listBox.PreviewKeyDown += ListBox_PreviewKeyDown;
            else
                listBox.PreviewKeyDown -= ListBox_PreviewKeyDown;
        }
    }

    private static void ListBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete) return;
        if (sender is not ListBox listBox) return;

        // Check IsEditMode on the DataContext via reflection (no common interface)
        var dataContext = listBox.DataContext;
        if (dataContext == null) return;

        var prop = dataContext.GetType().GetProperty("IsEditMode", BindingFlags.Public | BindingFlags.Instance);
        if (prop == null)
        {
            // Try parent UserControl's DataContext
            var parent = FindParent<UserControl>(listBox);
            if (parent?.DataContext != null)
            {
                dataContext = parent.DataContext;
                prop = dataContext.GetType().GetProperty("IsEditMode", BindingFlags.Public | BindingFlags.Instance);
            }
        }

        if (prop == null || prop.GetValue(dataContext) is not true) return;

        if (listBox.SelectedItem is ListBoxItem item)
        {
            item.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(child);
        if (parent == null) return null;
        if (parent is T result) return result;
        return FindParent<T>(parent);
    }
}
