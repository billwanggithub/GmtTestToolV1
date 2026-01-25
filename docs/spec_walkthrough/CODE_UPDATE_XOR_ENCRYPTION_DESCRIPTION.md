# 程式碼更新總結 - XOR 加密描述修正

**日期**: 2026-01-25  
**版本**: v1.1  
**目的**: 更新程式碼註解以精確反映 XOR 加密的實際用途

---

## 📋 更新原因

### 問題

原始註解描述 XOR 加密可用於 JSON 檔案，但實際實作中：
- **XorEncryptedFileSink** 專門用於日誌檔案加密
- **AutoDetectAndDecrypt** 中 XOR 解密主要檢查 `IsReadableText()`（可讀文字），而非僅檢查 JSON

### 目標

更新所有相關註解，明確說明：
- XOR 加密主要用於 **LOG 和文字檔案**
- XOR 不適合用於 JSON 暫存器配置檔案（應使用 AES）

---

## 📂 修改檔案清單

### 1. `Helpers/FileHelper.cs`

#### 修改 1 - XML 文件註解（第 227-239 行）

**修改前**:
```csharp
/// <summary>
/// 自動檢測檔案是否加密，並返回解密後的內容
/// 支援未加密、AES 加密、XOR 加密三種格式
/// </summary>
```

**修改後**:
```csharp
/// <summary>
/// 自動檢測檔案是否加密，並返回解密後的內容
/// 支援未加密、AES 加密、XOR 加密三種格式
/// 
/// 偵測順序：
/// 1. 未加密的 JSON 檔案（開頭為 { 或 [，且格式有效）
/// 2. AES 加密的 JSON 檔案（解密後為有效 JSON）
/// 3. XOR 加密的 LOG、文字檔案（解密後為可讀文字）
/// 4. 未加密的文字檔案（可讀文字，控制字元 <10%）
/// 5. 無法識別的格式（可能損壞或不支援）
/// </summary>
```

**改進**:
- ✅ 新增完整的偵測順序說明
- ✅ 明確標註 XOR 用於 LOG、文字檔案

---

#### 修改 2 - XOR 解密邏輯註解（第 287-305 行）

**修改前**:
```csharp
// 3. 嘗試 XOR 解密
try
{
    byte[] decryptedData = Xor(fileData);
    if (decryptedData.Length > 0)
    {
        string decrypted = Encoding.UTF8.GetString(decryptedData);
        if (!string.IsNullOrWhiteSpace(decrypted))
        {
            // 先檢查是否為有效 JSON
            if (IsValidJson(decrypted))
                return (decrypted, "XOR");
            
            // 如果不是 JSON，檢查是否為可讀文字（例如日誌檔案）
            if (IsReadableText(decrypted))
                return (decrypted, "XOR");
        }
    }
}
```

**修改後**:
```csharp
// 3. 嘗試 XOR 解密（主要用於 LOG 和文字檔案）
try
{
    byte[] decryptedData = Xor(fileData);
    if (decryptedData.Length > 0)
    {
        string decrypted = Encoding.UTF8.GetString(decryptedData);
        if (!string.IsNullOrWhiteSpace(decrypted))
        {
            // XOR 加密主要用於日誌檔案和文字檔案
            // 檢查解密後是否為可讀文字（控制字元 <10%）
            if (IsReadableText(decrypted))
                return (decrypted, "XOR");
        }
    }
}
```

**改進**:
- ✅ 移除 `IsValidJson()` 檢查（XOR 不用於 JSON）
- ✅ 只保留 `IsReadableText()` 檢查
- ✅ 註解更精確描述用途

---

### 2. `Helpers/XorEncryptedFileSink.cs`

**修改前**:
```csharp
/// <summary>
/// XOR 加密 Serilog Sink
/// 將日誌訊息透過 XOR 加密後寫入檔案
/// 
/// 修正策略：繞過 StreamWriter 緩衝，直接寫入加密 bytes
/// </summary>
```

**修改後**:
```csharp
/// <summary>
/// XOR 加密 Serilog Sink
/// 用於日誌檔案自動加密（User/BackDoor Mode）
/// 
/// 修正策略：繞過 StreamWriter 緩衝，直接寫入加密 bytes
/// 確保與 FileHelper.Xor() 的 XOR 算法完全一致
/// </summary>
```

**改進**:
- ✅ 明確標註用於日誌檔案
- ✅ 說明適用的操作模式
- ✅ 強調與 FileHelper.Xor() 的一致性

---

### 3. `Helpers/XorEncryptionStream.cs`

**修改前**:
```csharp
/// <summary>
/// XOR 加密 Stream Wrapper
/// 用於即時加密日誌檔案輸出，支援 Serilog 等日誌框架
/// </summary>
```

**修改後**:
```csharp
/// <summary>
/// XOR 加密 Stream Wrapper
/// 
/// ⚠️ 已棄用：因 StreamWriter 緩衝問題導致 XOR key 索引錯位
/// 請改用 XorEncryptedFileSink 直接控制加密過程
/// 
/// 保留此檔案僅供參考和歷史記錄
/// </summary>
```

**改進**:
- ✅ 明確標註為已棄用
- ✅ 說明棄用原因（技術債）
- ✅ 指引正確的替代方案

---

### 4. `Services/Infrastructure/LoggerService.cs`

**修改前**:
```csharp
if (shouldEncrypt)
{
    // 加密日誌：使用自訂 XorEncryptedFileSink
    var encryptedSink = new XorEncryptedFileSink(logFileName, formatter);
    // ...
}
else
{
    // 明文日誌
    _serilogLogger = new LoggerConfiguration()
        .WriteTo.File(path: logFileName, outputTemplate: outputTemplate)
        .CreateLogger();
}
```

**修改後**:
```csharp
if (shouldEncrypt)
{
    // 加密日誌：使用自訂 XorEncryptedFileSink（XOR 加密）
    // 適用於 User Mode 和 BackDoor Mode
    var encryptedSink = new XorEncryptedFileSink(logFileName, formatter);
    // ...
}
else
{
    // 明文日誌：適用於 Engineering Mode（方便除錯）
    _serilogLogger = new LoggerConfiguration()
        .WriteTo.File(path: logFileName, outputTemplate: outputTemplate)
        .CreateLogger();
}
```

**改進**:
- ✅ 明確標註使用 XOR 加密
- ✅ 說明適用的操作模式
- ✅ 補充明文日誌的用途

---

## 🔍 關鍵變更總結

### XOR 加密用途明確化

| 項目 | 修改前 | 修改後 |
|------|--------|--------|
| **適用檔案類型** | JSON 檔案、日誌檔案 | **僅限** LOG 和文字檔案 |
| **偵測方式** | `IsValidJson()` + `IsReadableText()` | **僅** `IsReadableText()` |
| **用途說明** | 通用加密方法 | 日誌檔案專用加密 |
| **適用模式** | 未明確說明 | User/BackDoor Mode 自動加密 |

### 文件一致性

**程式碼註解** ↔ **技術文件** ↔ **實際實作**

現在三者完全一致：
- ✅ XML 文件註解描述正確
- ✅ 內聯註解清晰明確
- ✅ 與 `docs/spec_walkthrough/MAINWINDOW_UI_STRUCTURE.md` 一致
- ✅ 反映實際的加密邏輯

---

## ✅ 驗證結果

### 建置狀態
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 測試建議

1. **解密測試**:
   - 解密 User Mode 產生的加密日誌 → 應成功識別為 XOR
   - 解密 AES 加密的 JSON 配置檔 → 應成功識別為 AES
   - 解密明文日誌 → 應識別為 None

2. **偵測順序測試**:
   - 準備各種格式的檔案（JSON、LOG、加密、明文）
   - 驗證 `AutoDetectAndDecrypt()` 按正確順序偵測

---

## 📚 相關文件

已同步更新的文件：
- `docs/spec_walkthrough/MAINWINDOW_UI_STRUCTURE.md` (v1.5)
- `docs/spec_walkthrough/LOG_AUTO_ENCRYPTION_IMPLEMENTATION.md` (v1.0)

---

**最後更新**: 2026-01-25 19:50  
**作者**: Development Team
