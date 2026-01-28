using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace GmtTestTool.Helpers
{
    /// <summary>
    /// 嵌入式資源載入輔助類
    /// 優先從文件系統載入（允許用戶覆蓋），如果找不到則回退到嵌入式資源
    /// </summary>
    public static class EmbeddedResourceHelper
    {
        /// <summary>
        /// 載入 JSON 文件內容（文件系統優先，嵌入式資源備援）
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <returns>JSON 文件內容</returns>
        /// <exception cref="FileNotFoundException">當文件系統和嵌入式資源都找不到文件時拋出</exception>
        public static string LoadJsonFile(string filePath)
        {
            return LoadJsonFile(filePath, "chips");
        }

        /// <summary>
        /// 載入 JSON 文件內容（文件系統優先，嵌入式資源備援）
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <param name="resourceFolder">嵌入式資源的資料夾名稱（預設: chips）</param>
        /// <returns>JSON 文件內容</returns>
        /// <exception cref="FileNotFoundException">當文件系統和嵌入式資源都找不到文件時拋出</exception>
        public static string LoadJsonFile(string filePath, string resourceFolder)
        {
            // 1. 優先從文件系統載入（允許用戶覆蓋內建的晶片定義）
            if (File.Exists(filePath))
            {
                return File.ReadAllText(filePath);
            }

            // 2. 回退到嵌入式資源
            string fileName = Path.GetFileName(filePath);
            string resourceName = $"GmtTestTool.{resourceFolder}.{fileName}";

            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream(resourceName);

            if (stream != null)
            {
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }

            throw new FileNotFoundException($"找不到 JSON 文件（文件系統或嵌入式資源）：{fileName}");
        }

        /// <summary>
        /// 非同步載入 JSON 文件內容
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <returns>JSON 文件內容</returns>
        public static async Task<string> LoadJsonFileAsync(string filePath)
        {
            return await Task.Run(() => LoadJsonFile(filePath, "chips"));
        }

        /// <summary>
        /// 非同步載入 JSON 文件內容
        /// </summary>
        /// <param name="filePath">文件路徑（可以是相對或絕對路徑）</param>
        /// <param name="resourceFolder">嵌入式資源的資料夾名稱（預設: chips）</param>
        /// <returns>JSON 文件內容</returns>
        public static async Task<string> LoadJsonFileAsync(string filePath, string resourceFolder)
        {
            return await Task.Run(() => LoadJsonFile(filePath, resourceFolder));
        }
    }
}
