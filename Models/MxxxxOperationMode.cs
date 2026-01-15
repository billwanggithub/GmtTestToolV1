namespace GmtTestTool.Models
{
    /// <summary>
    /// MXXXX 系列晶片的操作模式
    /// </summary>
    public enum MxxxxOperationMode
    {
        /// <summary>
        /// 閒置/正常運轉模式
        /// </summary>
        Exit,

        /// <summary>
        /// 編程模式 (暫存器讀寫與看門狗)
        /// </summary>
        Programming,

        /// <summary>
        /// 在線監測模式 (RPM 繪圖與日誌)
        /// </summary>
        Online
    }
}