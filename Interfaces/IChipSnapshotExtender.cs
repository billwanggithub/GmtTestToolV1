using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Defines an interface for chip ViewModels to extend the snapshot save/load process
    /// with their own specific attributes and post-load actions.
    /// </summary>
    public interface IChipSnapshotExtender
    {
        /// <summary>
        /// Gets the chip-specific attributes to be saved in the snapshot.
        /// </summary>
        /// <returns>A dictionary of attribute keys and values.</returns>
        IDictionary<string, object?> GetExtendedAttributes();

        /// <summary>
        /// Applies the loaded chip-specific attributes to the ViewModel.
        /// </summary>
        /// <param name="attributes">The dictionary of attributes loaded from the snapshot.</param>
        void ApplyExtendedAttributes(IDictionary<string, object?> attributes);

    /// <summary>
    /// 執行非同步後置任務 (如同步 UI 或硬體)
    /// </summary>
    Task OnPostLoadActionAsync();

    /// <summary>
    /// 取得該晶片定義的擴展屬性說明 (用於缺失提示)
    /// Key: 屬性鍵名, Value: 顯示名稱
    /// </summary>
    IDictionary<string, string> GetExtendedAttributeDefinitions();
}
}
