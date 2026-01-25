using System.IO;
using System.Text;

namespace GmtTestTool.Helpers;

/// <summary>
/// XOR 加密 Stream Wrapper
/// 
/// ⚠️ 已棄用：因 StreamWriter 緩衝問題導致 XOR key 索引錯位
/// 請改用 XorEncryptedFileSink 直接控制加密過程
/// 
/// 保留此檔案僅供參考和歷史記錄
/// </summary>
public class XorEncryptionStream : Stream
{
    private readonly Stream _baseStream;
    private readonly byte[] _key;
    private long _totalBytesWritten;  // 追蹤全域寫入位置
    private bool _disposed;

    /// <summary>
    /// 建構函式
    /// </summary>
    /// <param name="baseStream">底層檔案 Stream</param>
    /// <param name="key">加密金鑰（使用 GlobalConstants.Security.DefaultAESKey，與 FileHelper.Xor 一致）</param>
    public XorEncryptionStream(Stream baseStream, string? key = null)
    {
        _baseStream = baseStream ?? throw new ArgumentNullException(nameof(baseStream));
        key ??= Models.GlobalConstants.Security.DefaultAESKey;
        // 與 FileHelper.Xor 一致：PadRight(16).Substring(0, 16)
        _key = Encoding.UTF8.GetBytes(key.PadRight(16).Substring(0, 16));
        _totalBytesWritten = 0;
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => _baseStream.CanWrite;
    public override long Length => _baseStream.Length;
    public override long Position
    {
        get => _baseStream.Position;
        set => throw new NotSupportedException("Seek operations are not supported on XorEncryptionStream.");
    }

    /// <summary>
    /// 寫入加密資料
    /// </summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0 || offset >= buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException(nameof(count));

        // 加密資料 - 使用全域位置計算金鑰索引
        byte[] encryptedBuffer = new byte[count];
        for (int i = 0; i < count; i++)
        {
            // 與 FileHelper.Xor 一致：使用 (_totalBytesWritten + i) 作為金鑰索引
            encryptedBuffer[i] = (byte)(buffer[offset + i] ^ _key[(_totalBytesWritten + i) % _key.Length]);
        }

        // 寫入加密後的資料
        _baseStream.Write(encryptedBuffer, 0, count);
        _totalBytesWritten += count;
    }

    /// <summary>
    /// 非同步寫入加密資料
    /// </summary>
    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0 || offset >= buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException(nameof(count));

        // 加密資料 - 使用全域位置計算金鑰索引
        byte[] encryptedBuffer = new byte[count];
        for (int i = 0; i < count; i++)
        {
            // 與 FileHelper.Xor 一致：使用 (_totalBytesWritten + i) 作為金鑰索引
            encryptedBuffer[i] = (byte)(buffer[offset + i] ^ _key[(_totalBytesWritten + i) % _key.Length]);
        }

        // 寫入加密後的資料
        await _baseStream.WriteAsync(encryptedBuffer, 0, count, cancellationToken);
        _totalBytesWritten += count;
    }

    public override void Flush() => _baseStream.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => _baseStream.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("Read operations are not supported on XorEncryptionStream.");
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException("Seek operations are not supported on XorEncryptionStream.");
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException("SetLength is not supported on XorEncryptionStream.");
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _baseStream?.Flush();
                _baseStream?.Dispose();
            }
            _disposed = true;
        }
        base.Dispose(disposing);
    }
}
