using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using System.IO;
using System.Text;

namespace GmtTestTool.Helpers;

/// <summary>
/// XOR 加密 Serilog Sink
/// 用於日誌檔案自動加密（User/BackDoor Mode）
/// 
/// 修正策略：繞過 StreamWriter 緩衝，直接寫入加密 bytes
/// 確保與 FileHelper.Xor() 的 XOR 算法完全一致
/// </summary>
public class XorEncryptedFileSink : ILogEventSink, IDisposable
{
    private readonly ITextFormatter _formatter;
    private readonly FileStream _fileStream;
    private readonly byte[] _xorKey;
    private long _totalBytesWritten;
    private readonly object _syncRoot = new object();
    private bool _disposed;

    /// <summary>
    /// 建構函式
    /// </summary>
    /// <param name="filePath">日誌檔案路徑</param>
    /// <param name="formatter">Serilog 格式化器</param>
    public XorEncryptedFileSink(string filePath, ITextFormatter formatter)
    {
        _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

        // 直接使用 FileStream，避免 StreamWriter 緩衝問題
        _fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 4096, useAsync: false);
        
        // 準備 XOR key（與 FileHelper.Xor 一致）
        string key = Models.GlobalConstants.Security.DefaultAESKey;
        _xorKey = Encoding.UTF8.GetBytes(key.PadRight(16).Substring(0, 16));
        _totalBytesWritten = 0;
    }

    /// <summary>
    /// 發送日誌事件
    /// </summary>
    public void Emit(LogEvent logEvent)
    {
        if (logEvent == null) throw new ArgumentNullException(nameof(logEvent));

        lock (_syncRoot)
        {
            if (_disposed) return;

            // 格式化日誌到記憶體 StringWriter
            using (var stringWriter = new StringWriter())
            {
                _formatter.Format(logEvent, stringWriter);
                string logMessage = stringWriter.ToString();
                
                // 轉換為 UTF-8 bytes
                byte[] plainBytes = Encoding.UTF8.GetBytes(logMessage);
                
                // XOR 加密
                byte[] encryptedBytes = new byte[plainBytes.Length];
                for (int i = 0; i < plainBytes.Length; i++)
                {
                    encryptedBytes[i] = (byte)(plainBytes[i] ^ _xorKey[(_totalBytesWritten + i) % _xorKey.Length]);
                }
                
                // 寫入加密資料
                _fileStream.Write(encryptedBytes, 0, encryptedBytes.Length);
                _fileStream.Flush();
                
                // 更新全域位置
                _totalBytesWritten += plainBytes.Length;
            }
        }
    }

    /// <summary>
    /// 釋放資源
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            lock (_syncRoot)
            {
                _fileStream?.Flush();
                _fileStream?.Dispose();
                _disposed = true;
            }
        }
    }
}
