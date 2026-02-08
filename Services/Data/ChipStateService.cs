using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GmtTestTool.Services.Data
{
    public class ChipStateService : IChipStateService
    {
        private readonly IRegistryCacheService _registryCache;
        private readonly IOperationModeService _operationModeService;
        private string? _currentChipName;

        public string? CurrentChipName
        {
            get => _currentChipName;
            set
            {
                if (_currentChipName != value)
                {
                    _currentChipName = value;
                    OnPropertyChanged();
                }
            }
        }

        public event Action<string?, object>? ChipChanged;
        public event PropertyChangedEventHandler? PropertyChanged;

        public ChipStateService(IRegistryCacheService registryCache, IOperationModeService operationModeService)
        {
            _registryCache = registryCache;
            _operationModeService = operationModeService;

            // 初始化邏輯：優先順序 appsettings.json > 註冊表 > null
            var settings = SystemSettings.Load();

            // MXXXX in User Mode: skip chipName from appsettings, wait for hardware identification
            if (settings.ChipFamily == "MXXXX" && _operationModeService.CurrentMode == OperationMode.UserMode)
            {
                _currentChipName = null;
            }
            // 1. 優先使用 appsettings.json 的 chipName
            else if (!string.IsNullOrEmpty(settings.ChipName))
            {
                _currentChipName = settings.ChipName;
            }
            // 2. 找不到才查註冊表 (若非 UserMode)
            else if (_operationModeService.CurrentMode != OperationMode.UserMode)
            {
                _currentChipName = _registryCache.GetValue<string?>("LastSelectedChip", null);
            }
            // 3. 都沒有設為 null
            else
            {
                _currentChipName = null;
            }
        }

        public void SelectChip(string? chipName, object sender)
        {
            if (CurrentChipName == chipName) return;

            CurrentChipName = chipName;

            // 持久化到註冊表 (若非 UserMode)
            if (_operationModeService.CurrentMode != OperationMode.UserMode && !string.IsNullOrEmpty(chipName))
            {
                _registryCache.SetValue("LastSelectedChip", chipName);
            }

            ChipChanged?.Invoke(chipName, sender);
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
