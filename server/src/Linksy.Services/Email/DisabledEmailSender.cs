namespace Linksy.Services.Email;

/// <summary>Used when no provider is configured. It never logs message bodies, which would expose reset links.</summary>
public sealed class DisabledEmailSender : IEmailSender
{
    public bool IsEnabled => false;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Email is not configured.");
}
