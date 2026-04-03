using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OpenStream.Api.Hubs;
using OpenStream.Api.Metrics;

namespace OpenStream.Tests.Unit;

public sealed class GatewayHubTests
{
    private readonly GatewayMetrics _metrics = new();
    private readonly ILogger<GatewayHub> _logger = NullLogger<GatewayHub>.Instance;

    private GatewayHub CreateHub(out IGroupManager groups, out HubCallerContext context)
    {
        groups = Substitute.For<IGroupManager>();
        context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("conn-1");

        var clients = Substitute.For<IHubCallerClients>();
        var hub = new GatewayHub(_metrics, _logger)
        {
            Groups = groups,
            Clients = clients,
            Context = context
        };
        return hub;
    }

    [Fact]
    public async Task Subscribe_AddsConnectionToGroup()
    {
        var hub = CreateHub(out var groups, out var ctx);

        await hub.Subscribe("draws");

        await groups.Received(1).AddToGroupAsync("conn-1", "draws", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unsubscribe_RemovesConnectionFromGroup()
    {
        var hub = CreateHub(out var groups, out var ctx);

        await hub.Unsubscribe("draws");

        await groups.Received(1).RemoveFromGroupAsync("conn-1", "draws", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnConnected_IncrementsActiveConnectionsGauge()
    {
        var hub = CreateHub(out _, out _);
        var before = _metrics.ConnectionsActive.Value;

        await hub.OnConnectedAsync();

        _metrics.ConnectionsActive.Value.Should().Be(before + 1);
    }

    [Fact]
    public async Task OnDisconnected_DecrementsActiveConnectionsGauge()
    {
        var hub = CreateHub(out _, out _);
        await hub.OnConnectedAsync();   // bring to 1
        var after = _metrics.ConnectionsActive.Value;

        await hub.OnDisconnectedAsync(null);

        _metrics.ConnectionsActive.Value.Should().Be(after - 1);
    }

    [Fact]
    public async Task Subscribe_MultipleTopics_AddsConnectionToEachGroup()
    {
        var hub = CreateHub(out var groups, out _);

        await hub.Subscribe("draws");
        await hub.Subscribe("scores");

        await groups.Received(1).AddToGroupAsync("conn-1", "draws", Arg.Any<CancellationToken>());
        await groups.Received(1).AddToGroupAsync("conn-1", "scores", Arg.Any<CancellationToken>());
    }
}
