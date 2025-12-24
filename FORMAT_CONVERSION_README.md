# XML/JSON 格式轉換功能說明

本專案已新增 XML 和 JSON 格式之間的相互轉換功能，方便在不同系統間共享暫存器定義資料。

## 功能特性

### 1. XML 轉 JSON
- 支援轉換完整的多晶片 XML 檔案
- 可選擇只轉換特定晶片
- JSON 格式易讀，含縮排，支援 Unicode 中文字元

### 2. JSON 轉 XML
- 自動偵測 JSON 格式（完整設備或單一晶片）
- 重建完整的 XML 結構
- 保持與原始 XML 格式的完全相容性

## 使用方式

### 方式一：透過應用程式 UI

1. **匯出為 JSON**
   - 啟動應用程式
   - 點擊工具列的「匯出為 JSON」按鈕
   - **步驟 1**：選擇要轉換的 XML 檔案
     - 如果已載入 XML，會自動預設該檔案
     - 也可以選擇其他 XML 檔案
   - **步驟 2**：選擇 JSON 儲存位置和檔名
     - 預設檔名為 XML 檔名 + .json
   - 系統會根據情況決定匯出範圍：
     - 如果選擇的檔案與當前載入的相同，且有選擇特定晶片：只匯出該晶片
     - 否則：匯出所有晶片

2. **匯入 JSON**
   - 點擊工具列的「匯入 JSON」按鈕
   - **步驟 1**：選擇要轉換的 JSON 檔案
   - **步驟 2**：選擇輸出的 XML 檔案位置
     - 預設檔名為 JSON 檔名 + .xml
   - 轉換完成後，會詢問是否要載入新建立的 XML 檔案
     - 選擇「是」：自動載入並顯示暫存器
     - 選擇「否」：保持目前狀態

### 方式二：程式碼呼叫

```csharp
using GmtTestTool.Services;

// XML 轉 JSON（所有晶片）
FormatConverter.ConvertXmlToJson("MXXXX.xml", "MXXXX.json");

// XML 轉 JSON（指定晶片）
FormatConverter.ConvertXmlToJson("MXXXX.xml", "M8322AB.json", "M8322AB");

// JSON 轉 XML
FormatConverter.ConvertJsonToXml("MXXXX.json", "MXXXX_new.xml");
```

### 方式三：使用測試工具

```csharp
using GmtTestTool;

// 執行轉換測試
TestConversion.RunTest("MXXXX.xml");
```

## JSON 格式範例

### 完整設備格式
```json
{
  "protocol": "uart",
  "devices": [
    {
      "name": "M8322",
      "chips": [
        {
          "name": "M8322AB",
          "hardwareVersion": "AB",
          "description": "M8322AB",
          "peripherals": [
            {
              "name": "General",
              "description": "common registers",
              "groupName": "General",
              "baseAddress": 0,
              "registers": [
                {
                  "name": "BSR",
                  "displayName": "BSR",
                  "description": "ADC Common status register",
                  "addressOffset": 0,
                  "size": 32,
                  "access": "read-only",
                  "resetValue": 0,
                  "fields": [
                    {
                      "name": "OVR3",
                      "description": "Overrun flag of ADC3",
                      "bitOffset": 21,
                      "bitWidth": 1,
                      "access": "read-write"
                    }
                  ]
                }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

### 單一晶片格式
```json
{
  "name": "M8322AB",
  "hardwareVersion": "AB",
  "description": "M8322AB",
  "peripherals": [...]
}
```

## 資料結構說明

### DeviceData（完整設備）
- `protocol`: 通訊協定（如 "uart"）
- `devices`: 設備陣列

### DeviceInfo（設備資訊）
- `name`: 設備名稱（如 "M8322"）
- `chips`: 晶片陣列

### ChipData（晶片資料）
- `name`: 晶片名稱（如 "M8322AB"）
- `hardwareVersion`: 硬體版本
- `description`: 描述
- `peripherals`: 周邊模組陣列

### PeripheralData（周邊模組）
- `name`: 周邊名稱
- `description`: 描述
- `groupName`: 群組名稱
- `baseAddress`: 基底位址（固定為 0）
- `registers`: 暫存器陣列

### RegisterData（暫存器）
- `name`: 暫存器名稱
- `displayName`: 顯示名稱
- `description`: 描述
- `addressOffset`: 位址位移
- `size`: 大小（位元數）
- `access`: 存取權限（"read-only", "write-only", "read-write"）
- `resetValue`: 重置值
- `fields`: 欄位陣列

### FieldData（位元欄位）
- `name`: 欄位名稱
- `description`: 描述
- `bitOffset`: 位元位移
- `bitWidth`: 位元寬度
- `access`: 存取權限

## 技術細節

### 使用的技術
- **Newtonsoft.Json (JSON.NET)**: JSON 序列化/反序列化
- **System.Xml.Linq**: XML 解析/生成
- **CommunityToolkit.Mvvm**: MVVM 架構

### JSON 序列化設定
```csharp
Formatting = Indented              // 含縮排，易讀
ContractResolver = CamelCasePropertyNamesContractResolver  // 屬性名稱使用 camelCase
NullValueHandling = Ignore  // 忽略 null 值
```

### 檔案位置
- 服務類別: `Services/FormatConverter.cs`
- ViewModel 命令: `ViewModels/MainViewModel.cs`
- 測試工具: `TestConversion.cs`

## 應用場景

1. **跨平台資料交換**
   - JSON 格式廣泛支援，可用於不同系統間的資料交換

2. **版本控制友好**
   - JSON 的文字格式更適合 Git 等版本控制系統
   - 易於查看差異（diff）

3. **手動編輯**
   - JSON 格式更易讀，方便手動編輯和檢查

4. **自動化腳本**
   - 使用 Python、Node.js 等工具輕鬆處理 JSON

5. **資料備份**
   - 兩種格式互為備份，提高資料安全性

## 注意事項

1. 轉換過程會保留所有資料，包括：
   - 所有晶片定義
   - 所有周邊模組
   - 所有暫存器和欄位
   - 所有描述和註解

2. XML → JSON → XML 的往返轉換應該產生相同的結果

3. JSON 檔案大小通常比 XML 略小

4. 轉換過程中會自動處理特殊字元和 Unicode

## 疑難排解

### 問題：匯出按鈕無回應
- **解決**：確保已先載入 XML 檔案

### 問題：轉換失敗
- **解決**：檢查檔案格式是否正確，查看錯誤訊息

### 問題：中文亂碼
- **解決**：已自動使用 UTF-8 編碼，應該不會出現亂碼

## 更新記錄

### v1.0 (2024)
- 初始版本
- 支援 XML ↔ JSON 雙向轉換
- 整合至應用程式 UI
- 包含完整的資料結構定義
