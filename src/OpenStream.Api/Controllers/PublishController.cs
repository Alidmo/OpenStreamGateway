using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using OpenStream.Api.Hubs;
using OpenStream.Api.Metrics;

namespace OpenStream.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class PublishController : ControllerBase
{
    private readonly IHubContext<GatewayHub> _hubContext;
    private readonly GatewayMetrics _metrics;
    private readonly ILogger<PublishController> _logger;

    public PublishController(
        IHubContext<GatewayHub> hubContext,
        GatewayMetrics metrics,
        ILogger<PublishController> logger)
    {
        _hubContext = hubContext;
        _metrics = metrics;
        _logger = logger;
    }

    [HttpPost("publish")]
    public async Task<IActionResult> Publish([FromBody] PublishRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Topic) || string.IsNullOrWhiteSpace(request.EventName))
            return BadRequest(new { error = "topic and eventName are required." });

        var sw = System.Diagnostics.Stopwatch.StartNew();

        await _hubContext.Clients
            .Group(request.Topic)
            .SendAsync(request.EventName, request.Data, ct);

        sw.Stop();
        _metrics.PublishDuration.Observe(sw.Elapsed.TotalMilliseconds);

        _metrics.EventsPublished
            .WithLabels(request.Topic, request.EventName)
            .Inc();

        var traceId = HttpContext.Response.Headers["X-Trace-Id"].ToString();

        _logger.LogInformation(
            "Published event '{EventName}' to topic '{Topic}' [traceId={TraceId}]",
            request.EventName, request.Topic, traceId);

        return Accepted(new { traceId });
    }
}

public sealed record PublishRequest(
    string Topic,
    string EventName,
    JsonElement? Data);
