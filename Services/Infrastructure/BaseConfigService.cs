using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;
using Newtonsoft.Json;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// 配置服務的抽象基礎類別
    /// 所有配置服務應繼承此類別以獲得統一的載入/儲存邏輯
    /// </summary>
    /// <typeparam name="T">配置模型類型</typeparam>
    public abstract class BaseConfigService<T> : IConfigService<T> where T : class, new()
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly string _configFilePath;
        private T _currentConfig = new();

        /// <summary>
        /// 當前配置
        /// </summary>
        public T CurrentConfig => _currentConfig;

        /// <summary>
        /// 配置變更事件
        /// </summary>
        public event EventHandler<ConfigChangedEventArgs<T>>? ConfigChanged;

        /// <summary>
        /// 建構函式
        /// </summary>
        protected BaseConfigService()
        {
            _configFilePath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "configuration",
                "appsettings.json"
            );
        }

        /// <summary>
        /// 從 SystemSettings 取得配置區塊
        /// 子類別實作此方法以指定要讀取的配置區塊
        /// </summary>
        /// <param name="settings">系統設定</param>
        /// <returns>配置區塊</returns>
        protected abstract T GetConfigFromSettings(SystemSettings settings);

        /// <summary>
        /// 將配置區塊寫入 SystemSettings
        /// 子類別實作此方法以指定要寫入的配置區塊
        /// </summary>
        /// <param name="settings">系統設定</param>
        /// <param name="config">配置資料</param>
        protected abstract void SetConfigToSettings(SystemSettings settings, T config);

        /// <summary>
        /// 載入配置
        /// </summary>
        public async Task LoadAsync()
        {
            await _lock.WaitAsync();
            try
            {
                var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
                _currentConfig = GetConfigFromSettings(settings);

                // 若配置為 null，使用預設值
                if (_currentConfig == null)
                {
                    _currentConfig = new T();
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 儲存配置
        /// </summary>
        public async Task SaveAsync()
        {
            await _lock.WaitAsync();
            try
            {
                await SaveAsyncCore();
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 儲存配置（核心實現，不帶鎖）
        /// </summary>
        private async Task SaveAsyncCore()
        {
            var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
            SetConfigToSettings(settings, _currentConfig);
            await Task.Run(() => SystemSettings.Save(settings, _configFilePath));
        }

        /// <summary>
        /// 更新配置並觸發事件
        /// </summary>
        /// <param name="updateAction">更新動作</param>
        /// <param name="sender">發送者（用於避免循環通知）</param>
        protected async Task UpdateConfigAsync(Action<T> updateAction, object? sender = null)
        {
            await _lock.WaitAsync();
            try
            {
                updateAction(_currentConfig);
                await SaveAsyncCore();  // ✅ 調用不帶鎖的核心方法
                OnConfigChanged(new ConfigChangedEventArgs<T>(_currentConfig, sender));
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 觸發配置變更事件
        /// </summary>
        protected virtual void OnConfigChanged(ConfigChangedEventArgs<T> e)
        {
            ConfigChanged?.Invoke(this, e);
        }
    }
}
