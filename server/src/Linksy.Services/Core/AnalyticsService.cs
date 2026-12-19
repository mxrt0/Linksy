using Linksy.Common.Utilities;
using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;
using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Link;
using Linksy.Services.Results;
using Microsoft.EntityFrameworkCore;

namespace Linksy.Services.Core;

public class AnalyticsService(
    IClickRepository clickRepository,
    ILinkRepository linkRepository) : IAnalyticsService
{
    public const int MaxDays = 3650;
    public const int BreakdownSize = 5;
    public const string UnknownLabel = "Unknown";
    public const string OtherLabel = "Other";

    public static readonly string[] ExportHeader =
        ["clicked_at_utc", "source", "referrer_host", "device", "browser", "os"];

    public async Task<ServiceResult<LinkAnalyticsDto>> GetLinkAnalyticsAsync(Guid linkId, string userId, int days = 30)
    {
        var clicks = await GetOwnedClicksAsync(linkId, userId, days);
        if (clicks is null)
        {
            return ServiceResult<LinkAnalyticsDto>.Fail("Link not found.");
        }

        var grouped = await clicks
            .GroupBy(c => c.ClickedAt.Date)
            .Select(g => new DailyClicksDto
            {
                Date = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var referrers = await clicks
            .GroupBy(c =>
                c.Referer.Contains("google") ? "Google" :
                c.Referer.Contains("twitter") ? "Twitter/X" :
                c.Referer.Contains("discord") ? "Discord" :
                c.Referer.Trim() == ReferrerClassifier.QrMarker ? "QR" :
                string.IsNullOrWhiteSpace(c.Referer) ? "Direct" :
                "Other")
            .Select(g => new ReferrerStatDto
            {
                Source = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToListAsync();

        var devices = await clicks
            .GroupBy(c => c.DeviceType ?? UnknownLabel)
            .Select(g => new DeviceStatDto
            {
                Device = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToListAsync();

        var browsers = await clicks
            .GroupBy(c => c.Browser ?? UnknownLabel)
            .Select(g => new BreakdownStatDto { Name = g.Key, Count = g.Count() })
            .ToListAsync();

        var operatingSystems = await clicks
            .GroupBy(c => c.OperatingSystem ?? UnknownLabel)
            .Select(g => new BreakdownStatDto { Name = g.Key, Count = g.Count() })
            .ToListAsync();

        var referrerUrls = await clicks
            .Where(c => c.Referer != "" && c.Referer != ReferrerClassifier.QrMarker)
            .Select(c => c.Referer)
            .ToListAsync();

        var topSites = referrerUrls
            .Select(ReferrerClassifier.Host)
            .OfType<string>()
            .GroupBy(host => host)
            .Select(g => new BreakdownStatDto { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .Take(BreakdownSize)
            .ToList();

        var uniqueVisitors = await clicks
            .Where(c => c.VisitorId != null)
            .Select(c => c.VisitorId)
            .Distinct()
            .CountAsync();

        var result = new LinkAnalyticsDto
        {
            LinkId = linkId,
            TotalClicks = await clicks.CountAsync(),
            UniqueVisitors = uniqueVisitors,
            ClicksByDay = grouped,
            Referrers = referrers,
            Devices = devices,
            Browsers = TopWithOther(browsers),
            OperatingSystems = TopWithOther(operatingSystems),
            TopSites = topSites
        };

        return ServiceResult<LinkAnalyticsDto>.Ok(result);
    }

    public async Task<ServiceResult<string>> ExportClicksCsvAsync(Guid linkId, string userId, int days = 30)
    {
        var clicks = await GetOwnedClicksAsync(linkId, userId, days);
        if (clicks is null)
        {
            return ServiceResult<string>.Fail("Link not found.");
        }

        var rows = await clicks
            .OrderBy(c => c.ClickedAt)
            .Select(c => new { c.ClickedAt, c.Referer, c.DeviceType, c.Browser, c.OperatingSystem })
            .ToListAsync();

        var csv = CsvWriter.Write(ExportHeader, rows.Select(c => new[]
        {
            DateTime.SpecifyKind(c.ClickedAt, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ReferrerClassifier.Classify(c.Referer),
            ReferrerClassifier.Host(c.Referer),
            c.DeviceType,
            c.Browser,
            c.OperatingSystem
        }));

        return ServiceResult<string>.Ok(csv);
    }

    public static List<BreakdownStatDto> TopWithOther(IEnumerable<BreakdownStatDto> stats)
    {
        var ordered = stats
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .ToList();

        if (ordered.Count <= BreakdownSize)
        {
            return ordered;
        }

        var top = ordered.Take(BreakdownSize - 1).ToList();
        var rest = ordered.Skip(BreakdownSize - 1).Sum(x => x.Count);
        var existingOther = top.FirstOrDefault(x => x.Name == OtherLabel);

        if (existingOther is not null)
        {
            existingOther.Count += rest;
        }
        else
        {
            top.Add(new BreakdownStatDto { Name = OtherLabel, Count = rest });
        }

        return top;
    }

    private async Task<IQueryable<Click>?> GetOwnedClicksAsync(Guid linkId, string userId, int days)
    {
        var link = await linkRepository.FirstOrDefaultAsync(l => l.Id == linkId && l.UserId == userId);
        if (link is null)
        {
            return null;
        }

        var fromDate = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, MaxDays));

        return clickRepository.GetByLinkId(linkId)
            .Where(c => c.ClickedAt >= fromDate);
    }
}
