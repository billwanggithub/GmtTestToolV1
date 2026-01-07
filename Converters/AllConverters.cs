using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace GmtTestTool.Converters;

#region Numeric Converters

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
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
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

#endregion

#region Logic Converters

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
        // 只要其中一個值為 True (例如本身唯讀或是唯寫模式)，則結果為 True
        return values.OfType<bool>().Any(b => b);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

#endregion

#region Color Converters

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

#endregion

#region Visibility Converters

/// <summary>
/// 布林值轉可見性轉換器
/// </summary>
[ValueConversion(typeof(bool), typeof(Visibility))]
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            bool invert = parameter?.ToString() == "Invert";
            bool result = invert ? !boolValue : boolValue;
            return result ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Visibility visibility)
        {
            return visibility == Visibility.Visible;
        }
        return false;
    }
}

/// <summary>
/// 反轉布林值轉可見性轉換器 (True -> Collapsed, False -> Visible)
/// </summary>
[ValueConversion(typeof(bool), typeof(Visibility))]
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            return boolValue ? Visibility.Collapsed : Visibility.Visible;
        }
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Visibility visibility)
        {
            return visibility != Visibility.Visible;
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
            return Visibility.Collapsed;

        // 情況1: 比較 ItemType 枚舉
        if (value is ViewModels.RegisterItemViewModel.ItemType itemType &&
            parameter is string targetTypeStr)
        {
            bool isMatch = itemType.ToString().Equals(targetTypeStr, StringComparison.OrdinalIgnoreCase);
            return isMatch ? Visibility.Visible : Visibility.Collapsed;
        }

        // 情況2: 比較數值(例如 BitWidth)
        // 將 value 和 parameter 都轉換為字串進行比較
        string valueStr = value.ToString() ?? string.Empty;
        string paramStr = parameter.ToString() ?? string.Empty;
        bool match = valueStr == paramStr;

        return match ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// BitWidth 大於 1 時顯示轉換器
/// </summary>
[ValueConversion(typeof(int), typeof(Visibility))]
public class BitWidthGreaterThanOneConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int bitWidth)
        {
            return bitWidth > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 檢查集合是否有元素的轉換器
/// 用於判斷 ItemList 或 ComboBoxList 是否有項目
/// </summary>
public class HasItemsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is System.Collections.IEnumerable enumerable)
        {
            return enumerable.Cast<object>().Any()
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// ComboBox (ItemList) 顯示邏輯轉換器
/// 條件：ComboBoxList 為空 且 ItemList 有值
/// </summary>
public class ComboBoxItemListVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length != 2) return Visibility.Collapsed;

        bool hasComboBoxList = values[0] is System.Collections.IEnumerable comboBoxList
            && comboBoxList.Cast<object>().Any();
        bool hasItemList = values[1] is System.Collections.IEnumerable itemList
            && itemList.Cast<object>().Any();

        return !hasComboBoxList && hasItemList
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// CheckBox 顯示邏輯轉換器
/// 條件：無 ComboBoxList、無 ItemList、BitWidth = 1
/// </summary>
public class CheckBoxVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length != 3) return Visibility.Collapsed;

        bool hasComboBoxList = values[0] is System.Collections.IEnumerable comboBoxList
            && comboBoxList.Cast<object>().Any();
        bool hasItemList = values[1] is System.Collections.IEnumerable itemList
            && itemList.Cast<object>().Any();
        bool isSingleBit = values[2] is int bitWidth && bitWidth == 1;

        return !hasComboBoxList && !hasItemList && isSingleBit
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// TextBox 顯示邏輯轉換器
/// 條件：無 ComboBoxList、無 ItemList、BitWidth > 1
/// </summary>
public class TextBoxVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length != 3) return Visibility.Collapsed;

        bool hasComboBoxList = values[0] is System.Collections.IEnumerable comboBoxList
            && comboBoxList.Cast<object>().Any();
        bool hasItemList = values[1] is System.Collections.IEnumerable itemList
            && itemList.Cast<object>().Any();
        bool isMultiBit = values[2] is int bitWidth && bitWidth > 1;

        return !hasComboBoxList && !hasItemList && isMultiBit
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Null 轉可見性轉換器（值為 null 時顯示）
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value == null ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Not Null 轉可見性轉換器（值不為 null 時顯示）
/// </summary>
public class NotNullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value != null ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

#endregion
