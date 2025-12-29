# HID Report Parser 實作說明

## 概述

本專案已實作 HID 報告解析器（HidReportParser），參考 HidTestApp 的實作。所有從 USB HID 裝置接收的資料都會自動解析並分類到不同的 ConcurrentQueue 中，供 I2C/UART/HID 協議層使用。

## 架構變更

### 舊架構
```
ProtocolService → Transport.ReceiveDataAsync()
                → HidDevice.ReadReportAsync()
                → 返回原始 HID report
                → 協議層手動解析
```

### 新架構
```
USB 裝置連接 → 自動啟動背景讀取
            ↓
HidDeviceInstance.BackgroundReadLoop
            ↓
接收原始 HID report → ReportParser.ParseHidReport()
            ↓
根據命令類型分類到不同 Queue：
  - 0xA0 (FG Data)    → FgQueue
  - 0xA1 (Command)    → CommandQueue
  - 0xA2 (Flash Data) → FlashQueue
  - 0xA3 (UART Data)  → UartDataQueue
  - 0xB0 (I2C Data)   → I2cDataQueue
  - 0xAA (Measurement)→ MeasurementChannels
            ↓
協議層從對應 Queue 讀取資料（輪詢）
```

## 實作檔案

### 1. Services/HidReportParser.cs
HID 報告解析器類別，負責解析所有 HID 報告並分類。

**主要功能**：
- `ParseHidReport(byte[] buffer)` - 解析 HID 報告
- 6 個 ConcurrentQueue 儲存不同類型的資料
- 3 個事件通知資料接收（CommandDataReceived, I2cDataReceived, UartDataReceived）
- `ClearAllQueues()` - 清除所有佇列

**HID 報告格式**（HidSharp 包含 Report ID）：
```
buffer[0]: Report ID (0x00) - HidSharp 自動添加
buffer[1]: 命令/資料格式
           - 0xA0: FG data (Foreground data)
           - 0xA1: Command (命令回應 - ASCII 字串)
           - 0xA2: Flash data
           - 0xA3: UART data
           - 0xB0: I2C data
           - 0xAA: Measurement data
buffer[2]: 資料位元組計數
buffer[3]: 資料類型/檢查碼
buffer[4...]: 實際資料
```

### 2. Services/HidDeviceInstance.cs
**新增功能**：
- `ReportParser` 屬性 - 內建的 HidReportParser 實例
- 背景讀取循環自動呼叫 `ReportParser.ParseHidReport()`

**修改**：
```csharp
// 在 BackgroundReadLoopAsync() 中
if (bytesRead > 0)
{
    // 自動解析 HID 報告
    ReportParser.ParseHidReport(dataIn);

    // 觸發事件（用於自訂處理）
    HidInputReceived?.Invoke(this, new HidInputReceivedEventArgs(dataIn, bytesRead));
}
```

### 3. Services/UsbHidTransport.cs
**修改**：
- `ReceiveDataAsync()` - 從 `I2cDataQueue` 輪詢讀取
- `ReceiveResponseAsync()` - 從 `CommandQueue` 輪詢讀取

**實作細節**：
```csharp
// 輪詢讀取，超時時間 5 秒
const int pollIntervalMs = 10;
const int timeoutMs = 5000;

while (elapsedMs < timeoutMs)
{
    if (device.ReportParser.I2cDataQueue.TryDequeue(out byte[]? data))
    {
        return data;
    }
    await Task.Delay(pollIntervalMs, cancellationToken);
    elapsedMs += pollIntervalMs;
}
```

### 4. Services/UsbDeviceManager.cs
**修改**：
- 裝置連接後自動啟動背景讀取
- 斷開連接前停止背景讀取

```csharp
OnDeviceConnected = async () =>
{
    // 啟動背景 HID 報告讀取
    _currentDevice?.StartBackgroundReading();
    _logger.Information("背景 HID 報告讀取已啟動");
};
```

## 資料流程

### I2C 讀取流程
```
1. I2cProtocolService.ReadRegisterAsync(address)
   ↓
2. 發送命令: "I2C:get?:A0:00:1:100"
   ↓
3. 韌體處理並返回 HID report：
   - 0xB0 (I2C data) + 資料位元組
   - 0xA1 (Command) + "ACK" 狀態
   ↓
4. BackgroundReadLoop 接收 HID report
   ↓
5. ReportParser.ParseHidReport() 解析：
   - I2C 資料 → I2cDataQueue
   - ACK 狀態 → CommandQueue
   ↓
6. I2cProtocolService.ReadI2cDataAsync()
   - 從 I2cDataQueue 讀取資料
   - 從 CommandQueue 讀取狀態
   ↓
7. 返回解析後的數值
```

### UART 讀取流程
```
1. UartProtocolService.ReadRegisterAsync(address)
   ↓
2. 發送命令: "R:0x1000"
   ↓
3. 韌體返回 HID report：
   - 0xA1 (Command) + "0x1000:0xABCD"
   ↓
4. BackgroundReadLoop 接收並解析
   ↓
5. 資料進入 CommandQueue
   ↓
6. UartProtocolService.ReceiveResponseAsync()
   從 CommandQueue 讀取
   ↓
7. 解析字串並返回數值
```

## 優勢

### 1. 自動分類
所有資料自動根據命令類型分類到對應的 Queue，協議層無需手動解析 HID 報告格式。

### 2. 非阻塞式讀取
背景讀取循環持續運行，不會阻塞主執行緒或其他操作。

### 3. 緩衝機制
使用 ConcurrentQueue 作為緩衝區，避免資料遺失：
- CommandQueue: 最多 100 項
- UartDataQueue: 最多 1000 項
- I2cDataQueue: 最多 100 項

### 4. 多協議支援
同一套架構支援多種協議：
- I2C over HID (0xB0)
- UART over HID (0xA3)
- 命令/回應 (0xA1)
- 測量資料 (0xAA)

### 5. 解決批次讀取問題
配合 I2cProtocolService 的批次讀取限制（MaxBytesPerRead = 32），避免超過 USB HID 64 bytes 限制：
- 大量讀取自動分批
- 每批結果通過 I2cDataQueue 傳遞
- 協議層自動組合所有批次資料

## 除錯功能

### Parser 除錯事件
```csharp
// 訂閱除錯事件
device.ReportParser.DebugBufferReceived += (sender, message) =>
{
    Console.WriteLine($"[Parser Debug] {message}");
};
```

### 資料接收事件
```csharp
// I2C 資料接收通知
device.ReportParser.I2cDataReceived += (sender, data) =>
{
    Console.WriteLine($"I2C data received: {BitConverter.ToString(data)}");
};

// 命令回應接收通知
device.ReportParser.CommandDataReceived += (sender, command) =>
{
    Console.WriteLine($"Command received: {command}");
};
```

## 測試建議

### 1. 驗證背景讀取啟動
```csharp
// 檢查日誌，應該看到：
// "USB 裝置已連接並認證：VID=0x0483, PID=0x5750"
// "背景 HID 報告讀取已啟動"
```

### 2. 驗證資料分類
```csharp
// 訂閱 parser 事件，確認資料正確分類到對應 Queue
device.ReportParser.I2cDataReceived += (s, data) =>
    Console.WriteLine($"I2C: {data.Length} bytes");
```

### 3. 測試批次讀取
```csharp
// 讀取大量暫存器（超過 32 個）
// 應該自動分批，不會出現「USB 回應長度無效」錯誤
await i2cService.ReadMultipleRegistersAsync(0x00, 100);
```

### 4. 驗證 Queue 計數
```csharp
// 發送命令後檢查 Queue 計數
Console.WriteLine($"CommandQueue count: {device.ReportParser.CommandQueue.Count}");
Console.WriteLine($"I2cDataQueue count: {device.ReportParser.I2cDataQueue.Count}");
```

## 注意事項

1. **背景讀取必須啟動**：只有啟動背景讀取後，parser 才會自動工作
2. **輪詢超時**：ReceiveDataAsync/ReceiveResponseAsync 預設超時 5 秒
3. **Queue 大小限制**：超過限制時自動移除舊資料
4. **執行緒安全**：所有 Queue 都是 ConcurrentQueue，執行緒安全
5. **應用程式關閉時**：UsbDeviceManager 會自動停止背景讀取

## 相關文件

- `HidTestApp/HID_INPUT_EVENT_USAGE.md` - HID 輸入事件使用指南（參考實作）
- `Services/HidReportParser.cs` - Parser 實作原始碼
- `Services/HidDeviceInstance.cs` - HID 裝置實例（含背景讀取）
- `Services/UsbHidTransport.cs` - USB HID 傳輸層（使用 parser queue）
