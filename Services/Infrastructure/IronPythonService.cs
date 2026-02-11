using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;
using GmtTestTool.Services;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// IronPython 腳本執行服務
/// </summary>
public class IronPythonService : IPythonService
{
    private readonly ScriptEngine _engine;
    private readonly ILogger _logger;
    private readonly string _scriptsDirectory;

    public IronPythonService(ILogger logger)
    {
        _logger = logger;
        _engine = Python.CreateEngine();

        // 設定腳本目錄（檔案系統覆蓋用）
        _scriptsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "formulas");
    }

    /// <summary>
    /// 載入腳本內容（檔案系統優先，嵌入式資源備援）
    /// </summary>
    private string? LoadScriptContent(string scriptName)
    {
        // 1. 優先從檔案系統載入（允許用戶覆蓋）
        string scriptPath = Path.Combine(_scriptsDirectory, scriptName);
        if (File.Exists(scriptPath))
        {
            _logger.Debug($"[Python] 從檔案系統載入腳本: {scriptPath}");
            return File.ReadAllText(scriptPath);
        }

        // 2. 回退到嵌入式資源
        string resourceName = $"GmtTestTool.scripts.formulas.{scriptName}";
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream != null)
        {
            using var reader = new StreamReader(stream);
            _logger.Debug($"[Python] 從嵌入式資源載入腳本: {resourceName}");
            return reader.ReadToEnd();
        }

        return null;
    }

    public async Task<List<object?>?> RunScriptAsync(string scriptName)
    {
        _logger.Debug($"[Python] 正在執行腳本: {scriptName}");
        return await Task.Run(() =>
        {
            try
            {
                var scriptContent = LoadScriptContent(scriptName);
                if (scriptContent == null)
                {
                    _logger.Warning($"[Python] 腳本不存在（檔案系統和嵌入式資源均未找到）: {scriptName}");
                    return null;
                }

                var scope = _engine.CreateScope();

                // 執行腳本
                var source = _engine.CreateScriptSourceFromString(scriptContent);
                source.Execute(scope);

                // 獲取結果變數 "items"
                if (scope.TryGetVariable("items", out object result))
                {
                    if (result is System.Collections.IList list)
                    {
                        var output = new List<object?>();
                        foreach (var item in list)
                        {
                            output.Add(item);
                        }
                        _logger.Debug($"[Python] 腳本 {scriptName} 執行成功，回傳 {output.Count} 個項目");
                        return output;
                    }
                    else
                    {
                        _logger.Warning($"[Python] 腳本 {scriptName} 的 'items' 變數不是 List 類型 ({result?.GetType().Name})");
                    }
                }
                else
                {
                    _logger.Warning($"[Python] 腳本 {scriptName} 未定義 'items' 變數");
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.Error($"[Python] 執行腳本失敗 ({scriptName}): {ex.Message}");
                return null;
            }
        });
    }
}
