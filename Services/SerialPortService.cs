using System.IO.Ports;

namespace WpfApp1.Services;

/// <summary>
/// 串列埠硬體通訊服務
/// 透過串列埠與真實硬體通訊（未來擴展）
/// </summary>
public class SerialPortService : IHardwareInterface
{
    private SerialPort? _serialPort;
    private bool _isConnected;

    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 115200;

    public bool IsConnected => _isConnected && _serialPort?.IsOpen == true;

    /// <summary>
    /// 連線到串列埠
    /// </summary>
    public bool Connect()
    {
        try
        {
            Logger.Information($"[Serial] 嘗試連線到串列埠 {PortName}，鮑率 {BaudRate}");

            _serialPort = new SerialPort(PortName, BaudRate)
            {
                DataBits = 8,
                StopBits = StopBits.One,
                Parity = Parity.None,
                ReadTimeout = 1000,
                WriteTimeout = 1000
            };

            _serialPort.Open();
            _isConnected = true;
            Logger.Notice($"[Serial] 成功連線到 {PortName}");
            return true;
        }
        catch (Exception ex)
        {
            _isConnected = false;
            Logger.Exception($"[Serial] 連線到 {PortName} 失敗", ex);
            return false;
        }
    }

    /// <summary>
    /// 中斷連線
    /// </summary>
    public void Disconnect()
    {
        if (_serialPort?.IsOpen == true)
        {
            _serialPort.Close();
            Logger.Information($"[Serial] 已關閉串列埠 {PortName}");
        }
        _serialPort?.Dispose();
        _serialPort = null;
        _isConnected = false;
    }

    /// <summary>
    /// 讀取暫存器
    /// 協定格式: "R:ADDRESS\n"
    /// 回應格式: "V:VALUE\n"
    /// </summary>
    public uint ReadRegister(uint address)
    {
        if (!IsConnected || _serialPort == null)
        {
            Logger.Error("[Serial] 嘗試讀取暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        try
        {
            // 發送讀取命令
            string command = $"R:{address:X8}\n";
            Logger.Debug($"[Serial] 發送讀取命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收回應
            string response = _serialPort.ReadLine();
            Logger.Debug($"[Serial] 收到回應: {response.Trim()}");

            // 解析回應
            if (response.StartsWith("V:"))
            {
                string valueStr = response.Substring(2).Trim();
                uint value = Convert.ToUInt32(valueStr, 16);
                Logger.Debug($"[Serial] 讀取 0x{address:X8} = 0x{value:X8}");
                return value;
            }

            Logger.Error($"[Serial] 無效的回應格式: {response}");
            throw new Exception("無效的回應格式");
        }
        catch (Exception ex)
        {
            Logger.Exception($"[Serial] 讀取暫存器 0x{address:X8} 失敗", ex);
            throw new Exception($"讀取暫存器失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 寫入暫存器
    /// 協定格式: "W:ADDRESS:VALUE\n"
    /// 回應格式: "OK\n"
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!IsConnected || _serialPort == null)
        {
            Logger.Error("[Serial] 嘗試寫入暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        try
        {
            // 發送寫入命令
            string command = $"W:{address:X8}:{value:X8}\n";
            Logger.Debug($"[Serial] 發送寫入命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收確認
            string response = _serialPort.ReadLine();
            Logger.Debug($"[Serial] 收到回應: {response.Trim()}");

            if (!response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
            {
                Logger.Error($"[Serial] 寫入失敗，收到回應: {response}");
                throw new Exception($"寫入失敗: {response}");
            }

            Logger.Debug($"[Serial] 寫入 0x{address:X8} = 0x{value:X8} 成功");
        }
        catch (Exception ex)
        {
            Logger.Exception($"[Serial] 寫入暫存器 0x{address:X8} 失敗", ex);
            throw new Exception($"寫入暫存器失敗: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 獲取可用的串列埠列表
    /// </summary>
    public static string[] GetAvailablePorts()
    {
        return SerialPort.GetPortNames();
    }
}
