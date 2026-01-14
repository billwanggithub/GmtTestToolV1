using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

/// <summary>
/// ViewModel for the M8322BB chip model.
/// </summary>
public partial class M8322bbViewModel : M8322ViewModelBase, IDisposable
{
    public override string ChipName => "M8322BB";

    private readonly ILogger _logger;
    private readonly IOperationModeService _operationModeService;

    public M8322bbViewModel(ILogger logger, IOperationModeService operationModeService)
    {
        _logger = logger;
        _operationModeService = operationModeService;
        _logger.Information("[M8322BB] ViewModel initialized.");
    }

    public void Dispose()
    {
        _logger.Information("[M8322BB] Disposing ViewModel...");
    }
}
