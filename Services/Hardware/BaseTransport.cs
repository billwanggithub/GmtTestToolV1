using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 傳輸層基礎類別
    /// 提供通用的超時、取消和錯誤處理邏輯
    /// </summary>
    public abstract class BaseTransport : ITransportLayer
    {
        protected readonly ILogger Logger;
        protected bool Disposed;

        /// <summary>
        /// 預設超時時間（毫秒）
        /// </summary>
        protected virtual int DefaultTimeoutMs => 5000;

        protected BaseTransport(ILogger logger)
        {
            Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public abstract bool IsConnected { get; }

        public abstract Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

        public abstract Task DisconnectAsync(CancellationToken cancellationToken = default);

        public abstract Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default);

        public abstract Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default);

        public abstract Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default);

        public abstract Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default);

        public abstract Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default);

        public virtual Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public virtual Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Array.Empty<byte>());

        public virtual Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        /// <summary>
        /// 執行帶超時的操作
        /// </summary>
        protected async Task<T> ExecuteWithTimeoutAsync<T>(
            Func<CancellationToken, Task<T>> action,
            int timeoutMs,
            string timeoutMessage,
            CancellationToken externalToken = default)
        {
            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken, timeoutCts.Token);

            try
            {
                return await action(linkedCts.Token);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException($"{timeoutMessage} ({timeoutMs}ms)");
            }
        }

        /// <summary>
        /// 執行帶預設超時的操作
        /// </summary>
        protected Task<T> ExecuteWithDefaultTimeoutAsync<T>(
            Func<CancellationToken, Task<T>> action,
            string operation,
            CancellationToken cancellationToken = default)
        {
            return ExecuteWithTimeoutAsync(
                action,
                DefaultTimeoutMs,
                $"{operation}超時",
                cancellationToken);
        }

        /// <summary>
        /// 檢查連接狀態並拋出異常
        /// </summary>
        protected void ThrowIfNotConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("裝置未連接");
        }

        /// <summary>
        /// 檢查是否已釋放並拋出異常
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (Disposed)
                throw new ObjectDisposedException(GetType().Name);
        }

        public virtual void Dispose()
        {
            if (Disposed)
                return;

            Disposed = true;
        }
    }
}
