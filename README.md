# 微控制器暫存器視覺化與編輯工具

這是一個基於 WPF 的多晶片暫存器視覺化和編輯工具，支援透過 JSON 格式定義暫存器結構，可用於多種 MCU 系列（如 M8322, M8421, AT24C02 等）。

## 功能特色

### ✅ 已實現功能

1. **JSON 檔案解析**
   - 支援完整的裝置與晶片階層定義
   - 支援多晶片定義（例如：M8322AB, M8322CA, M8421AB, M8421CA）
   - 自動載入預設 JSON 檔案
   - 支援周邊模組、暫存器、以及位元欄位的階層解析

2. **樹狀結構顯示**
   - 三層樹狀結構：Peripheral → Register → Field
   - Peripheral 層顯示模組名稱、地址和描述
   - Register 層顯示暫存器名稱、位址和當前值
   - Field 層顯示位元欄位和 CheckBox 控制

3. **暫存器編輯功能**
   - 直接編輯暫存器的十六進位值
   - CheckBox 切換單一位元欄位
   - 自動同步暫存器值與位元欄位
   - 支援不同進位格式顯示（Hex, Decimal, Binary, Octal）

4. **分層硬體通訊架構**
   - **應用層**：統一的 IHardwareInterface 介面（ReadRegister/WriteRegister）
   - **協定層**：UART 協定服務、I2C 協定服務
   - **傳輸層**：USB/HID 傳輸（事件驅動）、USB/CDC 傳輸（虛擬串列埠）
   - **底層實作**：HidDeviceInstance、SerialPort
   - **支援組合**：
     - UART over USB/HID（透過 USB HID 的 UART 協定）
     - I2C over USB/HID（透過 USB HID 的 I2C 協定）
     - UART over USB/CDC（透過虛擬串列埠的 UART 協定）
   - **USB 自動連接與監控**：
     - 應用程式啟動時自動掃描並連接配置的 USB 裝置
     - 全域插拔監控（500ms 輪詢）與熱插拔支援
     - 裝置拔除後重新插入時自動重新連接
     - 零 CPU 佔用的事件驅動 HID 讀取架構

5. **搜尋與過濾**
   - 即時搜尋暫存器和欄位
   - 自動展開搜尋結果

6. **日誌與主控台**
   - 整合 Serilog 結構化日誌
   - 即時主控台視窗顯示操作狀態與硬體通訊

## 專案結構

```
GmtTestTool/
├── Models/                      # 資料模型
│   ├── RegisterModel.cs         # Peripheral、Register、Field 模型
│   ├── JsonParser.cs            # JSON 檔案解析器
│   ├── JsonModels.cs            # JSON 資料傳輸物件 (DTO)
│   └── ChipInfo.cs              # 晶片中繼資料
├── ViewModels/                  # 視圖模型（MVVM）
│   ├── MainViewModel.cs         # 主視窗 ViewModel
│   ├── RegisterViewViewModel.cs # 暫存器檢視邏輯 (Singleton)
│   ├── RegisterItemViewModel.cs # TreeView 項目 ViewModel
│   ├── I2cTestViewModel.cs      # I2C 測試工具邏輯
│   └── ConsoleViewModel.cs      # 主控台視窗邏輯
├── Services/                    # 服務層
│   ├── IHardwareInterface.cs    # 硬體通訊介面（應用層）
│   ├── I2cConfigService.cs      # I2C 參數同步服務
│   ├── UartProtocolService.cs   # UART 協定服務（協定層）
│   ├── I2cProtocolService.cs    # I2C 協定服務（協定層）
│   ├── ITransportLayer.cs       # 傳輸層介面
│   ├── UsbHidTransport.cs       # USB/HID 傳輸層實作
│   ├── UsbCdcTransport.cs       # USB/CDC 傳輸層實作
│   ├── UsbDeviceManager.cs      # USB 裝置管理器（全域監控）
│   ├── HidDeviceInstance.cs     # HID 裝置實例（底層操作，事件驅動）
│   └── HidReportParser.cs       # HID 報告解析器
├── Converters/                  # 值轉換器
├── MainWindow.xaml/cs           # 主視窗
├── App.xaml/cs                  # 應用程式入口
├── MXXXX.json                   # 預設晶片定義檔案
├── M8322CA.json                 # M8322 系列定義
└── M8421BA.json                 # M8421 系列定義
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

#### 載入晶片定義
- 應用程式啟動時會從 JSON 檔案載入晶片列表
- 在工具列的下拉選單選擇目標晶片（如 M8322CA）
- 系統會自動解析並生成暫存器樹狀結構

#### 瀏覽暫存器
- 展開 Peripheral 節點查看該模組的所有暫存器
- 展開 Register 節點查看該暫存器的所有位元欄位
- 每個節點顯示名稱、地址和描述

#### 編輯與通訊
- **編輯**：直接修改十六進位值或勾選位元欄位
- **讀取/寫入**：點擊「讀取」或「寫入」按鈕與硬體同步
- **連線**：USB 裝置插入後會自動連線，或手動點擊連線按鈕

#### I2C 配置同步
- 在暫存器檢視中修改 I2C 參數（如 Device Address），會自動同步至 I2C 測試視窗
- 支援不同晶片 JSON 定義中自定義的 I2C 參數

### 3. 硬體通訊協定

本專案採用**分層架構**，將協定層與傳輸層分離：

#### 協定層
- **UART (UartProtocolService)**: `R:ADDR\n` / `W:ADDR:VALUE\n`
- **I2C (I2cProtocolService)**: `I2C_READ:DEVICE_ADDR:REG_ADDR\n` / `I2C_WRITE:DEVICE_ADDR:REG_ADDR:VALUE\n`

#### 傳輸層
- **USB/HID**: 事件驅動讀取，支援 0xA1 (CMD), 0xB0 (I2C), 0xA3 (UART) 等報告類型
- **USB/CDC**: 標準虛擬串列埠通訊

## 技術架構

- **框架**: .NET 9.0 Windows + WPF
- **架構模式**: MVVM (CommunityToolkit.Mvvm)
- **相依性注入**: Microsoft.Extensions.DependencyInjection
- **日誌**: Serilog (Debug + File sinks)
- **通訊**: HidSharp (USB/HID) + System.IO.Ports (USB/CDC)

## 設計說明

### 位元操作

當使用者修改 Field 的 CheckBox：
1. Field.Value 改變
2. 觸發 PropertyChanged 事件
3. RegisterItemViewModel 呼叫 Register.UpdateValueFromField()
4. Register.Value 重新計算（位元遮罩運算）
5. UI 自動更新顯示

## 未來擴展方向

- [ ] 支援匯入/匯出自定義暫存器配置
- [ ] 實作暫存器值的歷史趨勢圖
- [ ] 增加更多硬體介面支援（如 SPI, CAN）
- [ ] 支援暫存器樹狀結構的動態編輯與存檔
- [ ] 整合深色主題切換功能

## 系統需求

- Windows 10/11
- .NET 9.0 Runtime

## 作者

使用 Gemini CLI 協助開發
日期：2025-12-31
