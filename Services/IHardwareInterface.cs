namespace GmtTestTool.Services;

/// <summary>
/// 硬體通訊介面
/// 定義讀取和寫入暫存器的方法
/// </summary>
public interface IHardwareInterface
{
    /// <summary>
    /// 讀取指定位址的暫存器值
    /// </summary>
    /// <param name="address">暫存器位址</param>
    /// <returns>暫存器值（32位元）</returns>
    uint ReadRegister(uint address);

    /// <summary>
    /// 寫入值到指定位址的暫存器
    /// </summary>
    /// <param name="address">暫存器位址</param>
    /// <param name="value">要寫入的值（32位元）</param>
    void WriteRegister(uint address, uint value);

    /// <summary>
    /// 連線到硬體
    /// </summary>
    /// <returns>是否成功連線</returns>
    bool Connect();

    /// <summary>
    /// 中斷與硬體的連線
    /// </summary>
    void Disconnect();

    /// <summary>
    /// 檢查是否已連線
    /// </summary>
    bool IsConnected { get; }
}
