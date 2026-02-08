using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// RegisterView 的 ViewModel 介面
    /// 為了便於單元測試與解除耦合而提取
    /// </summary>
    public interface IRegisterViewViewModel : INotifyPropertyChanged
    {
        ObservableCollection<ChipInfo> AvailableChips { get; }
        
        ChipInfo? SelectedChip { get; set; }
        
        ObservableCollection<RegisterItemViewModel> RegisterTree { get; }
        
        bool IsLinkageEnabled { get; set; }

        string ConnectionStatus { get; }

        bool IsConnected { get; }
        
        bool IsBatchOperating { get; }

        bool AllowEditReadOnly { get; set; }

        /// <summary>
        /// 根據名稱選取晶片 (支援 partial match)
        /// </summary>
        Task SelectChipByNameAsync(string chipName, string familyNameOrPath);

        /// <summary>
        /// 同步所有暫存器的參考並重新計算 (消除紅字)
        /// </summary>
        void SyncAllReferences();
        
        /// <summary>
        /// 根據 Web 欄位 ID 取得對應的 RegisterItemViewModel
        /// 注意：這個方法在 M8322caViewModel 中是自己的 private method，但在這裡列出是因為可能有用？
        /// 不，這是 M8322caViewModel 自己的。RegisterViewViewModel 不需要這個。
        /// </summary>
    }
}
