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

4. **硬體通訊介面**
   - 模擬硬體服務（用於測試）
   - 串列埠通訊服務（UART 協定）
   - USB HID 通訊服務（支援自動連接和熱插拔）
   - **USB 自動連接功能**：
     - 應用程式啟動時自動掃描並連接配置的 USB 裝置
     - 全域插拔監控（500ms 輪詢）
     - 裝置拔除後重新插入時自動重新連接
     - 可透過 `system.json` 配置 VID/PID 和啟用/停用自動連接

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
│   ├── IHardwareInterface.cs    # 硬體通訊介面
│   ├── MockHardwareService.cs   # 模擬硬體服務
│   └── SerialPortService.cs     # 串列埠服務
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

#### 串列埠協定（SerialPortService）

使用簡單的文字協定與硬體通訊：

**讀取暫存器**
```
發送: R:40012300\n
回應: V:00000010\n
```

**寫入暫存器**
```
發送: W:40012300:00000020\n
回應: OK\n
```

#### USB HID 協定（UsbHidService）

**報告格式**: `[Report ID][Header][Length][Data...]`

**讀取暫存器**
```
發送命令: R:XX\n      (XX = 位址的十六進位表示)
回應格式: ADDR:VALUE  (十六進位格式)
錯誤回應: ERROR:message
```

**寫入暫存器**
```
發送命令: W:XX:YY\n   (XX = 位址, YY = 值)
無回應（僅寫入）
```

**自動連接功能**
- 啟動時從 `system.json` 載入 VID/PID 配置
- 自動掃描並連接配置的 USB 裝置
- 支援裝置認證（可選）
- 全域監控持續偵測插拔事件
- 裝置重新插入時自動重新連接

**system.json 配置範例**
```json
{
  "vid": 1155,
  "pid": 22352,
  "enableAutoConnect": true,
  "authCommand": "AUTH\n",
  "authResponse": "OK"
}
```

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

- **框架**: .NET 9.0 + WPF
- **架構模式**: MVVM (Model-View-ViewModel)
- **MVVM 工具**: CommunityToolkit.Mvvm 8.3.2
  - Source Generator 自動生成屬性和命令
  - `[ObservableProperty]` 特性簡化屬性宣告
  - `[RelayCommand]` 特性自動生成命令
- **資料繫結**: ObservableObject + ObservableCollection
- **XML 解析**: System.Xml.Linq (LINQ to XML)
- **串列埠**: System.IO.Ports
- **UI 框架**: 標準 WPF 控件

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
