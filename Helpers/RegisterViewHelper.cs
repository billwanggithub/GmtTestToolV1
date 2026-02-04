using System;
using System.Collections.ObjectModel;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Helpers;

/// <summary>
/// RegisterViewViewModel 輔助類別
/// 負責 CRC 計算、格式化和樹狀結構導航等工具方法
/// </summary>
public class RegisterViewHelper
{
    private readonly ILogger _logger;
    private readonly GmtTestTool.Services.Interfaces.IChipSnapshotService _chipSnapshotService;

    public RegisterViewHelper(
        ILogger logger,
        GmtTestTool.Services.Interfaces.IChipSnapshotService chipSnapshotService)
    {
        _logger = logger;
        _chipSnapshotService = chipSnapshotService;
    }

    /// <summary>
    /// 更新當前晶片的暫存器即時 CRC 值
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <returns>CRC 字串（格式：REG: 0xXXXX）</returns>
    public string CalculateChipCrc(ObservableCollection<RegisterItemViewModel> registerTree)
    {
        try
        {
            if (registerTree.Count > 0)
            {
                string crc = _chipSnapshotService.CalculateStandardCrc(registerTree);
                return $"REG: 0x{crc}";
            }
            else
            {
                return "REG: 0x0000";
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"更新晶片即時 CRC 失敗: {ex.Message}");
            return "REG: ERROR";
        }
    }

    /// <summary>
    /// 更新當前晶片的基準 CRC 值（代表載入 JSON 或配置檔時的原始狀態）
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <returns>CRC 字串（格式：FILE: 0xXXXX）</returns>
    public string CalculateFileCrc(ObservableCollection<RegisterItemViewModel> registerTree)
    {
        try
        {
            if (registerTree.Count > 0)
            {
                string crc = _chipSnapshotService.CalculateStandardCrc(registerTree);
                return $"FILE: 0x{crc}";
            }
            else
            {
                return "FILE: 0x0000";
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"更新基準 CRC 失敗: {ex.Message}");
            return "FILE: ERROR";
        }
    }

    /// <summary>
    /// 取得目前選中項目所屬的 Peripheral 節點
    /// </summary>
    /// <param name="selectedTreeItem">當前選中的樹狀項目</param>
    /// <returns>所屬的 Peripheral 節點，若找不到則返回 null</returns>
    public static RegisterItemViewModel? GetCurrentPeripheralNode(RegisterItemViewModel? selectedTreeItem)
    {
        var current = selectedTreeItem;
        while (current != null)
        {
            if (current.Type == RegisterItemViewModel.ItemType.Peripheral)
                return current;
            current = current.Parent;
        }
        return null;
    }

    /// <summary>
    /// 根據位元大小計算十六進位顯示格式
    /// </summary>
    /// <param name="sizeInBits">位元數</param>
    /// <returns>十六進位格式字串（例如 "X2", "X4", "X8"）</returns>
    public static string GetHexFormat(uint sizeInBits)
    {
        // 計算需要的十六進位位數：每 4 位元 = 1 個十六進位字元
        int hexDigits = (int)((sizeInBits + 3) / 4); // 向上取整
        return $"X{hexDigits}";
    }

    /// <summary>
    /// 更新 I2C 設備地址（根據當前選中的周邊）
    /// </summary>
    /// <param name="hardwareService">硬體服務</param>
    /// <param name="currentProtocol">當前協議類型</param>
    /// <param name="peripheral">目標周邊（若為 null 則使用 General 周邊）</param>
    /// <param name="i2cDeviceAddress">預設 I2C 設備地址</param>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="i2cAddressResolver">I2C 地址解析器</param>
    public static void UpdateI2cDeviceAddressForPeripheral(
        IHardwareInterface hardwareService,
        ProtocolType currentProtocol,
        PeripheralModel? peripheral,
        byte i2cDeviceAddress,
        ObservableCollection<RegisterItemViewModel> registerTree,
        I2cAddressResolver i2cAddressResolver)
    {
        if (currentProtocol != ProtocolType.I2C || hardwareService is not II2cService i2cService)
            return;

        var defaultPeripheral = i2cAddressResolver.GetDefaultPeripheral(registerTree);
        i2cAddressResolver.UpdateServiceAddress(
            i2cService,
            peripheral,
            i2cDeviceAddress,
            defaultPeripheral,
            quietMode: false);
    }

    /// <summary>
    /// 同步所有暫存器的參考值（將當前值設為參考基準，清除紅字）
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    public static void SyncAllReferences(ObservableCollection<RegisterItemViewModel> registerTree)
    {
        foreach (var p in registerTree)
        {
            foreach (var r in p.Children)
            {
                r.SaveCurrentValueAsReference();
            }
        }
    }

    /// <summary>
    /// 重置所有暫存器的顏色（設為黑色）
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    public static void ResetAllColors(ObservableCollection<RegisterItemViewModel> registerTree)
    {
        foreach (var peripheralItem in registerTree)
        {
            if (peripheralItem.Peripheral == null) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Register != null)
                {
                    registerItem.SaveCurrentValueAsReference();
                }
            }
        }
    }
}
