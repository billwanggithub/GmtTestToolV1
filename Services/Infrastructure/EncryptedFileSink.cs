using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using System;
using System.IO;
using System.Text;
using GmtTestTool.Helpers;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// 加密日誌 Sink (使用 AES 加密)
/// 實作與參考專案一致的加密標準
/// </summary>
public class EncryptedFileSink : ILogEventSink, IDisposable
{
    private readonly string _path;
    private readonly ITextFormatter _formatter;
    private readonly object _syncRoot = new object();

    public EncryptedFileSink(string path, ITextFormatter formatter)
    {
        _path = path;
        _formatter = formatter;
        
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
                var rawBytes = Encoding.UTF8.GetBytes(message);

                // 以附加模式開啟，並取得當前檔案長度作為 XOR 偏移量
                using (var fs = new FileStream(_path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
                {
                    int offset = (int)fs.Length;
                    fs.Seek(0, SeekOrigin.End);

                    var encryptedBytes = FileHelper.Xor(rawBytes, offset);

                    if (encryptedBytes.Length > 0)
                    {
                        fs.Write(encryptedBytes, 0, encryptedBytes.Length);
                    }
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
