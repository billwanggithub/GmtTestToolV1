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
