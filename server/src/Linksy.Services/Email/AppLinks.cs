using System.Buffers.Text;
using System.Text;

namespace Linksy.Services.Email;

/// <summary>Builds the links that go into emails, pointing at the client app.</summary>
public sealed class AppLinks(string frontendOrigin)
{
    private readonly string _origin = frontendOrigin.TrimEnd('/');

    public string ResetPassword(string userId, string token) => Build("reset-password", userId, token);

    public string ConfirmEmail(string userId, string token) => Build("confirm-email", userId, token);

    /// <summary>Identity tokens contain '+', '/' and '='; this makes them safe in a query string.</summary>
    public static string EncodeToken(string token) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));

    public static bool TryDecodeToken(string? encoded, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrWhiteSpace(encoded)) return false;

        try
        {
            token = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded));
            return token.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private string Build(string path, string userId, string token)
        => $"{_origin}/{path}?uid={Uri.EscapeDataString(userId)}&token={EncodeToken(token)}";
}
