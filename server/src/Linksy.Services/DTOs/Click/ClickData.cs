using System;
using System.Collections.Generic;
using System.Text;

namespace Linksy.Services.DTOs.Click;

public class ClickData
{
    public string IpAddress { get; set; } = null!;
    public string Referer { get; set; } = null!;
    public string UserAgent { get; set; } = null!;
    public string? DeviceType { get; set; }
    public string? Browser { get; set; }
    public string? OperatingSystem { get; set; }
    public string? VisitorId { get; set; }

    public Linksy.Data.Models.Click ToClick(Guid linkId) => new()
    {
        Id = Guid.NewGuid(),
        LinkId = linkId,
        ClickedAt = DateTime.UtcNow,
        IpAddress = IpAddress,
        Referer = Referer,
        UserAgent = UserAgent,
        DeviceType = DeviceType,
        Browser = Browser,
        OperatingSystem = OperatingSystem,
        VisitorId = VisitorId
    };
}
