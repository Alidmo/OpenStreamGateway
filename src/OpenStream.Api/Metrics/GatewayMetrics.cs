using Prometheus;

namespace OpenStream.Api.Metrics;

public sealed class GatewayMetrics
{
    public Counter EventsPublished { get; } = Prometheus.Metrics.CreateCounter(
        "gateway_events_published_total",
        "Total number of events published through the gateway.",
        new CounterConfiguration { LabelNames = ["topic", "event_name"] });

    public Histogram PublishDuration { get; } = Prometheus.Metrics.CreateHistogram(
        "gateway_publish_duration_ms",
        "Duration of publish operations in milliseconds.",
        new HistogramConfiguration
        {
            Buckets = [1, 5, 10, 25, 50, 100, 200, 500],
        });

    public Gauge ConnectionsActive { get; } = Prometheus.Metrics.CreateGauge(
        "gateway_hub_connections_active",
        "Number of currently active SignalR hub connections.");
}
