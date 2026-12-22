using Linksy.Services.DTOs.Click;

namespace Linksy.Services.Core.Contracts;

/// <summary>Records a click on a short link. The production implementation queues it so the redirect never waits on the database.</summary>
public interface IClickRecorder
{
    Task RecordAsync(Guid linkId, ClickData data);
}
