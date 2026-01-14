using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GmtTestTool.Services.Interfaces
{
    /// <summary>
    /// 全域晶片狀態服務，用於同步不同視圖間的晶片選擇。
    /// </summary>
    public interface IChipStateService : INotifyPropertyChanged
    {
        /// <summary>
        /// 目前選中的晶片名稱（ID）
        /// </summary>
        string? CurrentChipName { get; set; }

        /// <summary>
        /// 設定選中的晶片，並標註發送者以避免循環通知。
        /// </summary>
        /// <param name="chipName">晶片名稱</param>
        /// <param name="sender">發送者實例</param>
        void SelectChip(string? chipName, object sender);

        /// <summary>
        /// 晶片變更事件（包含發送者資訊）
        /// </summary>
        event Action<string?, object>? ChipChanged;
    }
}
