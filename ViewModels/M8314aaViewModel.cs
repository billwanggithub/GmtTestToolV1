using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

public partial class M8314aaViewModel : M8314ViewModelBase, IDisposable
{
    public override string ChipName => "M8314AA";
    private readonly ILogger _logger;

    public M8314aaViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[M8314AA] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[M8314AA] Disposing...");
}
