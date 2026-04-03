using Microsoft.AspNetCore.SignalR;
using OpenStream.Api.Metrics;

namespace OpenStream.Api.Hubs;

public sealed class GatewayHub : Hub
{
    private readonly GatewayMetrics _metrics;
    private readonly ILogger<GatewayHub> _logger;

    public GatewayHub(GatewayMetrics metrics, ILogger<GatewayHub> logger)
    {
        _metrics = metrics;
        _logger = logger;
    }

    public override Task OnConnectedAsync()
    {
        _metrics.ConnectionsActive.Inc();
        _logger.LogInformation("Client connected: {ConnectionId}", Context.ConnectionId);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _metrics.ConnectionsActive.Dec();
        _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    public async Task Subscribe(string topic)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, topic);
        _logger.LogInformation("Client {ConnectionId} subscribed to topic '{Topic}'", Context.ConnectionId, topic);
    }

    public async Task Unsubscribe(string topic)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, topic);
        _logger.LogInformation("Client {ConnectionId} unsubscribed from topic '{Topic}'", Context.ConnectionId, topic);
    }
}
