using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    public class FirmwareUpdateService : IFirmwareUpdateService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        
        // 根據 BootLoader.cs 的定義
        private const string BootHeader = "GMTboot:";
        private const int PacketSize = 64;
        private const int ChunkSize = 1024; // 每 1024 bytes 需要一次 ACK
        private const uint DefaultStartAddress = 0x8000;

        public event EventHandler<int>? ProgressChanged;
        public event EventHandler<string>? StatusChanged;

        public FirmwareUpdateService(ITransportLayer transport, ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task StartUpdateAsync(string firmwarePath, CancellationToken cancellationToken = default)
        {
            try
            {
                if (!_transport.IsConnected)
                {
                    throw new InvalidOperationException("裝置未連接");
                }

                // 1. 讀取並處理檔案
                NotifyStatus($"讀取檔案: {Path.GetFileName(firmwarePath)}");
                byte[] rawData = await File.ReadAllBytesAsync(firmwarePath, cancellationToken);
                
                // 補足 1024 對齊
                int alignedLength = ((rawData.Length + ChunkSize - 1) / ChunkSize) * ChunkSize;
                byte[] dataToShip = new byte[alignedLength];
                for (int i = 0; i < alignedLength; i++) dataToShip[i] = 0xFF;
                Array.Copy(rawData, 0, dataToShip, 0, rawData.Length);

                // 2. 加密處理 (XOR 0xFF)
                NotifyStatus("正在進行數據編碼...");
                BootLoaderCodec(dataToShip);

                // 3. 進入 Bootloader 模式
                await EnterBootloaderAsync(cancellationToken);
                
                NotifyStatus("正在等待裝置重新連線 (Boot Mode)...");
                // 給予裝置重啟時間
                await Task.Delay(2000, cancellationToken);

                // 檢查是否仍在 Bootloader 模式 (此處依賴 UsbDeviceManager 自動重新連線)
                if (!_transport.IsConnected)
                {
                    // 嘗試等待更長時間
                    for(int i = 0; i < 10 && !_transport.IsConnected; i++)
                    {
                        await Task.Delay(1000, cancellationToken);
                    }
                    if (!_transport.IsConnected) throw new TimeoutException("無法切換至 Bootloader 模式或連線遺失");
                }

                // 4. 設定起始位址 (Reset Page)
                NotifyStatus("初始化 Flash 位址...");
                await SendBootCommandAsync(0x00, DefaultStartAddress, cancellationToken);
                await Task.Delay(100, cancellationToken);

                // 5. 開始寫入
                NotifyStatus("開始燒錄韌體...");
                int totalPackets = dataToShip.Length / PacketSize;
                
                for (int i = 0; i < totalPackets; i++)
                {
                    if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException();

                    byte[] packet = new byte[PacketSize];
                    Array.Copy(dataToShip, i * PacketSize, packet, 0, PacketSize);

                    // 發送 64-byte 數據包
                    await _transport.SendFlashDataAsync(packet, cancellationToken);

                    // 每 16 個包 (1024 bytes) 等待一次回報並更新進度
                    if ((i % 16) == 15 || i == totalPackets - 1)
                    {
                        var response = await ReceiveWithTimeoutAsync(2000, cancellationToken);
                        string echo = Encoding.ASCII.GetString(response);
                        if (!echo.Contains(BootHeader))
                        {
                            throw new Exception($"寫入校驗失敗 at packet {i}");
                        }
                        
                        int progress = (int)((double)(i + 1) / totalPackets * 100);
                        NotifyProgress(progress);
                        NotifyStatus($"已寫入 {(i + 1) * PacketSize} bytes ({progress}%)...");
                    }
                }

                // 6. 設定讀取保護 (可選)
                // NotifyStatus("正在設定讀取保護...");
                // await SendBootCommandAsync(0x08, 0, cancellationToken);

                // 7. 重啟裝置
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

        private async Task SendBootCommandAsync(byte cmdCode, uint param, CancellationToken ct)
        {
            byte[] cmd = Encoding.ASCII.GetBytes(BootHeader);
            Array.Resize(ref cmd, PacketSize);
            cmd[8] = cmdCode;
            
            // 所有指令都加上 ':' 並填入參數 (如果不需要參數則為 0)
            cmd[9] = (byte)':';
            cmd[10] = (byte)(param >> 24);
            cmd[11] = (byte)(param >> 16);
            cmd[12] = (byte)(param >> 8);
            cmd[13] = (byte)(param >> 0);
            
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

        private void BootLoaderCodec(byte[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                data[i] ^= 0xFF;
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