using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Linksy.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public abstract class BaseController : ControllerBase
{
    protected string? GetUserId() => User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
    protected string? GetUserName() => User.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value;

    protected void ClearAuthCookie()
    {
        Response.Cookies.Append("jwt", "", new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Path = "/",
            Expires = DateTime.UtcNow.AddDays(-1)
        });
    }
}
