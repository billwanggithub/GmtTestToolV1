using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        
        // 設定腳本目錄
        _scriptsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "formulas");
        
        // 確保目錄存在
        if (!Directory.Exists(_scriptsDirectory))
        {
            try
            {
                Directory.CreateDirectory(_scriptsDirectory);
            }
            catch (Exception ex)
            {
                _logger.Error($"無法建立腳本目錄 {_scriptsDirectory}: {ex.Message}");
            }
        }
    }

    public async Task<List<object?>?> RunScriptAsync(string scriptName)
    {
        _logger.Debug($"[Python] 正在執行腳本: {scriptName} (路徑: {_scriptsDirectory})");
        return await Task.Run(() =>
        {
            try
            {
                string scriptPath = Path.Combine(_scriptsDirectory, scriptName);
                if (!File.Exists(scriptPath))
                {
                    _logger.Warning($"[Python] 腳本不存在: {scriptPath}");
                    return null;
                }

                var scope = _engine.CreateScope();
                
                // 執行腳本
                _engine.ExecuteFile(scriptPath, scope);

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
