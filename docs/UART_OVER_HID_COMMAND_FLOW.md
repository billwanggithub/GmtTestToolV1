# UART over HID 暫存器讀寫命令流程

本文件詳細說明在使用 UART 協議時，讀取和寫入暫存器的完整命令流程。

## 目錄

- [架構概覽](#架構概覽)
- [讀取暫存器流程](#讀取暫存器流程)
- [寫入暫存器流程](#寫入暫存器流程)
- [批次讀取流程](#批次讀取流程)
- [批次寫入流程](#批次寫入流程)
- [HID 報告格式](#hid-報告格式)
- [M8xxx 命令格式](#m8xxx-命令格式)
- [事件驅動接收機制](#事件驅動接收機制)

---

## 架構概覽

UART over HID 的命令流程涉及多個層級：

```
Application Layer (RegisterViewViewModel)
    ↓
IHardwareInterface.ReadRegister/WriteRegister
    ↓
UartOverHidService (協議層)
    ↓
UsbHidTransport (傳輸層)
    ↓
HidDeviceInstance (HID 裝置管理)
    ↓
HidReportParser (報告解析)
    ↓
USB HID Driver
    ↓
硬體裝置 (MCU)
```

---

## 讀取暫存器流程

### 1. 應用層發起讀取

```csharp
// RegisterViewViewModel.cs:3060
var value = await _currentHardwareService.ReadRegisterAsync(address, token);
```

### 2. UartOverHidService 處理讀取

**位置**：`UartOverHidService.cs:340-345`

```csharp
public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
{
    // 使用批次讀取，count = 1
    var results = await ReadMultipleRegistersAsync(address, 1, cancellationToken);
    return results[0];
}
```

### 3. 批次讀取實作

**位置**：`UartOverHidService.cs:379-468`

#### 3.1 建立 M8xxx 批次讀取命令

```csharp
// 命令格式：A3[Addr][Length]
// 範例：A30004 = 從 0x00 讀取 4 個暫存器

int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);  // 例如：8 bits → 2 hex digits
int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);    // 例如：8 bits → 1 byte

string addressHex = startAddress.ToString($"X{addressHexDigits}");  // 位址
string lengthHex = count.ToString("X2");                             // 暫存器數量
string m8xxxCommand = $"A3{addressHex}{lengthHex}";                 // 完整命令
```

**範例**：
- 讀取位址 0x10 的單個暫存器（8-bit）：`A310`
  - `A3` = 讀取命令
  - `10` = 位址 0x10（2 位十六進位）
  - 對於單個暫存器，請使用 A2 命令：`A210`

#### 3.2 透過 UART:setb 格式發送

```csharp
byte[]? responseData = await WriteByteStringAndReadAsync(m8xxxCommand, DefaultReadDelay * count);
```

### 4. 發送 UART:setb 命令

**位置**：`UartOverHidService.cs:626-649`

```csharp
private async Task WriteByteStringAsync(string hexString)
{
    // 移除空格並轉大寫
    hexString = hexString.Replace(" ", "").Replace("\n", "").Replace("\r", "").ToUpper();

    // 計算位元組數
    int byteCount = hexString.Length / 2;

    // 組合命令：UART:setb:[byte_count]\n[hex_string]\n
    string command = $"UART:setb:{byteCount}\n{hexString}\n";

    // 發送命令
    await _transport.SendCommandAsync(command);
}
```

**範例**：
- `hexString` = `"A210"`（4 個字元 = 2 bytes）
- 計算後的 `byteCount` = 2
- 最終命令：`UART:setb:2\nA210\n`

### 5. UsbHidTransport 發送命令

**位置**：`UsbHidTransport.cs:137-148`

```csharp
public async Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default)
{
    // Boot 模式保護檢查
    if (IsBootDevice() && !IsAllowedInBootMode(command))
    {
        if (!silent) _logger.Warning($"[BootProtection] 裝置處於 Boot 模式，已攔截指令: {command.TrimEnd()}");
        return;
    }

    await GetDeviceOrThrow().SendCommandAsync(command, cancellationToken);

    if (!silent) _logger.Debug($"USB HID 已發送命令：{command.TrimEnd()}");
}
```

### 6. HidDeviceInstance 格式化為 HID 報告

**位置**：`HidDeviceInstance.cs:498-538`

```csharp
public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
{
    var cmdBytes = ParseCommandWithHexValues(command);

    await _hidLock.WaitAsync(cancellationToken);
    try
    {
        if (_config.UseReportHeader)  // 標準模式（預設）
        {
            const int maxDataPerPacket = 61; // 64 bytes - Header(1) - Length(1) - Reserved(1)
            int offset = 0;
            int remaining = cmdBytes.Length;

            while (remaining > 0)
            {
                int chunkSize = Math.Min(remaining, maxDataPerPacket);
                var dataOut = new byte[_config.ReportSize + 1]; // 65 bytes (含 Report ID)

                dataOut[0] = 0x00; // Report ID (HID 驅動程式使用)
                dataOut[1] = 0xA1; // Header (Command)
                dataOut[2] = (byte)chunkSize; // 資料長度
                dataOut[3] = 0x00; // Reserved

                Array.Copy(cmdBytes, offset, dataOut, 4, chunkSize); // 實際命令資料

                await _stream.WriteAsync(dataOut, 0, dataOut.Length, cancellationToken);

                offset += chunkSize;
                remaining -= chunkSize;
            }
        }
    }
    finally
    {
        _hidLock.Release();
    }
}
```

**HID 報告格式**（發送）：
```
[0x00] [0xA1] [Length] [0x00] [命令資料...] [0x00 padding...]
  ^      ^       ^       ^         ^
  |      |       |       |         |
Report  Header  Data   Reserved  實際命令（ASCII/Hex String）
 ID            Length             最多 61 bytes
```

**範例**（發送 `UART:setb:2\nA210\n`）：
```
Byte:  [00] [A1] [11] [00] [55 41 52 54 3A 73 65 74 62 3A 32 0A 41 32 31 30 0A] [00 00 00...]
       ─┬─ ─┬─ ─┬─ ─┬─ ────────────────────────┬──────────────────────────
        │   │   │   │                            │
     Report Header Len Reserved        ASCII: "UART:setb:2\nA210\n"
       ID                                      (17 bytes = 0x11)
```

### 7. 背景接收執行緒（事件驅動）

**位置**：`HidDeviceInstance.cs:650-700`（背景讀取迴圈）

```csharp
private async Task BackgroundReadLoopAsync(int loopId)
{
    while (!_backgroundReadCts.IsCancellationRequested)
    {
        try
        {
            var buffer = new byte[_config.ReportSize + 1];
            int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, _backgroundReadCts.Token);

            if (bytesRead > 0)
            {
                // 觸發原始接收事件
                HidInputReceived?.Invoke(this, new HidInputReceivedEventArgs(buffer, bytesRead));

                // 解析 HID 報告
                ReportParser.ParseHidReport(buffer);
            }
        }
        catch (OperationCanceledException) { break; }
        catch (Exception ex) { /* 錯誤處理 */ }
    }
}
```

### 8. HidReportParser 解析回應

**位置**：`HidReportParser.cs:110-200`

```csharp
public void ParseHidReport(byte[] buffer)
{
    if (!UseReportHeader) { /* 簡單模式 */ return; }

    // 標準格式：使用報告頭
    byte command = buffer[1];      // 資料格式/命令
    int byteCount = buffer[2];     // 位元組計數
    byte dataType = buffer[3];     // 資料類型/檢查碼

    switch (command)
    {
        case 0xA3: // UART data
            ParseUartData(buffer, byteCount);
            break;
        // 其他命令類型...
    }
}
```

**接收的 HID 報告格式**：
```
[0x00] [0xA3] [Length] [0x00] [UART 資料...] [0x00 padding...]
  ^      ^       ^       ^         ^
  |      |       |       |         |
Report  Header  Data   Reserved  實際 UART 回應資料
 ID    (UART)  Length             (最多 60 bytes)
```

**範例**（接收讀取回應 `0x5A`）：
```
Byte:  [00] [A3] [01] [00] [5A] [00 00 00...]
       ─┬─ ─┬─ ─┬─ ─┬─ ─┬─
        │   │   │   │   │
     Report 0xA3  1  Res  暫存器值 0x5A
       ID  UART byte
```

### 9. ParseUartData 處理 UART 資料

**位置**：`HidReportParser.cs:327-357`

```csharp
private void ParseUartData(byte[] buffer, int byteCount)
{
    int dataOffset = 4; // 跳過 Report ID, command, byteCount, dataType

    // 提取資料
    byte[] rxBuffer = new byte[byteCount];
    Array.Copy(buffer, dataOffset, rxBuffer, 0, byteCount);

    // 管理佇列大小
    while (UartDataQueue.Count >= MaxUartQueueSize)
    {
        UartDataQueue.TryDequeue(out _);
    }

    // 複製陣列以防止意外修改
    byte[] clonedBuffer = new byte[rxBuffer.Length];
    Array.Copy(rxBuffer, clonedBuffer, rxBuffer.Length);

    UartDataQueue.Enqueue(clonedBuffer);

    // 釋放信號量，通知有新的 UART 數據到達（事件驅動）
    if (!_disposed) _uartDataAvailable.Release();

    // 觸發事件
    UartDataReceived?.Invoke(this, clonedBuffer);
}
```

### 10. 等待並讀取 UART 資料

**位置**：`UartOverHidService.cs:658-684`

```csharp
private async Task<byte[]?> WriteByteStringAndReadAsync(string hexString, int delayMs = 10)
{
    await WriteByteStringAsync(hexString);
    await Task.Delay(delayMs);

    // 標準化接收邏輯，處理超時與類型檢查
    using var cts = new CancellationTokenSource(delayMs + DefaultReadTimeout);

    try
    {
        Task<byte[]> dataTask = (_transport is UsbHidTransport hidTransport)
            ? hidTransport.ReceiveUartDataAsync(cts.Token)
            : _transport.ReceiveDataAsync(cts.Token);
        return await dataTask;
    }
    catch (OperationCanceledException) { _logger.Warning("UART 查詢操作超時 (Cancelled)"); }
    catch (TimeoutException ex) { _logger.Warning($"UART 查詢操作超時: {ex.Message}"); }
    return null;
}
```

**位置**：`UsbHidTransport.cs:112-120`

```csharp
public async Task<byte[]> ReceiveUartDataAsync(CancellationToken cancellationToken = default)
{
    var data = await ExecuteWithTimeoutAsync(
        token => GetDeviceOrThrow().ReportParser.WaitForUartDataAsync(token),
        5000, "接收 UART 資料逾時", cancellationToken);

    _logger.Debug($"從 UartDataQueue 讀取 {data.Length} 位元組");
    return data;
}
```

**位置**：`HidReportParser.cs:501-523`

```csharp
public async Task<byte[]> WaitForUartDataAsync(CancellationToken cancellationToken = default)
{
    while (true)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

        // 先檢查佇列中是否已有數據
        if (UartDataQueue.TryDequeue(out byte[]? data))
        {
            return data;
        }

        try
        {
            // 等待信號量（事件驅動，無 CPU 輪詢）
            await _uartDataAvailable.WaitAsync(cancellationToken);
        }
        catch (ObjectDisposedException)
        {
            throw new OperationCanceledException("Parser was disposed while waiting.");
        }
    }
}
```

### 11. 解析批次讀取回應

**位置**：`UartOverHidService.cs:478-506`

```csharp
private uint[] ParseBatchReadResponse(byte[] responseData, int registerCount, int bytesPerRegister, int valueHexDigits)
{
    uint[] results = new uint[registerCount];

    for (int i = 0; i < registerCount; i++)
    {
        int startIndex = i * bytesPerRegister;
        int length = Math.Min(bytesPerRegister, responseData.Length - startIndex);

        if (length <= 0)
        {
            _logger.Warning($"批次讀取回應解析：暫存器 #{i} 資料不足，設為 0");
            results[i] = 0;
            continue;
        }

        // 提取該暫存器的位元組
        byte[] registerBytes = new byte[length];
        Array.Copy(responseData, startIndex, registerBytes, 0, length);

        // 轉換為 uint（小端序）
        results[i] = BytesToUInt(registerBytes);
    }

    return results;
}
```

### 12. 小端序轉換

**位置**：`UartOverHidService.cs:726-740`

```csharp
private uint BytesToUInt(byte[] bytes)
{
    if (bytes == null || bytes.Length == 0)
        return 0;

    uint value = 0;
    int count = Math.Min(bytes.Length, 4); // uint 最多 4 bytes

    for (int i = 0; i < count; i++)
    {
        value |= (uint)(bytes[i] << (i * 8));
    }

    return value;
}
```

**範例**：
- 輸入：`byte[] { 0x5A }` → 輸出：`0x5A`
- 輸入：`byte[] { 0x34, 0x12 }` → 輸出：`0x1234`（小端序）

### 13. 返回讀取結果

```csharp
// UartOverHidService.cs:443
_logger.Information($"UART 批次讀取完成：起始位址=0x{addressHex}, 成功讀取 {results.Length} 個暫存器");

// UartOverHidService.cs:344
return results[0]; // 返回單一暫存器值
```

---

## 寫入暫存器流程

### 1. 應用層發起寫入

```csharp
// RegisterViewViewModel.cs:3106
await _currentHardwareService.WriteRegisterAsync(address, value, token);
```

### 2. UartOverHidService 處理寫入

**位置**：`UartOverHidService.cs:352-356`

```csharp
public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
{
    // 使用批次寫入，count = 1
    await WriteMultipleRegistersAsync(address, new[] { value }, cancellationToken);
}
```

### 3. 批次寫入實作

**位置**：`UartOverHidService.cs:513-590`

#### 3.1 建立 M8xxx 單字節寫入命令

```csharp
// 命令格式：A0[Addr][Data]
// 範例：A0105A = 寫入位址 0x10，值 0x5A（單一暫存器）

int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

StringBuilder commandBuilder = new StringBuilder();
commandBuilder.Append("A0");  // 單字節寫入命令前綴
commandBuilder.Append(address.ToString($"X{addressHexDigits}"));  // 位址
commandBuilder.Append(value.ToString($"X{valueHexDigits}"));      // 單一數值

string m8xxxCommand = commandBuilder.ToString();
```

**範例**：
- 寫入位址 0x10，值 0x5A（8-bit）：`A0105A`
  - `A0` = 單字節寫入命令
  - `10` = 位址 0x10（2 位十六進位）
  - `5A` = 值 0x5A（2 位十六進位）

#### 3.2 透過 UART:setb 格式發送

```csharp
await WriteByteStringAsync(m8xxxCommand);
```

**範例**：
- `m8xxxCommand` = `"A0105A"`
- `byteCount` = 3
- 最終命令：`UART:setb:3\nA0105A\n`

### 4. HID 報告格式（發送）

**HID 報告格式**（發送 `UART:setb:3\nA0105A\n`）：
```
Byte:  [00] [A1] [10] [00] [55 41 52 54 3A 73 65 74 62 3A 33 0A 41 30 31 30 35 41 0A] [00 00 00...]
       ─┬─ ─┬─ ─┬─ ─┬─ ────────────────────────┬────────────────────────────
        │   │   │   │                           │
     Report Header Len Reserved        ASCII: "UART:setb:3\nA0105A\n"
       ID                                     (16 bytes)
```

### 5. 寫入後延遲

```csharp
// UartOverHidService.cs:576
await Task.Delay(DefaultWriteDelay, cancellationToken); // 預設 5ms

// UartOverHidService.cs:579
_logger.Information($"UART 批次寫入完成：起始位址=0x{finalAddrHex}, 成功寫入 {values.Length} 個暫存器");
```

**注意**：寫入操作通常不需要讀取回應，MCU 韌體直接處理寫入命令。

---

## 批次讀取流程

### M8xxx 讀取命令格式

**A2 命令（讀取單一暫存器）**：
```
A2[Addr]
```

- `A2`：讀取單一暫存器命令
- `[Addr]`：暫存器位址（十六進位，寬度根據 AddressSize 決定）

**範例**：
- 讀取位址 0x10 的暫存器：`A210`

**A3 命令（讀取多個暫存器）**：
```
A3[Addr][Length]
```

- `A3`：讀取多個暫存器命令
- `[Addr]`：起始位址（十六進位，寬度根據 AddressSize 決定）
- `[Length]`：要讀取的暫存器數量（2 位十六進位，最多 255）

**範例**：
- 從 0x00 讀取 4 個暫存器：`A30004`
  - `00` = 起始位址
  - `04` = 4 個暫存器
- 從 0x10 讀取 8 個暫存器：`A31008`
  - `10` = 起始位址
  - `08` = 8 個暫存器

### 讀取回應

M8xxx 晶片透過 UART 回應，格式為連續的位元組流（小端序）：

```
[Reg0_Byte0] [Reg0_Byte1] [Reg1_Byte0] [Reg1_Byte1] ...
```

**範例**（讀取 2 個 16-bit 暫存器，值為 0x1234 和 0x5678）：
```
接收資料：[34 12 78 56]
解析：
  Reg0 = bytes[0,1] = 0x34 | (0x12 << 8) = 0x1234
  Reg1 = bytes[2,3] = 0x78 | (0x56 << 8) = 0x5678
```

---

## 單字節寫入流程

### M8xxx 單字節寫入命令格式（A0）

```
A0[Addr][Data]
```

- `A0`：單字節寫入命令識別符
- `[Addr]`：位址（十六進位，寬度根據 AddressSize 決定）
- `[Data]`：單一暫存器值（十六進位，寬度根據 ValueSize 決定）

**範例**：
- 寫入位址 0x00，值 0x5A（8-bit）：`A0005A`
  - `A0` = 單字節寫入命令
  - `00` = 位址
  - `5A` = 值 0x5A
- 寫入位址 0x10，值 0x1234（16-bit）：`A0101234`
  - `A0` = 單字節寫入命令
  - `10` = 位址
  - `1234` = 值 0x1234

---

## 批次寫入流程（帶長度前綴）- A1 命令

### M8xxx A1 批次寫入命令格式

```
A1[Addr][Length][Data1][Data2]...
```

- `A1`：寫入命令識別符（帶長度前綴版本）
- `[Addr]`：起始位址（十六進位，寬度根據 AddressSize 決定）
- `[Length]`：暫存器數量（2 位十六進位，最多 255）
- `[Data1][Data2]...`：連續的暫存器值（十六進位，寬度根據 ValueSize 決定）

**與 A0 的差異**：
- **A0**：隱含長度（從資料位元組數推斷）
- **A1**：明確長度前綴（協議層面驗證）

**範例**：
- 從 0x10 寫入 5 個 8-bit 暫存器（0xAA, 0xBB, 0xCC, 0xDD, 0xEE）：`A11005AABBCCDDEE`
  - `A1` = 寫入命令（帶長度）
  - `10` = 起始位址
  - `05` = 寫入 5 個暫存器
  - `AABBCCDDEE` = 五個暫存器值

**實作位置**：`UartOverHidService.cs:508-603`

**序列圖**：
```
Application                UartOverHidService          Transport             MCU               M8xxx Chip
    |                              |                       |                  |                     |
    |-- WriteMultipleRegistersWithLengthAsync(0x10, [0xAA, 0xBB, 0xCC, 0xDD, 0xEE]) ------>|
    |                              |                       |                  |                     |
    |                              |-- 建立 A1 命令 ------|                  |                     |
    |                              |   "A11005AABBCCDDEE"  |                  |                     |
    |                              |                       |                  |                     |
    |                              |-- WriteByteStringAsync("A11005AABBCCDDEE") -->                |
    |                              |                       |                  |                     |
    |                              |                       |-- SendCommandAsync("UART:setb:8\nA11005AABBCCDDEE\n") ->|
    |                              |                       |                  |                     |
    |                              |                       |                  |-- HID Report 0xA1 ------->|
    |                              |                       |                  |    [00 A1 28 00 "UART:setb:8\nA11005AABBCCDDEE\n"]
    |                              |                       |                  |                     |
    |                              |                       |                  |<-- 解析 UART:setb -->|
    |                              |                       |                  |    提取 "A11005AABBCCDDEE"
    |                              |                       |                  |                     |
    |                              |                       |                  |-------- 發送 A11005AABBCCDDEE 到 M8xxx -------->|
    |                              |                       |                  |                     |
    |                              |                       |                  |                     |<-- 解析 A1 命令 -->
    |                              |                       |                  |                     |    Addr: 0x10
    |                              |                       |                  |                     |    Length: 5
    |                              |                       |                  |                     |    Data: AA,BB,CC,DD,EE
    |                              |                       |                  |                     |
    |                              |                       |                  |                     |<-- 寫入暫存器 -->
    |                              |                       |                  |                     |    0x10 = 0xAA
    |                              |                       |                  |                     |    0x11 = 0xBB
    |                              |                       |                  |                     |    0x12 = 0xCC
    |                              |                       |                  |                     |    0x13 = 0xDD
    |                              |                       |                  |                     |    0x14 = 0xEE
    |                              |                       |                  |                     |
    |                              |<-- Task.Delay(5ms) -->|                  |                     |
    |                              |                       |                  |                     |
    |<-- 返回（無回應資料） -------|                       |                  |                     |
    |                              |                       |                  |                     |
```

**時間序列**：
```
Time   Action
----   ------
T+0ms  發送 UART:setb 命令
T+1ms  MCU 解析命令
T+2ms  MCU 透過 UART 發送 A1 命令到晶片
T+3ms  晶片寫入 5 個暫存器
T+5ms  延遲完成，返回成功
```

---

## 看門狗重置流程 - A4 命令

### M8xxx A4 看門狗重置命令格式

```
A4
```

- `A4`：看門狗重置命令（無參數）

**功能**：重置晶片內部看門狗計時器，防止晶片在 Programming Mode 期間自動重置。

**實作位置**：
- 參考：`Communication_Commands_Reference.md` (A4 看門狗重置)
- 使用：燒錄流程中定期調用

**序列圖**：
```
Application          WatchdogTask              UartOverHidService         Transport          MCU            M8xxx Chip
    |                     |                           |                      |                 |                  |
    |-- StartWatchdogTask() -->                       |                      |                 |                  |
    |                     |                           |                      |                 |                  |
    |                     |-- while (!cancelled) -----|                      |                 |                  |
    |                     |                           |                      |                 |                  |
    |                     |-- SendCommandAsync("UART:setb:1\nA4\n") -------->|                 |                  |
    |                     |                           |                      |                 |                  |
    |                     |                           |                      |-- HID Report 0xA1 --->             |
    |                     |                           |                      |    [00 A1 10 00 "UART:setb:1\nA4\n"]
    |                     |                           |                      |                 |                  |
    |                     |                           |                      |                 |<-- 解析 UART:setb ->
    |                     |                           |                      |                 |    提取 "A4"
    |                     |                           |                      |                 |                  |
    |                     |                           |                      |                 |-------- 發送 A4 到 M8xxx ----->|
    |                     |                           |                      |                 |                  |
    |                     |                           |                      |                 |                  |<-- 重置看門狗計時器 -->
    |                     |                           |                      |                 |                  |    (內部操作，無回應)
    |                     |                           |                      |                 |                  |
    |                     |<-- Task.Delay(500ms) -----|                      |                 |                  |
    |                     |                           |                      |                 |                  |
    |                     |-- (重複發送) -------------|                      |                 |                  |
    |                     |                           |                      |                 |                  |
```

**時間序列**：
```
Time   Action
----   ------
T+0ms  發送 A4 命令
T+1ms  MCU 解析命令
T+2ms  MCU 透過 UART 發送 A4 到晶片
T+3ms  晶片重置看門狗計時器（內部操作）
T+500ms 延遲完成，準備下次發送
T+500ms 重複發送 A4
```

**注意事項**：
- ⚠️ **必須定期發送**：建議每 500ms 發送一次
- ⚠️ **超時風險**：如果超過看門狗超時時間（通常 1-2 秒）未發送，晶片將自動退出 PGM 模式
- ⚠️ **長時間操作**：任何延遲超過 500ms 的操作都應穿插 A4 命令
- 無回應（Fire-and-Forget）

**典型使用模式**：
```csharp
// 啟動背景看門狗任務
var watchdogCts = new CancellationTokenSource();
var watchdogTask = Task.Run(async () => {
    _logger.Information("[Watchdog Task] STARTED");
    while (!watchdogCts.Token.IsCancellationRequested) {
        try {
            await SendCommandAsync("UART:setb:1\nA4\n");
            await Task.Delay(500, watchdogCts.Token);
        } catch (OperationCanceledException) { break; }
    }
    _logger.Information("[Watchdog Task] STOPPED");
}, watchdogCts.Token);

// 執行燒錄操作...
await ProgramChipAsync();

// 停止看門狗任務
watchdogCts.Cancel();
await watchdogTask;
```

---

## 程式模式結束流程 - A5 命令

### M8xxx A5 程式模式結束命令格式

```
A5
```

- `A5`：程式模式結束命令（無參數）

**功能**：退出 Programming Mode，中斷程式燒錄模式，使晶片返回正常工作模式。

**實作位置**：
- 參考：`Communication_Commands_Reference.md` (A5 退出 PGM 模式)
- 使用：燒錄完成或錯誤恢復時調用

**序列圖**：
```
Application          MxxxxProtocolService      UartOverHidService         Transport          MCU            M8xxx Chip
    |                         |                           |                      |                 |                  |
    |-- ExitProgrammingModeAsync() -->                    |                      |                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |-- 日誌: "退出 PGM 模式" -->                     |                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |-- SendCommandAsync("UART:setb:1\nA5\nPWM:init:0:0:0:25000\n") ->|                  |
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |-- HID Report 0xA1 --->             |
    |                         |                           |                      |    [00 A1 2D 00 "UART:setb:1\nA5\nPWM:init..."]
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |<-- 解析 UART:setb ->
    |                         |                           |                      |                 |    提取 "A5"
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |-------- 發送 A5 到 M8xxx ----->|
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |                  |<-- 退出 PGM 模式 -->
    |                         |                           |                      |                 |                  |    狀態: PGM → Normal
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |<-- 解析 PWM:init -->                |
    |                         |                           |                      |    初始化 PWM (0% 占空比)            |
    |                         |                           |                      |                 |                  |
    |                         |-- 日誌: "PGM 模式已退出" -->                     |                 |                  |
    |                         |                           |                      |                 |                  |
    |<-- 返回 ---------------|                           |                      |                 |                  |
    |                         |                           |                      |                 |                  |
```

**時間序列**：
```
Time   Action
----   ------
T+0ms  發送組合命令（A5 + PWM init）
T+1ms  MCU 解析 UART:setb
T+2ms  MCU 透過 UART 發送 A5 到晶片
T+3ms  晶片退出 PGM 模式，狀態轉換
T+10ms MCU 執行 PWM 初始化（強制 0% 占空比）
T+15ms 返回成功
```

**注意事項**：
- ⚠️ **狀態轉換命令**：執行後晶片狀態從 Programming → Normal
- ⚠️ **必須停止背景任務**：發送 A5 前應停止所有看門狗和輪詢任務
- ⚠️ **安全措施**：建議與 PWM 初始化結合（強制 0% 占空比）
- 無回應（Fire-and-Forget）

**安全退出模式**：
```csharp
// 組合命令：A5 + PWM 初始化
public async Task ExitModeAndInitPwmAsync() {
    // 1. 停止所有背景任務
    _watchdogCts?.Cancel();
    _pollingCts?.Cancel();

    // 2. 等待任務完成
    await Task.WhenAll(_watchdogTask, _pollingTask);

    // 3. 發送組合命令（A5 + PWM init）
    string safetyCommand = "UART:setb:1\nA5\nPWM:init:0:0:0:25000\n";
    await _transport.SendCommandAsync(safetyCommand);

    // 4. 日誌記錄
    _logger.Information("[A5] PGM 模式已安全退出");
}
```

**與其他命令的協調**：
- **A4 (看門狗)**：A5 發送前必須停止 A4 背景任務
- **A6 (重載)**：A5 執行後記憶體狀態重置
- **PWM 初始化**：A5 後建議執行 PWM init 確保硬體安全

---

## 重新載入記憶體流程 - A6 命令

### M8xxx A6 重新載入命令格式

```
A6
```

- `A6`：重新載入記憶體命令（無參數）

**功能**：重新載入記憶體資料（從非揮發性儲存或內部快取重新載入到工作記憶體）

**實作位置**：
- 服務層：`UartOverHidService.cs:605-625`
- 高階包裝：`MxxxxProtocolService.cs:318-346`

**序列圖**：
```
Application          MxxxxProtocolService        UartOverHidService         Transport          MCU            M8xxx Chip
    |                         |                           |                      |                 |                  |
    |-- ReloadMemoryDataAsync() -->                       |                      |                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |-- 日誌: "準備重新載入..." -->                    |                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |-- SendCommandAsync("UART:setb:1\nA6\n") ------->|                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |-- HID Report 0xA1 --->             |
    |                         |                           |                      |    [00 A1 12 00 "UART:setb:1\nA6\n"]
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |<-- 解析 UART:setb ->
    |                         |                           |                      |                 |    提取 "A6"
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |-------- 發送 A6 到 M8xxx ----->|
    |                         |                           |                      |                 |                  |
    |                         |                           |                      |                 |                  |<-- 執行記憶體重載 -->
    |                         |                           |                      |                 |                  |    (50-100ms)
    |                         |                           |                      |                 |                  |
    |                         |<-- Task.Delay(50ms) ------|                      |                 |                  |
    |                         |                           |                      |                 |                  |
    |                         |-- 日誌: "記憶體重載命令已發送" -->                |                 |                  |
    |                         |                           |                      |                 |                  |
    |<-- 返回 ---------------|                           |                      |                 |                  |
    |                         |                           |                      |                 |                  |
```

**注意事項**：
- 無回應（Fire-and-Forget）
- 建議延遲 50ms 確保完成
- 此命令可能影響所有記憶體區域

---

## eFuse 寫入流程 - A7/A8 命令

⚠️ **警告：eFuse 寫入不可逆！一旦寫入無法恢復**

### M8xxx A7 寫入單個 eFuse 命令格式

```
A7[Addr]
```

- `A7`：寫入單個 eFuse 位元組命令
- `[Addr]`：eFuse 位址（十六進位，寬度根據 AddressSize 決定）

**範例**：`A710` - 寫入 eFuse 位址 0x10

### M8xxx A8 寫入多個 eFuse 命令格式

```
A8[Addr][Length]
```

- `A8`：寫入多個 eFuse 位元組命令
- `[Addr]`：起始 eFuse 位址（十六進位，寬度根據 AddressSize 決定）
- `[Length]`：位元組數（2 位十六進位，最多 255）

**範例**：`A81005` - 從 eFuse 位址 0x10 寫入 5 個位元組

**實作位置**：
- A7 服務層：`UartOverHidService.cs:627-680`
- A8 服務層：`UartOverHidService.cs:682-745`
- 高階包裝：`MxxxxProtocolService.cs:348-410`（包含確認機制）

**序列圖（A7 單個 eFuse）**：
```
Application         MxxxxProtocolService      UartOverHidService          Transport          MCU          M8xxx Chip
    |                        |                         |                       |                |                |
    |-- ProgramEfuseAsync(0x10, 1, confirmed=true) -->|                       |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 安全檢查：confirmed? -->                      |                |                |
    |                        |   (如果 false，拋出異常)                         |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 日誌 WARNING: "準備寫入 eFuse (不可逆！)" -->  |                |                |
    |                        |                         |                       |                |                |
    |                        |-- SendCommandAsync("UART:setb:2\nA710\n") ----->|                |                |
    |                        |                         |                       |                |                |
    |                        |                         |                       |-- HID Report 0xA1 ->            |
    |                        |                         |                       |    [00 A1 15 00 "UART:setb:2\nA710\n"]
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |<-- 解析 UART:setb -->
    |                        |                         |                       |                |    提取 "A710"
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |-------- 發送 A710 到 M8xxx ----->|
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |                |<-- 執行 eFuse 寫入 -->
    |                        |                         |                       |                |                |    (100ms)
    |                        |                         |                       |                |                |    ⚠️ 不可逆！
    |                        |                         |                       |                |                |
    |                        |<-- Task.Delay(100ms) ---|                       |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 日誌 INFO: "eFuse 寫入命令已發送" -->         |                |                |
    |                        |                         |                       |                |                |
    |<-- 返回 --------------|                         |                       |                |                |
    |                        |                         |                       |                |                |
```

**序列圖（A8 批次 eFuse）**：
```
Application         MxxxxProtocolService      UartOverHidService          Transport          MCU          M8xxx Chip
    |                        |                         |                       |                |                |
    |-- ProgramEfuseAsync(0x10, 5, confirmed=true) -->|                       |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 安全檢查：confirmed? -->                      |                |                |
    |                        |   (如果 false，拋出異常)                         |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 日誌 WARNING: "準備批次寫入 eFuse (不可逆！)" ->|                |                |
    |                        |                         |                       |                |                |
    |                        |-- SendCommandAsync("UART:setb:3\nA81005\n") --->|                |                |
    |                        |                         |                       |                |                |
    |                        |                         |                       |-- HID Report 0xA1 ->            |
    |                        |                         |                       |    [00 A1 18 00 "UART:setb:3\nA81005\n"]
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |<-- 解析 UART:setb -->
    |                        |                         |                       |                |    提取 "A81005"
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |-------- 發送 A81005 到 M8xxx ---->|
    |                        |                         |                       |                |                |
    |                        |                         |                       |                |                |<-- 批次 eFuse 寫入 -->
    |                        |                         |                       |                |                |    (5 × 20ms = 100ms)
    |                        |                         |                       |                |                |    ⚠️ 不可逆！
    |                        |                         |                       |                |                |
    |                        |<-- Task.Delay(100ms) ---|                       |                |                |
    |                        |  (delay = max(100, length × 20))                |                |                |
    |                        |                         |                       |                |                |
    |                        |-- 日誌 INFO: "eFuse 批次寫入命令已發送" -->     |                |                |
    |                        |                         |                       |                |                |
    |<-- 返回 --------------|                         |                       |                |                |
    |                        |                         |                       |                |                |
```

**安全機制**：
1. **確認標誌**：`confirmed` 參數必須為 `true`
2. **警告日誌**：記錄所有 eFuse 寫入操作
3. **延遲等待**：確保寫入完成

---

## 握手操作流程 - A9 命令

### M8xxx A9 握手命令格式

```
A9[Data]
```

- `A9`：握手命令
- `[Data]`：握手資料位元組（2 位十六進位）

**功能**：雙向通訊握手檢查（發送一個位元組，接收一個位元組回應）

**範例**：`A9AA` - 發送握手資料 0xAA

**實作位置**：
- 服務層：`UartOverHidService.cs:747-795`
- 高階包裝：`MxxxxProtocolService.cs:412-475`（包含驗證邏輯）

**序列圖**：
```
Application        MxxxxProtocolService      UartOverHidService         Transport          MCU          M8xxx Chip
    |                       |                        |                      |                |                |
    |-- PerformHandshakeAsync(0xAA, expectedResponse=0xAA) -->              |                |                |
    |                       |                        |                      |                |                |
    |                       |-- 日誌: "執行握手 (發送=0xAA)" -->             |                |                |
    |                       |                        |                      |                |                |
    |                       |-- SendCommandAsync("UART:setb:2\nA9AA\n") --->|                |                |
    |                       |                        |                      |                |                |
    |                       |                        |                      |-- HID Report 0xA1 ->            |
    |                       |                        |                      |    [00 A1 16 00 "UART:setb:2\nA9AA\n"]
    |                       |                        |                      |                |                |
    |                       |                        |                      |                |<-- 解析 UART:setb -->
    |                       |                        |                      |                |    提取 "A9AA"
    |                       |                        |                      |                |                |
    |                       |                        |                      |                |-------- 發送 A9AA 到 M8xxx ----->|
    |                       |                        |                      |                |                |
    |                       |                        |                      |                |                |<-- 處理握手 -->
    |                       |                        |                      |                |                |    接收: 0xAA
    |                       |                        |                      |                |                |    回應: 0xAA
    |                       |                        |                      |                |                |
    |                       |                        |                      |                |<-------- 回傳 0xAA 透過 UART ---|
    |                       |                        |                      |                |                |
    |                       |                        |                      |<-- HID Report 0xA3 (UART Data) --|
    |                       |                        |                      |    [00 A3 01 00 AA]
    |                       |                        |                      |                |                |
    |                       |                        |<-- ReceiveUartDataAsync() 返回 [0xAA] --|                |
    |                       |                        |                      |                |                |
    |                       |<-- 驗證回應 ----------|                      |                |                |
    |                       |    if (response == expectedResponse) {        |                |                |
    |                       |        日誌: "握手成功"                        |                |                |
    |                       |    }                   |                      |                |                |
    |                       |                        |                      |                |                |
    |<-- 返回 0xAA ---------|                        |                      |                |                |
    |                       |                        |                      |                |                |
```

**超時處理**：
```
Application        UartOverHidService         Transport          MCU          M8xxx Chip
    |                       |                      |                |                |
    |-- HandshakeAsync(0x55) -->                   |                |                |
    |                       |                      |                |                |
    |                       |-- SendCommandAsync("UART:setb:2\nA955\n") ->          |
    |                       |                      |-- HID Report -->               |
    |                       |                      |                |------- A955 ----->|
    |                       |                      |                |                |
    |                       |                      |                |                |<-- 無回應/故障 -->
    |                       |                      |                |                |
    |                       |<-- ReceiveUartDataAsync(2000ms timeout)               |
    |                       |    等待 2 秒...      |                |                |
    |                       |    拋出 TimeoutException                              |
    |                       |                      |                |                |
    |<-- 異常：握手操作超時 --|                      |                |                |
    |                       |                      |                |                |
```

**使用場景**：
- 進入 Programming Mode 前驗證通訊
- 檢查晶片是否在線且回應正常
- 驗證 UART 配置正確（鮑率、校驗位）

---

## HID 報告格式

### 標準格式（UseReportHeader = true，預設）

#### 發送格式

```
Offset  Field         Size    Description
------  -----------   ----    -----------
[0]     Report ID     1       0x00 (HidSharp 自動添加)
[1]     Header        1       0xA1 (Command)
[2]     Length        1       實際資料長度（最多 61）
[3]     Reserved      1       0x00
[4-64]  Data          61      實際命令資料（ASCII 或 Hex String）
```

#### 接收格式（UART 資料）

```
Offset  Field         Size    Description
------  -----------   ----    -----------
[0]     Report ID     1       0x00 (HidSharp 自動添加)
[1]     Header        1       0xA3 (UART Data)
[2]     Length        1       實際資料長度
[3]     Data Type     1       0x00
[4-64]  Data          60      實際 UART 回應資料
```

### 簡單格式（UseReportHeader = false）

直接發送/接收原始資料，不使用報告頭（用於 Bootloader 模式）：

```
Offset  Field         Size    Description
------  -----------   ----    -----------
[0]     Report ID     1       0x00 (HidSharp 自動添加)
[1-64]  Data          64      直接為原始資料
```

---

## M8xxx 命令格式

### 命令字首

- `A2`：讀取單一暫存器
- `A3`：讀取多個暫存器
- `A0`：寫入單一暫存器（單字節）
- `A1`：寫入多個暫存器（多字節，帶明確長度前綴）
- `A4`：看門狗重置 ⭐
- `A5`：程式模式結束
- `A6`：重新載入記憶體
- `A7`：寫入單個 eFuse 位元組 ⚠️
- `A8`：寫入多個 eFuse 位元組 ⚠️
- `A9`：握手操作

### 位址和數值寬度

根據晶片定義 JSON 中的 `addressSize` 和 `valueSize`：

| AddressSize | ValueSize | 位址寬度 | 數值寬度 | 範例讀取命令 | 範例寫入命令 |
|-------------|-----------|---------|---------|-------------|-------------|
| 8 bits      | 8 bits    | 2 hex   | 2 hex   | `A210` (單一), `A30004` (多個) | `A0105A` |
| 8 bits      | 16 bits   | 2 hex   | 4 hex   | `A210` (單一), `A30004` (多個) | `A0101234` |
| 16 bits     | 8 bits    | 4 hex   | 2 hex   | `A20010` (單一), `A2000100004` (多個) | `A0001012` |
| 16 bits     | 16 bits   | 4 hex   | 4 hex   | `A20010` (單一), `A3000104` (多個) | `A000101234` |

---

## 事件驅動接收機制

### 關鍵原則

⚠️ **禁止使用輪詢迴圈讀取 HID 佇列**

```csharp
// ❌ 錯誤：輪詢（浪費 CPU）
while (true)
{
    if (queue.TryDequeue(out var data))
    {
        // 處理
    }
    Thread.Sleep(10); // 浪費 CPU
}

// ✅ 正確：事件驅動（零 CPU 消耗）
var data = await _hidReportParser.WaitForUartDataAsync(timeout);
// 使用 SemaphoreSlim，零 CPU 消耗
```

### 事件驅動流程

1. **背景接收執行緒**：
   - `HidDeviceInstance` 啟動背景執行緒持續讀取 HID 報告
   - 使用 `HidStream.ReadAsync()` 阻塞等待（由 HID 驅動程式管理）

2. **報告解析**：
   - `HidReportParser.ParseHidReport()` 根據 Header 分類資料
   - 資料加入對應的佇列（`UartDataQueue`, `I2cDataQueue`, 等）

3. **信號量通知**：
   - 資料加入佇列後，`Release()` 對應的信號量
   - 等待中的 `WaitAsync()` 被喚醒

4. **事件驅動讀取**：
   - `WaitForUartDataAsync()` 使用 `_uartDataAvailable.WaitAsync()` 阻塞等待
   - 收到信號後從佇列取出資料並返回
   - **零 CPU 輪詢，高效能**

### 信號量管理

**位置**：`HidReportParser.cs:40-44`

```csharp
private readonly SemaphoreSlim _commandDataAvailable = new SemaphoreSlim(0);
private readonly SemaphoreSlim _i2cDataAvailable = new SemaphoreSlim(0);
private readonly SemaphoreSlim _uartDataAvailable = new SemaphoreSlim(0);
private readonly SemaphoreSlim _flashDataAvailable = new SemaphoreSlim(0);
```

**釋放信號**（解析器）：
```csharp
// HidReportParser.cs:353
if (!_disposed) _uartDataAvailable.Release();
```

**等待信號**（消費者）：
```csharp
// HidReportParser.cs:516
await _uartDataAvailable.WaitAsync(cancellationToken);
```

---

## 完整流程圖

### 讀取暫存器完整流程

```
┌─────────────────────────────────────────────────────────────────────────┐
│ Application Layer                                                       │
│ RegisterViewViewModel.ReadSingleRegister()                              │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - UartOverHidService                                     │
│ 1. ReadRegisterAsync(address)                                           │
│ 2. 建立 M8xxx 命令：A2[Addr]                                            │
│    範例：A210 (讀取位址 0x10 的暫存器)                                   │
│ 3. WriteByteStringAndReadAsync(m8xxxCommand)                            │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - 封裝為 UART:setb                                       │
│ 1. WriteByteStringAsync(hexString)                                      │
│ 2. 計算位元組數：byteCount = hexString.Length / 2                       │
│ 3. 組合命令：UART:setb:{byteCount}\n{hexString}\n                       │
│    範例：UART:setb:2\nA210\n                                            │
│ 4. 調用 _transport.SendCommandAsync(command)                            │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Transport Layer - UsbHidTransport                                       │
│ 1. Boot 模式保護檢查                                                    │
│ 2. GetDeviceOrThrow().SendCommandAsync(command)                         │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Device Layer - HidDeviceInstance                                        │
│ 1. ParseCommandWithHexValues(command) → cmdBytes                        │
│ 2. 使用報告頭格式（UseReportHeader = true）：                           │
│    dataOut[0] = 0x00 (Report ID)                                        │
│    dataOut[1] = 0xA1 (Header - Command)                                 │
│    dataOut[2] = chunkSize (Data Length, 最多 61)                        │
│    dataOut[3] = 0x00 (Reserved)                                         │
│    dataOut[4...] = cmdBytes (實際命令)                                  │
│ 3. _stream.WriteAsync(dataOut) → 發送到 USB HID 驅動程式                │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
                        ┌─────────────────┐
                        │  USB HID Driver │
                        └────────┬────────┘
                                 │
                                 ↓
                        ┌─────────────────┐
                        │   硬體裝置 (MCU) │
                        │ 處理 UART 命令   │
                        └────────┬────────┘
                                 │
                                 ↓ (回應資料)
                        ┌─────────────────┐
                        │  USB HID Driver │
                        └────────┬────────┘
                                 │
                                 ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Device Layer - HidDeviceInstance (背景讀取執行緒)                        │
│ 1. BackgroundReadLoopAsync() 持續執行                                   │
│ 2. buffer = await _stream.ReadAsync() (阻塞等待，由 HID 驅動管理)        │
│ 3. 觸發 HidInputReceived 事件                                           │
│ 4. ReportParser.ParseHidReport(buffer)                                  │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Parser Layer - HidReportParser                                          │
│ 1. 檢查 buffer[1]（Header）：                                           │
│    0xA3 = UART Data → ParseUartData()                                   │
│ 2. 提取資料：buffer[4...] (跳過 Report ID, Header, Length, DataType)    │
│ 3. UartDataQueue.Enqueue(clonedBuffer)                                  │
│ 4. _uartDataAvailable.Release() ← 釋放信號量，喚醒等待者                 │
│ 5. 觸發 UartDataReceived 事件                                           │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓ (等待中)
┌─────────────────────────────────────────────────────────────────────────┐
│ Transport Layer - UsbHidTransport                                       │
│ ReceiveUartDataAsync():                                                 │
│   await ReportParser.WaitForUartDataAsync(token)                        │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Parser Layer - HidReportParser                                          │
│ WaitForUartDataAsync():                                                 │
│ 1. 檢查 UartDataQueue 是否有資料                                        │
│ 2. 如果沒有，await _uartDataAvailable.WaitAsync() ← 阻塞等待信號量      │
│ 3. 被喚醒後，TryDequeue(out data) → 返回資料                            │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - UartOverHidService                                     │
│ 1. 接收 responseData (byte[])                                           │
│ 2. ParseBatchReadResponse(responseData, registerCount, bytesPerRegister)│
│ 3. 小端序轉換：BytesToUInt(registerBytes)                               │
│ 4. 返回 results[] (uint[])                                              │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Application Layer                                                       │
│ value = results[0] ← 讀取完成                                           │
└─────────────────────────────────────────────────────────────────────────┘
```

### 寫入暫存器完整流程

```
┌─────────────────────────────────────────────────────────────────────────┐
│ Application Layer                                                       │
│ RegisterViewViewModel.WriteSingleRegister(address, value)               │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - UartOverHidService                                     │
│ 1. WriteRegisterAsync(address, value)                                   │
│    → WriteMultipleRegistersAsync(address, new[] { value })              │
│ 2. 建立 M8xxx 命令：A0[Addr][Data]                                      │
│    範例：A0105A (寫入位址 0x10，值 0x5A)                                 │
│ 3. WriteByteStringAsync(m8xxxCommand)                                   │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - 封裝為 UART:setb                                       │
│ 1. 計算位元組數：byteCount = hexString.Length / 2                       │
│ 2. 組合命令：UART:setb:{byteCount}\n{hexString}\n                       │
│    範例：UART:setb:3\nA0105A\n                                          │
│ 3. 調用 _transport.SendCommandAsync(command)                            │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Transport Layer → Device Layer → USB HID Driver → 硬體裝置             │
│ (與讀取流程相同的發送路徑)                                               │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ MCU 處理寫入命令                                                         │
│ 寫入操作通常不需要回應（Fire-and-Forget）                               │
└─────────────────────────────────┬───────────────────────────────────────┘
                                  │
                                  ↓
┌─────────────────────────────────────────────────────────────────────────┐
│ Protocol Layer - UartOverHidService                                     │
│ await Task.Delay(DefaultWriteDelay) ← 5ms 延遲                          │
│ 寫入完成                                                                 │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## 關鍵時序參數

| 參數                  | 預設值   | 用途                     | 位置                              |
|----------------------|---------|-------------------------|----------------------------------|
| DefaultReadDelay     | 10ms    | 讀取操作後延遲             | UartOverHidService.cs:60         |
| DefaultWriteDelay    | 5ms     | 寫入操作後延遲             | UartOverHidService.cs:65         |
| DefaultReadTimeout   | 2000ms  | 讀取操作超時              | UartOverHidService.cs:70         |
| DefaultWriteTimeout  | 1000ms  | 寫入操作超時              | UartOverHidService.cs:75         |
| MaxUartQueueSize     | 1000    | UART 資料佇列最大容量      | HidReportParser.cs:102           |
| ReportSize           | 64      | HID 報告大小（不含 Report ID）| HidDeviceConfig.ReportSize     |

---

## 常見問題與除錯

### 1. 讀取超時

**症狀**：`UART 查詢操作超時 (Cancelled)`

**可能原因**：
- MCU 韌體未正確回應 UART 命令
- HID 報告格式錯誤（Header 不是 0xA3）
- 背景讀取執行緒未啟動（`EnableBackgroundReading = false`）

**除錯步驟**：
1. 檢查 `HidReportParser` 的除錯日誌：`DebugBufferReceived` 事件
2. 確認 `UseReportHeader` 設定與韌體一致
3. 確認 `EnableBackgroundReading = true`

### 2. 命令格式錯誤

**症狀**：MCU 不回應或回應錯誤資料

**可能原因**：
- AddressSize/ValueSize 設定錯誤
- M8xxx 命令格式不符合韌體期望

**除錯步驟**：
1. 檢查晶片 JSON 定義的 `addressSize` 和 `valueSize`
2. 查看實際發送的命令：`_logger.Debug($"發送 UART 批次讀取命令：{m8xxxCommand}")`
3. 使用 USB 分析儀（如 Wireshark）捕捉實際 HID 報告

### 3. 佇列溢出

**症狀**：`[UartDataQueue] TryDequeue (limit exceeded)`

**可能原因**：
- 應用層讀取速度慢於 MCU 回應速度
- 背景持續接收資料但未消費

**解決方案**：
- 增加 `MaxUartQueueSize`
- 優化應用層處理速度
- 在不需要時暫停背景讀取

---

## 參考文件

- **USB_HID自動偵測與讀寫流程.md**：HID 裝置管理和自動偵測機制
- **HID_REPORT_PARSER_實作說明.md**：HID 報告解析器詳細設計（如果存在）
- **CLAUDE.md**：專案開發規範和架構說明

---

**文件版本**：1.0
**最後更新**：2026-02-04
**作者**：開發團隊
