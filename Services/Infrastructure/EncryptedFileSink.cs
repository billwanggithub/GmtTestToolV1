using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using System;
using System.IO;
using System.Text;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// 簡單的加密日誌 Sink (使用 XOR 加密)
/// 用於滿足 GEMINI.md 中「寫入檔案的 log 需加密處理」的規範
/// </summary>
public class EncryptedFileSink : ILogEventSink, IDisposable
{
    private readonly string _path;
    private readonly ITextFormatter _formatter;
    private readonly object _syncRoot = new object();
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("GMT_LOG_SECRET_2026");

    public EncryptedFileSink(string path, ITextFormatter formatter)
    {
        _path = path;
        _formatter = formatter;
        
        // 確保目錄存在
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    public void Emit(LogEvent logEvent)
    {
        lock (_syncRoot)
        {
            using (var sw = new StringWriter())
            {
                _formatter.Format(logEvent, sw);
                var message = sw.ToString();
                var bytes = Encoding.UTF8.GetBytes(message);
                
                // 簡單的 XOR 加密
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = (byte)(bytes[i] ^ Key[i % Key.Length]);
                }

                // 以附加模式寫入二進位檔案
                using (var fs = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    fs.Write(bytes, 0, bytes.Length);
                }
            }
        }
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// Serilog 擴充方法，方便配置 EncryptedFileSink
/// </summary>
public static class EncryptedFileSinkExtensions
{
    public static Serilog.LoggerConfiguration EncryptedFile(
        this Serilog.Configuration.LoggerSinkConfiguration sinkConfiguration,
        string path,
        Serilog.Formatting.ITextFormatter formatter)
    {
        return sinkConfiguration.Sink(new EncryptedFileSink(path, formatter));
    }
}
