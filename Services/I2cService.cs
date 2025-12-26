using System.IO.Ports;

namespace GmtTestTool.Services;

/// <summary>
/// I2C 硬體通訊服務
/// 透過串列埠發送 I2C 協議命令與硬體通訊
/// </summary>
public class I2cService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1); // 互斥鎖，避免並發讀寫競爭
    private SerialPort? _serialPort;
    private bool _isConnected;

    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 115200;

    /// <summary>
    /// I2C 設備地址（7-bit 或 8-bit，根據實際硬體定義）
    /// </summary>
    public string DeviceAddress { get; set; } = "0x00";

    /// <summary>位址寬度（位元數）</summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>數值寬度（位元數）</summary>
    public uint ValueSize { get; set; } = 8;

    public bool IsConnected => _isConnected && _serialPort?.IsOpen == true;

    /// <summary>
    /// 建構函式（透過 DI 注入 Logger）
    /// </summary>
    public I2cService(ILogger logger)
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
            _logger.Information($"[I2C] 嘗試連線到串列埠 {PortName}，鮑率 {BaudRate}，設備地址 {DeviceAddress}");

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
            _logger.Notice($"[I2C] 成功連線到 {PortName}，設備地址 {DeviceAddress}");
            return true;
        }
        catch (Exception ex)
        {
            _isConnected = false;
            _logger.Exception($"[I2C] 連線到 {PortName} 失敗", ex);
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
            _logger.Information($"[I2C] 已關閉串列埠 {PortName}");
        }
        _serialPort?.Dispose();
        _serialPort = null;
        _isConnected = false;
    }

    /// <summary>
    /// 讀取暫存器
    /// 協定格式: "I2C_R:DEVICE_ADDR:REG_ADDR\n"
    /// 回應格式: "V:VALUE\n"
    /// </summary>
    public uint ReadRegister(uint address)
    {
        if (!IsConnected || _serialPort == null)
        {
            _logger.Error("[I2C] 嘗試讀取暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        // 使用信號量保護整個讀取流程，避免與寫入操作競爭
        _semaphore.Wait();
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 發送 I2C 讀取命令（使用動態格式）
            string command = $"I2C_R:{DeviceAddress}:{address.ToString(addressFormat)}\n";
            _logger.Debug($"[I2C] 發送讀取命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收回應
            string response = _serialPort.ReadLine();
            _logger.Debug($"[I2C] 收到回應: {response.Trim()}");

            // 解析回應
            if (response.StartsWith("V:"))
            {
                string valueStr = response.Substring(2).Trim();
                uint value = Convert.ToUInt32(valueStr, 16);
                _logger.Debug($"[I2C] 讀取 [設備:{DeviceAddress}] 暫存器 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
                return value;
            }

            _logger.Error($"[I2C] 無效的回應格式: {response}");
            throw new Exception("無效的回應格式");
        }
        catch (Exception ex)
        {
            string addressFormat = GetHexFormat(AddressSize);
            _logger.Exception($"[I2C] 讀取暫存器 0x{address.ToString(addressFormat)} 失敗", ex);
            throw new Exception($"讀取暫存器失敗: {ex.Message}", ex);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 寫入暫存器
    /// 協定格式: "I2C_W:DEVICE_ADDR:REG_ADDR:VALUE\n"
    /// 回應格式: "OK\n"
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!IsConnected || _serialPort == null)
        {
            _logger.Error("[I2C] 嘗試寫入暫存器但串列埠未連線");
            throw new InvalidOperationException("串列埠未連線");
        }

        // 使用信號量保護整個寫入流程，避免與讀取操作競爭
        _semaphore.Wait();
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 發送 I2C 寫入命令（使用動態格式）
            string command = $"I2C_W:{DeviceAddress}:{address.ToString(addressFormat)}:{value.ToString(valueFormat)}\n";
            _logger.Debug($"[I2C] 發送寫入命令: {command.Trim()}");
            _serialPort.WriteLine(command);

            // 接收確認
            string response = _serialPort.ReadLine();
            _logger.Debug($"[I2C] 收到回應: {response.Trim()}");

            if (!response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Error($"[I2C] 寫入失敗，收到回應: {response}");
                throw new Exception($"寫入失敗: {response}");
            }

            _logger.Debug($"[I2C] 寫入 [設備:{DeviceAddress}] 暫存器 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)} 成功");
        }
        catch (Exception ex)
        {
            string addressFormat = GetHexFormat(AddressSize);
            _logger.Exception($"[I2C] 寫入暫存器 0x{address.ToString(addressFormat)} 失敗", ex);
            throw new Exception($"寫入暫存器失敗: {ex.Message}", ex);
        }
        finally
        {
            _semaphore.Release();
        }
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
    /// 釋放資源（包含 SemaphoreSlim 和串列埠）
    /// </summary>
    public void Dispose()
    {
        Disconnect();
        _semaphore?.Dispose();
    }
}
