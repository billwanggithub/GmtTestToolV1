using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GmtTestTool.Converters;

/// <summary>
/// 驗證錯誤轉前景色轉換器
/// 當有驗證錯誤時，返回紅色；否則返回黑色
/// </summary>
public class VerificationErrorToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool hasError && hasError)
        {
            return new SolidColorBrush(Colors.Red);
        }

        return new SolidColorBrush(Colors.Black);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
