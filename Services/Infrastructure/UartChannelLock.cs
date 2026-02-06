using System;
using System.Threading;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// 共享 UART 通道鎖 — 確保 MxxxxProtocolService 和 UartOverHidService
    /// 序列化存取同一個 USB HID 裝置上的 UART 通道。
    ///
    /// 問題: 兩個服務各自擁有獨立的 SemaphoreSlim，但共用同一個 HidDeviceInstance
    /// 和 HidReportParser.UartDataQueue。未協調的鎖導致命令交錯和回應混亂。
    ///
    /// 解決: 注入此單例，兩個服務共用同一個 SemaphoreSlim(1,1)。
    /// </summary>
    public class UartChannelLock : IDisposable
    {
        public SemaphoreSlim Lock { get; } = new SemaphoreSlim(1, 1);

        public void Dispose() => Lock.Dispose();
    }
}
