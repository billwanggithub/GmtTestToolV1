using System.Threading;

namespace GmtTestTool.Services;

/// <summary>
/// IHardwareInterface 的同步包裝器擴展方法
/// 提供給需要同步調用的特殊場景使用（不推薦）
/// </summary>
public static class IHardwareInterfaceExtensions
{
    /// <summary>
    /// 同步讀取指定位址的暫存器值
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static uint ReadRegisterSync(this IHardwareInterface service, uint address)
    {
        return service.ReadRegisterAsync(address).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步寫入值到指定位址的暫存器
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static void WriteRegisterSync(this IHardwareInterface service, uint address, uint value)
    {
        service.WriteRegisterAsync(address, value).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步讀取多個暫存器
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static uint[] ReadMultipleRegistersSync(this IHardwareInterface service, uint startAddress, int count)
    {
        return service.ReadMultipleRegistersAsync(startAddress, count).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步寫入多個暫存器
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static void WriteMultipleRegistersSync(this IHardwareInterface service, uint startAddress, uint[] values)
    {
        service.WriteMultipleRegistersAsync(startAddress, values).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步讀取位址範圍內的暫存器
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static Dictionary<uint, uint> ReadRegisterRangeSync(this IHardwareInterface service, uint startAddress, uint endAddress)
    {
        return service.ReadRegisterRangeAsync(startAddress, endAddress).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步連線到硬體
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static bool ConnectSync(this IHardwareInterface service)
    {
        return service.ConnectAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// 同步中斷與硬體的連線
    /// 注意：這會阻塞當前執行緒，僅供特殊場景使用
    /// </summary>
    public static void DisconnectSync(this IHardwareInterface service)
    {
        service.DisconnectAsync().GetAwaiter().GetResult();
    }
}
