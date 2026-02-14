using System.ComponentModel;

namespace GmtTestTool.Interfaces
{
    /// <summary>
    /// Speed Curve 圖表所需的 ViewModel 介面，用於解耦 SpeedCurvePlotHelper。
    /// </summary>
    public interface ISpeedCurveViewModel : INotifyPropertyChanged
    {
        /// <summary>
        /// 控制游標十字線的顯示/隱藏
        /// </summary>
        bool IsShowCursor { get; set; }

        /// <summary>
        /// 游標位置的文字描述
        /// </summary>
        string CursorStatusText { get; set; }

        /// <summary>
        /// 是否處於編輯模式（拖曳/調整大小）
        /// </summary>
        bool IsEditMode { get; }
    }
}
