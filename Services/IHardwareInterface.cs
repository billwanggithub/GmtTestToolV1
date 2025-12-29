using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services;

/// <summary>
/// 硬體通訊介面
/// 定義讀取和寫入暫存器的方法（完全異步）
/// </summary>
public interface IHardwareInterface : IDisposable
{
    /// <summary>
    /// 位址寬度（位元數）
    /// 用於動態調整日誌和協議命令的十六進位顯示位數
    /// </summary>
    uint AddressSize { get; set; }

    /// <summary>
    /// 數值寬度（位元數）
    /// 用於動態調整日誌和協議命令的十六進位顯示位數
    /// </summary>
    uint ValueSize { get; set; }

    /// <summary>
    /// 異步讀取指定位址的暫存器值
    /// </summary>
    /// <param name="address">暫存器位址</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>暫存器值（32位元）</returns>
    Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default);

    /// <summary>
    /// 異步寫入值到指定位址的暫存器
    /// </summary>
    /// <param name="address">暫存器位址</param>
    /// <param name="value">要寫入的值（32位元）</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default);

    /// <summary>
    /// 從指定起始位址異步讀取多個暫存器
    /// </summary>
    /// <param name="startAddress">起始位址</param>
    /// <param name="count">要讀取的暫存器數量</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>暫存器值陣列（每個元素為 32位元）</returns>
    Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default);

    /// <summary>
    /// 從指定起始位址異步寫入多個暫存器
    /// </summary>
    /// <param name="startAddress">起始位址</param>
    /// <param name="values">要寫入的值陣列（每個元素為 32位元）</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default);

    /// <summary>
    /// 異步讀取指定位址範圍內的所有暫存器
    /// </summary>
    /// <param name="startAddress">起始位址</param>
    /// <param name="endAddress">結束位址（包含）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>位址與值的對應字典</returns>
    Task<Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default);

    /// <summary>
    /// 異步連線到硬體
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功連線</returns>
    Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 異步中斷與硬體的連線
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 檢查是否已連線
    /// </summary>
    bool IsConnected { get; }
}
