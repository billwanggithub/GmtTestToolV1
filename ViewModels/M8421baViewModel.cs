using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

public partial class M8421baViewModel : M8421ViewModelBase, IDisposable
{
    public override string ChipName => "M8421BA";
    private readonly ILogger _logger;

    public M8421baViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[M8421BA] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[M8421BA] Disposing...");
}
