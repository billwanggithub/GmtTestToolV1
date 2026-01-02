# GEMINI.md

本文件為 Gemini 在處理 **GmtTestTool** 專案時提供背景資訊與開發指引。

## Gemini Added Memories
- In the GmtTestTool project, the logic for identifying backdoor peripherals in `RegisterViewViewModel.cs` uses `item.Peripheral.Tag` (checking for "backdoor") instead of `item.DisplayName`.
- Configuration files (i2cconfig.json, uartconfig.json, usbconfig.json, system.json) are now located in the 'configuration' folder.
- Added <PreserveCompilationContext>true</PreserveCompilationContext> to GmtTestTool.csproj and lazy-loaded ScriptOptions in JsonParser.cs to fix runtime errors in published builds.
- Converted ScriptOptions to instance member in JsonParser.cs to enable logging of initialization errors and handling of empty Assembly.Location.
- Implemented manual Regex-based fallback for Enumerable.Range expressions in JsonParser to support Single-File publish where Roslyn fails.
- **Smart Startup Flow**: Implemented a strict sequential startup: USB Auto-detection -> Firmware Check -> Chip JSON Load. `MainViewModel` orchestrates this via `PerformStartupFlowAsync`.

## Project Overview

**GmtTestTool** is a WPF application designed for visualizing, editing, and interacting with microcontroller registers. It acts as a universal register tool that loads definitions from JSON files (supporting multiple chips/devices) and communicates with hardware via USB (HID/CDC) or Serial Port.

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

### Main Interface
-   **`MainViewModel`**: Orchestrates the app startup flow (`PerformStartupFlowAsync`), manages chip selection (`AvailableChips`), and handles window navigation.
-   **`RegisterViewViewModel`**: Manages the main register tree, search/filtering, and hardware interaction logic. Initialization is async (`InitializeAsync`) to support the startup sequence.
-   **`RegisterItemViewModel`**: Represents a node in the tree (Peripheral/Register/Field). Handles bit manipulation and sync logic.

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

## Critical Workflows

### 1. Smart Startup Flow (Strict Sequence)
-   **Step 1: USB Auto-Detection**: `UsbConnectionViewModel` scans and waits (up to 5s) for devices defined in `usbconfig.json`. Signals completion via `InitialDetectionTask`.
-   **Step 2: Firmware Check**: `MainViewModel` waits for detection. If connected, it verifies the firmware version against `system.json`. Prompts update if mismatch.
-   **Step 3: JSON Load**: Only after Step 1 & 2 complete, `RegisterViewViewModel.InitializeAsync` is called to load the Chip JSON.

### 2. Register Value Update (UI <-> Hardware)
-   **Write**: User checks box -> `Field.Value` changes -> `Register.UpdateValueFromField` -> `WriteRegisterCommand` -> Protocol Service -> Transport -> Hardware.
-   **Read**: User clicks Read -> Command sent -> Response parsed -> `Register.Value` updated -> `UpdateFieldsFromValue` -> UI updates.

### 3. USB Auto-Connect
-   `UsbDeviceManager` runs a background monitor (500ms interval).
-   Detects VID/PID defined in `usbconfig.json`.
-   Auto-connects if `EnableAutoConnect` is true.
-   Handles hot-plugging (reconnects on insertion).

### 4. I2C Config Sync
-   `I2cConfigService` acts as the source of truth.
-   When `RegisterView` or `I2cTestView` changes a setting -> updates Service -> Service fires `ConfigChanged` -> Other views update.
-   Prevents circular updates using sender checks.