using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 傳輸層介面
    /// 抽象底層通訊方式（USB/HID、USB/CDC 等）（完全異步）
    /// </summary>
    public interface ITransportLayer : IDisposable
    {
        /// <summary>
        /// 是否已連接
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// 異步連接到硬體
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>是否成功連接</returns>
        Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 異步斷開連接
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        Task DisconnectAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送資料
        /// </summary>
        /// <param name="data">要發送的資料</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>發送操作的非同步任務</returns>
        Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 接收資料
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>接收到的資料</returns>
        Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送 Flash 資料（用於韌體更新）
        /// Header = 0xA2
        /// </summary>
        Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 接收 Flash 資料（用於韌體更新）
        /// </summary>
        Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送混合數據（命令 + 二進位資料）
        /// Header = 0xA1, Type = 0x01
        /// </summary>
        Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送命令字串（便捷方法）
        /// </summary>
        /// <param name="command">命令字串</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default);

        /// <summary>
        /// 接收回應字串（便捷方法）
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>回應字串</returns>
        Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 接收命令回應原始位元組（用於 get? config 等二進位回應）
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>回應位元組陣列</returns>
        Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default);
    }
}
