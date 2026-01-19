using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;
using System;

namespace GmtTestTool.ViewModels
{
    public partial class G8202lViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8202L";
        private readonly ILogger _logger;

        public G8202lViewModel(ILogger logger)
        {
            _logger = logger;
            _logger.Information("[G8202L] ViewModel initialized.");
        }

        public void Dispose() => _logger.Information("[G8202L] Disposing...");
    }
}
