using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.TaggedFields;

/// <summary>
/// 負責管理並監控特定 Tag 的欄位，並在值變更時執行對應動作
/// </summary>
public partial class TaggedFieldsViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly Dictionary<string, Action<FieldModel>> _tagActions = new();

    /// <summary>
    /// 被監控的欄位集合 (使用 RegisterItemViewModel 以支援 DataTemplate)
    /// </summary>
    public ObservableCollection<RegisterItemViewModel> MonitoredFields { get; } = new();

    /// <summary>
    /// 建構函式
    /// </summary>
    public TaggedFieldsViewModel(ILogger logger)
    {
        _logger = logger;

        // 設計時資料 (只在 Designer 中使用)
        if (DesignerProperties.GetIsInDesignMode(new System.Windows.DependencyObject()))
        {
            // 建立範例欄位用於預覽
            for (int i = 0; i < 100; i++)
            {
                var dummyField = new FieldModel
                {
                    Name = $"範例欄位 {i + 1}",
                    Description = $"這是第 {i + 1} 個設計時預覽欄位",
                    NumericValue = (uint)(i * 10),
                    BitOffset = 0,
                    BitWidth = 8,
                    Tag = $"DEMO_TAG_{i}"
                };

                var dummyRegister = new RegisterModel
                {
                    Name = $"範例暫存器 {i + 1}",
                    AddressOffset = (uint)(0x1000 + i * 4),
                    Value = (uint)(0x12345678 + i)
                };

                MonitoredFields.Add(RegisterItemViewModel.FromField(dummyField, dummyRegister, _logger));
            }
        }
    }

    /// <summary>
    /// 註冊特定 Tag 的處理動作
    /// </summary>
    /// <param name="tag">目標 Tag</param>
    /// <param name="action">當該 Tag 的欄位值變更時要執行的動作</param>
    public void RegisterAction(string tag, Action<FieldModel> action)
    {
        if (_tagActions.ContainsKey(tag))
        {
            _tagActions[tag] = action;
        }
        else
        {
            _tagActions.Add(tag, action);
        }
        _logger.Debug($"已註冊 Tag '{tag}' 的處理動作");
    }

    /// <summary>
    /// 根據 Tags 載入欄位並開始監控
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構來源</param>
    /// <param name="tags">要監控的 Tags 列表</param>
    public void LoadFields(IEnumerable<RegisterItemViewModel> registerTree, IEnumerable<string> tags)
    {
        // 先清除舊的監控
        foreach (var item in MonitoredFields)
        {
            if (item.Field != null)
            {
                item.Field.PropertyChanged -= OnFieldPropertyChanged;
            }
        }
        MonitoredFields.Clear();

        foreach (var tag in tags)
        {
            var fieldItems = RegisterLookupHelper.FindFieldViewModelsByTag(registerTree, tag);
            foreach (var item in fieldItems)
            {
                if (!MonitoredFields.Contains(item) && item.Field != null)
                {
                    MonitoredFields.Add(item);
                    item.Field.PropertyChanged += OnFieldPropertyChanged;
                    _logger.Debug($"已加入監控欄位: {item.Field.Name} (Tag: {item.Field.Tag})");
                }
            }
        }
    }

    /// <summary>
    /// 當被監控的欄位屬性變更時觸發
    /// </summary>
    private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is FieldModel field && 
            (e.PropertyName == nameof(FieldModel.Value) || e.PropertyName == nameof(FieldModel.NumericValue)))
        {
            // 檢查是否有對應此 Tag 的動作
            if (!string.IsNullOrEmpty(field.Tag) && _tagActions.TryGetValue(field.Tag, out var action))
            {
                try
                {
                    action(field);
                }
                catch (Exception ex)
                {
                    _logger.Error($"執行 Tag '{field.Tag}' (欄位 {field.Name}) 的動作時發生錯誤: {ex.Message}");
                }
            }
        }
    }

    /// <summary>
    /// 清除所有資源
    /// </summary>
    public void Cleanup()
    {
        foreach (var item in MonitoredFields)
        {
            if (item.Field != null)
            {
                item.Field.PropertyChanged -= OnFieldPropertyChanged;
            }
        }
        MonitoredFields.Clear();
        _tagActions.Clear();
    }
}