using Linksy.Data.Models;
using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Auth;
using Linksy.Services.Email;
using Linksy.Services.Results;
using Linksy.Services.Results.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Linksy.Services.Core;

public class AuthService(
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    AppLinks links,
    ILogger<AuthService> logger) : IAuthService
{
    public const string InvalidCredentials = "Invalid email or password.";
    public const string EmailUnavailable = "Email isn't set up on this site yet, so this can't be sent.";
    public const string InvalidLink = "This link is invalid or has expired. Please request a new one.";
    public const string AlreadyConfirmed = "Your email address is already confirmed.";

    public bool EmailEnabled => emailSender.IsEnabled;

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
            Username = user.UserName,
            SecurityStamp = user.SecurityStamp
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

        if (result.Succeeded && emailSender.IsEnabled)
        {
            // A slow or failing email provider must never cost someone their sign-up;
            // they can resend the confirmation from their settings.
            try
            {
                await SendConfirmationAsync(user);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not send the confirmation email for a new account.");
            }
        }

        return new AuthResult
        {
            Succeeded = result.Succeeded,
            UserId = result.Succeeded ? user.Id : null,
            Username = result.Succeeded ? user.UserName : null,
            SecurityStamp = result.Succeeded ? user.SecurityStamp : null,
            Errors = result.Errors.Select(e => e.Description)
        };
    }

    public async Task<ServiceResult> SendPasswordResetAsync(string email)
    {
        if (!emailSender.IsEnabled)
            return ServiceResult.Fail(EmailUnavailable);

        var user = string.IsNullOrWhiteSpace(email) ? null : await userManager.FindByEmailAsync(email.Trim());

        // The response is the same whether or not the address has an account,
        // so the form can't be used to find out who is registered.
        if (user?.Email is null)
            return ServiceResult.Ok();

        try
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var link = links.ResetPassword(user.Id, token);
            await emailSender.SendAsync(EmailTemplates.PasswordReset(user.Email, user.UserName ?? "there", link));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send a password reset email.");
        }

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = string.IsNullOrWhiteSpace(request.UserId) ? null : await userManager.FindByIdAsync(request.UserId);

        if (user is null || !AppLinks.TryDecodeToken(request.Token, out var token))
            return ServiceResult.Fail(InvalidLink);

        var result = await userManager.ResetPasswordAsync(user, token, request.NewPassword ?? string.Empty);

        if (result.Succeeded)
            return ServiceResult.Ok();

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            return ServiceResult.Fail(InvalidLink);

        var fieldErrors = result.Errors.Select(e => $"newpassword:{e.Description}").ToList();
        return ServiceResult.Fail(fieldErrors.Count > 0 ? result.Errors.First().Description : "Could not reset the password.", fieldErrors);
    }

    public async Task<ServiceResult> ConfirmEmailAsync(ConfirmEmailRequest request)
    {
        var user = string.IsNullOrWhiteSpace(request.UserId) ? null : await userManager.FindByIdAsync(request.UserId);

        if (user is null || !AppLinks.TryDecodeToken(request.Token, out var token))
            return ServiceResult.Fail(InvalidLink);

        if (user.EmailConfirmed)
            return ServiceResult.Ok();

        var result = await userManager.ConfirmEmailAsync(user, token);
        return result.Succeeded ? ServiceResult.Ok() : ServiceResult.Fail(InvalidLink);
    }

    public async Task<ServiceResult> ResendConfirmationAsync(string userId)
    {
        if (!emailSender.IsEnabled)
            return ServiceResult.Fail(EmailUnavailable);

        var user = await userManager.FindByIdAsync(userId);
        if (user?.Email is null)
            return ServiceResult.Fail("User not found");

        if (user.EmailConfirmed)
            return ServiceResult.Fail(AlreadyConfirmed);

        try
        {
            await SendConfirmationAsync(user);
            return ServiceResult.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not resend a confirmation email.");
            return ServiceResult.Fail("The email could not be sent. Please try again later.");
        }
    }

    private async Task SendConfirmationAsync(ApplicationUser user)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = links.ConfirmEmail(user.Id, token);
        await emailSender.SendAsync(EmailTemplates.ConfirmEmail(user.Email!, user.UserName ?? "there", link));
    }
}
