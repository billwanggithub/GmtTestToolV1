using System.Globalization;
using System.Windows.Data;

namespace GmtTestTool.Converters;

/// <summary>
/// 布林值反轉轉換器
/// </summary>
[ValueConversion(typeof(bool), typeof(bool))]
public class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            return !boolValue;
        }
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            return !boolValue;
        }
        return false;
    }
}

/// <summary>
/// 唯讀狀態多重綁定轉換器
/// 輸入: [0] Item.IsReadOnly, [1] ViewModel.AllowEditReadOnly
/// 輸出: 最終的 IsReadOnly 狀態
/// </summary>
public class ReadOnlyMultiConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // values[0]: Item.IsReadOnly (本來是否唯讀)
        // values[1]: ViewModel.AllowEditReadOnly (是否強制允許編輯)

        bool isReadOnly = true;

        if (values.Length >= 2 && values[0] is bool ro && values[1] is bool allowEdit)
        {
            // 如果允許強制編輯(AllowEditReadOnly=true)，則唯讀狀態為 false
            // 否則，使用原始的 IsReadOnly 狀態
            isReadOnly = allowEdit ? false : ro;
        }

        // 檢查是否需要反轉 (用於 IsEnabled 綁定)
        if (parameter is string paramStr && paramStr.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            return !isReadOnly;
        }
        
        return isReadOnly;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
