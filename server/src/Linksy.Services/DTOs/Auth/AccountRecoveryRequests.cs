namespace Linksy.Services.DTOs.Auth;

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string UserId, string Token, string NewPassword);

public record ConfirmEmailRequest(string UserId, string Token);
