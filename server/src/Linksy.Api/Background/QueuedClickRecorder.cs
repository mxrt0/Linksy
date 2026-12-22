using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Click;

namespace Linksy.Api.Background;

/// <summary>Hands the click to <see cref="ClickQueue"/> and returns at once, so the visitor is redirected without waiting.</summary>
public sealed class QueuedClickRecorder(ClickQueue queue, ILogger<QueuedClickRecorder> logger) : IClickRecorder
{
    public Task RecordAsync(Guid linkId, ClickData data)
    {
        if (!queue.TryEnqueue(data.ToClick(linkId)))
            logger.LogWarning("Click queue is full; a click was not recorded ({Dropped} dropped so far).", queue.Dropped);

        return Task.CompletedTask;
    }
}
