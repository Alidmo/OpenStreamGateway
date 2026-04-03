using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace OpenStream.Tests.Unit;

/// <summary>
/// In-process integration tests for PublishController.
/// No Redis: the hub context is mocked at DI level, proving the API layer behaviour
/// (auth, routing, 202 response) without a real backplane.
/// </summary>
public sealed class PublishEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ValidApiKey = "test-api-key";

    private readonly HttpClient _client;

    public PublishEndpointTests(WebApplicationFactory<Program> factory)
    {
        _client = factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Gateway:ApiKey", ValidApiKey);
                // Disable Redis for unit-level endpoint tests
                builder.UseSetting("Gateway:RedisConnectionString", "");
            })
            .CreateClient();
    }

    [Fact]
    public async Task Publish_WithoutApiKey_Returns401()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/publish", new
        {
            topic = "draws",
            eventName = "DrawResult",
            data = new { number = 42 }
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Publish_WithWrongApiKey_Returns401()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/publish")
        {
            Content = JsonContent.Create(new { topic = "draws", eventName = "DrawResult", data = new { } })
        };
        request.Headers.Add("X-Api-Key", "wrong-key");

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Publish_WithValidKey_Returns202WithTraceId()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/publish")
        {
            Content = JsonContent.Create(new
            {
                topic = "draws",
                eventName = "DrawResult",
                data = new { number = 42 }
            })
        };
        request.Headers.Add("X-Api-Key", ValidApiKey);

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        response.Headers.Should().ContainKey("X-Trace-Id");

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        body.Should().ContainKey("traceId");
        body!["traceId"].Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Publish_WithEmptyTopic_Returns400()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/publish")
        {
            Content = JsonContent.Create(new { topic = "", eventName = "DrawResult", data = new { } })
        };
        request.Headers.Add("X-Api-Key", ValidApiKey);

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task HealthEndpoint_Returns200()
    {
        var response = await _client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MetricsEndpoint_ReturnsPrometheusText()
    {
        var response = await _client.GetAsync("/metrics");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("gateway_");
    }
}
