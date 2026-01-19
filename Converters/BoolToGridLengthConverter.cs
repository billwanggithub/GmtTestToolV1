using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace GmtTestTool.Converters;

/// <summary>
/// 布林值轉 GridLength 轉換器
/// 如果值為 True，返回參數指定的寬度 (預設 Auto)
/// 如果值為 False，返回 0
/// </summary>
[ValueConversion(typeof(bool), typeof(GridLength))]
public class BoolToGridLengthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isVisible && isVisible)
        {
            if (parameter is string paramStr)
            {
                if (string.Equals(paramStr, "Auto", StringComparison.OrdinalIgnoreCase))
                    return GridLength.Auto;
                
                if (double.TryParse(paramStr, out double width))
                    return new GridLength(width);
            }
            return GridLength.Auto;
        }
        
        return new GridLength(0);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
