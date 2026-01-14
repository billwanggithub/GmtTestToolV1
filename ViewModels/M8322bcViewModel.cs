using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

/// <summary>
/// ViewModel for the M8322BC chip model.
/// </summary>
public partial class M8322bcViewModel : M8322bbViewModel
{
    public override string ChipName => "M8322BC";

    public M8322bcViewModel(ILogger logger, IOperationModeService operationModeService) 
        : base(logger, operationModeService)
    {
        logger.Information("[M8322BC] ViewModel initialized (inherited from BB).");
    }
}
