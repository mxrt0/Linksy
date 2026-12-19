using System;
using System.Collections.Generic;
using System.Text;

namespace Linksy.Services.DTOs.Link;

public class LinkAnalyticsDto
{
    public Guid LinkId { get; set; }
    public int TotalClicks { get; set; }
    public int UniqueVisitors { get; set; }
    public List<DailyClicksDto> ClicksByDay { get; set; } = [];
    public List<ReferrerStatDto> Referrers { get; set; } = [];
    public List<DeviceStatDto> Devices { get; set; } = [];
    public List<BreakdownStatDto> Browsers { get; set; } = [];
    public List<BreakdownStatDto> OperatingSystems { get; set; } = [];
    public List<BreakdownStatDto> TopSites { get; set; } = [];
}

public class BreakdownStatDto
{
    public string Name { get; set; } = null!;
    public int Count { get; set; }
}

public class DeviceStatDto
{
    public string Device { get; set; } = null!;
    public int Count { get; set; }
}

public class ReferrerStatDto
{
    public string Source { get; set; } = null!;
    public int Count { get; set; }
}

public class DailyClicksDto
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
}
