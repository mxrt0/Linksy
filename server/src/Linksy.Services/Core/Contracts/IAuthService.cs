using Linksy.Data.Models;
using Linksy.Services.DTOs.Auth;
using Linksy.Services.Results;
using Linksy.Services.Results.Auth;

namespace Linksy.Services.Core.Contracts;

public interface IAuthService
{
    bool EmailEnabled { get; }
    Task<AuthResult> RegisterAsync(RegisterRequest request);
    Task<AuthResult> LoginAsync(LoginRequest request);
    Task<ApplicationUser?> GetUserByNameAsync(string username);
    Task<ServiceResult> SendPasswordResetAsync(string email);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request);
    Task<ServiceResult> ConfirmEmailAsync(ConfirmEmailRequest request);
    Task<ServiceResult> ResendConfirmationAsync(string userId);
}
