namespace Linksy.Services.Email;

public sealed record EmailMessage(string To, string Subject, string Html, string Text);

/// <summary>Sends transactional email (password resets, address confirmation).</summary>
public interface IEmailSender
{
    /// <summary>False when no provider is configured; callers then tell the user the feature is unavailable.</summary>
    bool IsEnabled { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
