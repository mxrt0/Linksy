using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Linksy.Services.Email;

namespace Linksy.Tests.Support;

/// <summary>Keeps sent emails in memory so tests can follow the links in them.</summary>
public sealed partial class RecordingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public bool IsEnabled { get; set; } = true;
    public bool Fail { get; set; }

    public IReadOnlyList<EmailMessage> Sent => _sent.ToList();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (Fail) throw new HttpRequestException("Provider is down.");
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public EmailMessage LastTo(string email) => _sent.Last(m => m.To == email);

    /// <summary>Returns the uid and token query values from the link in the plain-text body.</summary>
    public static (string UserId, string Token) LinkParts(EmailMessage message)
    {
        var match = LinkPattern().Match(message.Text);
        if (!match.Success) throw new InvalidOperationException("No link in the email.");
        return (Uri.UnescapeDataString(match.Groups["uid"].Value), match.Groups["token"].Value);
    }

    [GeneratedRegex(@"\?uid=(?<uid>[^&\s]+)&token=(?<token>[A-Za-z0-9_\-]+)")]
    private static partial Regex LinkPattern();
}
