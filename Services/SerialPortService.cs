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
            return true;
        }
        catch
        {
            _isConnected = false;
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
            throw new InvalidOperationException("串列埠未連線");

        try
        {
            // 發送讀取命令
            string command = $"R:{address:X8}\n";
            _serialPort.WriteLine(command);

            // 接收回應
            string response = _serialPort.ReadLine();

            // 解析回應
            if (response.StartsWith("V:"))
            {
                string valueStr = response.Substring(2).Trim();
                return Convert.ToUInt32(valueStr, 16);
            }

            throw new Exception("無效的回應格式");
        }
        catch (Exception ex)
        {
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
            throw new InvalidOperationException("串列埠未連線");

        try
        {
            // 發送寫入命令
            string command = $"W:{address:X8}:{value:X8}\n";
            _serialPort.WriteLine(command);

            // 接收確認
            string response = _serialPort.ReadLine();

            if (!response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"寫入失敗: {response}");
            }
        }
        catch (Exception ex)
        {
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
