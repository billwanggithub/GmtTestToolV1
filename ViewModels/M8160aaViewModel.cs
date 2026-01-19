using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

public partial class M8160aaViewModel : M8160ViewModelBase, IDisposable
{
    public override string ChipName => "M8160AA";
    private readonly ILogger _logger;

    public M8160aaViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[M8160AA] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[M8160AA] Disposing...");
}
