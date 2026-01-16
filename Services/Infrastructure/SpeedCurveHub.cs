using Microsoft.AspNetCore.SignalR;

namespace GmtTestTool.Services.Infrastructure;

/// <summary>
/// SignalR Hub for bidirectional field synchronization between WPF and HTML clients.
/// </summary>
public class SpeedCurveHub : Hub
{
    private readonly ILogger _logger;
    private static Action<string, object?>? _onFieldUpdateReceived;

    public SpeedCurveHub(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Register callback for field updates from HTML clients.
    /// </summary>
    public static void RegisterFieldUpdateCallback(Action<string, object?> callback)
    {
        _onFieldUpdateReceived = callback;
    }

    /// <summary>
    /// Called when HTML client connects.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        _logger.Information($"[SpeedCurveHub] Client connected: {Context.ConnectionId}");
        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Called when HTML client disconnects.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.Information($"[SpeedCurveHub] Client disconnected: {Context.ConnectionId}");
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Client → Server: Update a field value from HTML.
    /// </summary>
    /// <param name="fieldId">Field identifier (e.g., "Field0800", "Rpm1Setting")</param>
    /// <param name="value">New value (string, number, or null)</param>
    public async Task UpdateField(string fieldId, object? value)
    {
        _logger.Information($"[SpeedCurveHub] Received field update from HTML: {fieldId} = {value}");
        
        // Invoke WPF-side callback
        _onFieldUpdateReceived?.Invoke(fieldId, value);
        
        // Broadcast to other connected clients (if any)
        await Clients.Others.SendAsync("FieldUpdated", fieldId, value);
    }

    /// <summary>
    /// Client → Server: Request full state sync.
    /// </summary>
    public async Task RequestFullState()
    {
        _logger.Debug($"[SpeedCurveHub] Client {Context.ConnectionId} requested full state");
        // This will be handled by SpeedCurveWebService
        await Task.CompletedTask;
    }
}
