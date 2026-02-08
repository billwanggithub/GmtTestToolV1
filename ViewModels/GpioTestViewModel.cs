using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.Models;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels
{
    public partial class GpioTestViewModel : ObservableObject
    {
        private readonly IMcuService _mcuService;
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;

        public GpioTestViewModel(IMcuService mcuService, ILogger logger, UsbDeviceManager usbDeviceManager)
        {
            _mcuService = mcuService;
            _logger = logger;
            _usbDeviceManager = usbDeviceManager;

            // Load default configuration
            LoadDefaultGpios();
        }

        [ObservableProperty]
        private ObservableCollection<GpioPinViewModel> _gpios = new();

        [ObservableProperty]
        private bool _isModeVisible = false;

        /// <summary>
        /// 根據 Tag 尋找 GPIO pin（使用快照避免集合修改）
        /// </summary>
        public GpioPinViewModel? FindPinByTag(string tag)
        {
            var snapshot = Gpios.ToArray();
            return snapshot.FirstOrDefault(p => string.Equals(p.Tag, tag, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 根據 Tag 設定 GPIO pin 值並寫入硬體。
        /// 透過 UI Dispatcher 設定 Value 以保持 UI 同步。
        /// </summary>
        /// <returns>true = 成功, false = 找不到 pin</returns>
        public async Task<bool> SetPinValueByTagAsync(string tag, bool value)
        {
            var pin = FindPinByTag(tag);
            if (pin == null) return false;

            // 設定旗標避免 OnValueChanged 觸發重複寫入
            pin._isSettingProgrammatically = true;
            try
            {
                // 透過 UI Dispatcher 設定 Value 以更新綁定
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    pin.Value = value;
                });

                // 明確呼叫 WriteAsync 確保硬體命令按序執行
                await pin.WriteAsync();
            }
            finally
            {
                pin._isSettingProgrammatically = false;
            }

            return true;
        }

        private void LoadDefaultGpios()
        {
            var gpioConfigs = Helpers.GpioConfigLoader.Load();
            bool loadedFromFile = gpioConfigs != null && gpioConfigs.Count > 0;

            if (loadedFromFile)
            {
                Gpios.Clear();
                int index = 0;
                foreach (var dto in gpioConfigs!)
                {
                    var pin = new GpioPinViewModel(_mcuService, _logger)
                    {
                        Index = index++,
                        Port = dto.Port,
                        Pin = dto.Pin,
                        Mode = dto.Mode,
                        Value = dto.Value,
                        Name = dto.Name,
                        Tag = dto.Tag
                    };
                    Gpios.Add(pin);
                }
                _logger.Information($"Loaded {Gpios.Count} GPIOs from config");
            }
            else
            {
                // Default configuration for STM32F411CE (Legacy Fallback)
                var defaults = new[]
                {
                    new { Port = 1, Pin = 12, Mode = 3, Value = false, Name = "NSS", Tag = "NSS" },
                    new { Port = 1, Pin = 13, Mode = 3, Value = false, Name = "SCK", Tag = "SCK" },
                    new { Port = 1, Pin = 14, Mode = 3, Value = false, Name = "MISO", Tag = "MISO" },
                    new { Port = 1, Pin = 15, Mode = 3, Value = false, Name = "MOSI", Tag = "MOSI" },

                    new { Port = 0, Pin = 6, Mode = 3, Value = false, Name = "PA6", Tag = "PA6" },
                    new { Port = 2, Pin = 15, Mode = 3, Value = false, Name = "PC15", Tag = "PC15" },
                    new { Port = 1, Pin = 9, Mode = 3, Value = false, Name = "BUZZER", Tag = "BUZZER" },
                    new { Port = 0, Pin = 7, Mode = 3, Value = false, Name = "TRIGGER", Tag = "TRIGGER" },

                    new { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "ENA", Tag = "ENA" },
                    new { Port = 1, Pin = 2, Mode = 3, Value = false, Name = "EN_PWR", Tag = "EN_PWR" },
                    new { Port = 1, Pin = 0, Mode = 3, Value = false, Name = "EN_HV", Tag = "EN_HV" },
                    new { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "RELAY", Tag = "RELAY" },

                    new { Port = 1, Pin = 5, Mode = 3, Value = false, Name = "TXINV", Tag = "TXINV" },
                    new { Port = 1, Pin = 4, Mode = 3, Value = false, Name = "RXINV", Tag = "RXINV" },
                    new { Port = 2, Pin = 14, Mode = 3, Value = false, Name = "LEDG", Tag = "LEDG" },
                    new { Port = 1, Pin = 10, Mode = 3, Value = false, Name = "LEDR", Tag = "LEDR" },
                };

                Gpios.Clear();
                int index = 0;
                foreach (var def in defaults)
                {
                    var pin = new GpioPinViewModel(_mcuService, _logger)
                    {
                        Index = index++,
                        Port = def.Port,
                        Pin = def.Pin,
                        Mode = def.Mode,
                        Value = def.Value,
                        Name = def.Name,
                        Tag = def.Tag
                    };
                    Gpios.Add(pin);
                }
            }
        }

        [RelayCommand]
        private async Task Init()
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("Please connect device first");
                return;
            }

            _logger.Information("Initializing all GPIOs...");
            foreach (var gpio in Gpios)
            {
                await gpio.SetModeAsync();
            }
        }

        [RelayCommand]
        private async Task ReadAll()
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("Please connect device first");
                return;
            }

            foreach (var gpio in Gpios)
            {
                await gpio.ReadAsync();
            }
        }

        [RelayCommand]
        private async Task WriteAll()
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("Please connect device first");
                return;
            }

            foreach (var gpio in Gpios)
            {
                await gpio.WriteAsync();
            }
        }

        [RelayCommand]
        private void Save()
        {
            var items = new System.Collections.Generic.List<GpioConfigItem>();
            foreach (var gpio in Gpios)
            {
                items.Add(new GpioConfigItem
                {
                    Port = gpio.Port,
                    Pin = gpio.Pin,
                    Mode = gpio.Mode,
                    Value = gpio.Value ?? false,
                    Name = gpio.Name,
                    Tag = gpio.Tag
                });
            }

           // We want to save to a specific file selected by user, but GpioConfigLoader.Save saves to the system configured file.
           // However, keeping the "Save As" behavior is good for exporting.
           // But user said "save GIPIO following the same format".
           // I will keep SaveFileDialog for flexibility but use GpioConfigItem for serialization.
           
            SaveFileDialog saveFileDialog = new()
            {
                Title = "Save GPIO Setting",
                DefaultExt = "json",
                Filter = "json files (*.json)|*.json|All files (*.*)|*.*",
                FileName = "gpio_config.json"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try 
                {
                    var json = JsonConvert.SerializeObject(items, Formatting.Indented);
                    File.WriteAllText(saveFileDialog.FileName, json);
                    _logger.Information($"Saved GPIO config to {saveFileDialog.FileName}");
                }
                catch(Exception ex)
                {
                    _logger.Error($"Failed to save config: {ex.Message}");
                }
            }
        }

        [RelayCommand]
        private void Load()
        {
            OpenFileDialog openFileDialog = new()
            {
                Title = "Load GPIO Setting",
                DefaultExt = "json",
                Filter = "json files (*.json)|*.json|All files (*.*)|*.*",
                CheckFileExists = true
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    string json = File.ReadAllText(openFileDialog.FileName);
                    var dtos = JsonConvert.DeserializeObject<System.Collections.Generic.List<GpioConfigItem>>(json);

                    if (dtos != null)
                    {
                        Gpios.Clear();
                        int index = 0;
                        foreach (var dto in dtos)
                        {
                            var pin = new GpioPinViewModel(_mcuService, _logger)
                            {
                                Index = index++, // Re-index locally
                                Port = dto.Port,
                                Pin = dto.Pin,
                                Mode = dto.Mode,
                                Value = dto.Value,
                                Name = dto.Name,
                                Tag = dto.Tag 
                            };
                            Gpios.Add(pin);
                        }
                        _logger.Information($"Loaded GPIO config from {openFileDialog.FileName}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error($"Failed to load config: {ex.Message}");
                }
            }
        }
    }
}
