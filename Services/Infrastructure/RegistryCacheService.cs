using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// Registry 快取服務介面
    /// </summary>
    public interface IRegistryCacheService
    {
        /// <summary>
        /// 初始化快取（同步版本，適用於啟動階段）
        /// </summary>
        void Initialize();

        /// <summary>
        /// 初始化快取（從 Registry 讀取所有設定）
        /// </summary>
        Task InitializeAsync();

        /// <summary>
        /// 取得設定值
        /// </summary>
        T GetValue<T>(string key, T defaultValue);

        /// <summary>
        /// 設定並儲存值（非同步寫入 Registry）
        /// </summary>
        void SetValue<T>(string key, T value);

        /// <summary>
        /// 快取是否已就緒
        /// </summary>
        bool IsInitialized { get; }
    }

    /// <summary>
    /// Registry 快取服務實作
    /// </summary>
    public class RegistryCacheService : IRegistryCacheService
    {
        private readonly ConcurrentDictionary<string, object> _cache = new();
        private readonly IServiceProvider _serviceProvider;
        private bool _isInitialized = false;
        private ILogger? _logger;

        public bool IsInitialized => _isInitialized;

        private ILogger Logger => _logger ??= _serviceProvider.GetRequiredService<ILogger>();

        public RegistryCacheService(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public void Initialize()
        {
            if (_isInitialized) return;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                if (key != null)
                {
                    foreach (var valueName in key.GetValueNames())
                    {
                        var val = key.GetValue(valueName);
                        if (val != null)
                        {
                            _cache[valueName] = val;
                            System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] Initialize: 載入 {valueName} = {val}");
                        }
                    }
                }
                _isInitialized = true;
                System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] Registry 快取初始化完成 (同步)，載入 {_cache.Count} 個項目");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] Initialize 失敗: {ex.Message}");
            }
        }

        public async Task InitializeAsync()
        {
            if (_isInitialized) return;

            try
            {
                // 使用 Task.Run 避免阻塞 UI 執行緒
                var readTask = Task.Run(() =>
                {
                    var data = new Dictionary<string, object>();
                    using var key = Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                    if (key != null)
                    {
                        foreach (var valueName in key.GetValueNames())
                        {
                            var val = key.GetValue(valueName);
                            if (val != null)
                            {
                                data[valueName] = val;
                            }
                        }
                    }
                    return data;
                });

                // 加上超時保護 (500ms)，使用 ConfigureAwait(false) 避免死鎖
                if (await Task.WhenAny(readTask, Task.Delay(500)).ConfigureAwait(false) == readTask)
                {
                    var result = await readTask.ConfigureAwait(false);
                    foreach (var kvp in result)
                    {
                        _cache[kvp.Key] = kvp.Value;
                    }
                    _isInitialized = true;
                    // [Plan C] ConsoleWindow 已在平行任務前開啟，可安全使用 Logger
                    Logger.Information($"Registry 快取初始化完成，載入 {result.Count} 個項目");
                }
                else
                {
                    // [Plan C] ConsoleWindow 已在平行任務前開啟，可安全使用 Logger
                    Logger.Warning("[OPT-4] Registry 快取初始化超時，將使用預設值");
                }
            }
            catch (Exception ex)
            {
                // [Plan C] ConsoleWindow 已在平行任務前開啟，可安全使用 Logger
                Logger.Error($"[OPT-4] Registry 快取初始化失敗: {ex.Message}");
            }
        }

        public T GetValue<T>(string key, T defaultValue)
        {
            if (_cache.TryGetValue(key, out var val))
            {
                try
                {
                    if (typeof(T) == typeof(bool) && val is int intVal)
                    {
                        return (T)(object)(intVal != 0);
                    }
                    var result = (T)Convert.ChangeType(val, typeof(T));
                    if (_logger != null)
                        Logger.Debug($"[RegistryCacheService] GetValue: key={key}, value={result}");
                    else
                        System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] GetValue: key={key}, value={result}");
                    return result;
                }
                catch (Exception ex)
                {
                    if (_logger != null)
                        Logger.Debug($"[RegistryCacheService] GetValue: key={key}, 轉換失敗 ({ex.Message})，使用預設值={defaultValue}");
                    else
                        System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] GetValue: key={key}, 轉換失敗 ({ex.Message})，使用預設值={defaultValue}");
                    return defaultValue;
                }
            }
            if (_logger != null)
                Logger.Debug($"[RegistryCacheService] GetValue: key={key}, 快取未命中，使用預設值={defaultValue}");
            else
                System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] GetValue: key={key}, 快取未命中，使用預設值={defaultValue}");
            return defaultValue;
        }

        public void SetValue<T>(string key, T value)
        {
            // 更新快取
            _cache[key] = value ?? throw new ArgumentNullException(nameof(value));
            if (_logger != null)
                Logger.Debug($"[RegistryCacheService] SetValue: key={key}, value={value} (快取已更新)");
            else
                System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] SetValue: key={key}, value={value} (快取已更新)");

            // 背景寫入 Registry
            var logger = _logger; // Snapshot for async operation
            Task.Run(() =>
            {
                try
                {
                    using var regKey = Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                    if (regKey != null)
                    {
                        object valToSave = value;
                        if (value is bool b) valToSave = b ? 1 : 0;

                        regKey.SetValue(key, valToSave);
                        if (logger != null)
                            logger.Debug($"[RegistryCacheService] SetValue: key={key}, value={valToSave} (已寫入 Registry)");
                        else
                            System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] SetValue: key={key}, value={valToSave} (已寫入 Registry)");
                    }
                }
                catch (Exception ex)
                {
                    if (logger != null)
                        logger.Error($"背景寫入 Registry 失敗 ({key}): {ex.Message}");
                    else
                        System.Diagnostics.Debug.WriteLine($"[RegistryCacheService] 背景寫入 Registry 失敗 ({key}): {ex.Message}");
                }
            });
        }
    }
}
