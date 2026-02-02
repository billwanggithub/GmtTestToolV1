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

        public VoltageControlHelper(string name, decimal baseVoltage, decimal stepSize)
        {
            Name = name;
            BaseVoltage = baseVoltage;
            StepSize = stepSize;
        }

        /// <summary>
        /// 生成電壓下拉選單列表
        /// </summary>
        public List<decimal> GenerateItemList(int totalSteps = 1024)
        {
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

            int lsb = (int)(Lsb.Register.Value & 0x03);
            int msb = (int)(Msb.Register.Value & 0xFF);
            return (msb << 2) | lsb;
        }

        /// <summary>
        /// 更新暫存器值（分割為 LSB 和 MSB）
        /// </summary>
        public void UpdateRegisters(int value, bool isInitializing)
        {
            if (Lsb?.Register == null || Msb?.Register == null) return;
            if (isInitializing) return;

            // 保留 LSB 暫存器的其他位元（bits 7:2），僅更新 bits [1:0]
            Lsb.Register.Value = (Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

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
