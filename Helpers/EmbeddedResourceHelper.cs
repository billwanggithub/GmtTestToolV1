using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace GmtTestTool.Helpers
{
    /// <summary>
    /// 嵌入式資源載入輔助類
    /// 優先從嵌入式資源載入，如果找不到則回退到文件系統
    /// </summary>
    public static class EmbeddedResourceHelper
    {
        /// <summary>
        /// 載入 JSON 文件內容（嵌入式資源優先，文件系統備援）
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <returns>JSON 文件內容</returns>
        /// <exception cref="FileNotFoundException">當嵌入式資源和文件系統都找不到文件時拋出</exception>
        public static string LoadJsonFile(string filePath)
        {
            // 1. 嘗試從嵌入式資源載入
            string fileName = Path.GetFileName(filePath);
            string resourceName = $"GmtTestTool.chips.{fileName}";

            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream(resourceName);

            if (stream != null)
            {
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }

            // 2. 回退到文件系統
            if (File.Exists(filePath))
            {
                return File.ReadAllText(filePath);
            }

            throw new FileNotFoundException($"找不到 JSON 文件（嵌入式資源或文件系統）：{fileName}");
        }

        /// <summary>
        /// 非同步載入 JSON 文件內容
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <returns>JSON 文件內容</returns>
        public static async Task<string> LoadJsonFileAsync(string filePath)
        {
            return await Task.Run(() => LoadJsonFile(filePath));
        }
    }
}
