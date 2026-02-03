using System;
using System.ComponentModel;

namespace GmtTestTool.Services.Interfaces;

/// <summary>
/// 語言選項
/// Language options for the application
/// </summary>
public enum Language
{
    /// <summary>English</summary>
    English = 0,

    /// <summary>繁體中文 (Traditional Chinese)</summary>
    TraditionalChinese = 1,

    /// <summary>简体中文 (Simplified Chinese) - Default</summary>
    SimplifiedChinese = 2
}

/// <summary>
/// 語言服務介面 - 管理應用程式的多語言支援
/// Language service interface - Manages application multilingual support
/// </summary>
public interface ILanguageService : INotifyPropertyChanged
{
    /// <summary>
    /// 當前選擇的語言
    /// Currently selected language
    /// </summary>
    Language CurrentLanguage { get; set; }

    /// <summary>
    /// 語言變更事件 - 用於通知 UI 刷新
    /// Language changed event - Used to notify UI to refresh
    /// </summary>
    event EventHandler? LanguageChanged;

    /// <summary>
    /// 取得本地化字串
    /// Get localized string by key
    /// </summary>
    /// <param name="key">資源鍵值 (Resource key)</param>
    /// <returns>本地化字串 (Localized string)</returns>
    string GetString(string key);

    /// <summary>
    /// 取得格式化的本地化字串
    /// Get formatted localized string with parameters
    /// </summary>
    /// <param name="key">資源鍵值 (Resource key)</param>
    /// <param name="args">格式化參數 (Format arguments)</param>
    /// <returns>格式化的本地化字串 (Formatted localized string)</returns>
    string GetString(string key, params object[] args);

    /// <summary>
    /// 切換語言
    /// Switch to specified language
    /// </summary>
    /// <param name="language">目標語言 (Target language)</param>
    void SwitchLanguage(Language language);

    /// <summary>
    /// 取得語言的顯示名稱
    /// Get display name for a language
    /// </summary>
    /// <param name="language">語言 (Language)</param>
    /// <returns>顯示名稱 (Display name)</returns>
    string GetLanguageDisplayName(Language language);
}
