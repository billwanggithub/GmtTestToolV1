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

        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            // 儲存前檢查是否已設定
            if (RpmSettingOpenLoopSelectedIndex == null || RpmSettingCloseLoopSelectedIndex == null)
            {
                CustomMessageBox.Show("提醒：RPM 選項（Open/Close Loop）尚未選擇，將以空值儲存。", "資料不完整", MsgBoxButton.OK, MsgBoxImage.Warning);
            }

            var attributes = base.GetExtendedAttributes();
            // 直接儲存，若為 null 則在 JSON 中會呈現為 null
            attributes["RpmSettingOpenLoopSelectedIndex"] = RpmSettingOpenLoopSelectedIndex;
            attributes["RpmSettingCloseLoopSelectedIndex"] = RpmSettingCloseLoopSelectedIndex;
            return attributes;
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);

            bool isDataMissing = false;

            if (attributes.TryGetValue("RpmSettingOpenLoopSelectedIndex", out var openLoop))
            {
                RpmSettingOpenLoopSelectedIndex = openLoop != null ? Convert.ToInt32(openLoop) : null;
                if (RpmSettingOpenLoopSelectedIndex == null) isDataMissing = true;
            }
            else
            {
                isDataMissing = true;
            }

            if (attributes.TryGetValue("RpmSettingCloseLoopSelectedIndex", out var closeLoop))
            {
                RpmSettingCloseLoopSelectedIndex = closeLoop != null ? Convert.ToInt32(closeLoop) : null;
                if (RpmSettingCloseLoopSelectedIndex == null) isDataMissing = true;
            }
            else
            {
                isDataMissing = true;
            }

            // 載入後檢查是否遺失資料
            if (isDataMissing)
            {
                CustomMessageBox.Show("提醒：載入的配置檔案中不包含 RPM 選項設定。", "載入提示", MsgBoxButton.OK, MsgBoxImage.Information);
            }
        }
    }
}
