using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using Microsoft.Win32;
using Newtonsoft.Json;
using SharpVectors.Converters;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// Pattern Generator ViewModel - 控制 G8202L Pattern Generator MCU
    /// </summary>
    public partial class PatternGeneratorViewModel : SpecificChipViewModelBase, IDisposable
    {
        #region Constants & Fields
        
        private const uint MAX_REG_COUNT = 127;
        private readonly uint _mcuAddress7Bit;
        private readonly uint _mcuAddress8Bit;
        private const int I2C_CHUNK_SIZE = 16;
        private const int I2C_DELAY_MS = 100;
        private const uint REQUIRED_FIRMWARE_VERSION = 0x25062400;
        private const decimal DEFAULT_GCLK_FREQUENCY = 290000.0m;
        private const byte COMMAND_START = 0x01;
        private const byte COMMAND_STOP = 0x02;
        
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;
        
        private static readonly Uri Mode0ImageUri = new Uri("pack://application:,,,/Resources/G8202L_Pattern_Generator_Mode0.svg");
        private static readonly Uri Mode1ImageUri = new Uri("pack://application:,,,/Resources/G8202L_Pattern_Generator_Mode1.svg");
        private static readonly Uri Mode2ImageUri = new Uri("pack://application:,,,/Resources/G8202L_Pattern_Generator_Mode2.svg");
        private static readonly Uri Mode3ImageUri = new Uri("pack://application:,,,/Resources/G8202L_Pattern_Generator_Mode3.svg");
        
        #endregion

        #region ConfigStruct Definition
        
        /// <summary>
        /// 58 bytes 配置結構 - 與 MCU 通訊使用
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public unsafe struct ConfigStruct
        {
            public byte command;
            public byte mode;
            public ushort frameLength;
            public ushort totalLineCount;
            public ushort activeCount;
            public ushort vgh1Offset;
            public ushort vgh2Offset;
            public ushort gclk1Delay;
            public ushort gclk2Delay;
            public ushort spv1Offset;
            public ushort spv2Offset;
            public ushort rsti1Offset;
            public ushort rsti2Offset;
            public ushort endDelayOffset;
            public ushort xon1Delay;
            public ushort xon2Delay;
            public ushort prescaler;
            public float frequency;
            public float gclk1Duty;
            public float gclk2Duty;
            public float gclk2Phase;
            public float spv_duty;
            public uint version;
        }
        
        #endregion

        #region ConfigClass Definition
        
        /// <summary>
        /// 配置類別 - 用於 UI 綁定
        /// </summary>
        public partial class ConfigClass : ObservableObject
        {
            [ObservableProperty] private byte _command;
            [ObservableProperty] private byte _mode;
            [ObservableProperty] private ushort _frameLength;
            [ObservableProperty] private ushort _totalLineCount;
            [ObservableProperty] private ushort _activeCount;
            [ObservableProperty] private ushort _vgh1Offset;
            [ObservableProperty] private ushort _vgh2Offset;
            [ObservableProperty] private ushort _gclk1Delay;
            [ObservableProperty] private ushort _gclk2Delay;
            [ObservableProperty] private ushort _spv1Offset;
            [ObservableProperty] private ushort _spv2Offset;
            [ObservableProperty] private ushort _rsti1Offset;
            [ObservableProperty] private ushort _rsti2Offset;
            [ObservableProperty] private ushort _endDelayOffset;
            [ObservableProperty] private ushort _xon1Delay;
            [ObservableProperty] private ushort _xon2Delay;
            [ObservableProperty] private ushort _prescaler;
            [ObservableProperty] private float _frequency;
            [ObservableProperty] private float _gclk1Duty;
            [ObservableProperty] private float _gclk2Duty;
            [ObservableProperty] private float _gclk2Phase;
            [ObservableProperty] private float _spvDuty;
            [ObservableProperty] private uint _version;

            /// <summary>從 Struct 填充屬性</summary>
            public unsafe void FromStruct(ConfigStruct s)
            {
                Command = s.command;
                Mode = s.mode;
                FrameLength = s.frameLength;
                TotalLineCount = s.totalLineCount;
                ActiveCount = s.activeCount;
                Vgh1Offset = s.vgh1Offset;
                Vgh2Offset = s.vgh2Offset;
                Gclk1Delay = s.gclk1Delay;
                Gclk2Delay = s.gclk2Delay;
                Spv1Offset = s.spv1Offset;
                Spv2Offset = s.spv2Offset;
                Rsti1Offset = s.rsti1Offset;
                Rsti2Offset = s.rsti2Offset;
                EndDelayOffset = s.endDelayOffset;
                Xon1Delay = s.xon1Delay;
                Xon2Delay = s.xon2Delay;
                Prescaler = s.prescaler;
                Frequency = s.frequency;
                Gclk1Duty = s.gclk1Duty;
                Gclk2Duty = s.gclk2Duty;
                Gclk2Phase = s.gclk2Phase;
                SpvDuty = s.spv_duty;
                Version = s.version;
            }

            /// <summary>轉換為 Struct</summary>
            public unsafe ConfigStruct ToStruct()
            {
                return new ConfigStruct
                {
                    command = Command,
                    mode = Mode,
                    frameLength = FrameLength,
                    totalLineCount = TotalLineCount,
                    activeCount = ActiveCount,
                    vgh1Offset = Vgh1Offset,
                    vgh2Offset = Vgh2Offset,
                    gclk1Delay = Gclk1Delay,
                    gclk2Delay = Gclk2Delay,
                    spv1Offset = Spv1Offset,
                    spv2Offset = Spv2Offset,
                    rsti1Offset = Rsti1Offset,
                    rsti2Offset = Rsti2Offset,
                    endDelayOffset = EndDelayOffset,
                    xon1Delay = Xon1Delay,
                    xon2Delay = Xon2Delay,
                    prescaler = Prescaler,
                    frequency = Frequency,
                    gclk1Duty = Gclk1Duty,
                    gclk2Duty = Gclk2Duty,
                    gclk2Phase = Gclk2Phase,
                    spv_duty = SpvDuty
                };
            }

            /// <summary>Struct 轉 byte[]</summary>
            public unsafe byte[] StructToBytes(ConfigStruct config)
            {
                int size = sizeof(ConfigStruct);
                byte[] bytes = new byte[size];
                fixed (byte* pBuffer = bytes)
                {
                    Buffer.MemoryCopy(&config, pBuffer, size, size);
                }
                return bytes;
            }

            /// <summary>byte[] 轉 Struct</summary>
            public unsafe ConfigStruct BytesToStruct(byte[] bytes)
            {
                ConfigStruct config = new ConfigStruct();
                int size = sizeof(ConfigStruct);
                if (bytes.Length < size)
                    throw new ArgumentException("Byte array too small");

                fixed (byte* bp = bytes)
                {
                    Buffer.MemoryCopy(bp, &config, size, size);
                }
                return config;
            }
        }
        
        #endregion

        #region Properties
        
        public override string ChipName => "PATTERN_GENERATOR";

        [ObservableProperty]
        private ConfigClass _configData = new ConfigClass
        {
            Command = 0x00,
            Mode = 0,
            FrameLength = 5,
            TotalLineCount = 20,
            ActiveCount = 15,
            Vgh1Offset = 5,
            Vgh2Offset = 20,
            Gclk1Delay = 10,
            Gclk2Delay = 1,
            Spv1Offset = 4,
            Spv2Offset = 9,
            Rsti1Offset = 5,
            Rsti2Offset = 10,
            EndDelayOffset = 5,
            Xon1Delay = 10,
            Xon2Delay = 15,
            Prescaler = 0,
            Frequency = (float)DEFAULT_GCLK_FREQUENCY,
            Gclk1Duty = 50f,
            Gclk2Duty = 25f,
            Gclk2Phase = 25f,
            SpvDuty = 20f
        };

        [ObservableProperty]
        private uint? _currentFirmwareVersion;

        [ObservableProperty]
        private decimal _gclkPeriodUs = 1000000 / DEFAULT_GCLK_FREQUENCY;

        [ObservableProperty]
        private Uri _selectedModeImage = Mode0ImageUri;

        [ObservableProperty]
        private SvgViewbox? _svgView;

        [ObservableProperty]
        private System.Collections.Generic.List<byte> _modeList = new() { 0, 1, 2, 3 };

        #endregion

        #region Constructor
        
        public PatternGeneratorViewModel(ILogger logger, II2cService i2cService, uint mcuAddress7Bit = 0x12, uint mcuAddress8Bit = 0x24)
        {
            _logger = logger;
            _i2cService = i2cService;
            _mcuAddress7Bit = mcuAddress7Bit;
            _mcuAddress8Bit = mcuAddress8Bit;

            _logger.Information("[PATTERN_GENERATOR] ViewModel initialized.");
            
            // 訂閱配置變更事件
            ConfigData.PropertyChanged += OnConfigDataPropertyChanged;
            
            // 初始化 SVG 視圖
            InitializeSvgView();
        }
        
        #endregion

        #region Commands
        
        /// <summary>啟動 Pattern Generator</summary>
        [RelayCommand]
        private async Task StartPatternGenerator()
        {
            try
            {
                _logger.Information("[PATTERN_GENERATOR] 啟動 Pattern Generator...");

                // Step 1: 讀取 MCU 配置
                ConfigStruct? mcuConfig = await ReadMcuConfigAsync();
                if (mcuConfig == null)
                {
                    _logger.Error("[PATTERN_GENERATOR] 無法讀取 MCU 配置。");
                    await ShowErrorAsync("啟動失敗", "無法讀取 MCU 配置,請檢查連線。");
                    return;
                }

                // Step 2: 檢查韌體版本
                CurrentFirmwareVersion = mcuConfig.Value.version;
                _logger.Information($"[PATTERN_GENERATOR] 韌體版本: 0x{CurrentFirmwareVersion:X8}");

                if (CurrentFirmwareVersion != REQUIRED_FIRMWARE_VERSION)
                {
                    string msg = $"韌體版本不符!\n\n" +
                                 $"當前版本: 0x{CurrentFirmwareVersion:X8}\n" +
                                 $"需要版本: 0x{REQUIRED_FIRMWARE_VERSION:X8}\n\n" +
                                 $"請更新韌體後再試。";
                    await ShowWarningAsync("韌體版本不符", msg);
                    return;
                }

                // Step 3: 寫入配置到 MCU
                var configStruct = ConfigData.ToStruct();
                configStruct.version = mcuConfig.Value.version; // 保留 MCU 版本
                await WriteMcuConfigAsync(configStruct);

                // Step 4: 發送啟動命令
                byte[] startCommand = new byte[] { COMMAND_START };
                bool success = await _i2cService.WriteBytesAsync((byte)_mcuAddress8Bit, 0, startCommand);

                if (success)
                {
                    _logger.Information("[PATTERN_GENERATOR] 啟動成功!");
                    await ShowInfoAsync("成功", "Pattern Generator 已啟動。");
                }
                else
                {
                    _logger.Error("[PATTERN_GENERATOR] 啟動命令發送失敗。");
                    await ShowErrorAsync("啟動失敗", "啟動命令發送失敗。");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 啟動異常: {ex.Message}");
                await ShowErrorAsync("啟動異常", ex.Message);
            }
        }

        /// <summary>停止 Pattern Generator</summary>
        [RelayCommand]
        private async Task StopPatternGenerator()
        {
            try
            {
                _logger.Information("[PATTERN_GENERATOR] 停止 Pattern Generator...");

                byte[] stopCommand = new byte[] { COMMAND_STOP };
                bool success = await _i2cService.WriteBytesAsync((byte)_mcuAddress8Bit, 0, stopCommand);

                if (success)
                {
                    _logger.Information("[PATTERN_GENERATOR] 停止成功!");
                    await ShowInfoAsync("成功", "Pattern Generator 已停止。");
                }
                else
                {
                    _logger.Error("[PATTERN_GENERATOR] 停止命令發送失敗。");
                    await ShowErrorAsync("停止失敗", "停止命令發送失敗。");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 停止異常: {ex.Message}");
                await ShowErrorAsync("停止異常", ex.Message);
            }
        }

        /// <summary>儲存配置到 JSON 檔案</summary>
        [RelayCommand]
        private async Task SaveConfiguration()
        {
            try
            {
                SaveFileDialog saveFileDialog = new()
                {
                    RestoreDirectory = true,
                    Title = "儲存配置",
                    DefaultExt = "json",
                    FileName = "PatternGenerator",
                    Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    string json = JsonConvert.SerializeObject(ConfigData, Formatting.Indented);
                    await File.WriteAllTextAsync(saveFileDialog.FileName, json);
                    _logger.Information($"[PATTERN_GENERATOR] 配置已儲存: {saveFileDialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 儲存配置失敗: {ex.Message}");
                MessageBox.Show($"儲存配置失敗: {ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>從 JSON 檔案載入配置</summary>
        [RelayCommand]
        private async Task LoadConfiguration()
        {
            try
            {
                OpenFileDialog openFileDialog = new()
                {
                    RestoreDirectory = true,
                    Title = "載入配置",
                    DefaultExt = "json",
                    Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*"
                };

                if (openFileDialog.ShowDialog() == true)
                {
                    string json = await File.ReadAllTextAsync(openFileDialog.FileName);
                    var loadedConfig = JsonConvert.DeserializeObject<ConfigClass>(json);
                    
                    if (loadedConfig != null)
                    {
                        ConfigData.FromStruct(loadedConfig.ToStruct());  // 更新現有物件而非替換
                        _logger.Information($"[PATTERN_GENERATOR] 配置已載入: {openFileDialog.FileName}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 載入配置失敗: {ex.Message}");
                MessageBox.Show($"載入配置失敗: {ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Private Methods - I2C Communication
        
        /// <summary>從 MCU 讀取配置 (Chunked Read)</summary>
        private async Task<ConfigStruct?> ReadMcuConfigAsync()
        {
            int size = Marshal.SizeOf<ConfigStruct>();
            byte[] readBytes = new byte[size];

            int fullChunks = size / I2C_CHUNK_SIZE;
            int remainder = size % I2C_CHUNK_SIZE;

            try
            {
                // 讀取完整的 chunks
                for (int i = 0; i < fullChunks; i++)
                {
                    uint offset = (uint)(i * I2C_CHUNK_SIZE);
                    byte[] chunk = await _i2cService.ReadBytesAsync((byte)_mcuAddress8Bit, offset, I2C_CHUNK_SIZE);
                    
                    if (chunk == null || chunk.Length == 0)
                    {
                        _logger.Error($"[PATTERN_GENERATOR] Chunk {i} 讀取失敗。");
                        return null;
                    }
                    
                    Array.Copy(chunk, 0, readBytes, offset, I2C_CHUNK_SIZE);
                    await Task.Delay(I2C_DELAY_MS);
                }

                // 讀取剩餘的 bytes
                if (remainder > 0)
                {
                    uint offset = (uint)(fullChunks * I2C_CHUNK_SIZE);
                    byte[] chunk = await _i2cService.ReadBytesAsync((byte)_mcuAddress8Bit, offset, remainder);
                    
                    if (chunk == null || chunk.Length == 0)
                    {
                        _logger.Error("[PATTERN_GENERATOR] Remainder chunk 讀取失敗。");
                        return null;
                    }
                    
                    Array.Copy(chunk, 0, readBytes, offset, remainder);
                }

                DumpBytes(readBytes, "Read Data");
                ConfigStruct config = ConfigData.BytesToStruct(readBytes);
                return config;
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 讀取配置異常: {ex.Message}");
                return null;
            }
        }

        /// <summary>寫入配置到 MCU (Chunked Write)</summary>
        private async Task WriteMcuConfigAsync(ConfigStruct config)
        {
            byte[] sendBytes = ConfigData.StructToBytes(config);
            DumpBytes(sendBytes, "Write Data");

            int fullChunks = sendBytes.Length / I2C_CHUNK_SIZE;
            int remainder = sendBytes.Length % I2C_CHUNK_SIZE;

            try
            {
                // 寫入完整的 chunks
                for (int i = 0; i < fullChunks; i++)
                {
                    byte[] chunk = sendBytes.Skip(i * I2C_CHUNK_SIZE).Take(I2C_CHUNK_SIZE).ToArray();
                    uint offset = (uint)(i * I2C_CHUNK_SIZE);
                    
                    bool success = await _i2cService.WriteBytesAsync((byte)_mcuAddress8Bit, offset, chunk);
                    if (!success)
                    {
                        _logger.Error($"[PATTERN_GENERATOR] Chunk {i} 寫入失敗。");
                        throw new Exception($"Chunk {i} 寫入失敗。");
                    }
                    
                    await Task.Delay(I2C_DELAY_MS);
                }

                // 寫入剩餘的 bytes
                if (remainder > 0)
                {
                    byte[] chunk = sendBytes.Skip(fullChunks * I2C_CHUNK_SIZE).Take(remainder).ToArray();
                    uint offset = (uint)(fullChunks * I2C_CHUNK_SIZE);
                    
                    bool success = await _i2cService.WriteBytesAsync((byte)_mcuAddress8Bit, offset, chunk);
                    if (!success)
                    {
                        _logger.Error("[PATTERN_GENERATOR] Remainder chunk 寫入失敗。");
                        throw new Exception("Remainder chunk 寫入失敗。");
                    }
                }

                _logger.Information("[PATTERN_GENERATOR] 配置寫入完成。");
            }
            catch (Exception ex)
            {
                _logger.Error($"[PATTERN_GENERATOR] 寫入配置異常: {ex.Message}");
                throw;
            }
        }

        /// <summary>Dump bytes 到 log (偵錯用)</summary>
        private void DumpBytes(byte[] bytes, string title = "Data")
        {
            int size = Marshal.SizeOf<ConfigStruct>();
            string byteString = "";
            string header = $"================ {title} ================";
            _logger.Debug(header);

            for (int index = 0; index < Math.Min(size, bytes.Length); index++)
            {
                byteString += $"{bytes[index]:X2} ";
                if (index % 16 == 15)
                {
                    byteString += "\n";
                }
            }
            _logger.Debug(byteString);
            _logger.Debug(new string('=', header.Length));
        }

        #endregion

        #region Private Methods - UI & SVG
        
        /// <summary>初始化 SVG 視圖</summary>
        private void InitializeSvgView()
        {
            var action = () =>
            {
                try
                {
                    SvgView = new SvgViewbox
                    {
                        Source = SelectedModeImage,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Stretch = System.Windows.Media.Stretch.Fill
                    };
                }
                catch (Exception ex)
                {
                    _logger.Error($"[PATTERN_GENERATOR] SVG 載入失敗: {ex.Message}");
                }
            };

            if (Application.Current.Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                Application.Current.Dispatcher.Invoke(action);
            }
        }

        /// <summary>配置屬性變更事件處理</summary>
        private void OnConfigDataPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ConfigClass.Mode))
            {
                UpdateSvgForMode(ConfigData.Mode);
            }
            else if (e.PropertyName == nameof(ConfigClass.Frequency))
            {
                GclkPeriodUs = (decimal)(1000000m / (decimal)ConfigData.Frequency);
            }
        }

        /// <summary>根據 Mode 更新 SVG 圖表</summary>
        private void UpdateSvgForMode(byte mode)
        {
            SelectedModeImage = mode switch
            {
                0 => Mode0ImageUri,
                1 => Mode1ImageUri,
                2 => Mode2ImageUri,
                3 => Mode3ImageUri,
                _ => throw new ArgumentException($"不支援的 Mode: {mode}")
            };

            var updateAction = () =>
            {
                if (SvgView == null)
                {
                    SvgView = new SvgViewbox
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Stretch = System.Windows.Media.Stretch.Fill
                    };
                }
                SvgView.Source = SelectedModeImage;
            };

            if (Application.Current.Dispatcher.CheckAccess())
            {
                updateAction();
            }
            else
            {
                Application.Current.Dispatcher.Invoke(updateAction);
            }

            _logger.Information($"[PATTERN_GENERATOR] Mode 切換至: {mode}");
        }

        /// <summary>顯示錯誤訊息</summary>
        private Task ShowErrorAsync(string title, string message)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            return Task.CompletedTask;
        }

        /// <summary>顯示警告訊息</summary>
        private Task ShowWarningAsync(string title, string message)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return Task.CompletedTask;
        }

        /// <summary>顯示資訊訊息</summary>
        private Task ShowInfoAsync(string title, string message)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            return Task.CompletedTask;
        }

        #endregion

        #region IDisposable
        
        public void Dispose()
        {
            if (ConfigData != null)
            {
                ConfigData.PropertyChanged -= OnConfigDataPropertyChanged;
            }
            _logger.Information("[PATTERN_GENERATOR] ViewModel disposed.");
        }
        
        #endregion
    }
}
