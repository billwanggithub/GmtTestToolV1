using System;
using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using GmtTestTool.Services.Infrastructure;
using Microsoft.Extensions.DependencyInjection; // For getting service from App.ServiceProvider if needed, or via Constructor

namespace GmtTestTool.Views.Windows
{
    public partial class WebBrowserWindow : Window
    {
        private readonly IWebViewMessagingService _messagingService;
        private readonly string _targetUrl;

        public WebBrowserWindow(string url, IWebViewMessagingService messagingService)
        {
            InitializeComponent();
            _targetUrl = url;
            _messagingService = messagingService;

            InitializeWebView();
            
            this.Closed += WebBrowserWindow_Closed;
        }

        private async void InitializeWebView()
        {
            try
            {
                // Check for remote debugging flag
                var envOptions = new CoreWebView2EnvironmentOptions();
                
                // Allow debugging if env var is set or debug mode (optional logic)
                 string? debugPort = Environment.GetEnvironmentVariable("WEBVIEW2_REMOTE_DEBUGGING_PORT");
                 if (!string.IsNullOrEmpty(debugPort))
                 {
                     envOptions.AdditionalBrowserArguments = $"--remote-debugging-port={debugPort}";
                 }
                 // Default to 9222 if in Debug build? Or let user set it. 
                 // Let's just use a hardcoded check for development convenience if desired.
#if DEBUG
                 if (string.IsNullOrEmpty(debugPort))
                 {
                     // envOptions.AdditionalBrowserArguments = "--remote-debugging-port=9222"; 
                     // Uncomment above to enable by default in Debug
                 }
#endif

                var env = await CoreWebView2Environment.CreateAsync(null, null, envOptions);

                await MyWebView.EnsureCoreWebView2Async(env);
                
                // Register with service
                _messagingService.RegisterWebView(MyWebView.CoreWebView2);

                MyWebView.Source = new Uri(_targetUrl);
                
                MyWebView.NavigationCompleted += (s, e) =>
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    if (e.IsSuccess)
                    {
                        StatusText.Text = "Ready";
                    }
                    else
                    {
                        StatusText.Text = $"Failed to load: {e.WebErrorStatus}";
                    }
                };
            }
            catch (Exception ex)
            {
                MessageBox.Show($"WebView Initialization Failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "Initialization Failed";
            }
        }

        private void WebBrowserWindow_Closed(object? sender, EventArgs e)
        {
            _messagingService.UnregisterWebView();
            MyWebView.Dispose();
        }
    }
}
