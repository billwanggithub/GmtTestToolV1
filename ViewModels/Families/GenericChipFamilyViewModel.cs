using GmtTestTool.Interfaces;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace GmtTestTool.ViewModels.Families
{
    /// <summary>
    /// Generic 晶片家族 ViewModel
    /// 用於未特別實作的晶片家族，動態載入對應的 JSON 定義檔
    /// </summary>
    public partial class GenericChipFamilyViewModel : ChipFamilyViewModelBase
    {
        /// <summary>
        /// 家族名稱 (動態設定，由建構子傳入)
        /// </summary>
        public override string FamilyName { get; }

        /// <summary>
        /// 建構子
        /// </summary>
        /// <param name="serviceProvider">服務提供者</param>
        /// <param name="chipDefinitionLoader">晶片定義載入器</param>
        /// <param name="registerViewViewModel">暫存器視圖 ViewModel</param>
        /// <param name="operationModeService">操作模式服務</param>
        /// <param name="chipStateService">晶片狀態服務</param>
        /// <param name="logger">日誌服務</param>
        /// <param name="familyName">家族名稱 (例如: "PXXXX", "SXXXX")</param>
        public GenericChipFamilyViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IChipStateService chipStateService,
            ILogger logger,
            string familyName)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, operationModeService, chipStateService, logger)
        {
            FamilyName = familyName;
        }

        // ✅ 所有邏輯由基類處理：
        // - InitializeAsync()：載入晶片定義 + 自動選擇
        // - OnSelectedChipChangedCoreAsync()：使用預設 GenericSpecificChipViewModel
        // - 全域事件處理：OnGlobalChipChanged(), OnOperationModeChanged()
        // - Proxy Commands：SaveSnapshotCommand, LoadSnapshotCommand, OpenRegisterViewCommand, ShowSelectionDialogCommand
        // - Registry 管理：LoadLastSelectedChipFromRegistry(), SaveLastSelectedChipToRegistry()
    }
}