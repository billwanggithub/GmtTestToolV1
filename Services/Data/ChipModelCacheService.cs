using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Data
{
    /// <summary>
    /// Service for caching Chip Models (Peripherals/Registers) to ensure
    /// multiple views of the same chip share the same underlying data instance.
    /// </summary>
    public class ChipModelCacheService
    {
        // Key: ChipName (uppercase), Value: List of PeripheralModel
        private readonly ConcurrentDictionary<string, List<PeripheralModel>> _cache = new();
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        /// <summary>
        /// Retrieves cached chip data or loads it from file if not present.
        /// Thread-safe for concurrent access to the same chip.
        /// </summary>
        public async Task<List<PeripheralModel>> GetOrLoadChipDataAsync(
            string chipName, 
            string filePath, 
            JsonParser parser,
            IProgress<string>? progress = null)
        {
            if (string.IsNullOrEmpty(chipName)) throw new ArgumentNullException(nameof(chipName));
            
            string key = chipName.ToUpperInvariant();

            // Fast path: return existing cache
            if (_cache.TryGetValue(key, out var data))
            {
                return data;
            }

            // Get or create a lock for this specific chip
            var chipLock = _locks.GetOrAdd(key, k => new SemaphoreSlim(1, 1));
            
            await chipLock.WaitAsync();
            try
            {
                // Double-check cache after acquiring lock
                if (_cache.TryGetValue(key, out data))
                {
                    return data;
                }

                // Not in cache, proceed to load
                // Convert progress if necessary or pass directly if parser supports it
                // Note: JsonParser.ParseJsonFileAsync signature might need verification based on usage
                var loadedPeripherals = await parser.ParseJsonFileAsync(filePath, chipName, progress);

                // Store in cache
                _cache[key] = loadedPeripherals;
                
                return loadedPeripherals;
            }
            finally
            {
                chipLock.Release();
            }
        }

        /// <summary>
        /// Clear cache for a specific chip.
        /// Useful when force reloading definitions.
        /// </summary>
        public void ClearCache(string chipName)
        {
            string key = chipName.ToUpperInvariant();
            _cache.TryRemove(key, out _);
            // Note: We don't remove the lock to avoid race conditions, letting it persist is fine (lightweight)
        }

        /// <summary>
        /// Clear all caches
        /// </summary>
        public void ClearAll()
        {
            _cache.Clear();
            _locks.Clear();
        }
    }
}
