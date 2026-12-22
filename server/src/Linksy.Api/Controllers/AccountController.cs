using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Profile;
using Linksy.Services.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Linksy.Api.Controllers;

[Authorize]
[EnableRateLimiting(RateLimitPolicies.Standard)]
public class AccountController(IAccountService accountService, IAuthService authService) : BaseController
{
    [HttpPost("resend-confirmation")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> ResendConfirmation()
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await authService.ResendConfirmationAsync(userId);
        if (!result.Success)
        {
            return result.Error == Linksy.Services.Core.AuthService.EmailUnavailable
                ? StatusCode(StatusCodes.Status503ServiceUnavailable, result)
                : BadRequest(result);
        }

        return NoContent();
    }

    [HttpGet("profile")]
    public async Task<ActionResult<ProfileDto>> GetProfile()
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await accountService.GetUserProfileAsync(userId);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result.Data);
    }

    [HttpPut("profile")]
    public async Task<ActionResult<ProfileDto>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await accountService.UpdateUserProfileAsync(userId, request);
        if (!result.Success || result is not ServiceResult<ProfileDto> r)
        {
            return BadRequest(result);
        }
        else
        {
            return Ok(r.Data);
        }       
    }

    [HttpPut("password")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await accountService.ChangeUserPasswordAsync(userId, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        ClearAuthCookie();
        return NoContent();
    }

    [HttpDelete]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> DeleteAccount([FromBody] DeleteAccountRequest request)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await accountService.DeleteAccountAsync(userId, request.Password);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        ClearAuthCookie();
        return NoContent();
    }
}
