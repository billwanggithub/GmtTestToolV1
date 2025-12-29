# STM32 暫存器視覺化與編輯工具

這是一個基於 WPF 的 STM32F411 微控制器暫存器視覺化和編輯工具，可以載入 SVD (System View Description) 檔案並顯示完整的暫存器結構。

## 功能特色

### ✅ 已實現功能

1. **SVD 檔案解析**
   - 完整支援 CMSIS-SVD 1.1 格式
   - 自動載入 STM32F411.svd 檔案
   - 支援 31 個周邊模組、459 個暫存器、2,849 個位元欄位

2. **樹狀結構顯示**
   - 三層樹狀結構：Peripheral → Register → Field
   - Peripheral 層顯示模組名稱、基址和描述
   - Register 層顯示暫存器名稱、位址和當前值
   - Field 層顯示位元欄位和 CheckBox 控制

3. **暫存器編輯功能**
   - 直接編輯暫存器的十六進位值
   - CheckBox 切換單一位元欄位
   - 自動同步暫存器值與位元欄位
   - 唯讀暫存器不可編輯

4. **分層硬體通訊架構**
   - **應用層**：統一的 IHardwareInterface 介面（ReadRegister/WriteRegister）
   - **協定層**：UART 協定服務、I2C 協定服務
   - **傳輸層**：USB/HID 傳輸、USB/CDC 傳輸（虛擬串列埠）
   - **底層實作**：HidDeviceInstance、SerialPort
   - **支援組合**：
     - UART over USB/HID（透過 USB HID 的 UART 協定）
     - I2C over USB/HID（透過 USB HID 的 I2C 協定）
     - UART over USB/CDC（透過虛擬串列埠的 UART 協定）
   - **USB 自動連接功能**：
     - 應用程式啟動時自動掃描並連接配置的 USB 裝置
     - 全域插拔監控（500ms 輪詢）
     - 裝置拔除後重新插入時自動重新連接
     - 可透過 `usbconfig.json` 配置 VID/PID 和啟用/停用自動連接

5. **搜尋與過濾**
   - 即時搜尋暫存器和欄位
   - 自動展開搜尋結果

6. **使用者介面**
   - 工具列提供常用操作
   - 狀態列顯示操作狀態和連線狀態
   - 右側資訊面板（預留擴展）

## 專案結構

```
GmtTestTool/
├── Models/                      # 資料模型
│   ├── RegisterModel.cs         # Peripheral、Register、Field 模型
│   └── SvdParser.cs             # SVD 檔案解析器
├── ViewModels/                  # 視圖模型（MVVM）
│   ├── MainViewModel.cs         # 主視窗 ViewModel
│   ├── RegisterItemViewModel.cs # TreeView 項目 ViewModel
│   └── RelayCommand.cs          # 命令實作
├── Services/                    # 服務層
│   ├── IHardwareInterface.cs    # 硬體通訊介面（應用層）
│   ├── MockHardwareService.cs   # 模擬硬體服務
│   ├── UsbHidService.cs         # USB HID 服務（向後兼容包裝）
│   ├── SerialPortService.cs     # 串列埠服務（舊版）
│   ├── UartProtocolService.cs   # UART 協定服務（協定層）
│   ├── I2cProtocolService.cs    # I2C 協定服務（協定層）
│   ├── ITransportLayer.cs       # 傳輸層介面
│   ├── UsbHidTransport.cs       # USB/HID 傳輸層實作
│   ├── UsbCdcTransport.cs       # USB/CDC 傳輸層實作
│   ├── UsbDeviceManager.cs      # USB 裝置管理器
│   └── HidDeviceInstance.cs     # HID 裝置實例（底層操作）
├── Converters/                  # 值轉換器
│   └── HexConverter.cs          # 十六進位轉換器
├── MainWindow.xaml/cs           # 主視窗
├── App.xaml/cs                  # 應用程式入口
├── STM32F411.svd                # SVD 檔案（完整）
└── register.svd                 # SVD 檔案（片段，參考用）
```

## 使用方法

### 1. 編譯與運行

```bash
# 還原套件
dotnet restore

# 編譯專案
dotnet build

# 運行應用程式
dotnet run
```

### 2. 基本操作

#### 載入 SVD 檔案
- 應用程式啟動時會自動載入 `STM32F411.svd`
- 也可以點擊「載入 SVD」按鈕重新載入

#### 瀏覽暫存器
- 展開 Peripheral 節點查看該模組的所有暫存器
- 展開 Register 節點查看該暫存器的所有位元欄位
- 每個節點顯示名稱、位址/位移和描述

#### 編輯暫存器值
- **Register 層**：直接在 TextBox 中編輯十六進位值（例如：0x00001234）
- **Field 層**：使用 CheckBox 切換單一位元的開關

#### 硬體通訊
1. 點擊「未連線」按鈕切換為「已連線」
2. 點擊「讀取全部」從硬體讀取所有暫存器值
3. 點擊「寫入全部」將當前值寫入硬體
4. 點擊「重新整理」重新讀取所有值

#### 搜尋暫存器
- 在搜尋框輸入關鍵字
- 系統會自動過濾並展開包含關鍵字的項目
- 支援搜尋名稱和描述

### 3. 硬體通訊協定

本專案採用**分層架構**，將協定層與傳輸層分離：

```
應用層（IHardwareInterface）
    ↓
協定層（UART、I2C）
    ↓
傳輸層（USB/HID、USB/CDC）
    ↓
底層實作（HidDeviceInstance、SerialPort）
```

#### 協定層

##### UART 協定（UartProtocolService）

使用簡單的文字協定與硬體通訊：

**讀取暫存器**
```
發送: R:ADDR\n        (ADDR = 位址的十六進位表示)
回應: ADDR:VALUE      (透過 USB/HID)
或
回應: V:VALUE         (透過 USB/CDC)
錯誤: ERROR:message
```

**寫入暫存器**
```
發送: W:ADDR:VALUE\n  (ADDR、VALUE = 十六進位)
無回應（僅寫入）
```

##### I2C 協定（I2cProtocolService）

**讀取暫存器**
```
發送: I2C_READ:DEVICE_ADDR:REG_ADDR\n
回應: VALUE           (十六進位格式)
錯誤: ERROR:message
```

**寫入暫存器**
```
發送: I2C_WRITE:DEVICE_ADDR:REG_ADDR:VALUE\n
回應: OK
```

**配置說明**
- `DeviceAddress`: I2C 裝置地址（7位元或10位元，預設 0x50）
- `AddressSize`: 位址寬度（位元數，預設 8）
- `ValueSize`: 數值寬度（位元數，預設 8）

#### 傳輸層

##### USB/HID 傳輸（UsbHidTransport）

**報告格式**: `[Report ID][Header][Length][Reserved][Data...]`

**特色**：
- 使用 HidSharp 函式庫進行低階 HID 操作
- 支援裝置認證（可選）
- 自動處理 HID 報告封包格式

##### USB/CDC 傳輸（UsbCdcTransport）

**特色**：
- 使用虛擬 COM 埠（SerialPort）進行通訊
- 支援標準串列埠參數：PortName、BaudRate、ReadTimeout、WriteTimeout
- 預設設定：115200 baud, 8N1

#### USB 自動連接功能

**全域監控架構**：
- 啟動時從 `usbconfig.json` 載入 VID/PID 配置
- 自動掃描並連接配置的 USB 裝置
- 支援裝置認證（可選）
- 全域監控持續偵測插拔事件（500ms 輪詢）
- 裝置重新插入時自動重新連接

**usbconfig.json 配置範例**
```json
{
  "vid": 1155,
  "pid": 22352,
  "enableAutoConnect": true,
  "authCommand": "AUTH\n",
  "authResponse": "OK"
}
```

#### 支援的組合

| 協定 | 傳輸 | 使用案例 |
|------|------|---------|
| UART | USB/HID | 透過 USB HID 的 UART 協定（當前預設） |
| I2C  | USB/HID | 透過 USB HID 的 I2C 協定 |
| UART | USB/CDC | 透過虛擬串列埠的 UART 協定 |

### 4. 擴展串列埠通訊

若要使用真實的硬體通訊，請修改 `MainViewModel.cs`:

```csharp
// 將 MockHardwareService 改為 SerialPortService
_hardwareService = new SerialPortService
{
    PortName = "COM3",  // 修改為實際的串列埠
    BaudRate = 115200
};
```

## 技術架構

### 核心框架

- **框架**: .NET 9.0 + WPF
- **架構模式**: MVVM (Model-View-ViewModel)
- **MVVM 工具**: CommunityToolkit.Mvvm 8.4.0
  - Source Generator 自動生成屬性和命令
  - `[ObservableProperty]` 特性簡化屬性宣告
  - `[RelayCommand]` 特性自動生成命令
- **相依性注入**: Microsoft.Extensions.DependencyInjection 10.0.1
- **資料繫結**: ObservableObject + ObservableCollection
- **JSON 解析**: Newtonsoft.Json 13.0.4
- **串列埠**: System.IO.Ports 9.0.0
- **USB HID**: HidSharp 2.1.0
- **日誌框架**: Serilog 4.3.0
- **UI 框架**: 標準 WPF 控件

### 分層硬體通訊架構

本專案實作了清晰的分層架構，將協定與傳輸分離：

```
┌─────────────────────────────────────────┐
│   應用層 (Application Layer)            │
│   IHardwareInterface                    │
│   - ReadRegister(address)               │
│   - WriteRegister(address, value)       │
└─────────────────┬───────────────────────┘
                  ↓
┌─────────────────────────────────────────┐
│   協定層 (Protocol Layer)               │
│   ┌─────────────────┐ ┌───────────────┐│
│   │UartProtocolSvc  │ │I2cProtocolSvc ││
│   │R:ADDR\n         │ │I2C_READ:...   ││
│   │W:ADDR:VALUE\n   │ │I2C_WRITE:...  ││
│   └─────────────────┘ └───────────────┘│
└─────────────────┬───────────────────────┘
                  ↓
┌─────────────────────────────────────────┐
│   傳輸層 (Transport Layer)              │
│   ITransportLayer                       │
│   ┌─────────────────┐ ┌───────────────┐│
│   │UsbHidTransport  │ │UsbCdcTransport││
│   │HID 報告格式     │ │虛擬 COM 埠    ││
│   └─────────────────┘ └───────────────┘│
└─────────────────┬───────────────────────┘
                  ↓
┌─────────────────────────────────────────┐
│   底層實作 (Low-level Implementation)   │
│   ┌─────────────────┐ ┌───────────────┐│
│   │HidDeviceInstance│ │SerialPort     ││
│   │UsbDeviceManager │ │               ││
│   └─────────────────┘ └───────────────┘│
└─────────────────────────────────────────┘
```

**設計優勢**：
- **關注點分離**：協定邏輯與傳輸機制完全解耦
- **彈性組合**：可自由組合不同協定與傳輸層（UART over USB/HID、I2C over USB/HID、UART over USB/CDC）
- **易於擴展**：新增協定或傳輸層只需實作對應介面
- **向後兼容**：UsbHidService 作為包裝層保持現有程式碼相容性
- **測試友善**：每層可獨立測試和模擬

## 設計說明

### 資料模型層次

```
PeripheralModel (周邊模組)
└── RegisterModel[] (暫存器陣列)
    └── FieldModel[] (位元欄位陣列)
```

### 資料流

```
SVD 檔案 → SvdParser → PeripheralModel
                        ↓
                   RegisterItemViewModel
                        ↓
                    TreeView (UI)
```

### 位元操作

當使用者修改 Field 的 CheckBox：
1. Field.Value 改變
2. 觸發 PropertyChanged 事件
3. RegisterItemViewModel 呼叫 Register.UpdateValueFromField()
4. Register.Value 重新計算（位元遮罩運算）
5. UI 自動更新顯示

## 已知限制

1. **效能優化**
   - 大量暫存器載入時可能需要時間
   - 未實作虛擬化或延遲載入

2. **硬體通訊**
   - 目前使用模擬服務
   - 串列埠協定需要實際硬體配合

3. **UI 功能**
   - 右側資訊面板尚未實作詳細內容
   - 未實作 Undo/Redo 功能
   - 未實作配置匯入/匯出

## 未來擴展方向

- [ ] 支援更多 MCU 的 SVD 檔案
- [ ] 實作 ST-Link 或 J-Link 通訊協定
- [ ] 加入暫存器值的歷史記錄
- [ ] 支援匯出/匯入配置（JSON 格式）
- [ ] 加入暫存器值的比較功能
- [ ] 支援深色主題
- [ ] 優化大量資料載入效能
- [ ] 加入更詳細的欄位說明和列舉值

## 系統需求

- Windows 10/11
- .NET 9.0 Runtime
- 約 50MB 磁碟空間

## 授權

此專案為教育和開發目的使用。STM32F411.svd 檔案版權歸 STMicroelectronics 所有。

## 作者

使用 Claude Code 協助開發
日期：2025-12-23
