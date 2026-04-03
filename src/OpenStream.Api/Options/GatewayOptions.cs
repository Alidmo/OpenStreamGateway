namespace OpenStream.Api.Options;

public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    public string RedisConnectionString { get; set; } = "localhost:6379";
    public string HubPath { get; set; } = "/hubs/gateway";
    public string[] AllowedOrigins { get; set; } = ["http://localhost:5173"];
    public string ApiKey { get; set; } = "change-me-in-production";
}
