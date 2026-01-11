using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.Services;

/// <summary>
/// 定義 Python 腳本執行服務介面
/// 負責執行嵌入式 Python 腳本並回傳結果
/// </summary>
public interface IPythonService
{
    /// <summary>
    /// 執行指定名稱的 Python 腳本
    /// </summary>
    /// <param name="scriptName">腳本檔名 (例如: "generate_options.py")</param>
    /// <returns>
    /// 腳本執行結果列表
    /// 若為 Map 模式，列表元素為 Dictionary (包含 index/value)
    /// 若為 List 模式，列表元素為數值或字串
    /// </returns>
    Task<List<object?>?> RunScriptAsync(string scriptName);
}
