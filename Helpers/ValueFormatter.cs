using GmtTestTool.Models;
using System;
using System.Globalization;

namespace GmtTestTool.Helpers;

public static class ValueFormatter
{
    public static string Format(uint value, int bitWidth, NumericFormat format)
    {
        uint mask = GetMask(bitWidth);
        uint maskedValue = value & mask;

        return format switch
        {
            NumericFormat.Binary => Convert.ToString(maskedValue, 2).PadLeft(bitWidth, '0'),
            NumericFormat.Hex => FormatHex(maskedValue, bitWidth),
            NumericFormat.Decimal => maskedValue.ToString(),
            _ => maskedValue.ToString()
        };
    }

    public static string FormatHex(uint value, int bitWidth)
    {
        uint mask = GetMask(bitWidth);
        uint maskedValue = value & mask;
        int hexDigits = (bitWidth + 3) / 4;
        return $"0x{maskedValue.ToString($"X{hexDigits}")}";
    }

    public static bool TryParse(string input, int bitWidth, NumericFormat format, out uint result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(input)) return false;

        try
        {
            uint parsedValue = format switch
            {
                NumericFormat.Binary => Convert.ToUInt32(input.Replace("0b", "").Replace("0B", ""), 2),
                NumericFormat.Hex => Convert.ToUInt32(input.Replace("0x", "").Replace("0X", ""), 16),
                NumericFormat.Decimal => uint.Parse(input),
                _ => 0
            };

            result = parsedValue & GetMask(bitWidth);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryParseHex(string input, int bitWidth, out uint result)
    {
         return TryParse(input, bitWidth, NumericFormat.Hex, out result);
    }

    private static uint GetMask(int bitWidth)
    {
        return bitWidth >= 32 ? uint.MaxValue : (1u << bitWidth) - 1;
    }
}
