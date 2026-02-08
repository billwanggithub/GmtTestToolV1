using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;
using GmtTestTool.Views;
using Microsoft.Extensions.DependencyInjection;

namespace GmtTestTool.Services;

/// <summary>
/// 批次操作服務：負責執行暫存器的批次讀取、寫入和驗證
/// 支援進度顯示、分頁邏輯和指令延遲
/// </summary>
public class RegisterBatchOperationService
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly Helpers.I2cAddressResolver _i2cAddressResolver;

    public RegisterBatchOperationService(
        ILogger logger,
        IServiceProvider serviceProvider,
        Helpers.I2cAddressResolver i2cAddressResolver)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _i2cAddressResolver = i2cAddressResolver;
    }

    /// <summary>
    /// 執行批次讀取所有暫存器
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="hardwareService">硬體服務</param>
    /// <param name="currentProtocol">當前協議類型</param>
    /// <param name="selectedChip">選中的晶片資訊</param>
    /// <param name="token">取消標記</param>
    /// <param name="onProgress">進度回調（當前數量, 總數量, 百分比）</param>
    /// <returns>讀取結果訊息</returns>
    public async Task<(int ReadCount, int MismatchCount)> ReadAllRegistersAsync(
        ObservableCollection<RegisterItemViewModel> registerTree,
        IHardwareInterface hardwareService,
        ProtocolType currentProtocol,
        ChipInfo? selectedChip,
        CancellationToken token,
        Action<int, int, double>? onProgress = null,
        Func<Task>? onHardwareAccess = null)
    {
        int readCount = 0;
        int mismatchCount = 0;

        var visiblePeripherals = registerTree.Where(p => p.IsVisible && p.Peripheral != null).ToList();
        var allReadableRegs = new List<(RegisterItemViewModel Item, PeripheralModel Peripheral)>();

        foreach (var pItem in visiblePeripherals)
        {
            var regs = pItem.Children.Where(r => r.Register != null).ToList();
            foreach (var reg in regs)
            {
                allReadableRegs.Add((reg, pItem.Peripheral!));
            }
        }

        int totalRegisters = allReadableRegs.Count;
        if (totalRegisters == 0)
        {
            return (0, 0);
        }

        // 抑制 CRC 更新，待全部讀取完成後統一更新
        foreach (var pNode in registerTree)
        {
            if (pNode.Peripheral != null)
            {
                pNode.Peripheral.IsSuppressingCrcUpdate = true;
            }
        }

        try
        {
            // 按照周邊分組處理
            var peripheralGroups = allReadableRegs.GroupBy(x => x.Peripheral).ToList();

            foreach (var peripheralGroup in peripheralGroups)
            {
                token.ThrowIfCancellationRequested();

                var peripheral = peripheralGroup.Key;
                UpdateI2cDeviceAddressForPeripheral(hardwareService, peripheral, registerTree);

                uint baseAddress = peripheral.BaseAddress;
                var registers = peripheralGroup.Select(x => x.Item).OrderBy(r => r.Register!.AddressOffset).ToList();

                // 批次讀取優化（連續位址合併）
                int i = 0;
                while (i < registers.Count)
                {
                    token.ThrowIfCancellationRequested();

                    var group = new List<RegisterItemViewModel> { registers[i] };

                    // 檢查連續位址
                    while (i + 1 < registers.Count &&
                           registers[i + 1].Register!.AddressOffset == registers[i].Register!.AddressOffset + 1 &&
                           group.Count < 8)
                    {
                        i++;
                        group.Add(registers[i]);
                    }

                    if (group.Count > 1)
                    {
                        uint startAddr = baseAddress + group[0].Register!.AddressOffset;
                        uint[] values = await hardwareService.ReadMultipleRegistersAsync(startAddr, group.Count, token);
                        if (onHardwareAccess != null) await onHardwareAccess();

                        for (int j = 0; j < group.Count; j++)
                        {
                            var reg = group[j].Register!;
                            uint oldValue = reg.Value;
                            reg.SetValueFromHardware(values[j]);
                            if (oldValue != values[j]) mismatchCount++;

                            // I2C protocol: log each register in batch read
                            if (currentProtocol == ProtocolType.I2C)
                            {
                                uint address = baseAddress + reg.AddressOffset;
                                _logger.Information($"[I2C Read] 0x{address:X4} = 0x{values[j]:X2}");
                            }
                        }
                        readCount += group.Count;
                    }
                    else
                    {
                        var reg = group[0].Register!;
                        uint address = baseAddress + reg.AddressOffset;
                        uint oldValue = reg.Value;
                        uint value = await hardwareService.ReadRegisterAsync(address, token);
                        if (onHardwareAccess != null) await onHardwareAccess();
                        reg.SetValueFromHardware(value);
                        if (oldValue != value) mismatchCount++;
                        readCount++;

                        // I2C protocol: log individual register read
                        if (currentProtocol == ProtocolType.I2C)
                        {
                            _logger.Information($"[I2C Read] 0x{address:X4} = 0x{value:X2}");
                        }
                    }

                    double progress = (double)readCount * 100 / totalRegisters;
                    onProgress?.Invoke(readCount, totalRegisters, progress);

                    i++;
                }
            }
        }
        finally
        {
            // 恢復並執行一次性更新
            foreach (var pNode in registerTree)
            {
                if (pNode.Peripheral != null)
                {
                    pNode.Peripheral.IsSuppressingCrcUpdate = false;
                    pNode.Peripheral.UpdateCrc();
                }
            }
        }

        return (readCount, mismatchCount);
    }

    /// <summary>
    /// 執行批次寫入操作
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="hardwareService">硬體服務</param>
    /// <param name="currentProtocol">當前協議類型</param>
    /// <param name="i2cBytesPerPage">I2C 每頁位元組數</param>
    /// <param name="uartBytesPerPage">UART 每頁位元組數</param>
    /// <param name="i2cWriteDelay">I2C 寫入延遲（毫秒）</param>
    /// <param name="uartWriteDelay">UART 寫入延遲（毫秒）</param>
    /// <param name="currentPeripheralNode">當前選中的周邊節點（若為 null 則處理全部）</param>
    /// <param name="isResetMode">是否為重置模式</param>
    /// <param name="resetValue">重置值（僅在重置模式有效）</param>
    /// <param name="token">取消標記</param>
    /// <param name="onProgress">進度回調（當前數量, 總數量, 百分比）</param>
    /// <returns>處理的暫存器數量</returns>
    public async Task<int> WriteBatchAsync(
        ObservableCollection<RegisterItemViewModel> registerTree,
        IHardwareInterface hardwareService,
        ProtocolType currentProtocol,
        int i2cBytesPerPage,
        int uartBytesPerPage,
        int i2cWriteDelay,
        int uartWriteDelay,
        RegisterItemViewModel? currentPeripheralNode,
        bool isResetMode,
        uint resetValue,
        CancellationToken token,
        Action<int, int, double>? onProgress = null,
        Func<Task>? onHardwareAccess = null)
    {
        IEnumerable<RegisterItemViewModel> peripheralsToProcess;

        if (currentPeripheralNode != null)
            peripheralsToProcess = new List<RegisterItemViewModel> { currentPeripheralNode };
        else
            peripheralsToProcess = registerTree.Where(p => p.IsVisible).ToList();

        // 1. 數據預處理
        var peripheralsList = peripheralsToProcess.ToList();
        int totalRegisters = 0;
        foreach (var p in peripheralsList)
        {
            if (p.Peripheral != null)
            {
                // Write All 操作包含所有暫存器（包括唯讀暫存器）
                var regs = p.Children.Where(r => r.Register != null).ToList();
                totalRegisters += regs.Count;
                if (isResetMode)
                {
                    foreach (var r in regs)
                    {
                        r.Register!.Value = resetValue;
                    }
                }
            }
        }

        if (totalRegisters == 0)
        {
            return 0;
        }

        // 2. 寫入階段
        int processedCount = 0;
        int bytesInCurrentPage = 0;
        int pageSize = currentProtocol == ProtocolType.I2C ? i2cBytesPerPage : uartBytesPerPage;
        int writeDelay = currentProtocol == ProtocolType.I2C ? i2cWriteDelay : uartWriteDelay;

        foreach (var pItem in peripheralsList)
        {
            if (pItem.Peripheral == null) continue;
            UpdateI2cDeviceAddressForPeripheral(hardwareService, pItem.Peripheral, registerTree);

            // Write All 操作包含所有暫存器（包括唯讀暫存器）
            var writableRegs = pItem.Children.Where(r => r.Register != null)
                                .OrderBy(r => r.Register!.AddressOffset).ToList();

            int i = 0;
            while (i < writableRegs.Count)
            {
                token.ThrowIfCancellationRequested();
                var batch = new List<RegisterItemViewModel> { writableRegs[i] };
                int currentBatchBytes = (int)(writableRegs[i].Register!.Size / 8);

                while (i + 1 < writableRegs.Count &&
                       writableRegs[i + 1].Register!.AddressOffset == writableRegs[i].Register!.AddressOffset + 1 &&
                       (bytesInCurrentPage + currentBatchBytes + (int)(writableRegs[i + 1].Register!.Size / 8)) <= pageSize)
                {
                    i++;
                    batch.Add(writableRegs[i]);
                    currentBatchBytes += (int)(writableRegs[i].Register!.Size / 8);
                }

                uint startAddr = pItem.Peripheral.BaseAddress + batch[0].Register!.AddressOffset;
                uint[] values = batch.Select(r => r.Register!.Value).ToArray();

                if (batch.Count == 1)
                {
                    await hardwareService.WriteRegisterAsync(startAddr, values[0], token);
                    if (onHardwareAccess != null) await onHardwareAccess();

                    // I2C protocol: log individual register write
                    if (currentProtocol == ProtocolType.I2C)
                    {
                        _logger.Information($"[I2C Write] 0x{startAddr:X4} = 0x{values[0]:X2}");
                    }
                }
                else
                {
                    await hardwareService.WriteMultipleRegistersAsync(startAddr, values, token);
                    if (onHardwareAccess != null) await onHardwareAccess();

                    // I2C protocol: log each register in batch write
                    if (currentProtocol == ProtocolType.I2C)
                    {
                        for (int j = 0; j < batch.Count; j++)
                        {
                            uint address = pItem.Peripheral.BaseAddress + batch[j].Register!.AddressOffset;
                            _logger.Information($"[I2C Write] 0x{address:X4} = 0x{values[j]:X2}");
                        }
                    }
                }

                processedCount += batch.Count;
                bytesInCurrentPage += currentBatchBytes;

                if (bytesInCurrentPage >= pageSize)
                {
                    await Task.Delay(writeDelay, token);
                    bytesInCurrentPage = 0;
                }
                else
                {
                    await Task.Delay(5, token);
                }

                double progress = (double)processedCount * 50 / totalRegisters;
                onProgress?.Invoke(processedCount, totalRegisters, progress);

                i++;
            }
        }

        return processedCount;
    }

    /// <summary>
    /// 執行批次驗證操作
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="hardwareService">硬體服務</param>
    /// <param name="currentProtocol">當前協議類型</param>
    /// <param name="currentPeripheralNode">當前選中的周邊節點</param>
    /// <param name="token">取消標記</param>
    /// <param name="onProgress">進度回調</param>
    public async Task VerifyBatchAsync(
        ObservableCollection<RegisterItemViewModel> registerTree,
        IHardwareInterface hardwareService,
        ProtocolType currentProtocol,
        RegisterItemViewModel? currentPeripheralNode,
        CancellationToken token,
        Action<int, int, double>? onProgress = null)
    {
        _logger.Debug($"[VerifyBatch] 開始執行，協定: {currentProtocol}");

        IEnumerable<RegisterItemViewModel> peripheralsToProcess;

        if (currentPeripheralNode != null)
            peripheralsToProcess = new List<RegisterItemViewModel> { currentPeripheralNode };
        else
            peripheralsToProcess = registerTree.Where(p => p.IsVisible).ToList();

        var peripheralsList = peripheralsToProcess.ToList();
        int totalRegisters = 0;
        foreach (var p in peripheralsList)
        {
            if (p.Peripheral != null)
            {
                // Verify All 操作包含所有暫存器（包括唯讀暫存器）
                var regs = p.Children.Where(r => r.Register != null).ToList();
                totalRegisters += regs.Count;
            }
        }

        if (totalRegisters == 0)
        {
            return;
        }

        int verifiedCount = 0;
        var mismatchedItems = new List<(RegisterItemViewModel Item, uint WrittenValue, uint ReadbackValue, uint Address, string PeripheralName)>();

        foreach (var pItem in peripheralsList)
        {
            if (pItem.Peripheral == null) continue;
            UpdateI2cDeviceAddressForPeripheral(hardwareService, pItem.Peripheral, registerTree);

            // Verify All 操作包含所有暫存器（包括唯讀暫存器）
            var regsToVerify = pItem.Children.Where(r => r.Register != null)
                                .OrderBy(r => r.Register!.AddressOffset).ToList();

            int i = 0;
            while (i < regsToVerify.Count)
            {
                token.ThrowIfCancellationRequested();
                var batch = new List<RegisterItemViewModel> { regsToVerify[i] };
                while (i + 1 < regsToVerify.Count &&
                       regsToVerify[i + 1].Register!.AddressOffset == regsToVerify[i].Register!.AddressOffset + 1 &&
                       batch.Count < 8)
                {
                    i++;
                    batch.Add(regsToVerify[i]);
                }

                uint startAddr = pItem.Peripheral.BaseAddress + batch[0].Register!.AddressOffset;
                try
                {
                    if (batch.Count == 1)
                    {
                        // Save written value before verification
                        uint writtenValue = batch[0].Register!.Value;
                        batch[0].SaveCurrentValueAsReference();

                        uint readback = await hardwareService.ReadRegisterAsync(startAddr, token);

                        // I2C protocol: log verification read
                        if (currentProtocol == ProtocolType.I2C)
                        {
                            _logger.Information($"[I2C Verify Read] 0x{startAddr:X4} = 0x{readback:X2} (期望: 0x{writtenValue:X2})");
                        }

                        if (readback != writtenValue)
                        {
                            // Update register with readback value
                            batch[0].Register!.SetValueFromHardware(readback);

                            // Record mismatch for I2C protocol logging
                            if (currentProtocol == ProtocolType.I2C)
                            {
                                mismatchedItems.Add((batch[0], writtenValue, readback, startAddr, pItem.DisplayName));
                            }
                        }
                    }
                    else
                    {
                        // Save written values before verification
                        uint[] writtenValues = batch.Select(r => r.Register!.Value).ToArray();
                        foreach (var reg in batch)
                        {
                            reg.SaveCurrentValueAsReference();
                        }

                        uint[] readbacks = await hardwareService.ReadMultipleRegistersAsync(startAddr, batch.Count, token);

                        // I2C protocol: log batch verification reads
                        if (currentProtocol == ProtocolType.I2C)
                        {
                            for (int j = 0; j < batch.Count; j++)
                            {
                                uint address = pItem.Peripheral.BaseAddress + batch[j].Register!.AddressOffset;
                                _logger.Information($"[I2C Verify Read] 0x{address:X4} = 0x{readbacks[j]:X2} (期望: 0x{writtenValues[j]:X2})");
                            }
                        }

                        for (int j = 0; j < batch.Count; j++)
                        {
                            if (readbacks[j] != writtenValues[j])
                            {
                                // Update register with readback value
                                batch[j].Register!.SetValueFromHardware(readbacks[j]);

                                // Record mismatch for I2C protocol logging
                                if (currentProtocol == ProtocolType.I2C)
                                {
                                    uint address = pItem.Peripheral.BaseAddress + batch[j].Register!.AddressOffset;
                                    mismatchedItems.Add((batch[j], writtenValues[j], readbacks[j], address, pItem.DisplayName));
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore verification errors
                }

                verifiedCount += batch.Count;
                double progress = 50 + ((double)verifiedCount * 50 / totalRegisters);
                onProgress?.Invoke(verifiedCount, totalRegisters, progress);

                i++;
                await Task.Delay(5, token);
            }
        }

        // I2C protocol: Log verification summary
        if (currentProtocol == ProtocolType.I2C)
        {
            if (mismatchedItems.Count > 0)
            {
                _logger.Warning($"=== [I2C Verify] 發現 {mismatchedItems.Count} 個不匹配項目 ===");
                foreach (var (item, written, readback, address, peripheralName) in mismatchedItems)
                {
                    _logger.Warning($"  [{peripheralName}] {item.Register!.Name} @ 0x{address:X4}: 寫入=0x{written:X2}, 讀回=0x{readback:X2}");
                }
                _logger.Warning("=== [I2C Verify] 不匹配項目列表結束 ===");
            }
            else
            {
                _logger.Information($"[I2C Verify] 驗證完成：所有 {verifiedCount} 個暫存器匹配");
            }
        }

        _logger.Debug($"[VerifyBatch] 完成，共驗證 {verifiedCount} 個暫存器，不匹配: {mismatchedItems.Count}");
    }

    /// <summary>
    /// 更新 I2C 設備地址（如果是 I2C 協議）
    /// </summary>
    private void UpdateI2cDeviceAddressForPeripheral(
        IHardwareInterface hardwareService,
        PeripheralModel peripheral,
        ObservableCollection<RegisterItemViewModel> registerTree)
    {
        if (hardwareService is not II2cService i2cService)
            return;

        var defaultPeripheral = _i2cAddressResolver.GetDefaultPeripheral(registerTree);
        _i2cAddressResolver.UpdateServiceAddress(
            i2cService, peripheral, i2cService.DeviceAddress, defaultPeripheral, quietMode: false);
    }
}
