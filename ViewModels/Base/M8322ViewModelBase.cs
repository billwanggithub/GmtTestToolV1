using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Services;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Base class for the M8322 chip family (BB, BC, CA, etc.).
    /// </summary>
    public abstract partial class M8322ViewModelBase : SpecificChipViewModelBase
    {
        [ObservableProperty] private uint? _rpmSettingOpenLoopSelectedIndex;
        [ObservableProperty] private uint? _rpmSettingCloseLoopSelectedIndex;

        partial void OnRpmSettingCloseLoopSelectedIndexChanged(uint? value)
        {
            OnCloseLoopRpmSelectionChanged();
        }

        partial void OnRpmSettingOpenLoopSelectedIndexChanged(uint? value)
        {
            OnOpenLoopRpmSelectionChanged();
        }

        /// <summary>
        /// 閉環轉速選項變更時觸發，子類別可覆寫以更新 RPM 計算和曲線
        /// </summary>
        protected virtual void OnCloseLoopRpmSelectionChanged() { }

        /// <summary>
        /// 開環轉速選項變更時觸發，子類別可覆寫以更新 FG Ratio 暫存器
        /// </summary>
        protected virtual void OnOpenLoopRpmSelectionChanged() { }

        public override IDictionary<string, string> GetExtendedAttributeDefinitions()
        {
            return new Dictionary<string, string>
            {
                { "RpmSettingOpenLoopSelectedIndex", "Open Loop RPM 選項" },
                { "RpmSettingCloseLoopSelectedIndex", "Close Loop RPM 選項" }
            };
        }

        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            var attributes = base.GetExtendedAttributes();

            var openLoopValue = RpmSettingOpenLoopSelectedIndex;
            var closeLoopValue = RpmSettingCloseLoopSelectedIndex;

            attributes["RpmSettingOpenLoopSelectedIndex"] = openLoopValue;
            attributes["RpmSettingCloseLoopSelectedIndex"] = closeLoopValue;
            return attributes;
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);

            if (attributes.TryGetValue("RpmSettingOpenLoopSelectedIndex", out var openLoop) && openLoop != null)
            {
                RpmSettingOpenLoopSelectedIndex = Convert.ToUInt32(openLoop);
            }

            if (attributes.TryGetValue("RpmSettingCloseLoopSelectedIndex", out var closeLoop) && closeLoop != null)
            {
                RpmSettingCloseLoopSelectedIndex = Convert.ToUInt32(closeLoop);
            }
        }
    }
}
