using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace GmtTestTool.Converters;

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

/// <summary>
/// 數值相等性轉可見性轉換器
/// 用於根據數值(如 uint)與參數比較來控制可見性
/// </summary>
[ValueConversion(typeof(uint), typeof(Visibility))]
public class NumericEqualityToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
            return Visibility.Collapsed;

        // 嘗試將兩者都轉換為 uint 進行比較
        try
        {
            uint valueUint = System.Convert.ToUInt32(value);
            uint paramUint = System.Convert.ToUInt32(parameter);
            return valueUint == paramUint ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            // 如果轉換失敗，回退到字串比較
            return value.ToString() == parameter.ToString()
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 數值不等性轉可見性轉換器
/// 用於根據數值(如 uint)與參數不相等來顯示可見性
/// </summary>
[ValueConversion(typeof(uint), typeof(Visibility))]
public class NumericInequalityToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
            return Visibility.Collapsed;

        try
        {
            uint valueUint = System.Convert.ToUInt32(value);
            uint paramUint = System.Convert.ToUInt32(parameter);
            return valueUint != paramUint ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            return value.ToString() != parameter.ToString()
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
