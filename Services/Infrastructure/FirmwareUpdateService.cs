using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    public class FirmwareUpdateService : IFirmwareUpdateService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        
        // Bootloader 協定常數
        private const string BootHeader = "GMTboot:";
        private const int PacketSize = 64;
        private const int ChunkSize = 1024;
        private const int PacketsPerChunk = ChunkSize / PacketSize; // 16 packets = 1 chunk
        private const uint DefaultStartAddress = 0x8000;
        
        // 超時與重試設定
        private const int AckTimeoutMs = 2000;
        private const int ReconnectionMaxRetries = 10;
        private const int ReconnectionRetryDelayMs = 1000;
        private const int BootloaderInitialDelayMs = 2000;

        public event EventHandler<int>? ProgressChanged;
        public event EventHandler<string>? StatusChanged;

        public FirmwareUpdateService(ITransportLayer transport, ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task StartUpdateAsync(string firmwarePath, bool skipBootloaderEntry = false, CancellationToken cancellationToken = default)
        {
            try
            {
                ValidateConnection();

                // 1. 讀取並對齊韌體資料
                NotifyStatus($"讀取檔案: {Path.GetFileName(firmwarePath)}");
                byte[] rawData = await File.ReadAllBytesAsync(firmwarePath, cancellationToken);
                byte[] alignedData = AlignDataToChunkSize(rawData);

                // 2. 加密處理 (XOR 0xFF)
                NotifyStatus("正在進行數據編碼...");
                ApplyXorEncryption(alignedData);

                // 3. 進入 Bootloader 模式並等待重新連線 (若需要)
                if (!skipBootloaderEntry)
                {
                    NotifyStatus("正在請求進入 Bootloader 模式...");
                    await EnterBootloaderAsync(cancellationToken);
                    NotifyStatus("正在等待裝置重新連線 (Boot Mode)...");
                    await Task.Delay(BootloaderInitialDelayMs, cancellationToken);
                    await WaitForReconnectionAsync(cancellationToken);
                }
                else
                {
                    NotifyStatus("已在 Bootloader 模式，跳過切換步驟...");
                }

                // 4. 初始化 Flash 位址
                NotifyStatus("初始化 Flash 位址...");
                await SendBootCommandAsync(0x00, DefaultStartAddress, cancellationToken);
                await Task.Delay(100, cancellationToken);

                // 5. 燒錄韌體
                await FlashFirmwareAsync(alignedData, cancellationToken);

                // 6. 重啟裝置
                await ResetMcuAsync(cancellationToken);

                NotifyStatus("韌體更新成功！");
                NotifyProgress(100);
            }
            catch (Exception ex)
            {
                _logger.Error($"韌體更新失敗: {ex.Message}");
                NotifyStatus($"錯誤: {ex.Message}");
                throw;
            }
        }

        public async Task EnterBootloaderAsync(CancellationToken cancellationToken = default)
        {
            if (!_transport.IsConnected) return;

            NotifyStatus("正在請求進入 Bootloader 模式...");
            await _transport.SendCommandAsync("RTC:set:0:424CA5A5\n", cancellationToken: cancellationToken);
            await _transport.SendCommandAsync("*RST\n", cancellationToken: cancellationToken);
        }

        public async Task ResetMcuAsync(CancellationToken cancellationToken = default)
        {
            if (!_transport.IsConnected) return;

            NotifyStatus("正在重啟裝置...");
            await SendBootCommandAsync(0x01, 0, cancellationToken);
            await Task.Delay(500, cancellationToken);
        }

        // ==================== 私有輔助方法 ====================

        private void ValidateConnection()
        {
            if (!_transport.IsConnected)
            {
                throw new InvalidOperationException("裝置未連接");
            }
        }

        private byte[] AlignDataToChunkSize(byte[] rawData)
        {
            int alignedLength = ((rawData.Length + ChunkSize - 1) / ChunkSize) * ChunkSize;
            byte[] aligned = Enumerable.Repeat((byte)0xFF, alignedLength).ToArray();
            Array.Copy(rawData, 0, aligned, 0, rawData.Length);
            return aligned;
        }

        private void ApplyXorEncryption(byte[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                data[i] ^= 0xFF;
            }
        }

        private async Task WaitForReconnectionAsync(CancellationToken cancellationToken)
        {
            if (_transport.IsConnected) return;

            for (int retry = 0; retry < ReconnectionMaxRetries; retry++)
            {
                await Task.Delay(ReconnectionRetryDelayMs, cancellationToken);
                if (_transport.IsConnected) return;
            }

            throw new TimeoutException("無法切換至 Bootloader 模式或連線遺失");
        }

        private async Task FlashFirmwareAsync(byte[] data, CancellationToken cancellationToken)
        {
            NotifyStatus("開始燒錄韌體...");
            int totalPackets = data.Length / PacketSize;

            for (int packetIndex = 0; packetIndex < totalPackets; packetIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 發送單個封包
                byte[] packet = ExtractPacket(data, packetIndex);
                await _transport.SendFlashDataAsync(packet, cancellationToken);

                // 每個 Chunk 結束或最後一個封包時等待 ACK
                bool isChunkEnd = (packetIndex % PacketsPerChunk) == (PacketsPerChunk - 1);
                bool isLastPacket = packetIndex == totalPackets - 1;

                if (isChunkEnd || isLastPacket)
                {
                    await ValidateAckAsync(packetIndex, cancellationToken);
                    UpdateProgress(packetIndex + 1, totalPackets);
                }
            }
        }

        private byte[] ExtractPacket(byte[] data, int packetIndex)
        {
            byte[] packet = new byte[PacketSize];
            Array.Copy(data, packetIndex * PacketSize, packet, 0, PacketSize);
            return packet;
        }

        private async Task ValidateAckAsync(int packetIndex, CancellationToken cancellationToken)
        {
            byte[] response = await ReceiveWithTimeoutAsync(AckTimeoutMs, cancellationToken);
            
            if (!Encoding.ASCII.GetString(response).Contains(BootHeader))
            {
                throw new Exception($"寫入校驗失敗 at packet {packetIndex}");
            }
        }

        private void UpdateProgress(int currentPacket, int totalPackets)
        {
            int progress = (int)((double)currentPacket / totalPackets * 100);
            NotifyProgress(progress);
            NotifyStatus($"已寫入 {currentPacket * PacketSize} bytes ({progress}%)...");
        }

        private async Task SendBootCommandAsync(byte cmdCode, uint param, CancellationToken ct)
        {
            byte[] cmd = new byte[PacketSize];
            byte[] header = Encoding.ASCII.GetBytes(BootHeader);
            Array.Copy(header, cmd, header.Length);

            cmd[8] = cmdCode;
            cmd[9] = (byte)':';
            cmd[10] = (byte)(param >> 24);
            cmd[11] = (byte)(param >> 16);
            cmd[12] = (byte)(param >> 8);
            cmd[13] = (byte)param;

            await _transport.SendFlashDataAsync(cmd, ct);
        }

        private async Task<byte[]> ReceiveWithTimeoutAsync(int timeoutMs, CancellationToken ct)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeoutMs);
            
            try
            {
                return await _transport.ReceiveFlashDataAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException("等待裝置回應逾時 (ACK Timeout)");
            }
        }

        private void NotifyProgress(int progress)
        {
            ProgressChanged?.Invoke(this, progress);
        }

        private void NotifyStatus(string status)
        {
            _logger.Information($"[FirmwareUpdate] {status}");
            StatusChanged?.Invoke(this, status);
        }
    }
}