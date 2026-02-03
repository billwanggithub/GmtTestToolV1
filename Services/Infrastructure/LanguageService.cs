using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Services.Interfaces;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// 語言服務實作 - 管理應用程式的多語言支援
/// Language service implementation - Manages application multilingual support
///
/// 功能 (Features):
/// - 支援英文、繁體中文、簡體中文 (Supports English, Traditional Chinese, Simplified Chinese)
/// - Registry 持久化語言偏好 (Persists language preference to registry)
/// - 動態切換 ResourceDictionary (Dynamically switches ResourceDictionary)
/// - 事件通知 UI 更新 (Event-based UI notification)
/// </summary>
public partial class LanguageService : ObservableObject, ILanguageService
{
    private const string RegistryKey = "Language";
    private const string DefaultLanguageResourcePath = "Resources/Languages/Strings.zh-CN.xaml";

    private readonly IRegistryCacheService _registryCache;
    private readonly ILogger _logger;

    [ObservableProperty]
    private Language _currentLanguage;

    // Cache for loaded string resources (for GetString method)
    private Dictionary<string, string> _stringCache = new();

    /// <summary>
    /// 語言變更事件
    /// Language changed event
    /// </summary>
    public event EventHandler? LanguageChanged;

    public LanguageService(IRegistryCacheService registryCache, ILogger logger)
    {
        _registryCache = registryCache;
        _logger = logger;

        // Load language preference from registry (default: SimplifiedChinese)
        int langInt = _registryCache.GetValue(RegistryKey, (int)Language.SimplifiedChinese);
        _currentLanguage = (Language)langInt;

        // Load the initial language resource dictionary
        LoadLanguageResourceDictionary(_currentLanguage);

        _logger.Information($"[LanguageService] 初始化完成，當前語言: {GetLanguageDisplayName(_currentLanguage)}");
    }

    /// <summary>
    /// 當語言屬性變更時觸發
    /// Triggered when CurrentLanguage property changes
    /// </summary>
    partial void OnCurrentLanguageChanged(Language value)
    {
        // Save to registry
        _registryCache.SetValue(RegistryKey, (int)value);

        // Reload resource dictionary
        LoadLanguageResourceDictionary(value);

        // Notify listeners
        LanguageChanged?.Invoke(this, EventArgs.Empty);

        _logger.Information($"[LanguageService] 語言已切換: {GetLanguageDisplayName(value)}");
    }

    /// <summary>
    /// 載入語言資源字典
    /// Load language resource dictionary
    /// </summary>
    private void LoadLanguageResourceDictionary(Language language)
    {
        try
        {
            // Remove old language dictionary
            var oldDict = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source?.OriginalString.Contains("/Languages/Strings.") == true);

            if (oldDict != null)
            {
                Application.Current.Resources.MergedDictionaries.Remove(oldDict);
                System.Diagnostics.Debug.WriteLine($"[LanguageService] 移除舊語言字典: {oldDict.Source}");
            }

            // Determine new resource path
            string resourcePath = language switch
            {
                Language.English => "Resources/Languages/Strings.en-US.xaml",
                Language.TraditionalChinese => "Resources/Languages/Strings.zh-TW.xaml",
                Language.SimplifiedChinese => "Resources/Languages/Strings.zh-CN.xaml",
                _ => DefaultLanguageResourcePath
            };

            // Load new language dictionary using pack URI
            var packUri = new Uri($"pack://application:,,,/{resourcePath}", UriKind.Absolute);
            var newDict = new ResourceDictionary
            {
                Source = packUri
            };

            Application.Current.Resources.MergedDictionaries.Add(newDict);

            // Update string cache for code-behind access
            UpdateStringCache(newDict);

            System.Diagnostics.Debug.WriteLine($"[LanguageService] 已載入語言字典: {resourcePath}");
        }
        catch (Exception ex)
        {
            _logger.Exception($"[LanguageService] 載入語言資源失敗: {language}", ex);

            // Fallback to default language if error occurs
            if (language != Language.SimplifiedChinese)
            {
                _logger.Warning($"[LanguageService] 回退至預設語言 (Simplified Chinese)");
                LoadLanguageResourceDictionary(Language.SimplifiedChinese);
            }
        }
    }

    /// <summary>
    /// 更新字串快取 (用於 GetString 方法)
    /// Update string cache (for GetString method)
    /// </summary>
    private void UpdateStringCache(ResourceDictionary dictionary)
    {
        _stringCache.Clear();

        foreach (var key in dictionary.Keys)
        {
            if (key is string stringKey && dictionary[key] is string stringValue)
            {
                _stringCache[stringKey] = stringValue;
            }
        }

        System.Diagnostics.Debug.WriteLine($"[LanguageService] 字串快取已更新: {_stringCache.Count} 項");
    }

    /// <summary>
    /// 取得本地化字串
    /// Get localized string by key
    /// </summary>
    public string GetString(string key)
    {
        // Try to get from cache first
        if (_stringCache.TryGetValue(key, out var cachedValue))
        {
            return cachedValue;
        }

        // Try to get from Application.Current.Resources (fallback)
        if (Application.Current.Resources[key] is string resourceValue)
        {
            return resourceValue;
        }

        // If not found, log warning and return placeholder
        _logger.Warning($"[LanguageService] 找不到翻譯鍵: {key}");
        return $"[{key}]";
    }

    /// <summary>
    /// 取得格式化的本地化字串
    /// Get formatted localized string with parameters
    /// </summary>
    public string GetString(string key, params object[] args)
    {
        string template = GetString(key);

        try
        {
            return string.Format(template, args);
        }
        catch (FormatException ex)
        {
            _logger.Exception($"[LanguageService] 字串格式化失敗: {key}", ex);
            return template; // Return unformatted string as fallback
        }
    }

    /// <summary>
    /// 切換語言
    /// Switch to specified language
    /// </summary>
    public void SwitchLanguage(Language language)
    {
        CurrentLanguage = language;
    }

    /// <summary>
    /// 取得語言的顯示名稱
    /// Get display name for a language
    /// </summary>
    public string GetLanguageDisplayName(Language language)
    {
        return language switch
        {
            Language.English => "English",
            Language.TraditionalChinese => "繁體中文",
            Language.SimplifiedChinese => "简体中文",
            _ => "Unknown"
        };
    }
}
