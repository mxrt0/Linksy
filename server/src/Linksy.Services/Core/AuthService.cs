using Linksy.Data.Models;
using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Auth;
using Linksy.Services.Results.Auth;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace Linksy.Services.Core;

public class AuthService(UserManager<ApplicationUser> userManager) : IAuthService
{
    public const string InvalidCredentials = "Invalid email or password.";

    public async Task<ApplicationUser?> GetUserByNameAsync(string username)
    {
        return await userManager.FindByNameAsync(username);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null)
        {
            return new AuthResult
            {
                Succeeded = false,
                Errors = new[] { AuthService.InvalidCredentials }
            };
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);

        if (!passwordValid)
        {
            return new AuthResult
            {
                Succeeded = false,
                Errors = new[] { AuthService.InvalidCredentials }
            };
        }

        return new AuthResult
        {
            Succeeded = true,
            UserId = user.Id,
            Username = user.UserName
        };
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request)
    {
       var user = new ApplicationUser
        {
            UserName = request.Username,
            DisplayName = request.Username,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);

        return new AuthResult
        {
            Succeeded = result.Succeeded,
            UserId = result.Succeeded ? user.Id : null,
            Errors = result.Errors.Select(e => e.Description)
        };
    }
}
