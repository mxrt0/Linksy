using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Click;
using Linksy.Services.DTOs.Link;
using Linksy.Services.Results;
using Linksy.Services.Results.Link;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Linksy.Api.Controllers;

[Authorize]
[EnableRateLimiting(RateLimitPolicies.Standard)]
public class LinksController(ILinkService linkService, IAliasService aliasService) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<LinkDto>>> GetLinks()
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await linkService.GetLinksAsync(userId);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result.Data);
    }

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    public async Task<ActionResult<LinkDto>> CreateLink(CreateLinkRequest request)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await linkService.CreateLinkAsync(request, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result.Data);
    }

    [HttpPut("{linkId:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    public async Task<ActionResult<LinkDto>> UpdateLink(Guid linkId, UpdateLinkRequest request)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await linkService.UpdateLinkAsync(linkId, request, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result.Data);
    }

    [HttpPatch("{linkId}")]
    public async Task<ActionResult<LinkDto>> ToggleLinkActive(Guid linkId)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await linkService.ToggleLinkActiveAsync(linkId, userId);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result.Data);
    }

    [HttpDelete("{linkId}")]
    public async Task<ActionResult> DeleteLink(Guid linkId)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await linkService.DeleteLinkAsync(linkId, userId);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return NoContent();
    }

    [HttpGet("alias/check")]
    public async Task<ActionResult<bool>> CheckAliasAvailable([FromQuery] string alias)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await aliasService.CheckAsync(alias);
        return Ok(result);
    }

    [HttpGet("alias/preview")]
    public ActionResult<string> GetAliasPreview()
    {
        return Ok(new { preview = aliasService.GeneratePreviewAlias() });
    }
}
