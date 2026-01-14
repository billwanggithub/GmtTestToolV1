using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GmtTestTool.Converters;

/// <summary>
/// BitWidth 轉顏色轉換器
/// BitWidth = 1 時使用一種顏色，BitWidth > 1 時使用另一種顏色
/// </summary>
[ValueConversion(typeof(int), typeof(Brush))]
public class BitWidthToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int bitWidth)
        {
            if (bitWidth == 1)
            {
                // BitWidth = 1: 淺藍色背景
                return new SolidColorBrush(Color.FromRgb(173, 216, 230)); // LightBlue
            }
            else if (bitWidth > 1)
            {
                // BitWidth > 1: 淺綠色背景
                return new SolidColorBrush(Color.FromRgb(144, 238, 144)); // LightGreen
            }
        }
        // 預設: 透明
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 驗證錯誤轉前景色轉換器
/// 當有驗證錯誤時，返回紅色；否則返回黑色
/// </summary>
[ValueConversion(typeof(bool), typeof(Brush))]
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

/// <summary>
/// 布林值轉顏色轉換器
/// 支援 parameter 指定顏色名稱 (如: Primary)
/// </summary>
public class BoolToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool boolValue = value is bool b && b;
        string? colorParam = parameter as string;

        if (boolValue)
        {
            if (colorParam == "Primary")
                return System.Windows.Application.Current.Resources["PrimaryBrush"] as Brush ?? Brushes.Blue;
            return Brushes.Red;
        }

        return System.Windows.Application.Current.Resources["TextPrimaryBrush"] as Brush ?? Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 值變更狀態轉前景色轉換器
/// 當值已變更時（IsValueChanged = true），返回紅色；否則返回黑色
/// 用於標記 [R] 按鈕讀取後值不同的暫存器
/// </summary>
[ValueConversion(typeof(bool), typeof(Brush))]
public class ValueChangedToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isChanged && isChanged)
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
