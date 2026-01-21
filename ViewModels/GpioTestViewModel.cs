using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Diagnostics;
using GmtTestTool.ViewModels;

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

        // PEN control properties
        [ObservableProperty]
        private bool _isPenEnabled = false;

        [ObservableProperty]
        private uint _td1Duration = 0u;

        [ObservableProperty]
        private uint _td2Duration = 0u;

        // Logging hooks for PEN property changes
        partial void OnIsPenEnabledChanged(bool value)
        {
            _logger?.Information($"PEN enabled changed: {value}");
            Debug.WriteLine($"PEN enabled changed: {value}");
            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd1DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td1Duration changed: {value} ms");
            Debug.WriteLine($"PEN Td1Duration changed: {value} ms");
            // Force open console if needed
            ForceOpenConsole();
        }

        partial void OnTd2DurationChanged(uint value)
        {
            _logger?.Information($"PEN Td2Duration changed: {value} ms");
            Debug.WriteLine($"PEN Td2Duration changed: {value} ms");
            // Force open console if needed
            ForceOpenConsole();
        }

        private void ForceOpenConsole()
        {
            try
            {
                // Try to get MainViewModel from DI container
                if (App.Current is App app && app.ServiceProvider != null)
                {
                    var mainViewModel = app.ServiceProvider.GetService(typeof(MainViewModel)) as MainViewModel;
                    if (mainViewModel?.OpenConsoleCommand?.CanExecute(null) == true)
                    {
                        mainViewModel.OpenConsoleCommand.Execute(null);
                    }
                }
            }
            catch
            {
                // Ignore if cannot force open console
            }
        }

        private void LoadDefaultGpios()
        {
            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "gpioconfig.json");
            bool loadedFromFile = false;

            if (File.Exists(configPath))
            {
                try
                {
                    string json = File.ReadAllText(configPath);
                    var dtos = JsonConvert.DeserializeObject<System.Collections.Generic.List<GpioDto>>(json);

                    if (dtos != null && dtos.Count > 0)
                    {
                        Gpios.Clear();
                        int index = 0;
                        foreach (var dto in dtos)
                        {
                            var pin = new GpioPinViewModel(_mcuService, _logger)
                            {
                                Index = index++,
                                Port = dto.Port,
                                Pin = dto.Pin,
                                Mode = dto.Mode,
                                Value = dto.Value,
                                Name = dto.Name
                            };
                            Gpios.Add(pin);
                        }
                        _logger.Information($"Loaded GPIO configuration from {configPath}");
                        loadedFromFile = true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warning($"Failed to load GPIO config file: {ex.Message}. Falling back to defaults.");
                }
            }

            if (!loadedFromFile)
            {
                // Default configuration for STM32F411CE (from original GpioModel.cs)
                var defaults = new[]
                {
                    new { Port = 1, Pin = 12, Mode = 3, Value = false, Name = "NSS" },
                    new { Port = 1, Pin = 13, Mode = 3, Value = false, Name = "SCK" },
                    new { Port = 1, Pin = 14, Mode = 3, Value = false, Name = "MISO" },
                    new { Port = 1, Pin = 15, Mode = 3, Value = false, Name = "MOSI" },

                    new { Port = 0, Pin = 6, Mode = 3, Value = false, Name = "PA6" },
                    new { Port = 2, Pin = 15, Mode = 3, Value = false, Name = "PC15" },
                    new { Port = 1, Pin = 9, Mode = 3, Value = false, Name = "BUZZER" },
                    new { Port = 0, Pin = 7, Mode = 3, Value = false, Name = "TRIGGER" },

                    new { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "ENA" },
                    new { Port = 1, Pin = 2, Mode = 3, Value = false, Name = "EN_PWR" },
                    new { Port = 1, Pin = 0, Mode = 3, Value = false, Name = "EN_HV" },
                    new { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "RELAY" },

                    new { Port = 1, Pin = 5, Mode = 3, Value = false, Name = "TXINV" },
                    new { Port = 1, Pin = 4, Mode = 3, Value = false, Name = "RXINV" },
                    new { Port = 2, Pin = 14, Mode = 3, Value = false, Name = "LEDG" },
                    new { Port = 1, Pin = 10, Mode = 3, Value = false, Name = "LEDR" },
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
                        Name = def.Name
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
            var dtos = new System.Collections.Generic.List<GpioDto>();
            foreach (var gpio in Gpios)
            {
                dtos.Add(new GpioDto
                {
                    Port = gpio.Port,
                    Pin = gpio.Pin,
                    Mode = gpio.Mode,
                    Value = gpio.Value,
                    Name = gpio.Name
                });
            }

            var json = JsonConvert.SerializeObject(dtos, Formatting.Indented);

            SaveFileDialog saveFileDialog = new()
            {
                Title = "Save GPIO Setting",
                DefaultExt = "json",
                Filter = "json files (*.json)|*.json|All files (*.*)|*.*",
                FileName = "gpio_config.json"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                File.WriteAllText(saveFileDialog.FileName, json);
                _logger.Information($"Saved GPIO config to {saveFileDialog.FileName}");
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
                    var dtos = JsonConvert.DeserializeObject<System.Collections.Generic.List<GpioDto>>(json);

                    if (dtos != null)
                    {
                        Gpios.Clear();
                        foreach (var dto in dtos)
                        {
                            var pin = new GpioPinViewModel(_mcuService, _logger)
                            {
                                Port = dto.Port,
                                Pin = dto.Pin,
                                Mode = dto.Mode,
                                Value = dto.Value,
                                Name = dto.Name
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

        // DTO for serialization
        private class GpioDto
        {
            public int Port { get; set; }
            public int Pin { get; set; }
            public int Mode { get; set; }
            public bool? Value { get; set; }
            public string Name { get; set; } = "";
        }
    }
}
