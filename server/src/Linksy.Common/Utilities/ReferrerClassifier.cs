namespace Linksy.Common.Utilities;

public static class ReferrerClassifier
{
    public const string QrMarker = "qr";

    public static string Classify(string? referrer)
    {
        if (string.IsNullOrWhiteSpace(referrer))
        {
            return "Direct";
        }

        if (referrer.Contains("google"))
        {
            return "Google";
        }

        if (referrer.Contains("twitter"))
        {
            return "Twitter/X";
        }

        if (referrer.Contains("discord"))
        {
            return "Discord";
        }

        return referrer.Trim() == QrMarker ? "QR" : "Other";
    }

    public static string? Host(string? referrer)
    {
        if (string.IsNullOrWhiteSpace(referrer) || referrer.Trim() == QrMarker)
        {
            return null;
        }

        if (!Uri.TryCreate(referrer.Trim(), UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();

        return host.StartsWith("www.") ? host[4..] : host;
    }
}
