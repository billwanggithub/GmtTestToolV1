using System;
using System.Threading;
using System.Threading.Tasks;
using HidSharp;

namespace GmtTestTool.Services
{
    /// <summary>
    /// HID 報告接收事件參數
    /// </summary>
    public class HidReportReceivedEventArgs : EventArgs
    {
        public byte[] Data { get; }
        public int Length { get; }

        public HidReportReceivedEventArgs(byte[] data, int length)
        {
            Data = data;
            Length = length;
        }
    }

    /// <summary>
    /// HID 背景報告讀取服務
    /// 負責持續讀取 HID 報告並觸發事件
    /// </summary>
    public class HidReportReader : IDisposable
    {
        private readonly ILogger? _logger;
        private readonly HidReportParser _parser;
        private readonly int _reportSize;
        private readonly int _loopId;

        private CancellationTokenSource? _readCts;
        private Task? _readTask;
        private bool _disposed;
        private static int _loopCounter;

        /// <summary>
        /// 當接收到 HID 報告時觸發
        /// </summary>
        public event EventHandler<HidReportReceivedEventArgs>? ReportReceived;

        /// <summary>
        /// 當讀取循環出現錯誤時觸發
        /// </summary>
        public event EventHandler<string>? ErrorOccurred;

        /// <summary>
        /// 是否正在讀取
        /// </summary>
        public bool IsReading => _readTask != null && !_readTask.IsCompleted;

        public HidReportReader(HidReportParser parser, int reportSize = 64, ILogger? logger = null)
        {
            _parser = parser ?? throw new ArgumentNullException(nameof(parser));
            _reportSize = reportSize;
            _logger = logger;
            _loopId = Interlocked.Increment(ref _loopCounter);
        }

        /// <summary>
        /// 開始背景讀取
        /// </summary>
        public void Start(HidStream stream)
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));

            if (IsReading)
            {
                _logger?.Debug($"[HidReportReader] 背景讀取已在執行（迴圈 ID: {_loopId}）");
                return;
            }

            // 設置無限超時，事件驅動模式
            stream.ReadTimeout = Timeout.Infinite;

            _readCts = new CancellationTokenSource();
            _readTask = Task.Run(async () => await ReadLoopAsync(stream, _readCts.Token));

            _logger?.Debug($"[HidReportReader] 背景讀取已啟動（迴圈 ID: {_loopId}）");
        }

        /// <summary>
        /// 停止背景讀取
        /// </summary>
        public async Task StopAsync()
        {
            if (_readTask == null)
                return;

            _logger?.Debug($"[HidReportReader] 正在停止背景讀取（迴圈 ID: {_loopId}）...");

            _readCts?.Cancel();

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await _readTask.ConfigureAwait(false);
                stopwatch.Stop();
                _logger?.Debug($"[HidReportReader] 背景讀取已停止（迴圈 ID: {_loopId}，等待時間: {stopwatch.ElapsedMilliseconds}ms）");
            }
            catch (OperationCanceledException)
            {
                stopwatch.Stop();
                _logger?.Debug($"[HidReportReader] 背景讀取已取消（迴圈 ID: {_loopId}，等待時間: {stopwatch.ElapsedMilliseconds}ms）");
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger?.Error($"[HidReportReader] 停止背景讀取時發生錯誤（迴圈 ID: {_loopId}）：{ex.Message}");
            }
            finally
            {
                _readCts?.Dispose();
                _readCts = null;
                _readTask = null;
            }
        }

        /// <summary>
        /// 同步停止（用於 Dispose）
        /// </summary>
        private void StopSync()
        {
            if (_readTask == null)
                return;

            try
            {
                _readCts?.Cancel();

                if (!_readTask.Wait(TimeSpan.FromSeconds(3)))
                {
                    _logger?.Warning("[HidReportReader] 停止背景讀取超時（3秒）");
                }
            }
            catch (AggregateException ex)
            {
                if (ex.InnerException is not OperationCanceledException)
                {
                    _logger?.Error($"[HidReportReader] 停止時發生錯誤：{ex.InnerException?.Message ?? ex.Message}");
                }
            }
            finally
            {
                _readCts?.Dispose();
                _readCts = null;
                _readTask = null;
            }
        }

        private async Task ReadLoopAsync(HidStream stream, CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[_reportSize];

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

                        if (bytesRead > 0)
                        {
                            // 複製資料
                            byte[] dataReceived = new byte[bytesRead];
                            Array.Copy(buffer, dataReceived, bytesRead);

                            _logger?.Debug($"[HidReportReader] 接收到 {bytesRead} 位元組 HID 報告");

                            // 解析報告
                            _parser.ParseHidReport(dataReceived);

                            // 觸發事件
                            ReportReceived?.Invoke(this, new HidReportReceivedEventArgs(dataReceived, bytesRead));
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        _logger?.Debug($"[HidReportReader] 串流已關閉（迴圈 ID: {_loopId}）");
                        break;
                    }
                    catch (System.IO.IOException ex)
                    {
                        _logger?.Warning($"[HidReportReader] IO 錯誤（迴圈 ID: {_loopId}）：{ex.Message}");
                        ErrorOccurred?.Invoke(this, ex.Message);
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger?.Error($"[HidReportReader] 讀取錯誤（迴圈 ID: {_loopId}）：{ex.Message}");
                        ErrorOccurred?.Invoke(this, ex.Message);

                        // 錯誤後延遲重試
                        try
                        {
                            await Task.Delay(100, cancellationToken);
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                    }
                }
            }
            finally
            {
                _logger?.Debug($"[HidReportReader] 讀取迴圈已退出（迴圈 ID: {_loopId}）");
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            StopSync();
            _disposed = true;
        }
    }
}
