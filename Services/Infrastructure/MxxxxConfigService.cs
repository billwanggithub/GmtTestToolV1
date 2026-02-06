using System;
using System.IO;
using System.Threading.Tasks;
using GmtTestTool.Models;
using Newtonsoft.Json;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// MXXXX 配置服務介面
    /// </summary>
    public interface IMxxxxConfigService : IConfigService<MxxxxConfiguration>
    {
    }

    /// <summary>
    /// MXXXX 配置服務實作
    /// 使用獨立的 configuration/mxxxxConfiguration.json 檔案
    /// </summary>
    public class MxxxxConfigService : IMxxxxConfigService
    {
        private readonly ILogger? _logger;
        private readonly string _configFilePath;
        private MxxxxConfiguration _currentConfig = new();

        public MxxxxConfiguration CurrentConfig => _currentConfig;
        public event EventHandler<ConfigChangedEventArgs<MxxxxConfiguration>>? ConfigChanged;

        /// <summary>
        /// 建構函式
        /// </summary>
        public MxxxxConfigService(ILogger logger)
        {
            _logger = logger;
            _configFilePath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "configuration",
                "mxxxxConfiguration.json"
            );
            _logger?.Information($"[MxxxxConfigService] Service initialized, config path: {_configFilePath}");
        }

        /// <summary>
        /// 無參數建構函式（用於測試或特殊場景）
        /// </summary>
        public MxxxxConfigService() : this(null!)
        {
        }

        /// <summary>
        /// 載入配置
        /// </summary>
        public async Task LoadAsync()
        {
            try
            {
                if (!File.Exists(_configFilePath))
                {
                    _logger?.Warning($"[MxxxxConfigService] Config file not found: {_configFilePath}, using defaults");
                    _currentConfig = new MxxxxConfiguration();
                    await SaveAsync(); // 建立預設配置檔
                    return;
                }

                var json = await File.ReadAllTextAsync(_configFilePath);
                _currentConfig = JsonConvert.DeserializeObject<MxxxxConfiguration>(json) ?? new MxxxxConfiguration();
                _logger?.Debug($"[MxxxxConfigService] Configuration loaded: Baud={_currentConfig.BaudRate}, High={_currentConfig.HighTimeMs}ms");
            }
            catch (Exception ex)
            {
                _logger?.Error($"[MxxxxConfigService] Failed to load config: {ex.Message}");
                _currentConfig = new MxxxxConfiguration();
            }
        }

        /// <summary>
        /// 儲存配置
        /// </summary>
        public async Task SaveAsync()
        {
            try
            {
                var directory = Path.GetDirectoryName(_configFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonConvert.SerializeObject(_currentConfig, Formatting.Indented);
                await File.WriteAllTextAsync(_configFilePath, json);
                _logger?.Debug($"[MxxxxConfigService] Configuration saved to {_configFilePath}");

                ConfigChanged?.Invoke(this, new ConfigChangedEventArgs<MxxxxConfiguration>(_currentConfig));
            }
            catch (Exception ex)
            {
                _logger?.Error($"[MxxxxConfigService] Failed to save config: {ex.Message}");
            }
        }
    }
}
