using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Click;

namespace Linksy.Services.Core;

/// <summary>Saves the click before returning. Used by tests that need counts to be exact straight away.</summary>
public sealed class ImmediateClickRecorder(ILinkService linkService) : IClickRecorder
{
    public Task RecordAsync(Guid linkId, ClickData data) => linkService.TrackClickAsync(linkId, data);
}
