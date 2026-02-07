using GmtTestTool.ViewModels;
using GmtTestTool.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GmtTestTool.Helpers
{
    /// <summary>
    /// 電壓控制輔助類別，處理雙暫存器（LSB/MSB）的電壓控制邏輯
    /// </summary>
    public class VoltageControlHelper
    {
        public RegisterItemViewModel? Lsb { get; set; }
        public RegisterItemViewModel? Msb { get; set; }
        public decimal BaseVoltage { get; }
        public decimal StepSize { get; }
        public string Name { get; }
        public int LsbBits { get; }

        public VoltageControlHelper(string name, decimal baseVoltage, decimal stepSize, int lsbBits = 2)
        {
            Name = name;
            BaseVoltage = baseVoltage;
            StepSize = stepSize;
            LsbBits = lsbBits;
        }

        /// <summary>
        /// 生成電壓下拉選單列表
        /// </summary>
        public List<decimal> GenerateItemList(int totalSteps = -1)
        {
            if (totalSteps < 0)
                totalSteps = 256 << LsbBits; // 2-bit LSB → 1024, 1-bit LSB → 512

            return Enumerable.Range(0, totalSteps)
                .Select(i => Math.Round(i * StepSize + BaseVoltage, 3))
                .ToList();
        }

        /// <summary>
        /// 從暫存器同步當前值
        /// </summary>
        public int SyncFromRegisters()
        {
            if (Lsb?.Register == null || Msb?.Register == null) return 0;

            uint lsbMask = (1u << LsbBits) - 1; // 2-bit → 0x03, 1-bit → 0x01
            int lsb = (int)(Lsb.Register.Value & lsbMask);
            int msb = (int)(Msb.Register.Value & 0xFF);
            return (msb << LsbBits) | lsb;
        }

        /// <summary>
        /// 更新暫存器值（分割為 LSB 和 MSB）
        /// </summary>
        public void UpdateRegisters(int value, bool isInitializing)
        {
            if (Lsb?.Register == null || Msb?.Register == null) return;
            if (isInitializing) return;

            uint lsbMask = (1u << LsbBits) - 1; // 2-bit → 0x03, 1-bit → 0x01
            uint preserveMask = ~lsbMask & 0xFFu;
            Lsb.Register.Value = (Lsb.Register.Value & preserveMask) | (uint)(value & lsbMask);
            Msb.Register.Value = (uint)((value >> LsbBits) & 0xFFu);

            // 標記變更以支援視覺化追蹤
            Lsb.CheckValueChange();
            Msb.CheckValueChange();
        }

        /// <summary>
        /// 訂閱暫存器變更事件
        /// </summary>
        public void SubscribeToChanges(Action syncAction)
        {
            if (Lsb?.Register != null)
            {
                Lsb.Register.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(RegisterModel.Value))
                        syncAction();
                };
            }

            if (Msb?.Register != null)
            {
                Msb.Register.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(RegisterModel.Value))
                        syncAction();
                };
            }
        }

        /// <summary>
        /// 讀取雙暫存器
        /// </summary>
        public async System.Threading.Tasks.Task ReadAsync()
        {
            if (Lsb != null && Lsb.ReadRegisterCommand.CanExecute(null))
                await Lsb.ReadRegisterCommand.ExecuteAsync(null);

            if (Msb != null && Msb.ReadRegisterCommand.CanExecute(null))
                await Msb.ReadRegisterCommand.ExecuteAsync(null);
        }

        /// <summary>
        /// 寫入雙暫存器
        /// </summary>
        public async System.Threading.Tasks.Task WriteAsync()
        {
            if (Lsb != null && Lsb.WriteRegisterCommand.CanExecute(null))
                await Lsb.WriteRegisterCommand.ExecuteAsync(null);

            if (Msb != null && Msb.WriteRegisterCommand.CanExecute(null))
                await Msb.WriteRegisterCommand.ExecuteAsync(null);
        }
    }
}
