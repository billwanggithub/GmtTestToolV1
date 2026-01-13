using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using Newtonsoft.Json;

namespace GmtTestTool.Services.Data
{
    public class SnapshotService : ISnapshotService
    {
        private readonly ILogger _logger;

        public SnapshotService(ILogger logger)
        {
            _logger = logger;
        }

        public async Task SaveToPlainJsonAsync(string filePath, ChipSnapshotModel snapshot)
        {
            try
            {
                string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
                await File.WriteAllTextAsync(filePath, json);
                _logger.Information($"Snapshot saved to {filePath} (Plain JSON)");
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to save plain JSON snapshot: {ex.Message}");
                throw;
            }
        }

        public async Task SaveToEncryptedAsync(string filePath, ChipSnapshotModel snapshot)
        {
            try
            {
                string json = JsonConvert.SerializeObject(snapshot);
                byte[] jsonData = Encoding.UTF8.GetBytes(json);
                byte[] encryptedData = Encrypt(jsonData);
                await File.WriteAllBytesAsync(filePath, encryptedData);
                _logger.Information($"Snapshot saved to {filePath} (Encrypted)");
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to save encrypted snapshot: {ex.Message}");
                throw;
            }
        }

        public async Task<(ChipSnapshotModel? Model, bool IsEncrypted)> LoadSnapshotAsync(string filePath)
        {
            try
            {
                byte[] fileData = await File.ReadAllBytesAsync(filePath);
                string json;
                bool isEncrypted = false;

                // Simple check for encryption: if it's not starting with '{' it might be encrypted
                if (fileData.Length > 0 && fileData[0] == '{')
                {
                    json = Encoding.UTF8.GetString(fileData);
                    isEncrypted = false;
                }
                else
                {
                    byte[] decryptedData = Decrypt(fileData);
                    json = Encoding.UTF8.GetString(decryptedData);
                    isEncrypted = true;
                }

                return (JsonConvert.DeserializeObject<ChipSnapshotModel>(json), isEncrypted);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to load snapshot from {filePath}: {ex.Message}");
                return (null, false);
            }
        }

        public uint CalculateCrc(IEnumerable<RegisterValueEntry> entries)
        {
            // Using existing CRC-16 helper but storing in uint for future compatibility
            uint[] values = entries.Select(e => e.Value).ToArray();
            return CrcHelper.CalculateCrc16(values);
        }

        private byte[] Encrypt(byte[] data)
        {
            using (Aes aes = Aes.Create())
            {
                var key = Encoding.UTF8.GetBytes(GlobalConstants.Security.DefaultAESKey.PadRight(16).Substring(0, 16));
                var iv = Encoding.UTF8.GetBytes(GlobalConstants.Security.DefaultAESIV.PadRight(16).Substring(0, 16));
                
                aes.Key = key;
                aes.IV = iv;

                using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                    {
                        cs.Write(data, 0, data.Length);
                    }
                    return ms.ToArray();
                }
            }
        }

        private byte[] Decrypt(byte[] data)
        {
            using (Aes aes = Aes.Create())
            {
                var key = Encoding.UTF8.GetBytes(GlobalConstants.Security.DefaultAESKey.PadRight(16).Substring(0, 16));
                var iv = Encoding.UTF8.GetBytes(GlobalConstants.Security.DefaultAESIV.PadRight(16).Substring(0, 16));

                aes.Key = key;
                aes.IV = iv;

                using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
                using (var ms = new MemoryStream(data))
                using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
                using (var outputMs = new MemoryStream())
                {
                    cs.CopyTo(outputMs);
                    return outputMs.ToArray();
                }
            }
        }
    }
}
