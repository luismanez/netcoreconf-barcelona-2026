using System.Diagnostics;
using System.Threading.Channels;
using PackageSortingDemo.Foundry;

namespace PackageSortingDemo.Batches;

internal sealed class BatchItem(
    int fileIndex, string fileName, string packageId, string? note, byte[]? image, string? format, string? intakeError)
{
    public Guid Id { get; } = Guid.NewGuid();
    public int FileIndex { get; } = fileIndex;
    public string FileName { get; } = fileName;
    public string PackageId { get; } = packageId;
    public string? Note { get; } = note;
    public byte[]? Image { get; } = image;
    public string? Format { get; } = format;
    public string? IntakeError { get; } = intakeError;
    public string Status { get; set; } = intakeError is null ? "queued" : "failed";
    public string? Route { get; private set; }
    public bool HumanReview { get; private set; }
    public double? Threshold { get; private set; }
    public double? QueueMs { get; set; }
    public DecisionCall? Call { get; set; }
    public string? Error => IntakeError ?? Call?.Error;

    public string? UrgencyLabel => Call?.Decision is { } result
        ? new[] { "Low", "Normal", "High", "Critical" }[(int)Math.Round(result.Urgency, MidpointRounding.AwayFromZero)]
        : null;

    public void ApplyThreshold(double threshold)
    {
        var decision = Call!.Decision!;
        Threshold = threshold;
        HumanReview = decision.RouteProbabilities[decision.ProposedRoute] < threshold;
        Route = HumanReview ? "inspect" : decision.ProposedRoute;
    }

    public ItemSummary Summary() => new(Id, FileIndex, FileName, PackageId, Note, Status, Route, HumanReview, UrgencyLabel, Error);

    public ItemDetail Detail() => new(Summary(), Call?.Decision, Call?.RawJson, QueueMs, Call?.HttpMs, Threshold);
}

internal sealed record ItemSummary(Guid Id, int FileIndex, string FileName, string PackageId, string? Note,
    string Status, string? Route, bool HumanReview, string? Urgency, string? Error);

internal sealed record ItemDetail(ItemSummary Item, DecisionResult? Decision, string? RawJson, double? QueueMs,
    double? HttpMs, double? Threshold);

internal sealed record BatchMetrics(int Total, int Classified, int IntakeErrors, int ProcessingErrors,
    double? PerSecond, double? P50Ms, double? P95Ms);

internal sealed record BatchEvent(string Kind, DateTimeOffset At, string Message, ItemSummary? Item, BatchMetrics? Metrics);

internal sealed class Batch(IReadOnlyList<BatchItem> items)
{
    public Guid Id { get; } = Guid.NewGuid();
    public IReadOnlyList<BatchItem> Items { get; } = items;
    public object Gate { get; } = new();
    public long? StartedAt { get; set; }
    public long? FinishedAt { get; set; }
    public bool StreamAttached { get; set; }
    public bool Replaced { get; set; }
    public Channel<BatchEvent> Events { get; } = Channel.CreateUnbounded<BatchEvent>(new() { SingleReader = true });

    public void Publish(string kind, string message, BatchItem? item = null, bool includeMetrics = false) =>
        Events.Writer.TryWrite(new(kind, DateTimeOffset.UtcNow, message, item?.Summary(), includeMetrics ? Metrics() : null));

    public BatchMetrics Metrics()
    {
        var latencies = Items.Where(item => item.Status == "sorted" && item.Call?.HttpMs is not null)
            .Select(item => item.Call!.HttpMs!.Value).Order().ToArray();
        var count = latencies.Length;
        var classified = Items.Count(item => item.Status == "sorted");
        var intakeErrors = Items.Count(item => item.IntakeError is not null);
        var processingErrors = Items.Count(item => item.Status == "failed" && item.IntakeError is null);
        double? elapsed = StartedAt is { } start
            ? Stopwatch.GetElapsedTime(start, FinishedAt ?? Stopwatch.GetTimestamp()).TotalSeconds
            : null;
        double? median = count == 0 ? null : (latencies[(count - 1) / 2] + latencies[count / 2]) / 2;
        double? p95 = count == 0 ? null : latencies[(int)Math.Ceiling(count * 0.95) - 1];
        return new(Items.Count, classified, intakeErrors, processingErrors,
            elapsed is > 0 ? classified / elapsed.Value : null, median, p95);
    }
}

internal sealed class BatchStore
{
    private readonly object _gate = new();
    private Batch? _current;

    public bool TryStage(Batch batch)
    {
        lock (_gate)
        {
            if (_current is { } current)
            {
                lock (current.Gate)
                {
                    if (current.StartedAt.HasValue && !current.FinishedAt.HasValue)
                        return false;

                    current.Replaced = true;
                    current.Events.Writer.TryComplete();
                }
            }

            _current = batch;
            return true;
        }
    }

    public Batch? Find(Guid id)
    {
        lock (_gate)
            return _current?.Id == id ? _current : null;
    }

}
