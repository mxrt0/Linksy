using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Linksy.Api.Controllers;

[EnableRateLimiting(RateLimitPolicies.Standard)]
public class AuthController(
    IConfiguration config,
    IAuthService authService,
    IJwtService jwtService
) : BaseController
{
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult> Me()
    {
        var username = GetUserName()!;

        return Ok(new { username });
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await authService.LoginAsync(request);

        if (!result.Succeeded)
            return BadRequest(result.Errors);

        var newJwt = jwtService.GenerateToken(result.UserId!, result.Username!, result.SecurityStamp);

        Response.Cookies.Append("jwt", newJwt, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Expires = DateTime.UtcNow.AddMinutes(config.GetValue<double>("Jwt:ExpiryMinutes"))
        });

        return Ok(new AuthResponse
        {
            Username = result.Username!
        });
    }

    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> Register([FromBody] RegisterRequest request)
    {
        var result = await authService.RegisterAsync(request);

        if (!result.Succeeded)
            return BadRequest(result.Errors);

        var newJwt = jwtService.GenerateToken(result.UserId!, request.Username, result.SecurityStamp);

        Response.Cookies.Append("jwt", newJwt, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Path = "/",
            Expires = DateTime.UtcNow.AddMinutes(config.GetValue<double>("Jwt:ExpiryMinutes"))
        });

        return Ok(new AuthResponse
        {
            Username = request.Username
        });
    }

    [HttpGet("options")]
    public ActionResult Options() => Ok(new { emailEnabled = authService.EmailEnabled });

    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var result = await authService.SendPasswordResetAsync(request.Email);

        if (!result.Success)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, result);

        return Ok(new { message = "If that address has a Linksy account, a reset link is on its way." });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        var result = await authService.ResetPasswordAsync(request);
        return result.Success ? NoContent() : BadRequest(result);
    }

    [HttpPost("confirm-email")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult> ConfirmEmail([FromBody] ConfirmEmailRequest request)
    {
        var result = await authService.ConfirmEmailAsync(request);
        return result.Success ? NoContent() : BadRequest(result);
    }

    [HttpPost("logout")]
    public async Task<ActionResult> Logout()
    {
        ClearAuthCookie();
        return Ok();
    }
}
