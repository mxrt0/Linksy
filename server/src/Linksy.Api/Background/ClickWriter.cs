using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;

namespace Linksy.Api.Background;

public sealed class ClickWriterOptions
{
    public int MaxBatchSize { get; init; } = 100;
    public TimeSpan FlushInterval { get; init; } = TimeSpan.FromSeconds(1);
}

/// <summary>
/// Saves queued clicks in batches: up to <see cref="ClickWriterOptions.MaxBatchSize"/> clicks, or
/// whatever arrived within <see cref="ClickWriterOptions.FlushInterval"/> of the first one.
/// On shutdown <see cref="StopAsync"/> drains the queue, so a normal restart loses nothing.
/// </summary>
public sealed class ClickWriter(
    ClickQueue queue,
    IServiceScopeFactory scopes,
    ClickWriterOptions options,
    ILogger<ClickWriter> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = queue.Reader;
        var batch = new List<Click>(options.MaxBatchSize);

        try
        {
            while (await reader.WaitToReadAsync(stoppingToken))
            {
                using (var window = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken))
                {
                    window.CancelAfter(options.FlushInterval);

                    while (batch.Count < options.MaxBatchSize)
                    {
                        if (reader.TryRead(out var click))
                        {
                            batch.Add(click);
                            continue;
                        }

                        try
                        {
                            if (!await reader.WaitToReadAsync(window.Token))
                                break;
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                    }
                }

                await SaveAsync(batch);
                batch.Clear();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: StopAsync drains what is left.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Waits for ExecuteAsync to finish. It may never have started at all: since .NET 10 it
        // runs on a background thread, and a quick shutdown can cancel it first. So drain here.
        await base.StopAsync(cancellationToken);

        var batch = new List<Click>(options.MaxBatchSize);
        while (queue.Reader.TryRead(out var click))
        {
            batch.Add(click);
            if (batch.Count >= options.MaxBatchSize)
            {
                await SaveAsync(batch);
                batch.Clear();
            }
        }

        await SaveAsync(batch);
    }

    private async Task SaveAsync(List<Click> batch)
    {
        if (batch.Count == 0) return;

        if (await TrySaveAsync(batch))
            return;

        // One bad click (say, for a link deleted a moment ago) shouldn't lose the rest of the batch.
        if (batch.Count > 1)
        {
            foreach (var click in batch)
                await TrySaveAsync([click]);
        }
    }

    private async Task<bool> TrySaveAsync(IReadOnlyCollection<Click> clicks)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IClickRepository>();
            await repository.AddRangeAsync(clicks);
            queue.MarkSaved(clicks.Count);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not save {Count} click(s).", clicks.Count);
            return false;
        }
    }
}
