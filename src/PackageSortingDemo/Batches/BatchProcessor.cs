using System.Diagnostics;
using PackageSortingDemo.Foundry;

namespace PackageSortingDemo.Batches;

internal sealed class BatchProcessor(
    FoundryClient foundry, IConfiguration configuration, IHostApplicationLifetime lifetime, ILogger<BatchProcessor> logger)
{
    public void Start(Batch batch)
    {
        var concurrency = Math.Clamp(configuration.GetValue("Batch:Concurrency", 8), 1, 16);
        var threshold = Math.Clamp(configuration.GetValue("Batch:ReviewThreshold", 0.65), 0, 1);
        _ = Task.Run(() => ProcessAsync(batch, concurrency, threshold));
    }

    private async Task ProcessAsync(Batch batch, int concurrency, double threshold)
    {
        try
        {
            await Parallel.ForEachAsync(batch.Items.Where(item => item.IntakeError is null),
                new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = lifetime.ApplicationStopping },
                async (item, token) =>
                {
                    lock (batch.Gate)
                    {
                        item.QueueMs = Stopwatch.GetElapsedTime(batch.StartedAt!.Value).TotalMilliseconds;
                        item.Status = "scanning";
                        batch.Publish("item", "Foundry request started.", item);
                    }

                    DecisionCall call;
                    try
                    {
                        call = await foundry.DecideAsync(item.Note!, item.Image!, item.Format!, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        call = new(null, null, null, "The app stopped before this request finished.");
                    }
                    catch (Exception ex)
                    {
                        logger.LogError("Package {PackageId} failed during processing ({ErrorType}).", item.PackageId, ex.GetType().Name);
                        call = new(null, null, null, "An unexpected error prevented this package from being classified.");
                    }

                    lock (batch.Gate)
                    {
                        item.Call = call;
                        if (call.Decision is not null)
                        {
                            batch.Publish("log", $"Foundry answered in {call.HttpMs:0} ms.", item);
                            item.ApplyThreshold(threshold);
                            item.Status = "sorted";
                            var message = item.HumanReview ? "Routed to Inspect for human review." : $"Routed to {item.Route}.";
                            batch.Publish("item", message, item, includeMetrics: true);
                        }
                        else
                        {
                            item.Status = "failed";
                            batch.Publish("item", call.Error!, item, includeMetrics: true);
                        }
                    }
                });
        }
        catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
        {
            // Mark work still in the queue as interrupted before closing the batch.
        }
        finally
        {
            lock (batch.Gate)
            {
                foreach (var item in batch.Items.Where(item => item.Status is "queued" or "scanning"))
                {
                    item.Call = new(null, null, null, "Batch processing stopped before this package finished.");
                    item.Status = "failed";
                    batch.Publish("item", item.Error!, item);
                }

                batch.FinishedAt = Stopwatch.GetTimestamp();
                batch.Publish("finished", "Batch complete.", includeMetrics: true);
                batch.Events.Writer.TryComplete();
            }
        }
    }
}
