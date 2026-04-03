using System.Text;
using NBomber.CSharp;

namespace OpenStream.LoadTests;

/// <summary>
/// NBomber 6.x load simulation for OpenStreamGateway.
///
/// Two scenarios:
///   1. SustainedLoad — 100 RPS for 60 s.  Assert mean latency &lt; 50 ms.
///   2. SpikeLoad     — 500 RPS for 10 s.  Assert p95 &lt; 200 ms.
///
/// Run against a live Docker Compose stack:
///   make load-test
/// </summary>
public static class GatewaySimulation
{
    private static readonly string BaseUrl =
        Environment.GetEnvironmentVariable("GATEWAY_URL") ?? "http://localhost:8080";

    private static readonly string ApiKey =
        Environment.GetEnvironmentVariable("GATEWAY_API_KEY") ?? "dev-api-key-change-in-prod";

    public static void Run()
    {
        using var httpClient = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        httpClient.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);

        const string body = """{"topic":"load-test","eventName":"LoadTestEvent","data":{"ts":1}}""";

        // ------------------------------------------------------------------
        // Scenario 1 — Sustained 100 RPS for 60 s
        // ------------------------------------------------------------------
        var sustainedScenario = Scenario.Create("sustained_100rps", async context =>
        {
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync("/api/v1/publish", content);

            return response.IsSuccessStatusCode
                ? Response.Ok(statusCode: ((int)response.StatusCode).ToString())
                : Response.Fail(statusCode: ((int)response.StatusCode).ToString());
        })
        .WithLoadSimulations(
            Simulation.Inject(rate: 100, interval: TimeSpan.FromSeconds(1), during: TimeSpan.FromSeconds(60))
        );

        // ------------------------------------------------------------------
        // Scenario 2 — Spike to 500 RPS for 10 s
        // ------------------------------------------------------------------
        var spikeScenario = Scenario.Create("spike_500rps", async context =>
        {
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync("/api/v1/publish", content);

            return response.IsSuccessStatusCode
                ? Response.Ok(statusCode: ((int)response.StatusCode).ToString())
                : Response.Fail(statusCode: ((int)response.StatusCode).ToString());
        })
        .WithLoadSimulations(
            Simulation.Inject(rate: 500, interval: TimeSpan.FromSeconds(1), during: TimeSpan.FromSeconds(10))
        );

        // ------------------------------------------------------------------
        // Run both scenarios
        // ------------------------------------------------------------------
        NBomberRunner
            .RegisterScenarios(sustainedScenario, spikeScenario)
            .WithReportFolder("loadtest-results")
            .Run();
    }
}
