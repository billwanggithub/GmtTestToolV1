using System;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace GmtTestTool.Converters;

/// <summary>
/// 布林值取反轉換器
/// </summary>
public class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue) return !boolValue;
        return value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue) return !boolValue;
        return value;
    }
}

/// <summary>
/// 相等性轉換器
/// 將綁定值與 Parameter 進行比較，相等則回傳 True
/// </summary>
public class EqualityToBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value?.ToString() == parameter?.ToString();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue && boolValue)
        {
            return parameter;
        }
        return Binding.DoNothing;
    }
}

/// <summary>
/// 唯讀多重轉換器
/// 用於決定 TextBox 是否應為唯讀 (結合 IsReadOnly 與 IsWriteOnly 等屬性)
/// </summary>
public class ReadOnlyMultiConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return values.FirstOrDefault() ?? false;

        bool isReadOnly = values[0] is bool b1 && b1;
        bool allowEdit = values[1] is bool b2 && b2;

        // 實際的唯讀狀態：是唯讀 且 不允許編輯唯讀項
        bool result = isReadOnly && !allowEdit;

        // 如果參數是 Invert，則回傳 IsEnabled 狀態 (非唯讀)
        if (parameter?.ToString() == "Invert")
        {
            return !result;
        }

        return result;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        return null!;
    }
}

/// <summary>
/// 布林值轉連線文字轉換器 (True -> Disconnect, False -> Connect)
/// </summary>
public class BoolToConnectTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue) return boolValue ? "Disconnect" : "Connect";
        return "Connect";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 布林值轉忙碌文字轉換器 (True -> Busy, False -> Ready)
/// </summary>
public class BoolToBusyTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue) return boolValue ? "Busy..." : "Ready";
        return "Ready";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
