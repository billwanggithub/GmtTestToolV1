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
        [ObservableProperty] private object? _rpmSettingOpenLoopSelectedIndex;
        [ObservableProperty] private object? _rpmSettingCloseLoopSelectedIndex;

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
            attributes["RpmSettingOpenLoopSelectedIndex"] = RpmSettingOpenLoopSelectedIndex;
            attributes["RpmSettingCloseLoopSelectedIndex"] = RpmSettingCloseLoopSelectedIndex;
            return attributes;
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);

            if (attributes.TryGetValue("RpmSettingOpenLoopSelectedIndex", out var openLoop) && openLoop != null)
            {
                RpmSettingOpenLoopSelectedIndex = Convert.ToInt32(openLoop);
            }

            if (attributes.TryGetValue("RpmSettingCloseLoopSelectedIndex", out var closeLoop) && closeLoop != null)
            {
                RpmSettingCloseLoopSelectedIndex = Convert.ToInt32(closeLoop);
            }
        }
    }
}
