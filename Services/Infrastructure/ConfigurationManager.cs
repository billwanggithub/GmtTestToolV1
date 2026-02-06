using System;
using System.IO;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// 統一配置管理器
    /// 負責初始化所有配置服務，並處理舊配置檔案的遷移
    /// </summary>
    public class ConfigurationManager
    {
        private readonly I2cConfigService _i2cConfigService;
        private readonly UartConfigService _uartConfigService;
        private readonly PwmConfigService _pwmConfigService;
        private readonly IMxxxxConfigService _mxxxxConfigService;
        private readonly ILogger _logger;
        private readonly string _configDirectory;

        /// <summary>
        /// 建構函式
        /// </summary>
        public ConfigurationManager(
            I2cConfigService i2cConfigService,
            UartConfigService uartConfigService,
            PwmConfigService pwmConfigService,
            IMxxxxConfigService mxxxxConfigService,
            ILogger logger)
        {
            _i2cConfigService = i2cConfigService;
            _uartConfigService = uartConfigService;
            _pwmConfigService = pwmConfigService;
            _mxxxxConfigService = mxxxxConfigService;
            _logger = logger;
            _configDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration");
        }

        /// <summary>
        /// 初始化所有配置（含自動遷移）
        /// </summary>
        public async Task InitializeAsync()
        {
            _logger.Debug("[ConfigurationManager] 開始初始化配置...");

            // 檢查並遷移舊配置檔案
            await MigrateConfigsIfNeededAsync();

            // 載入所有配置
            await LoadAllAsync();

            _logger.Debug("[ConfigurationManager] 配置初始化完成");
        }

        /// <summary>
        /// 載入所有配置
        /// </summary>
        public async Task LoadAllAsync()
        {
            await _i2cConfigService.LoadAsync();
            await _uartConfigService.LoadAsync();
            await _pwmConfigService.LoadAsync();
            await _mxxxxConfigService.LoadAsync();
        }

        /// <summary>
        /// 儲存所有配置
        /// </summary>
        public async Task SaveAllAsync()
        {
            await _i2cConfigService.SaveAsync();
            await _uartConfigService.SaveAsync();
            await _pwmConfigService.SaveAsync();
            await _mxxxxConfigService.SaveAsync();
        }

        /// <summary>
        /// 遷移舊配置檔案到 appsettings.json
        /// </summary>
        private async Task MigrateConfigsIfNeededAsync()
        {
            var i2cPath = Path.Combine(_configDirectory, "i2cconfig.json");
            var uartPath = Path.Combine(_configDirectory, "uartconfig.json");
            var pwmPath = Path.Combine(_configDirectory, "pwmconfig.json");
            var systemPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");

            bool needsMigration = File.Exists(i2cPath) || File.Exists(uartPath) || File.Exists(pwmPath);

            if (!needsMigration)
            {
                _logger.Debug("[ConfigurationManager] 無需遷移配置");
                return;
            }

            _logger.Debug("[ConfigurationManager] 偵測到舊配置檔案，開始遷移...");

            try
            {
                // 載入或建立 SystemSettings
                var settings = SystemSettings.Load(systemPath);

                // 遷移 I2C 配置
                if (File.Exists(i2cPath))
                {
                    _logger.Debug("[ConfigurationManager] 遷移 i2cconfig.json...");
                    var i2cConfig = await Task.Run(() => I2cConfig.LoadFromFile(i2cPath));
                    settings.I2c = i2cConfig;
                    BackupOldConfig(i2cPath);
                }

                // 遷移 UART 配置
                if (File.Exists(uartPath))
                {
                    _logger.Debug("[ConfigurationManager] 遷移 uartconfig.json...");
                    var uartConfig = await Task.Run(() => UartConfig.LoadFromFile(uartPath));
                    settings.Uart = uartConfig;
                    BackupOldConfig(uartPath);
                }

                // 遷移 PWM 配置
                if (File.Exists(pwmPath))
                {
                    _logger.Debug("[ConfigurationManager] 遷移 pwmconfig.json...");
                    var pwmConfig = await Task.Run(() => PwmConfig.LoadFromFile(pwmPath));
                    settings.Pwm = pwmConfig;
                    BackupOldConfig(pwmPath);
                }

                // 儲存整合後的配置
                await Task.Run(() => SystemSettings.Save(settings, systemPath));
                _logger.Debug("[ConfigurationManager] 配置遷移完成");
            }
            catch (Exception ex)
            {
                _logger.Debug($"[ConfigurationManager] 配置遷移失敗：{ex.Message}");
                // 遷移失敗不阻塞啟動，將使用預設配置
            }
        }

        /// <summary>
        /// 備份舊配置檔案（重命名為 .bak）
        /// </summary>
        private void BackupOldConfig(string filePath)
        {
            try
            {
                var backupPath = filePath + ".bak";

                // 若備份檔案已存在，先刪除
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Move(filePath, backupPath);
                _logger.Debug($"[ConfigurationManager] 已備份：{Path.GetFileName(filePath)} → {Path.GetFileName(backupPath)}");
            }
            catch (Exception ex)
            {
                _logger.Debug($"[ConfigurationManager] 備份失敗 {filePath}：{ex.Message}");
            }
        }
    }
}
