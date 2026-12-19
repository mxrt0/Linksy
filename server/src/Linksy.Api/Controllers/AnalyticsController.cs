using Linksy.Services.Core.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Linksy.Api.Controllers;

[Authorize]
[EnableRateLimiting(RateLimitPolicies.Standard)]
public class AnalyticsController(IAnalyticsService analyticsService) : BaseController
{
    [HttpGet("{linkId:guid}")]
    public async Task<ActionResult> GetLinkAnalytics(Guid linkId, [FromQuery] int days = 30)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await analyticsService.GetLinkAnalyticsAsync(linkId, userId, days);  

        if (!result.Success)
        {
            return NotFound(result);
        }

        return Ok(result.Data);  
    }

    [HttpGet("{linkId:guid}/export")]
    public async Task<ActionResult> ExportClicks(Guid linkId, [FromQuery] int days = 30)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await analyticsService.ExportClicksCsvAsync(linkId, userId, days);

        if (!result.Success)
        {
            return NotFound(result);
        }

        return File(System.Text.Encoding.UTF8.GetBytes(result.Data!), "text/csv; charset=utf-8", $"linksy-{linkId}-{days}d.csv");
    }
}
