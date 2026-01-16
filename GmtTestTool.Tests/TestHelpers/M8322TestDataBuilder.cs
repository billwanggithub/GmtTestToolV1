using GmtTestTool.Models;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GmtTestTool.Tests.TestHelpers
{
    /// <summary>
    /// M8322 測試資料建構器
    /// 用於建立模擬的 ChipInfo、PeripheralModel、RegisterModel、FieldModel
    /// </summary>
    public static class M8322TestDataBuilder
    {
        /// <summary>
        /// 建立簡化的 M8322CA ChipModel (僅包含測試所需的關鍵暫存器)
        /// </summary>
        public static ChipModel CreateMinimalM8322ChipModel()
        {
            var chipModel = new ChipModel("M8322CA")
            {
                Name = "M8322CA",
                HardwareVersion = "CA", // 模擬 Tag 或 Version
                Description = "Test Chip for M8322caViewModel",
                Peripherals = new ObservableCollection<PeripheralModel>()
            };

            // 建立 CONFIG 周邊設備
            var configPeripheral = new PeripheralModel
            {
                Name = "CONFIG",
                I2cDeviceAddress = (byte)0x90,
                Registers = new List<RegisterModel>()
            };

            // === 關鍵暫存器定義 ===

            // 1. Register 0x05 - Fan Curve Mode (Field0500) and Speed Curve Points
            // Note: Register 0x05 is treated as a multi-byte abstract register here to match ViewModel binding (Field05xx)
            configPeripheral.Registers.Add(CreateRegister(0x05, "REG_MODE_CURVE", new[]
            {
                CreateField("FanCurveModeVar", 0, 2, new List<object?> { "Min", "Low", "Mid", "High" }),
                CreateField("Xp1Var", 2, 2, new List<object?> { "0%", "10%", "20%", "30%" }),
                CreateField("Xp2Var", 4, 2, new List<object?> { "40%", "50%", "60%", "70%" }),
                CreateField("Xp3Var", 6, 2, new List<object?> { "80%", "90%", "100%" }),
                
                CreateField("Null_Gap1", 8, 4), 

                CreateField("Yp1Var", 12, 2),
                CreateField("Yp2Var", 14, 2),
                CreateField("Yp3Var", 16, 2),
                
                CreateField("Null_Gap2", 18, 4), 
                
                CreateField("Rp1Var", 22, 2),
                CreateField("Rp2Var", 24, 2),
                CreateField("Rp3Var", 26, 2)
            }, 32)); // Size 32 bits

            // 2. Register 0x03 - Align Settings
            configPeripheral.Registers.Add(CreateRegister(0x03, "REG_ALIGN", new[]
            {
                CreateField("AlignCycleVar", 0, 3, new List<object?> { 10, 20, 30, 40 }), // Field0301
                CreateField("Null1", 3, 1), // Placeholder
                CreateField("AlignSpeed", 4, 3, new List<object?> { 100, 200, 300, 400 }), // Field0303
                CreateField("IpdSpeedVar", 5, 2) // Field0305
            }));

            // ... (rest is same, calls use default size 8)

            // 3. Register 0x04 - PWM Frequency Bit1
            configPeripheral.Registers.Add(CreateRegister(0x04, "REG_PWM_CTRL", new[]
            {
                CreateField("Null1", 0, 6),
                CreateField("PwmFreqBit1", 6, 1), // Field0406
                CreateField("UpdateTimeOption", 7, 1) // Field0407
            }));

            // 4. Register 0x01 - PWM Frequency Bit0
            configPeripheral.Registers.Add(CreateRegister(0x01, "REG_SYSTEM", new[]
            {
                CreateField("Null1", 0, 7),
                CreateField("PwmFreqBit0", 7, 1) // Field0107
            }));

            // 5. Register 0x0A - Kp Bit0
            configPeripheral.Registers.Add(CreateRegister(0x0A, "REG_PID", new[]
            {
                CreateField("Null1", 0, 7),
                CreateField("SteadyZoneOption", 7, 1) // Field0A07
            }));

            // 6. Register 0x02 - Floating Phase Bit1
            configPeripheral.Registers.Add(CreateRegister(0x02, "REG_PHASE", new[]
            {
                CreateField("Null1", 0, 5),
                CreateField("FloatingPhaseBit1", 5, 1), // Field0205
                CreateField("OutputDriver1", 6, 1), // Field0206
                CreateField("OutputDriver2", 7, 1)  // Field0207
            }));

            // 7. Register 0x0B - Floating Phase Bit0
            configPeripheral.Registers.Add(CreateRegister(0x0B, "REG_CONTROL", new[]
            {
                CreateField("Null1", 0, 1),
                CreateField("FloatingPhaseBit0", 1, 1) // Field0B01
            }));

            // 8. Register 0x06 - SS Double
            configPeripheral.Registers.Add(CreateRegister(0x06, "REG_SS", new[]
            {
                CreateField("Null1", 0, 6),
                CreateField("OptionSsDouble", 6, 1) // Field0606
            }));

            // 9. Register 0x07 - Output Duty Change Time
            configPeripheral.Registers.Add(CreateRegister(0x07, "REG_DUTY", new[]
            {
                CreateField("OutputDutyChangeTime", 0, 3, new List<object?> { 10, 20, 30, 40 }) // Field0707
            }));

            // 10. Register 0x09 - RPM 1
            configPeripheral.Registers.Add(CreateRegister(0x09, "REG_RPM1", new[]
            {
                CreateField("Rpm1Value", 0, 8) // Field0900
            }));

            // 11. Register 0x0C - IPD Speed / Control
            configPeripheral.Registers.Add(CreateRegister(0x0C, "REG_IPD_CTRL", new[]
            {
                CreateField("Null_Gap", 0, 4),
                CreateField("IpdSpeedVar", 4, 2) // Field0C04
            }));

            // 12. Register 0x0D - IPD Detection
            configPeripheral.Registers.Add(CreateRegister(0x0D, "REG_IPD", new[]
            {
                CreateField("IpdDetectionCurrentBit0", 0, 1), // Field0D00 (注意: 原文是 0x0C[0])
                CreateField("Null1", 1, 2),
                CreateField("IpdDetectionCurrentBit1", 3, 1), // Field0D03
                CreateField("Null2", 4, 2),
                CreateField("OutputDriver3", 6, 1) // Field0D06
            }));

            // 12. Register 0x0F - Acceleration Stability & Ipd CL Level & Align Cycle
            configPeripheral.Registers.Add(CreateRegister(0x0F, "REG_ACCEL", new[]
            {
                CreateField("Null1", 0, 2),
                CreateField("IpdClLevelBit1", 2, 1), // Field0F02
                CreateField("AccelerationStabilityBit1", 3, 1), // Field0F03
                CreateField("Null_Gap", 4, 1),
                CreateField("AlignCycleVar", 5, 2, new List<object?> { 10, 20, 30, 40 }) // Field0F05
            }));

            chipModel.Peripherals.Add(configPeripheral);

            return chipModel;
        }

        /// <summary>
        /// 建立 RegisterModel
        /// </summary>
        private static RegisterModel CreateRegister(int address, string name, FieldModel[] fields, uint size = 8)
        {
            var register = new RegisterModel
            {
                AddressOffset = unchecked((uint)address),
                Name = name,
                DisplayName = name,
                Size = size, // Use parameter
                Fields = new List<FieldModel>(fields)
            };

            return register;
        }

        /// <summary>
        /// 建立 FieldModel
        /// </summary>
        private static FieldModel CreateField(string name, int startBit, int bitWidth, List<object?>? itemList = null)
        {
            return new FieldModel
            {
                Name = name,
                BitOffset = startBit,
                BitWidth = bitWidth,
                Options = itemList?.ToArray(),
                ItemList = itemList
            };
        }

        /// <summary>
        /// 建立包含完整 Speed Curve 配置的 ChipInfo
        /// </summary>
        public static ChipModel CreateFullSpeedCurveChipModel()
        {
            // TODO: 擴展為包含 Xp1~Xp3, Yp1~Yp3, Rp1~Rp3 的完整定義
            // 這裡先回傳基本版本
            return CreateMinimalM8322ChipModel();
        }

        // /// <summary>
        // /// 建立測試用的 PeripheralViewModel (需要 RegisterTree)
        // /// </summary>
        // public static PeripheralViewModel CreateTestPeripheralViewModel(ChipInfo chipInfo)
        // {
        //     var peripheral = chipInfo.Peripherals[0];
        //     // 注意: PeripheralViewModel 需要 ILogger
        //     // 這裡回傳 PeripheralModel，實際使用時需要轉換
        //     return null!; // TODO: 實作完整的 ViewModel 建構邏輯
        // }

        // TODO: 實作 ViewModel 建構方法
        // 注意: 專案中沒有 PeripheralViewModel，改用 RegisterTree 相關類別
    }
}
