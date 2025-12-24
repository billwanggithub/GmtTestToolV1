using System.Globalization;
using System.Windows.Data;

namespace GmtTestTool.Converters;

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
/// 也可用於比較數值(例如 BitWidth)
/// </summary>
public class ItemTypeToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
            return System.Windows.Visibility.Collapsed;

        // 情況1: 比較 ItemType 枚舉
        if (value is ViewModels.RegisterItemViewModel.ItemType itemType &&
            parameter is string targetTypeStr)
        {
            bool isMatch = itemType.ToString().Equals(targetTypeStr, StringComparison.OrdinalIgnoreCase);
            return isMatch ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }

        // 情況2: 比較數值(例如 BitWidth)
        // 將 value 和 parameter 都轉換為字串進行比較
        string valueStr = value.ToString();
        string paramStr = parameter.ToString();
        bool match = valueStr == paramStr;

        return match ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// BitWidth 轉顏色轉換器
/// BitWidth = 1 時使用一種顏色，BitWidth > 1 時使用另一種顏色
/// </summary>
[ValueConversion(typeof(int), typeof(System.Windows.Media.Brush))]
public class BitWidthToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int bitWidth)
        {
            if (bitWidth == 1)
            {
                // BitWidth = 1: 淺藍色背景
                return new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(173, 216, 230)); // LightBlue
            }
            else if (bitWidth > 1)
            {
                // BitWidth > 1: 淺綠色背景
                return new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(144, 238, 144)); // LightGreen
            }
        }
        // 預設: 透明
        return System.Windows.Media.Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// BitWidth 大於 1 時顯示轉換器
/// </summary>
[ValueConversion(typeof(int), typeof(System.Windows.Visibility))]
public class BitWidthGreaterThanOneConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int bitWidth)
        {
            return bitWidth > 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }
        return System.Windows.Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
