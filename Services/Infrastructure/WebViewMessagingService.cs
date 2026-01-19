using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace GmtTestTool.Services.Infrastructure;

public interface IWebViewMessagingService
{
    /// <summary>
    /// Registers the CoreWebView2 instance to enable communication.
    /// Also subscribes to WebMessageReceived.
    /// </summary>
    void RegisterWebView(CoreWebView2 webView);

    /// <summary>
    /// Unregisters the current WebView instance (e.g. on window close).
    /// </summary>
    void UnregisterWebView();

    /// <summary>
    /// Checks if a WebView is currently registered and ready.
    /// </summary>
    bool IsWebViewReady { get; }

    /// <summary>
    /// Sends a single field update to the WebView.
    /// </summary>
    void BroadcastFieldUpdate(string fieldId, object? value);

    /// <summary>
    /// Sends the full state dictionary to the WebView.
    /// </summary>
    void BroadcastFullState(IDictionary<string, object?> fields);

    /// <summary>
    /// Event fired when the WebView sends a 'updateField' message.
    /// </summary>
    event Action<string, object?>? OnFieldUpdateReceived;

    /// <summary>
    /// Event fired when the WebView sends a 'requestFullState' message.
    /// </summary>
    event Action? OnFullStateRequested;
}

public class WebViewMessagingService : IWebViewMessagingService
{
    private readonly ILogger _logger;
    private CoreWebView2? _webView;

    public bool IsWebViewReady => _webView != null;

    public event Action<string, object?>? OnFieldUpdateReceived;
    public event Action? OnFullStateRequested;

    public WebViewMessagingService(ILogger logger)
    {
        _logger = logger;
    }

    public void RegisterWebView(CoreWebView2 webView)
    {
        if (_webView == webView) return;

        if (_webView != null)
        {
            UnregisterWebView();
        }

        _webView = webView;
        _webView.WebMessageReceived += OnWebMessageReceived;
        _logger.Information("[WebViewMessagingService] WebView registered.");
    }

    public void UnregisterWebView()
    {
        if (_webView != null)
        {
            _webView.WebMessageReceived -= OnWebMessageReceived;
            _webView = null;
            _logger.Information("[WebViewMessagingService] WebView unregistered.");
        }
    }

    public void BroadcastFieldUpdate(string fieldId, object? value)
    {
        if (_webView == null) return;

        try
        {
            var message = new
            {
                type = "FieldUpdated",
                fieldId = fieldId,
                value = value
            };
            string json = JsonSerializer.Serialize(message);
            _webView.PostWebMessageAsJson(json);
            _logger.Debug($"[WebViewMessagingService] Sent Update: {fieldId}={value}");
        }
        catch (Exception ex)
        {
            _logger.Error($"[WebViewMessagingService] Failed to send update: {ex.Message}");
        }
    }

    public void BroadcastFullState(IDictionary<string, object?> fields)
    {
        if (_webView == null) return;

        try
        {
            var message = new
            {
                type = "FullStateUpdated",
                fields = fields
            };
            string json = JsonSerializer.Serialize(message);
            _webView.PostWebMessageAsJson(json);
            _logger.Debug($"[WebViewMessagingService] Sent Full State ({fields.Count} items)");
        }
        catch (Exception ex)
        {
            _logger.Error($"[WebViewMessagingService] Failed to send full state: {ex.Message}");
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            // Message string is expected to be JSON string
            string json = e.WebMessageAsJson;
            // The JSON from PostMessage is usually just the value if raw, or a JSON object stringified.
            // However, WebMessageAsJson returns the actual JSON string representation.
            // Let's assume the JS sends: window.chrome.webview.postMessage({ type: '...', ... })
            
            // Note: WebMessageAsJson is the logical JSON string.
            // If JS calls postMessage({a:1}), WebMessageAsJson = "{\"a\":1}"
            // We need to parse this string to an object/element.
            
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // In some cases (string message), the root might be a string.
            // But we expect an object structure.
            if (root.ValueKind == JsonValueKind.String)
            {
                 // Double encoded? Or just a simple string message?
                 // Let's try parsing again if it looks like JSON, or handle as commands.
                 // For now, assume object structure: { "type": "...", "payload": ... }
                 // Actually, let's verify JS implementation first.
            }

            if (root.TryGetProperty("type", out var typeProp))
            {
                string type = typeProp.GetString() ?? "";
                
                if (type == "updateField")
                {
                    string fieldId = root.GetProperty("fieldId").GetString() ?? "";
                    
                    // Handle value (could be boolean, number, string)
                    object? val = null;
                    var valProp = root.GetProperty("value");
                    switch (valProp.ValueKind)
                    {
                        case JsonValueKind.True: val = true; break;
                        case JsonValueKind.False: val = false; break;
                        case JsonValueKind.Number: val = valProp.GetDouble(); break; // Or smarter usage
                        case JsonValueKind.String: val = valProp.GetString(); break;
                        case JsonValueKind.Null: val = null; break;
                    }
                    
                    // Convert double to int if needed? Or let ViewModel handle conversion.
                    // For safety, let's keep it structurally simple.
                    
                    OnFieldUpdateReceived?.Invoke(fieldId, val);
                }
                else if (type == "requestFullState")
                {
                    OnFullStateRequested?.Invoke();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"[WebViewMessagingService] Error parsing message: {ex.Message}");
        }
    }
}
