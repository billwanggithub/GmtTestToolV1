# GEMINI.md

本文件為 Gemini 在處理 **GmtTestTool** 專案時提供背景資訊與開發指引。

## 專案概覽 (Project Overview)

**GmtTestTool** 是一個 WPF 應用程式，專為微控制器暫存器的視覺化、編輯與互動而設計。它作為一個通用的暫存器工具，透過 JSON 檔案載入定義（支援多種晶片/裝置），並透過 USB (HID/CDC) 或 Serial Port 與硬體進行通訊。

## 建置與執行 (Build and Run)

```bash
# 還原套件
dotnet restore

# 建置專案
dotnet build

# 執行應用程式
dotnet run
```

## 專案依賴 (Dependencies)

-   **目標框架**: .NET 9.0 Windows
-   **核心函式庫**:
    -   `CommunityToolkit.Mvvm` (8.4.0): MVVM 架構 (使用 Source Generators)。
    -   `Microsoft.Extensions.DependencyInjection` (10.0.1): 依賴注入容器。
    -   `Newtonsoft.Json` (13.0.4): JSON 解析與序列化。
    -   `Serilog` (4.3.0): 結構化日誌 (File + Debug sinks)。
    -   `System.IO.Ports` (9.0.0): 串列通訊。
    -   `HidSharp` (2.1.0): USB HID 通訊。
    -   `Microsoft.CodeAnalysis.CSharp.Scripting`: 動態表達式評估 (具備備援邏輯)。

## 架構與設計模式 (Architecture & Design Patterns)

### 1. MVVM 與依賴注入 (DI)

-   **DI 設定**: `App.xaml.cs` 初始化 `ServiceCollection`。`ServiceCollectionExtensions.AddApplicationServices()` 負責註冊所有服務與 ViewModels。
-   **資料綁定**: `MainWindow` 透過建構函式注入接收 `MainViewModel`。
-   **視窗建立**: 子視窗 (如 `ConsoleWindow`, `ChipsEditorWindow`) 透過 `IServiceProvider` 解析 (Transient 模式)，以確保狀態乾淨並維持正確的 DI 關係。**切勿在子視窗設定 `Owner` 屬性** 以避免 Z-order 問題；應使用明確的清除機制。
-   **Source Generators**: 大量使用 `[ObservableProperty]` 與 `[RelayCommand]` 以減少重複樣板程式碼。

### 2. 資料流與 JSON 結構

-   **來源**: `MXXXX.json` (或類似檔案) 定義了裝置、晶片、周邊 (Peripherals)、暫存器 (Registers) 與欄位 (Fields)。
-   **解析器**: `JsonParser` 將定義讀入 `ChipInfo` 與 `PeripheralModel`。
-   **視覺化**: `RegisterViewViewModel` 將模型映射至 `RegisterItemViewModel` (TreeView 節點)。
-   **編輯**: `ChipsEditorViewModel` 允許透過 GUI 編輯 JSON 結構。

### 3. 資源管理 (關鍵)

-   **UI 資產 (圖片/圖示)**:
    -   **位置**: `Assets/` 目錄。
    -   **建置動作 (Build Action)**: `Resource` (允許 WPF XAML 透過 `/Assets/...` 路徑存取)。
    -   **用途**: 應用程式圖示 (`GMT_LOGO.ico`)、公司 Logo (`gmt_horizonaltal_logo.png`)。
-   **晶片定義 (JSON)**:
    -   **位置**: `chips/` 目錄。
    -   **建置動作 (Build Action)**: `EmbeddedResource` (嵌入至 EXE 中)。
    -   **載入邏輯**: `EmbeddedResourceHelper` 會 *優先* 檢查檔案系統 (EXE 旁的 `chips/` 資料夾)，若無則回退使用嵌入式資源。這允許使用者在不重新編譯的情況下覆蓋定義。

### 4. 硬體通訊層

1.  **應用層**: `RegisterItemViewModel` 呼叫 `ReadRegister/WriteRegister`。
2.  **介面層**: `IHardwareInterface` 定義合約。
3.  **協定層**:
    -   `UartProtocolService`: 格式化指令 (例如 `ADDR:VALUE`)。
    -   `I2cProtocolService`: 處理 I2C 專屬指令。
4.  **傳輸層** (`ITransportLayer`):
    -   `UsbHidTransport`: 使用 `HidSharp`。**事件驅動 (Async/Await)**，配合 `SemaphoreSlim` 與 `HidReportParser`。**絕無 CPU 輪詢 (No Polling)**。
    -   `UsbCdcTransport`: 使用 `SerialPort` (虛擬 COM Port)。

## 核心功能與 ViewModels

### 主介面
-   **`MainViewModel`**: 統籌應用程式，管理晶片選擇，並處理視窗導航。
-   **`RegisterViewViewModel`**: 管理主要暫存器樹狀圖、搜尋/過濾功能，以及硬體互動邏輯。
-   **`RegisterItemViewModel`**: 代表樹狀圖中的節點 (Peripheral/Register/Field)。處理位元操作與同步邏輯。

### 工具與編輯器
-   **`ChipsEditorViewModel`**: 完整的 JSON 編輯器，用於建立/修改晶片定義。
-   **`RegisterTestViewModel`**: 用於批次測試暫存器的「測試工作台」。
-   **`FirmwareUpdateViewModel`**: 透過 Bootloader 協定處理 MCU 韌體更新 (1024-byte 分塊, XOR 編碼)。
-   **`I2cTestViewModel`**: 低階 I2C 指令測試。

### 工具程式
-   **`ConsoleViewModel`**: 透過 `Serilog` 整合顯示應用程式日誌。

## 檔案結構重點

-   **`Assets/`**: UI 圖片與圖示 (`Resource`)。
-   **`chips/`**: 暫存器定義 JSON (`EmbeddedResource`)。
-   **`configuration/`**: 設定檔 (`usbconfig.json`, `i2cconfig.json`, `system.json`)。
-   **`Services/`**: 核心邏輯 (硬體, 日誌, 電源)。
-   **`ViewModels/`**: 所有 UI 邏輯。
-   **`Views/`**: XAML 檔案。
-   **`Helpers/`**: `RegisterLookupHelper`, `CrcHelper`, `EmbeddedResourceHelper`.

## 開發慣例

-   **Async/Await**: 所有 I/O 綁定操作 (硬體、檔案) 務必使用非同步。
-   **命名規則**: 公開屬性使用 PascalCase，私有欄位使用 camelCase 並加底線 `_` 前綴。
-   **錯誤處理**: 透過 `ILogger` (Serilog) 記錄錯誤。透過 `StatusMessage` 屬性顯示使用者友善訊息。
-   **單一檔案發布**: 應用程式支援單一檔案發布。`JsonParser` 會偵測此模式，若 Roslyn scripting 失敗則自動回退至手動表達式評估。

## 關鍵工作流程

### 1. 暫存器數值更新 (UI <-> 硬體)
-   **寫入**: 使用者勾選核取方塊 -> `Field.Value` 變更 -> `Register.UpdateValueFromField` -> `WriteRegisterCommand` -> 協定服務 -> 傳輸層 -> 硬體。
-   **讀取**: 使用者點擊讀取 -> 發送指令 -> 解析回應 -> `Register.Value` 更新 -> `UpdateFieldsFromValue` -> UI 更新。

### 2. USB 自動連線
-   `UsbDeviceManager` 執行背景監控 (500ms 間隔)。
-   偵測 `usbconfig.json` 中定義的 VID/PID。
-   若 `EnableAutoConnect` 為真，則自動連線。

### 3. I2C 設定同步
-   `I2cConfigService` 作為單一真理來源 (Source of Truth)。
-   當 `RegisterView` 或 `I2cTestView` 變更設定 -> 更新 Service -> Service 觸發 `ConfigChanged` -> 其他視圖更新。