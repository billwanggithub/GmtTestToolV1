using System.Globalization;
using System.Windows.Data;

namespace WpfApp1.Converters;

/// <summary>
/// 十六進位值轉換器
/// 用於在 UI 和資料模型之間轉換十六進位字串
/// </summary>
[ValueConversion(typeof(uint), typeof(string))]
public class HexConverter : IValueConverter
{
    /// <summary>
    /// 將數值轉換為十六進位字串（用於顯示）
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is uint uintValue)
        {
            return $"0x{uintValue:X8}";
        }
        return "0x00000000";
    }

    /// <summary>
    /// 將十六進位字串轉換回數值（用於編輯）
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string strValue)
        {
            strValue = strValue.Trim().Replace("0x", "").Replace("0X", "");

            if (uint.TryParse(strValue, NumberStyles.HexNumber, null, out uint result))
            {
                return result;
            }
        }
        return 0u;
    }
}

/// <summary>
/// 布林值轉可見性轉換器
/// </summary>
[ValueConversion(typeof(bool), typeof(System.Windows.Visibility))]
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            bool invert = parameter?.ToString() == "Invert";
            bool result = invert ? !boolValue : boolValue;
            return result ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }
        return System.Windows.Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is System.Windows.Visibility visibility)
        {
            return visibility == System.Windows.Visibility.Visible;
        }
        return false;
    }
}

/// <summary>
/// 項目類型轉可見性轉換器
/// 根據 RegisterItemViewModel 的 Type 屬性控制可見性
/// </summary>
public class ItemTypeToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ViewModels.RegisterItemViewModel.ItemType itemType &&
            parameter is string targetTypeStr)
        {
            bool isMatch = itemType.ToString().Equals(targetTypeStr, StringComparison.OrdinalIgnoreCase);
            return isMatch ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }
        return System.Windows.Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
