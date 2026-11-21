using System.Diagnostics;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Antiforgery;
using PackageSortingDemo.Intake;

namespace PackageSortingDemo.Batches;

internal static class BatchEndpoints
{
    public static void MapBatchEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/batches");
        api.MapPost("", StageAsync);
        api.MapPost("/{id:guid}/start", StartAsync);
        api.MapGet("/{id:guid}/events", Stream);
        api.MapGet("/{id:guid}/items/{itemId:guid}", Details);
        api.MapPost("/{id:guid}/items/{itemId:guid}/threshold", ReplayAsync);
    }

    private static async Task<IResult> StageAsync(IFormFileCollection files, BatchIntake intake,
        BatchStore store, CancellationToken cancellationToken)
    {
        if (files.Count is < 1 or > 60)
            return Results.BadRequest(new { error = "Choose between 1 and 60 photos." });

        var items = new List<BatchItem>(files.Count);
        for (var index = 0; index < files.Count; index++)
            items.Add(await intake.ReadAsync(files[index], index, cancellationToken));

        var batch = new Batch(items);
        if (!store.TryStage(batch))
            return Results.Conflict(new { error = "Wait for the current batch to finish." });

        return Results.Ok(new { batch.Id, items = items.Select(item => item.Summary()).ToArray(), metrics = batch.Metrics() });
    }

    private static async Task<IResult> StartAsync(Guid id, HttpContext context, IAntiforgery antiforgery,
        BatchStore store, BatchProcessor processor)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The request token is invalid. Reload the app and try again." });
        if (store.Find(id) is not { } batch)
            return Results.NotFound();

        lock (batch.Gate)
        {
            if (batch.Replaced)
                return Results.NotFound();
            if (batch.StartedAt.HasValue)
                return Results.Ok();
            if (!batch.StreamAttached)
                return Results.Conflict(new { error = "Open the live event stream before starting." });
            if (batch.Items.All(item => item.IntakeError is not null))
                return Results.BadRequest(new { error = "This batch has no ready packages." });

            batch.StartedAt = Stopwatch.GetTimestamp();
            batch.Publish("started", "Batch started.", includeMetrics: true);
            foreach (var item in batch.Items)
                batch.Publish("log", item.IntakeError ?? "Queued for classification.", item);
        }

        processor.Start(batch);
        return Results.Ok();
    }

    private static IResult Stream(Guid id, BatchStore store, CancellationToken cancellationToken)
    {
        if (store.Find(id) is not { } batch)
            return Results.NotFound();
        lock (batch.Gate)
        {
            if (batch.Replaced)
                return Results.NotFound();
            if (batch.StreamAttached || batch.StartedAt.HasValue)
                return Results.Conflict();
            batch.StreamAttached = true;
        }
        return TypedResults.ServerSentEvents(ReadEvents(batch, cancellationToken));
    }

    private static async IAsyncEnumerable<SseItem<BatchEvent>> ReadEvents(
        Batch batch, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            yield return new(new BatchEvent("ready", DateTimeOffset.UtcNow, "Conveyor connected.", null, null));
            await foreach (var message in batch.Events.Reader.ReadAllAsync(cancellationToken))
                yield return new(message);
        }
        finally
        {
            lock (batch.Gate)
                batch.StreamAttached = false;
        }
    }

    private static IResult Details(Guid id, Guid itemId, BatchStore store)
    {
        if (store.Find(id) is not { } batch)
            return Results.NotFound();
        lock (batch.Gate)
            return batch.Items.FirstOrDefault(item => item.Id == itemId) is { } match
                ? Results.Ok(match.Detail())
                : Results.NotFound();
    }

    private static async Task<IResult> ReplayAsync(Guid id, Guid itemId, ThresholdRequest request,
        HttpContext context, IAntiforgery antiforgery, BatchStore store)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The request token is invalid. Reload the app and try again." });
        if (request.Threshold is not (>= 0 and <= 1))
            return Results.BadRequest(new { error = "The threshold must be between 0% and 100%." });
        if (store.Find(id) is not { } batch)
            return Results.NotFound();

        lock (batch.Gate)
        {
            var item = batch.Items.FirstOrDefault(item => item.Id == itemId);
            if (item is null)
                return Results.NotFound();
            if (item.Status != "sorted")
                return Results.Conflict(new { error = "Classify the package before changing its threshold." });

            item.ApplyThreshold(request.Threshold.Value);
            return Results.Ok(item.Detail());
        }
    }

    private sealed record ThresholdRequest(double? Threshold);
}
