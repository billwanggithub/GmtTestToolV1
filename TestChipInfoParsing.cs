using GmtTestTool.Models;

namespace GmtTestTool;

/// <summary>
/// 測試 ChipInfo 解析功能
/// </summary>
public class TestChipInfoParsing
{
    public static void TestParsing()
    {
        string xmlPath = @"D:\Temp\register\GmtTestTool\MXXXX.xml";

        try
        {
            var chips = SvdParser.GetAvailableChips(xmlPath);

            Console.WriteLine($"找到 {chips.Count} 個晶片：\n");

            foreach (var chip in chips)
            {
                Console.WriteLine($"裝置: {chip.DeviceName}");
                Console.WriteLine($"  名稱: {chip.Name}");
                Console.WriteLine($"  硬體版本: {chip.HardwareVersion}");
                Console.WriteLine($"  暫存器版本: {chip.RegisterVersion}");
                Console.WriteLine($"  描述: {chip.Description}");
                Console.WriteLine($"  通訊協定: {chip.Protocol}");
                Console.WriteLine($"  位址: {chip.Address}");
                Console.WriteLine();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"錯誤: {ex.Message}");
        }
    }
}
