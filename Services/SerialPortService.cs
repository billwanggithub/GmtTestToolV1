using System.IO.Ports;

namespace GmtTestTool.Services;

/// <summary>
/// 串列埠硬體通訊服務
/// 透過串列埠與真實硬體通訊（未來擴展）
/// </summary>
public class SerialPortService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1); // 互斥鎖，避免並發讀寫競爭
    private SerialPort? _serialPort;
    private bool _isConnected;

    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 115200;

    /// <summary>位址寬度（位元數）</summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>數值寬度（位元數）</summary>
    public uint ValueSize { get; set; } = 8;

    public bool IsConnected => _isConnected && _serialPort?.IsOpen == true;

    /// <summary>
    /// 建構函式（透過 DI 注入 Logger）
    /// </summary>
    public SerialPortService(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 連線到串列埠
    /// </summary>
    public bool Connect()
    {
        try
        {
            _logger.Information($"[Serial] 嘗試連線到串列埠 {PortName}，鮑率 {BaudRate}");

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
            _logger.Notice($"[Serial] 成功連線到 {PortName}");
            return true;
        }
        catch (Exception ex)
        {
            _isConnected = false;
            _logger.Exception($"[Serial] 連線到 {PortName} 失敗", ex);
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
            _logger.Information($"[Serial] 已關閉串列埠 {PortName}");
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
            _logger.Error("[Serial] 嘗試讀取暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        // 使用信號量保護整個讀取流程，避免與寫入操作競爭
        _semaphore.Wait();
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 發送讀取命令（使用動態格式）
            string command = $"R:{address.ToString(addressFormat)}\n";
            _logger.Debug($"[Serial] 發送讀取命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收回應
            string response = _serialPort.ReadLine();
            _logger.Debug($"[Serial] 收到回應: {response.Trim()}");

            // 解析回應
            if (response.StartsWith("V:"))
            {
                string valueStr = response.Substring(2).Trim();
                uint value = Convert.ToUInt32(valueStr, 16);
                _logger.Debug($"[Serial] 讀取 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
                return value;
            }

            _logger.Error($"[Serial] 無效的回應格式: {response}");
            throw new Exception("無效的回應格式");
        }
        catch (Exception ex)
        {
            string addressFormat = GetHexFormat(AddressSize);
            _logger.Exception($"[Serial] 讀取暫存器 0x{address.ToString(addressFormat)} 失敗", ex);
            throw new Exception($"讀取暫存器失敗: {ex.Message}", ex);
        }
        finally
        {
            _semaphore.Release();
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
            _logger.Error("[Serial] 嘗試寫入暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        // 使用信號量保護整個寫入流程，避免與讀取操作競爭
        _semaphore.Wait();
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 發送寫入命令（使用動態格式）
            string command = $"W:{address.ToString(addressFormat)}:{value.ToString(valueFormat)}\n";
            _logger.Debug($"[Serial] 發送寫入命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收確認
            string response = _serialPort.ReadLine();
            _logger.Debug($"[Serial] 收到回應: {response.Trim()}");

            if (!response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Error($"[Serial] 寫入失敗，收到回應: {response}");
                throw new Exception($"寫入失敗: {response}");
            }

            _logger.Debug($"[Serial] 寫入 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)} 成功");
        }
        catch (Exception ex)
        {
            string addressFormat = GetHexFormat(AddressSize);
            _logger.Exception($"[Serial] 寫入暫存器 0x{address.ToString(addressFormat)} 失敗", ex);
            throw new Exception($"寫入暫存器失敗: {ex.Message}", ex);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 獲取可用的串列埠列表
    /// </summary>
    public static string[] GetAvailablePorts()
    {
        return SerialPort.GetPortNames();
    }

    /// <summary>
    /// 根據位元大小計算十六進位顯示格式
    /// </summary>
    private string GetHexFormat(uint sizeInBits)
    {
        int hexDigits = (int)((sizeInBits + 3) / 4);
        return $"X{hexDigits}";
    }

    /// <summary>
    /// 讀取多個暫存器（循環調用單一讀取）
    /// </summary>
    public uint[] ReadMultipleRegisters(uint startAddress, int count)
    {
        var values = new uint[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = ReadRegister(startAddress + (uint)i);
        }
        _logger.Debug($"[Serial] 多位元組讀取：起始=0x{startAddress:X}, 數量={count}");
        return values;
    }

    /// <summary>
    /// 寫入多個暫存器（循環調用單一寫入）
    /// </summary>
    public void WriteMultipleRegisters(uint startAddress, uint[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            WriteRegister(startAddress + (uint)i, values[i]);
        }
        _logger.Debug($"[Serial] 多位元組寫入：起始=0x{startAddress:X}, 數量={values.Length}");
    }

    /// <summary>
    /// 讀取位址範圍內的所有暫存器
    /// </summary>
    public Dictionary<uint, uint> ReadRegisterRange(uint startAddress, uint endAddress)
    {
        var result = new Dictionary<uint, uint>();
        for (uint address = startAddress; address <= endAddress; address++)
        {
            result[address] = ReadRegister(address);
        }
        int count = (int)(endAddress - startAddress + 1);
        _logger.Debug($"[Serial] 範圍讀取：0x{startAddress:X}-0x{endAddress:X}，共 {count} 個暫存器");
        return result;
    }

    /// <summary>
    /// 釋放資源（包含 SemaphoreSlim 和串列埠）
    /// </summary>
    public void Dispose()
    {
        Disconnect();
        _semaphore?.Dispose();
    }
}
