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
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                RestoreDirectory = true,
                Title = title,
                DefaultExt = $".{fileType}",
                FileName = fileName,
                Filter = fileType == "log" ? GlobalConstants.UI.LogFileFilter : GlobalConstants.UI.EncryptedFileFilter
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
                aes.Key = Encoding.UTF8.GetBytes(key.PadRight(32).Substring(0, 32));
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
                aes.Key = Encoding.UTF8.GetBytes(key.PadRight(32).Substring(0, 32));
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
                    aes.Key = Encoding.UTF8.GetBytes(key.PadRight(32).Substring(0, 32));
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
                    aes.Key = Encoding.UTF8.GetBytes(Key.PadRight(32).Substring(0, 32));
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
    }
}
