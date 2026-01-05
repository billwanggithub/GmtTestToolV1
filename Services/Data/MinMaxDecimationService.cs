using GmtTestTool.Services.Interfaces;
using ScottPlot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GmtTestTool.Services.Data
{
    /// <summary>
    /// 實作峰值保留 (Min-Max) 數據抽取演算法
    /// </summary>
    public class MinMaxDecimationService : IDecimationService
    {
        public List<Coordinates> Decimate(List<Coordinates> rawData, int targetCount)
        {
            int n = rawData.Count;

            // 如果原始數據點數本來就很少，直接回傳
            if (n <= targetCount || targetCount <= 0)
            {
                return new List<Coordinates>(rawData);
            }

            // Min-Max 抽取：每個 Bucket 找出最大與最小值
            // 為了保留視覺特徵，我們需要 targetCount / 2 個 Buckets
            int bucketCount = targetCount / 2;
            int bucketSize = n / bucketCount;

            List<Coordinates> decimated = new List<Coordinates>(targetCount + 2);

            // 始終保留第一個點
            decimated.Add(rawData[0]);

            for (int i = 0; i < bucketCount; i++)
            {
                int start = i * bucketSize;
                int end = (i == bucketCount - 1) ? n : (i + 1) * bucketSize;

                if (start >= n) break;

                double minY = double.MaxValue;
                double maxY = double.MinValue;
                int minIdx = start;
                int maxIdx = start;

                for (int j = start; j < end; j++)
                {
                    double y = rawData[j].Y;
                    if (y < minY)
                    {
                        minY = y;
                        minIdx = j;
                    }
                    if (y > maxY)
                    {
                        maxY = y;
                        maxIdx = j;
                    }
                }

                // 根據索引順序加入，避免波形在 X 軸上反向跳轉
                if (minIdx < maxIdx)
                {
                    decimated.Add(rawData[minIdx]);
                    decimated.Add(rawData[maxIdx]);
                }
                else if (minIdx > maxIdx)
                {
                    decimated.Add(rawData[maxIdx]);
                    decimated.Add(rawData[minIdx]);
                }
                else
                {
                    decimated.Add(rawData[minIdx]);
                }
            }

            // 始終保留最後一個點
            if (decimated.Last().X != rawData[n - 1].X)
            {
                decimated.Add(rawData[n - 1]);
            }

            return decimated;
        }
    }
}
