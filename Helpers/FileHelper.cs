using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using GmtTestTool.Models;

namespace GmtTestTool.Helpers
{
    /// <summary>
    /// 檔案處理與加密工具類別
    /// 實作與參考專案相容的 AES 加解密演算法
    /// </summary>
    public static class FileHelper
    {
        private static string Key => GlobalConstants.Security.DefaultAESKey;
        private static string IV => GlobalConstants.Security.DefaultAESIV;

        /// <summary>
        /// XOR 加密/解密 (對稱運算)
        /// 支援 offset 以確保分段寫入時的位元對齊
        /// </summary>
        public static byte[] Xor(byte[] data, int offset = 0, string? key = null)
        {
            if (data == null || data.Length == 0) return Array.Empty<byte>();

            byte[] keyBytes = Encoding.UTF8.GetBytes((key ?? Key).PadRight(16).Substring(0, 16));
            byte[] result = new byte[data.Length];

            for (int i = 0; i < data.Length; i++)
            {
                // 使用 (offset + i) 確保全檔解密時的對齊性
                result[i] = (byte)(data[i] ^ keyBytes[(offset + i) % keyBytes.Length]);
            }

            return result;
        }

        /// <summary>
        /// 顯示開啟檔案對話框 (移植自參考專案並優化)
        /// </summary>
        public static string? ShowLoadFileDialog(string? fileType = "log", string? title = "開啟檔案", string? fileName = null)
        {
            string filter = fileType switch
            {
                "log" => GlobalConstants.UI.LogFileFilter,
                "enc" => GlobalConstants.UI.EncryptedFileFilter,
                "encrypt" => GlobalConstants.UI.EncryptDecryptFileFilter,
                _ => GlobalConstants.UI.EncryptedFileFilter
            };

            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                RestoreDirectory = true,
                Title = title,
                DefaultExt = $".{fileType}",
                Filter = filter,
                FileName = fileName,
                CheckFileExists = true,
                CheckPathExists = true
            };

            Window? owner = Application.Current?.MainWindow;
            bool? result = openFileDialog.ShowDialog(owner);

            return result == true ? openFileDialog.FileName : null;
        }

        /// <summary>
        /// 顯示儲存檔案對話框 (移植自參考專案並優化)
        /// </summary>
        public static string? ShowSaveFileDialog(string? fileType = "log", string? title = "儲存檔案", string? fileName = null)
        {
            string filter = fileType switch
            {
                "log" => GlobalConstants.UI.LogFileFilter,
                "enc" => GlobalConstants.UI.EncryptedFileFilter,
                "encrypt" => GlobalConstants.UI.EncryptDecryptFileFilter,
                _ => GlobalConstants.UI.EncryptedFileFilter
            };

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                RestoreDirectory = true,
                Title = title,
                DefaultExt = $".{fileType}",
                FileName = fileName,
                Filter = filter
            };

            Window? owner = Application.Current?.MainWindow;
            bool? result = saveFileDialog.ShowDialog(owner);

            return result == true ? saveFileDialog.FileName : null;
        }

        /// <summary>
        /// 加密字串為位元組陣列 (用於日誌 Sink)
        /// </summary>
        public static byte[] EncryptStringToBytes(string plainText, string? key = null)
        {
            if (string.IsNullOrEmpty(plainText)) return Array.Empty<byte>();

            key ??= Key;

            using (Aes aes = Aes.Create())
            {
                aes.Key = Encoding.UTF8.GetBytes(key.PadRight(16).Substring(0, 16));
                aes.IV = Encoding.UTF8.GetBytes(IV);

                using (MemoryStream msEncrypt = new MemoryStream())
                {
                    using (ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
                    using (CryptoStream csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write))
                    {
                        using (StreamWriter swEncrypt = new StreamWriter(csEncrypt))
                        {
                            swEncrypt.Write(plainText);
                        }
                        return msEncrypt.ToArray();
                    }
                }
            }
        }

        /// <summary>
        /// 檔案加密 (移植自參考專案)
        /// </summary>
        public static void EncryptFile(string inputFile, string outputFile, string? key = null)
        {
            key ??= Key;

            using (Aes aes = Aes.Create())
            {
                aes.Key = Encoding.UTF8.GetBytes(key.PadRight(16).Substring(0, 16));
                aes.IV = Encoding.UTF8.GetBytes(IV);

                using (FileStream fsOutput = new FileStream(outputFile, FileMode.Create))
                using (CryptoStream cs = new CryptoStream(fsOutput, aes.CreateEncryptor(), CryptoStreamMode.Write))
                using (StreamWriter sw = new StreamWriter(cs))
                {
                    string plainText = File.ReadAllText(inputFile);
                    sw.Write(plainText);
                }
            }
        }

        /// <summary>
        /// 檔案解密 (移植自參考專案)
        /// </summary>
        public static bool DecryptFile(string inputFile, string outputFile, string? key = null)
        {
            try
            {
                key ??= Key;

                using (Aes aes = Aes.Create())
                {
                    aes.Key = Encoding.UTF8.GetBytes(key.PadRight(16).Substring(0, 16));
                    aes.IV = Encoding.UTF8.GetBytes(IV);

                    using (FileStream fsInput = new FileStream(inputFile, FileMode.Open))
                    using (CryptoStream cs = new CryptoStream(fsInput, aes.CreateDecryptor(), CryptoStreamMode.Read))
                    using (StreamReader sr = new StreamReader(cs))
                    {
                        string decryptedText = sr.ReadToEnd();
                        File.WriteAllText(outputFile, decryptedText);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 解密檔案內容並返回字串 (移植自參考專案)
        /// </summary>
        public static string? DecryptFileToString(string? filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;

            try
            {
                using (Aes aes = Aes.Create())
                {
                    aes.Key = Encoding.UTF8.GetBytes(Key.PadRight(16).Substring(0, 16));
                    aes.IV = Encoding.UTF8.GetBytes(IV);
                    
                    using (FileStream fsInput = new FileStream(filePath, FileMode.Open))
                    using (CryptoStream cs = new CryptoStream(fsInput, aes.CreateDecryptor(), CryptoStreamMode.Read))
                    using (StreamReader sr = new StreamReader(cs))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 非同步附加文字到檔案
        /// </summary>
        public static async Task AppendTextToFileAsync(string filePath, string text)
        {
            try
            {
                using (FileStream stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (StreamWriter writer = new StreamWriter(stream, Encoding.UTF8))
                {
                    await writer.WriteAsync(text);
                }
            }
            catch
            {
                // 忽略錯誤或由呼叫者處理
            }
        }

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
        /// <param name="filePath">檔案路徑</param>
        /// <returns>(content, encryptionType) - 內容和加密類型 (None/AES/XOR/Unknown)</returns>
        public static async Task<(string? Content, string EncryptionType)> AutoDetectAndDecrypt(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return (null, "None");

            try
            {
                byte[] fileData = await File.ReadAllBytesAsync(filePath);
                
                if (fileData.Length == 0)
                    return (null, "None");

                // 1. 檢查是否為未加密的 JSON 檔案
                if (fileData[0] == '{' || fileData[0] == '[')
                {
                    string content = Encoding.UTF8.GetString(fileData);
                    if (IsValidJson(content))
                        return (content, "None");
                }

                // 2. 嘗試 AES 解密
                try
                {
                    using (Aes aes = Aes.Create())
                    {
                        aes.Key = Encoding.UTF8.GetBytes(Key.PadRight(16).Substring(0, 16));
                        aes.IV = Encoding.UTF8.GetBytes(IV);

                        using (MemoryStream ms = new MemoryStream(fileData))
                        using (CryptoStream cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read))
                        using (StreamReader sr = new StreamReader(cs))
                        {
                            string decrypted = sr.ReadToEnd();
                            if (!string.IsNullOrWhiteSpace(decrypted))
                            {
                                // 驗證解密結果是否為有效 JSON
                                if (IsValidJson(decrypted))
                                    return (decrypted, "AES");
                            }
                        }
                    }
                }
                catch
                {
                    // AES 解密失敗，繼續嘗試 XOR
                }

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
                catch
                {
                    // XOR 解密失敗
                }

                // 4. 嘗試作為未加密的非 JSON 文字檔案讀取
                try
                {
                    string content = Encoding.UTF8.GetString(fileData);
                    // 如果是可讀的文字檔案（例如 .log），視為未加密
                    if (!string.IsNullOrWhiteSpace(content) && IsReadableText(content))
                        return (content, "None");
                }
                catch
                {
                    // 無法以文字形式讀取
                }

                // 5. 無法識別的格式
                return (null, "Unknown");
            }
            catch (Exception)
            {
                return (null, "Unknown");
            }
        }

        /// <summary>
        /// 檢查字串是否為可讀的文字內容（排除亂碼）
        /// </summary>
        private static bool IsReadableText(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            // 檢查是否包含過多控制字元或不可見字元（排除換行、tab、空格）
            int controlCharCount = 0;
            foreach (char c in content)
            {
                if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')
                    controlCharCount++;
            }

            // 如果控制字元超過 10%，視為亂碼（可能是加密資料）
            double controlCharRatio = (double)controlCharCount / content.Length;
            return controlCharRatio < 0.1;
        }

        /// <summary>
        /// 檢查字串是否為有效的 JSON 格式
        /// </summary>
        private static bool IsValidJson(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            content = content.Trim();
            if ((content.StartsWith("{") && content.EndsWith("}")) ||
                (content.StartsWith("[") && content.EndsWith("]")))
            {
                try
                {
                    Newtonsoft.Json.Linq.JToken.Parse(content);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }
    }
}
