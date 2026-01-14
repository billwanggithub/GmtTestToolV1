using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Base class for the M8421 chip family.
    /// </summary>
    public abstract partial class M8421ViewModelBase : SpecificChipViewModelBase
    {
        [ObservableProperty] private int _maxRpmSetting = 8000;
        [ObservableProperty] private int _minRpmSetting = 500;
        [ObservableProperty] private int _ymdIndex = 32;
        [ObservableProperty] private int _xmdIndex = 32;
        [ObservableProperty] private int _protection1Setting = 400;
        [ObservableProperty] private int _protection2Setting = 1000;
        [ObservableProperty] private int _protection3Setting = 0;

        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            var attributes = base.GetExtendedAttributes();
            attributes["MaxRpmSetting"] = MaxRpmSetting;
            attributes["MinRpmSetting"] = MinRpmSetting;
            attributes["YmdIndex"] = YmdIndex;
            attributes["XmdIndex"] = XmdIndex;
            attributes["Protection1Setting"] = Protection1Setting;
            attributes["Protection2Setting"] = Protection2Setting;
            attributes["Protection3Setting"] = Protection3Setting;
            return attributes;
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);

            if (attributes.TryGetValue("MaxRpmSetting", out var maxRpm)) MaxRpmSetting = Convert.ToInt32(maxRpm);
            if (attributes.TryGetValue("MinRpmSetting", out var minRpm)) MinRpmSetting = Convert.ToInt32(minRpm);
            if (attributes.TryGetValue("YmdIndex", out var ymd)) YmdIndex = Convert.ToInt32(ymd);
            if (attributes.TryGetValue("XmdIndex", out var xmd)) XmdIndex = Convert.ToInt32(xmd);
            if (attributes.TryGetValue("Protection1Setting", out var p1)) Protection1Setting = Convert.ToInt32(p1);
            if (attributes.TryGetValue("Protection2Setting", out var p2)) Protection2Setting = Convert.ToInt32(p2);
            if (attributes.TryGetValue("Protection3Setting", out var p3)) Protection3Setting = Convert.ToInt32(p3);
        }
    }
}
