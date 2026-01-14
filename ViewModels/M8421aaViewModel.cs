using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

public partial class M8421aaViewModel : M8421ViewModelBase, IDisposable
{
    public override string ChipName => "M8421AA";
    private readonly ILogger _logger;

    public M8421aaViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[M8421AA] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[M8421AA] Disposing...");
}
