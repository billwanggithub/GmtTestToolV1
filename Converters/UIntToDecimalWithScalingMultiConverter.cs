using System;
using System.Globalization;
using System.Windows.Data;

namespace GmtTestTool.Converters
{
    /// <summary>
    /// 將 UInt/UShort 乘以 Decimal 換算因子,並顯示為字串
    /// 用於 Offset → 微秒的換算顯示
    /// </summary>
    public class UIntToDecimalWithScalingMultiConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2)
                return "N/A";

            // values[0]: uint or ushort (offset)
            // values[1]: decimal (scaling factor, e.g., GclkPeriodUs)

            if (values[1] is decimal scalingFactor)
            {
                if (values[0] is uint uintValue)
                {
                    decimal result = uintValue * scalingFactor;
                    return $"{Math.Round(result, 0)} μs";
                }
                else if (values[0] is ushort ushortValue)
                {
                    decimal result = ushortValue * scalingFactor;
                    return $"{Math.Round(result, 0)} μs";
                }
            }

            return "N/A";
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException("UIntToDecimalWithScalingMultiConverter does not support ConvertBack.");
        }
    }
}
