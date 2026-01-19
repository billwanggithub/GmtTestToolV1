using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;
using System;

namespace GmtTestTool.ViewModels
{
    public partial class G8202pViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8202P";
        private readonly ILogger _logger;

        public G8202pViewModel(ILogger logger)
        {
            _logger = logger;
            _logger.Information("[G8202P] ViewModel initialized.");
        }

        public void Dispose() => _logger.Information("[G8202P] Disposing...");
    }
}
