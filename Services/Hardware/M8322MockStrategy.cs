using System;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// M8322 模擬策略 (用於初期開發驗證)
    /// </summary>
    public class M8322MockStrategy : IMxxxxSpecificStrategy
    {
        private readonly Random _random = new Random();
        private double _time = 0;

        public async Task ExecuteProgrammingPatternAsync()
        {
            // 模擬發送 PGM Pattern 的延遲
            await Task.Delay(100);
        }

        public Task<RpmRawData?> ReadRpmRawDataAsync()
        {
            // 模擬正常回傳數據
            _time += 0.1;
            double sineValue = Math.Sin(_time) * 500 + 512;
            ushort speed = (ushort)Math.Clamp(sineValue, 0, 1023);
            ushort fullRaw = (ushort)(speed | 0x0040); // 模擬 0x89[6]=1 (close loop)
            return Task.FromResult<RpmRawData?>(new RpmRawData(speed, true, 0x40, fullRaw));
        }

        public double CalculateRpm(RpmRawData rawData)
        {
            // 模擬簡單的 1:1 轉換（使用 FullRaw 保持向後相容）
            return rawData.FullRaw;
        }
    }
}
