using System;
using System.IO;
using GmtTestTool.Services;

namespace GmtTestTool;

/// <summary>
/// 測試 XML 和 JSON 轉換功能的工具類別
///
/// 使用方式：在需要測試時，將此類別的 RunTest() 方法標記為程式進入點
/// 或在其他地方呼叫此方法
/// </summary>
public class TestConversion
{
    /// <summary>
    /// 執行轉換測試
    /// </summary>
    public static void RunTest(string xmlPath)
    {
        Console.WriteLine("=== XML/JSON 轉換測試 ===\n");

        try
        {
            // 測試檔案路徑
            string jsonPath = Path.ChangeExtension(xmlPath, ".json");
            string reconvertedXmlPath = Path.GetFileNameWithoutExtension(xmlPath) + "_reconverted.xml";

            // 檢查 XML 檔案是否存在
            if (!File.Exists(xmlPath))
            {
                Console.WriteLine($"錯誤: 找不到檔案 {xmlPath}");
                Console.WriteLine("請確保 XML 檔案存在。");
                return;
            }

            Console.WriteLine($"1. 正在將 {xmlPath} 轉換為 JSON...");
            FormatConverter.ConvertXmlToJson(xmlPath, jsonPath);
            Console.WriteLine($"   ✓ 成功建立 {jsonPath}");
            Console.WriteLine($"   檔案大小: {new FileInfo(jsonPath).Length} bytes\n");

            Console.WriteLine($"2. 正在將 {jsonPath} 轉換回 XML...");
            FormatConverter.ConvertJsonToXml(jsonPath, reconvertedXmlPath);
            Console.WriteLine($"   ✓ 成功建立 {reconvertedXmlPath}");
            Console.WriteLine($"   檔案大小: {new FileInfo(reconvertedXmlPath).Length} bytes\n");

            Console.WriteLine("3. 測試完成！");
            Console.WriteLine($"   - 原始 XML: {xmlPath}");
            Console.WriteLine($"   - 轉換 JSON: {jsonPath}");
            Console.WriteLine($"   - 重建 XML: {reconvertedXmlPath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n錯誤: {ex.Message}");
            Console.WriteLine($"詳細資訊:\n{ex}");
        }
    }
}
