using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HidSharp;

namespace GmtTestTool.Services
{
    /// <summary>
    /// HID 裝置認證服務
    /// 負責處理裝置認證流程
    /// </summary>
    public class HidAuthenticator
    {
        private readonly ILogger? _logger;

        public HidAuthenticator(ILogger? logger = null)
        {
            _logger = logger;
        }

        /// <summary>
        /// 執行裝置認證
        /// </summary>
        /// <param name="stream">HID 串流</param>
        /// <param name="authCommand">認證命令</param>
        /// <param name="expectedResponse">預期回應</param>
        /// <param name="useReportHeader">是否使用報告標頭</param>
        /// <param name="reportSize">報告大小</param>
        /// <param name="timeoutMs">超時時間（毫秒）</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>認證是否成功</returns>
        public async Task<bool> AuthenticateAsync(
            HidStream stream,
            string authCommand,
            string expectedResponse,
            bool useReportHeader,
            int reportSize = 64,
            int timeoutMs = 1000,
            CancellationToken cancellationToken = default)
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));

            if (string.IsNullOrWhiteSpace(authCommand))
                throw new ArgumentException("認證命令不能為空", nameof(authCommand));

            if (string.IsNullOrWhiteSpace(expectedResponse))
                throw new ArgumentException("預期回應不能為空", nameof(expectedResponse));

            try
            {
                // 準備認證命令
                var cmdBytes = ParseCommandWithHexValues(authCommand);

                // 發送命令
                await SendAuthCommandAsync(stream, cmdBytes, useReportHeader, reportSize, cancellationToken);

                // 讀取回應
                var response = await ReceiveAuthResponseAsync(stream, useReportHeader, reportSize, timeoutMs, cancellationToken);

                // 驗證回應
                bool isValid = response.Contains(expectedResponse);

                if (!isValid)
                {
                    _logger?.Debug($"認證失敗: 預期 '{expectedResponse}', 實際 '{response}'");
                }

                return isValid;
            }
            catch (Exception ex)
            {
                _logger?.Error($"認證過程發生錯誤: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 檢查是否需要認證（認證參數是否完整）
        /// </summary>
        public static bool RequiresAuthentication(string? authCommand, string? expectedResponse)
        {
            return !string.IsNullOrWhiteSpace(authCommand) && !string.IsNullOrWhiteSpace(expectedResponse);
        }

        private async Task SendAuthCommandAsync(
            HidStream stream,
            byte[] cmdBytes,
            bool useReportHeader,
            int reportSize,
            CancellationToken cancellationToken)
        {
            if (useReportHeader)
            {
                // 使用報告頭格式
                const int maxDataPerPacket = 61;
                int offset = 0;
                int remaining = cmdBytes.Length;

                while (remaining > 0)
                {
                    int chunkSize = Math.Min(remaining, maxDataPerPacket);
                    var dataOut = new byte[reportSize + 1];

                    dataOut[0] = 0x00; // Report ID
                    dataOut[1] = 0xA1; // Header
                    dataOut[2] = (byte)chunkSize;
                    dataOut[3] = 0x00; // Reserved

                    Array.Copy(cmdBytes, offset, dataOut, 4, chunkSize);

                    await stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                    offset += chunkSize;
                    remaining -= chunkSize;
                }
            }
            else
            {
                // 簡單格式（無報告頭）
                if (cmdBytes.Length > reportSize)
                    throw new ArgumentException($"認證命令長度 ({cmdBytes.Length}) 超過報告大小 ({reportSize})");

                var dataOut = new byte[reportSize + 1];
                dataOut[0] = 0x00; // Report ID
                Array.Copy(cmdBytes, 0, dataOut, 1, cmdBytes.Length);

                await stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);
            }
        }

        private async Task<string> ReceiveAuthResponseAsync(
            HidStream stream,
            bool useReportHeader,
            int reportSize,
            int timeoutMs,
            CancellationToken cancellationToken)
        {
            var dataIn = new byte[reportSize];
            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                await stream.ReadAtLeastAsync(dataIn, dataIn.Length, false, linkedCts.Token);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException($"認證超時 ({timeoutMs}ms)");
            }

            // 解碼回應
            if (useReportHeader)
            {
                // 標準格式：從 buffer[1] 開始解析（跳過 Report ID）
                return Encoding.ASCII.GetString(dataIn, 1, dataIn.Length - 1).TrimEnd('\0');
            }
            else
            {
                // 簡單格式：從 buffer[0] 開始解析
                return Encoding.ASCII.GetString(dataIn, 0, dataIn.Length).TrimEnd('\0');
            }
        }

        /// <summary>
        /// 解析命令字符串中的十六進制值
        /// 支持格式：GMTboot:0x05 → [G][M][T][b][o][o][t][:][0x05]
        /// </summary>
        private byte[] ParseCommandWithHexValues(string command)
        {
            var result = new System.Collections.Generic.List<byte>();
            int i = 0;

            while (i < command.Length)
            {
                // 檢查是否為 0x 開頭的十六進制值
                if (i + 3 < command.Length && command[i] == '0' && (command[i + 1] == 'x' || command[i + 1] == 'X'))
                {
                    string hexString = command.Substring(i + 2, Math.Min(2, command.Length - i - 2));

                    // 如果只有一個字符，也嘗試解析
                    if (hexString.Length == 1 && i + 3 < command.Length)
                    {
                        char nextChar = command[i + 3];
                        if (!Uri.IsHexDigit(nextChar))
                        {
                            if (byte.TryParse(hexString, System.Globalization.NumberStyles.HexNumber, null, out byte hexValue))
                            {
                                result.Add(hexValue);
                                i += 3;
                                continue;
                            }
                        }
                    }

                    // 嘗試解析兩個十六進制字符
                    if (hexString.Length >= 1 && byte.TryParse(hexString, System.Globalization.NumberStyles.HexNumber, null, out byte hexByte))
                    {
                        result.Add(hexByte);
                        i += 2 + hexString.Length;
                        continue;
                    }
                }

                // 普通字符，使用 ISO-8859-1 編碼
                byte[] charBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(new char[] { command[i] });
                result.AddRange(charBytes);
                i++;
            }

            return result.ToArray();
        }
    }
}
