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
    ///
    /// Uses shared Task pattern: multiple concurrent callers for the same chip
    /// will await the same loading Task instead of blocking on a SemaphoreSlim.
    /// This prevents deadlocks when multiple RegisterViewViewModel instances
    /// simultaneously request the same chip data.
    /// </summary>
    public class ChipModelCacheService
    {
        // Key: ChipName (uppercase), Value: List of PeripheralModel (completed results)
        private readonly ConcurrentDictionary<string, List<PeripheralModel>> _cache = new();

        // Key: ChipName (uppercase), Value: in-flight loading Task (shared by all concurrent callers)
        private readonly ConcurrentDictionary<string, Task<List<PeripheralModel>>> _loadingTasks = new();

        /// <summary>
        /// Retrieves cached chip data or loads it from file if not present.
        /// Thread-safe: concurrent callers for the same chip share the same loading Task
        /// (no SemaphoreSlim held during loading, avoiding deadlocks).
        /// </summary>
        public async Task<List<PeripheralModel>> GetOrLoadChipDataAsync(
            string chipName,
            string filePath,
            JsonParser parser,
            IProgress<string>? progress = null,
            System.Threading.CancellationToken token = default)
        {
            if (string.IsNullOrEmpty(chipName)) throw new ArgumentNullException(nameof(chipName));

            string key = chipName.ToUpperInvariant();

            // Fast path: return existing cache
            if (_cache.TryGetValue(key, out var data))
            {
                return data;
            }

            // Get or create a shared loading task for this chip.
            // All concurrent callers for the same chip will await the same Task.
            // Only the first caller's parser/progress/filePath will be used for loading.
            // NOTE: We do NOT pass the caller's CancellationToken to the shared loading task,
            // because if one caller cancels, the shared task should still complete for others.
            // IMPORTANT: Use Task.Run to ensure loading starts on a thread pool thread,
            // not on the UI thread. This prevents deadlocks where Task.Run inside
            // ParseJsonFileAsync gets "Scheduled" but never picked up because the
            // UI thread's synchronous event chain hasn't fully yielded yet.
            var loadingTask = _loadingTasks.GetOrAdd(key, _ =>
                Task.Run(async () => await LoadAndCacheAsync(key, chipName, filePath, parser, progress)));

            try
            {
                return await loadingTask.WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // If THIS caller's token was cancelled, re-throw.
                // The shared loading task may still complete successfully for other callers.
                throw;
            }
            catch
            {
                // If the shared task failed, remove it so the next caller can retry
                _loadingTasks.TryRemove(key, out _);
                throw;
            }
        }

        /// <summary>
        /// Core loading logic — called once per chip, result shared by all concurrent callers.
        /// </summary>
        private async Task<List<PeripheralModel>> LoadAndCacheAsync(
            string key,
            string chipName,
            string filePath,
            JsonParser parser,
            IProgress<string>? progress)
        {
            try
            {
                var loadedPeripherals = await parser.ParseJsonFileAsync(filePath, chipName, progress)
                    .ConfigureAwait(false);

                // Store in result cache
                _cache[key] = loadedPeripherals;

                return loadedPeripherals;
            }
            finally
            {
                // Remove the in-flight task (result is now in _cache or an exception was thrown)
                _loadingTasks.TryRemove(key, out _);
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
            _loadingTasks.TryRemove(key, out _);
        }

        /// <summary>
        /// Clear all caches
        /// </summary>
        public void ClearAll()
        {
            _cache.Clear();
            _loadingTasks.Clear();
        }
    }
}
