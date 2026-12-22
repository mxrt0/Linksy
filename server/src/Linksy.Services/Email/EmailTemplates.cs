using System.Net;

namespace Linksy.Services.Email;

public static class EmailTemplates
{
    public static EmailMessage PasswordReset(string to, string username, string link) => Build(
        to,
        "Reset your Linksy password",
        username,
        "Someone asked to reset the password for your Linksy account. If that was you, use the button below. The link works once and expires in 2 hours.",
        "Reset password",
        link,
        "If you didn't ask for this, you can ignore this email. Your password stays the same.");

    public static EmailMessage ConfirmEmail(string to, string username, string link) => Build(
        to,
        "Confirm your email for Linksy",
        username,
        "Thanks for signing up. Please confirm that this is your email address. The link expires in 2 hours; you can send a new one from your account settings.",
        "Confirm email",
        link,
        "If you didn't create a Linksy account, you can ignore this email.");

    private static EmailMessage Build(string to, string subject, string username, string intro, string action, string link, string footer)
    {
        var name = WebUtility.HtmlEncode(username);
        var href = WebUtility.HtmlEncode(link);

        var html = $"""
            <!DOCTYPE html>
            <html><body style="margin:0;padding:24px;background:#f4f4f7;font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#111827">
              <div style="max-width:480px;margin:0 auto;background:#ffffff;border-radius:16px;padding:32px">
                <p style="margin:0 0 4px;font-size:13px;letter-spacing:2px;text-transform:uppercase;color:#6366f1">Linksy</p>
                <h1 style="margin:0 0 16px;font-size:20px">Hi {name},</h1>
                <p style="margin:0 0 24px;line-height:1.6">{WebUtility.HtmlEncode(intro)}</p>
                <a href="{href}" style="display:inline-block;background:#4f46e5;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:10px;font-weight:600">{WebUtility.HtmlEncode(action)}</a>
                <p style="margin:24px 0 0;font-size:13px;color:#6b7280;line-height:1.6">Or paste this link into your browser:<br><span style="word-break:break-all">{href}</span></p>
                <p style="margin:24px 0 0;font-size:13px;color:#6b7280">{WebUtility.HtmlEncode(footer)}</p>
              </div>
            </body></html>
            """;

        var text = $"Hi {username},\n\n{intro}\n\n{action}: {link}\n\n{footer}\n";

        return new EmailMessage(to, subject, html, text);
    }
}
