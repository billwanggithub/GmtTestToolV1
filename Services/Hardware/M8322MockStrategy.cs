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

        public Task<ushort?> ReadRpmRawDataAsync()
        {
            // 模擬正常回傳數據
            _time += 0.1;
            double sineValue = Math.Sin(_time) * 1000 + 3000;
            return Task.FromResult<ushort?>((ushort)sineValue);
        }

        public double CalculateRpm(ushort rawData)
        {
            // 模擬簡單的 1:1 轉換
            return rawData;
        }
    }
}
