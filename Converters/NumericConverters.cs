using System;
using System.Globalization;
using System.Windows.Data;
using GmtTestTool.Models;

namespace GmtTestTool.Converters;

/// <summary>
/// 十六進位值轉換器
/// 用於在 UI 和資料模型之間轉換十六進位字串
/// 支援 uint 和 byte 類型
/// </summary>
[ValueConversion(typeof(uint), typeof(string))]
[ValueConversion(typeof(byte), typeof(string))]
public class HexConverter : IValueConverter
{
    /// <summary>
    /// 將數值轉換為十六進位字串（用於顯示）
    /// ConverterParameter 可指定格式，例如 "X2"、"X4"（不含 0x 前綴）
    /// 未指定時使用預設格式（含 0x 前綴）
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        // 如果指定了 ConverterParameter（如 "X2", "X4"），使用該格式（不含 0x 前綴）
        if (parameter is string format && !string.IsNullOrEmpty(format))
        {
            if (value is uint uintVal)
                return uintVal.ToString(format);
            if (value is byte byteVal)
                return byteVal.ToString(format);
            return 0.ToString(format);
        }

        // 預設行為：含 0x 前綴
        if (value is uint uintValue)
        {
            return $"0x{uintValue:X8}";
        }
        else if (value is byte byteValue)
        {
            return $"0x{byteValue:X2}";
        }
        return "0x00";
    }

    /// <summary>
    /// 將十六進位字串轉換回數值（用於編輯）
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string strValue)
        {
            strValue = strValue.Trim().Replace("0x", "").Replace("0X", "");

            // 根據目標類型轉換
            if (targetType == typeof(byte))
            {
                if (byte.TryParse(strValue, NumberStyles.HexNumber, null, out byte byteResult))
                {
                    return byteResult;
                }
                return (byte)0;
            }
            else if (targetType == typeof(uint))
            {
                if (uint.TryParse(strValue, NumberStyles.HexNumber, null, out uint uintResult))
                {
                    return uintResult;
                }
                return 0u;
            }
        }
        return targetType == typeof(byte) ? (byte)0 : 0u;
    }
}

public class FormatToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not NumericFormat format)
            return 60.0;

        int bitWidth;
        if (values[1] is int i)
            bitWidth = i;
        else if (values[1] is uint u)
            bitWidth = (int)u;
        else
            return 60.0;

        return format switch
        {
            NumericFormat.Binary => Math.Max(60.0, bitWidth * 7.5 + 12),
            _ => 60.0
        };
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
