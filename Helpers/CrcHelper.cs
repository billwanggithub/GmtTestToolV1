using GmtTestTool.Models;

namespace GmtTestTool.Helpers;

/// <summary>
/// CRC 計算輔助類
/// 實現 CRC-16-CCITT 算法
/// </summary>
public static class CrcHelper
{
    // CRC-16-CCITT 查找表
    public static readonly ushort[] Crc16Table = new ushort[256];

    static CrcHelper()
    {
        // 預先計算 CRC-16-CCITT 查找表
        const ushort polynomial16 = 0x1021; // CRC-16-CCITT polynomial
        for (ushort i = 0; i < 256; i++)
        {
            ushort crc = (ushort)(i << 8);
            for (int j = 0; j < 8; j++)
            {
                if ((crc & 0x8000) != 0)
                {
                    crc = (ushort)((crc << 1) ^ polynomial16);
                }
                else
                {
                    crc <<= 1;
                }
            }
            Crc16Table[i] = crc;
        }
    }

    /// <summary>
    /// 計算 CRC-16-CCITT
    /// </summary>
    /// <param name="bytes">位元組陣列</param>
    /// <returns>計算出的 CRC-16 值</returns>
    public static ushort CalculateCrc16(byte[] bytes)
    {
        if (bytes == null)
            throw new ArgumentNullException(nameof(bytes));

        ushort crc = 0xFFFF; // CRC-16-CCITT 初始值

        // 使用預先計算的查找表更新 CRC 值
        foreach (byte b in bytes)
        {
            byte tableIndex = (byte)((crc >> 8) ^ b);
            crc = (ushort)((crc << 8) ^ Crc16Table[tableIndex]);
        }
        return crc;
    }

    /// <summary>
    /// 計算 CRC-16-CCITT（從 uint 陣列）
    /// </summary>
    /// <param name="uintData">uint 陣列</param>
    /// <returns>計算出的 CRC-16 值</returns>
    public static ushort CalculateCrc16(uint[] uintData)
    {
        byte[] bytes = uintData.Select(i => (byte)(i & 0xFF)).ToArray();
        return CalculateCrc16(bytes);
    }

    /// <summary>
    /// 計算 CRC-16-CCITT（僅從 RegisterModel 列表的數值計算）
    /// </summary>
    /// <param name="list">RegisterModel 列表</param>
    /// <returns>計算出的 CRC-16 值</returns>
    public static ushort CalculateCrc16(List<RegisterModel>? list)
    {
        if (list == null || list.Count == 0)
        {
            return 0;
        }

        // 提取數值並根據 RegisterModel.Size 決定位元組數 (Big Endian)
        var payload = new List<byte>();
        foreach (var reg in list.Where(x => x != null).OrderBy(x => x.AddressOffset))
        {
            uint val = reg.Value;

            if (reg.Size <= 8)
            {
                payload.Add((byte)(val & 0xFF));
            }
            else if (reg.Size <= 16)
            {
                payload.Add((byte)((val >> 8) & 0xFF));
                payload.Add((byte)(val & 0xFF));
            }
            else if (reg.Size <= 24)
            {
                payload.Add((byte)((val >> 16) & 0xFF));
                payload.Add((byte)((val >> 8) & 0xFF));
                payload.Add((byte)(val & 0xFF));
            }
            else
            {
                payload.Add((byte)((val >> 24) & 0xFF));
                payload.Add((byte)((val >> 16) & 0xFF));
                payload.Add((byte)((val >> 8) & 0xFF));
                payload.Add((byte)(val & 0xFF));
            }
        }

        return CalculateCrc16(payload.ToArray());
    }
}
