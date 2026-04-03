using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Testcontainers.Redis;

namespace OpenStream.Tests.Integration;

/// <summary>
/// Proves the Redis backplane delivers events across two independent API instances.
///
/// Architecture:
///   [Client] ──WebSocket──► [InstanceA TestServer]
///                                     │
///                               Redis backplane
///                                     │
///   [HTTP POST] ─────────────────► [InstanceB TestServer]
///
/// The client subscribes on InstanceA. The POST hits InstanceB.
/// The Redis pub/sub backplane must relay the SignalR message to InstanceA.
/// </summary>
[Collection("CrossInstance")]
public sealed class CrossInstanceDeliveryTests : IAsyncLifetime
{
    private const string ValidApiKey = "integration-test-key";
    private const string TestTopic = "draws";

    private RedisContainer _redis = null!;
    private WebApplicationFactory<Program> _factoryA = null!;
    private WebApplicationFactory<Program> _factoryB = null!;

    public async Task InitializeAsync()
    {
        // Start a real Redis container
        _redis = new RedisBuilder()
            .WithImage("redis:7.4-alpine")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(6379))
            .Build();

        await _redis.StartAsync();

        var redisCs = _redis.GetConnectionString();

        _factoryA = CreateFactory(redisCs);
        _factoryB = CreateFactory(redisCs);
    }

    private static WebApplicationFactory<Program> CreateFactory(string redisCs) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Gateway:ApiKey", ValidApiKey);
            builder.UseSetting("Gateway:RedisConnectionString", redisCs);
            builder.UseSetting("Gateway:AllowedOrigins:0", "http://localhost");
        });

    [Fact]
    public async Task EventPostedToInstanceB_IsReceivedByClientOnInstanceA()
    {
        // ---------------------------------------------------------------
        // Build a SignalR HubConnection that uses InstanceA's TestServer
        // ---------------------------------------------------------------
        var serverA = _factoryA.Server;

        var hubConnection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/gateway", opts =>
            {
                // Wire the SignalR HTTP transport through InstanceA's in-memory TestServer
                opts.HttpMessageHandlerFactory = _ => serverA.CreateHandler();
            })
            .Build();

        var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubConnection.On<object>("DrawResult", payload =>
        {
            tcs.TrySetResult(payload);
        });

        await hubConnection.StartAsync();
        await hubConnection.InvokeAsync("Subscribe", TestTopic);

        // Allow SignalR group subscription to propagate through Redis
        await Task.Delay(300);

        // ---------------------------------------------------------------
        // POST to InstanceB
        // ---------------------------------------------------------------
        var clientB = _factoryB.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/publish")
        {
            Content = JsonContent.Create(new
            {
                topic = TestTopic,
                eventName = "DrawResult",
                data = new { number = 42, drawDate = "2026-04-03" }
            })
        };
        request.Headers.Add("X-Api-Key", ValidApiKey);

        var response = await clientB.SendAsync(request);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Accepted);

        // ---------------------------------------------------------------
        // Assert client on InstanceA receives the event within 5 seconds
        // ---------------------------------------------------------------
        var completed = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        completed.Should().Be(tcs.Task, "Redis backplane must deliver the event cross-instance");

        tcs.Task.Result.Should().NotBeNull();

        await hubConnection.StopAsync();
    }

    [Fact]
    public async Task ClientSubscribedToDifferentTopic_DoesNotReceiveEvent()
    {
        var serverA = _factoryA.Server;

        var hubConnection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/gateway", opts =>
            {
                opts.HttpMessageHandlerFactory = _ => serverA.CreateHandler();
            })
            .Build();

        var received = false;
        hubConnection.On<object>("DrawResult", _ => received = true);

        await hubConnection.StartAsync();
        await hubConnection.InvokeAsync("Subscribe", "scores");  // different topic

        await Task.Delay(200);

        var clientB = _factoryB.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/publish")
        {
            Content = JsonContent.Create(new
            {
                topic = TestTopic,   // "draws" — client is on "scores"
                eventName = "DrawResult",
                data = new { }
            })
        };
        request.Headers.Add("X-Api-Key", ValidApiKey);

        await clientB.SendAsync(request);
        await Task.Delay(500);  // give it time to NOT arrive

        received.Should().BeFalse("client subscribed to 'scores' must not receive 'draws' events");

        await hubConnection.StopAsync();
    }

    public async Task DisposeAsync()
    {
        await _factoryA.DisposeAsync();
        await _factoryB.DisposeAsync();
        await _redis.DisposeAsync();
    }
}
