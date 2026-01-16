using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// Interface for the SpeedCurve web synchronization service.
/// </summary>
public interface ISpeedCurveWebService : IDisposable
{
    /// <summary>
    /// Start the SignalR server on the specified port.
    /// </summary>
    Task StartAsync(int port = 5050);

    /// <summary>
    /// Stop the SignalR server.
    /// </summary>
    Task StopAsync();

    /// <summary>
    /// Whether the server is currently running.
    /// </summary>
    bool IsRunning { get; }
    
    /// <summary>
    /// Whether any HTML clients are currently connected.
    /// </summary>
    bool HasClients { get; }

    /// <summary>
    /// The server URL (e.g., "http://localhost:5050").
    /// </summary>
    string ServerUrl { get; }

    /// <summary>
    /// Broadcast a single field update to all connected HTML clients.
    /// </summary>
    void BroadcastFieldUpdate(string fieldId, object? value);

    /// <summary>
    /// Broadcast full state to all connected HTML clients.
    /// </summary>
    void BroadcastFullState(IDictionary<string, object?> fields);

    /// <summary>
    /// Event fired when an HTML client updates a field.
    /// </summary>
    event Action<string, object?>? OnFieldUpdateReceived;

    /// <summary>
    /// Event fired when a client requests the full state (e.g., on connection).
    /// </summary>
    event Action? OnFullStateRequested;

    /// <summary>
    /// Open the HTML page in the default browser.
    /// </summary>
    void OpenInBrowser();
}

/// <summary>
/// Service that manages the embedded Kestrel server for SignalR WebSocket communication.
/// </summary>
public class SpeedCurveWebService : ISpeedCurveWebService
{
    private readonly ILogger _logger;
    private WebApplication? _app;
    private IHubContext<SpeedCurveHub>? _hubContext;
    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private int _port = 5050;
    private bool _isDisposed;
    private int _connectedClients = 0;

    public bool IsRunning => _app != null;
    public bool HasClients => _connectedClients > 0;
    public string ServerUrl => $"http://localhost:{_port}";

    public event Action<string, object?>? OnFieldUpdateReceived;
    public event Action? OnFullStateRequested;

    public SpeedCurveWebService(ILogger logger)
    {
        _logger = logger;
    }

    public async Task StartAsync(int port = 5050)
    {
        if (IsRunning)
        {
            _logger.Warning("[SpeedCurveWebService] Server is already running.");
            return;
        }

        _port = port;
        _cts = new CancellationTokenSource();

        try
        {
            var builder = WebApplication.CreateBuilder();

            // Configure Kestrel to use the specified port
            builder.WebHost.UseUrls(ServerUrl);

            // Add SignalR services with shorter timeout for faster disconnect detection
            builder.Services.AddSignalR(options =>
            {
                options.ClientTimeoutInterval = TimeSpan.FromSeconds(10); // 客戶端超時（預設 30 秒）
                options.KeepAliveInterval = TimeSpan.FromSeconds(5);      // 心跳間隔（預設 15 秒）
                options.HandshakeTimeout = TimeSpan.FromSeconds(5);        // 握手超時
            });
            builder.Services.AddSingleton(_logger);
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAll",
                    builder => builder.AllowAnyOrigin()
                                      .AllowAnyMethod()
                                      .AllowAnyHeader());
            });

            _app = builder.Build();

            // Enable CORS
            _app.UseCors("AllowAll");

            // Enable static files from wwwroot
            var wwwrootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");
            if (Directory.Exists(wwwrootPath))
            {
                _app.UseDefaultFiles();
                _app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(wwwrootPath),
                    RequestPath = "",
                    OnPrepareResponse = ctx =>
                    {
                        ctx.Context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
                        ctx.Context.Response.Headers["Pragma"] = "no-cache";
                        ctx.Context.Response.Headers["Expires"] = "0";
                    }
                });
            }
            else
            {
                _logger.Warning($"[SpeedCurveWebService] wwwroot not found at: {wwwrootPath}");
            }

            // Map SignalR hub
            _app.MapHub<SpeedCurveHub>("/speedcurvehub");

            // Register callback for field updates from HTML
            SpeedCurveHub.RegisterFieldUpdateCallback((fieldId, value) =>
            {
                OnFieldUpdateReceived?.Invoke(fieldId, value);
            });

            // Register callbacks for connection tracking
            SpeedCurveHub.RegisterConnectionCallbacks(
                onConnected: (id) => 
                {
                    Interlocked.Increment(ref _connectedClients);
                    _logger.Information($"[SpeedCurveWebService] Client count: {_connectedClients}");
                },
                onDisconnected: (id) => 
                {
                    Interlocked.Decrement(ref _connectedClients);
                    _logger.Information($"[SpeedCurveWebService] Client count: {_connectedClients}");
                }
            );

            // Register callback for full state request
            SpeedCurveHub.RegisterRequestCallback((id) =>
            {
                OnFullStateRequested?.Invoke();
            });

            // Start the server (awaiting ensures we catch port conflicts immediately)
            await _app.StartAsync(_cts.Token);
            
            // Get hub context for broadcasting
            _hubContext = _app.Services.GetService<IHubContext<SpeedCurveHub>>();

            _logger.Information($"[SpeedCurveWebService] Server started at {ServerUrl}");
        }
        catch (Exception ex)
        {
            _logger.Error($"[SpeedCurveWebService] Failed to start server: {ex.Message}");
            await StopAsync(); // Cleanup on failure
            throw;
        }
    }

    public async Task StopAsync()
    {
        if (_app != null)
        {
            try
            {
                _logger.Information("[SpeedCurveWebService] Stopping server...");
                
                // Stop the app
                await _app.StopAsync();
                await _app.DisposeAsync();
                
                _app = null;
                _hubContext = null;
                _cts?.Dispose();
                _cts = null;
                _runTask = null; // No longer used, but kept for cleanup compatibility

                _logger.Information("[SpeedCurveWebService] Server stopped.");
            }
            catch (Exception ex)
            {
                _logger.Error($"[SpeedCurveWebService] Error stopping server: {ex.Message}");
            }
        }
    }

    public void BroadcastFieldUpdate(string fieldId, object? value)
    {
        if (_hubContext == null)
        {
            _logger.Warning("[SpeedCurveWebService] Cannot broadcast - server not running.");
            return;
        }

        try
        {
            _hubContext.Clients.All.SendAsync("FieldUpdated", fieldId, value);
            _logger.Debug($"[SpeedCurveWebService] Broadcast: {fieldId} = {value}");
        }
        catch (Exception ex)
        {
            _logger.Error($"[SpeedCurveWebService] Broadcast error: {ex.Message}");
        }
    }

    public void BroadcastFullState(IDictionary<string, object?> fields)
    {
        if (_hubContext == null)
        {
            _logger.Warning("[SpeedCurveWebService] Cannot broadcast - server not running.");
            return;
        }

        try
        {
            _hubContext.Clients.All.SendAsync("FullStateUpdated", fields);
            _logger.Information($"[SpeedCurveWebService] Broadcast full state ({fields.Count} fields)");
        }
        catch (Exception ex)
        {
            _logger.Error($"[SpeedCurveWebService] Broadcast error: {ex.Message}");
        }
    }

    public void OpenInBrowser()
    {
        if (HasClients)
        {
            _logger.Warning("[SpeedCurveWebService] Browser already open (client connected). Skipping launch.");
            return;
        }

        if (!IsRunning)
        {
            _logger.Warning("[SpeedCurveWebService] Cannot open browser - server not running.");
            return;
        }

        var url = $"{ServerUrl}/speedcurve.html";
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            _logger.Information($"[SpeedCurveWebService] Opened browser: {url}");
        }
        catch (Exception ex)
        {
            _logger.Error($"[SpeedCurveWebService] Failed to open browser: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        try
        {
            // Run on thread pool to avoid deadlocking UI thread if called from OnExit
            // and enforce a timeout so we don't hang the application shutdown
            Task.Run(async () => await StopAsync()).Wait(TimeSpan.FromSeconds(3));
        }
        catch (Exception ex)
        {
            // Keep going, we are exiting anyway
            System.Diagnostics.Debug.WriteLine($"[SpeedCurveWebService] Dispose error: {ex.Message}");
        }

        GC.SuppressFinalize(this);
    }
}
