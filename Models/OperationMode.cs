namespace GmtTestTool.Models
{
    /// <summary>
    /// 系統操作權限模式
    /// </summary>
    public enum OperationMode
    {
        /// <summary>
        /// 一般使用者模式 (隱藏 Backdoor 暫存器)
        /// </summary>
        UserMode,

        /// <summary>
        /// 後門模式 (顯示所有暫存器)
        /// </summary>
        BackDoorMode,

        /// <summary>
        /// 工程模式 (顯示所有暫存器)
        /// </summary>
        EngineeringMode
    }
}
