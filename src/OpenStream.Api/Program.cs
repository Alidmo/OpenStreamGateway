using OpenStream.Api.Hubs;
using OpenStream.Api.Metrics;
using OpenStream.Api.Middleware;
using OpenStream.Api.Options;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Configuration
// ---------------------------------------------------------------------------
builder.Services.Configure<GatewayOptions>(
    builder.Configuration.GetSection(GatewayOptions.SectionName));

var gatewayOptions = builder.Configuration
    .GetSection(GatewayOptions.SectionName)
    .Get<GatewayOptions>() ?? new GatewayOptions();

// ---------------------------------------------------------------------------
// CORS
// ---------------------------------------------------------------------------
builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy =>
    policy.WithOrigins(gatewayOptions.AllowedOrigins)
          .AllowAnyHeader()
          .AllowAnyMethod()
          .AllowCredentials()));

// ---------------------------------------------------------------------------
// SignalR + Redis backplane
// ---------------------------------------------------------------------------
var signalR = builder.Services.AddSignalR(opts =>
{
    opts.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

var redisCs = gatewayOptions.RedisConnectionString;
if (!string.IsNullOrWhiteSpace(redisCs))
{
    signalR.AddStackExchangeRedis(redisCs, opts =>
    {
        opts.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("osg");
    });
}

// ---------------------------------------------------------------------------
// Observability
// ---------------------------------------------------------------------------
builder.Services.AddSingleton<GatewayMetrics>();

// ---------------------------------------------------------------------------
// API
// ---------------------------------------------------------------------------
builder.Services.AddControllers();

builder.Services.AddHealthChecks();

var app = builder.Build();

// ---------------------------------------------------------------------------
// Middleware pipeline
// ---------------------------------------------------------------------------
app.UseCors();
app.UseMiddleware<TraceIdMiddleware>();
app.UseMiddleware<ApiKeyMiddleware>();

app.UseRouting();

// Prometheus HTTP metrics (request counts, duration, in-flight)
app.UseHttpMetrics();

app.MapControllers();
app.MapHub<GatewayHub>(gatewayOptions.HubPath);
app.MapHealthChecks("/health");
app.MapMetrics("/metrics");  // prometheus-net scrape endpoint

app.Run();

// Make Program accessible to WebApplicationFactory in tests
public partial class Program { }
