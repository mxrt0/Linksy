using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Linksy.Common.Utilities;

public static class ClientPrivacy
{
    public const string UnknownAddress = "unknown";
    public const int VisitorIdLength = 32;

    private const string KeyDerivationLabel = "linksy-visitor";

    public static string AnonymiseIp(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || !IPAddress.TryParse(address.Trim(), out var ip))
        {
            return UnknownAddress;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        var bytes = ip.GetAddressBytes();

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            bytes[3] = 0;
            return new IPAddress(bytes).ToString();
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            Array.Clear(bytes, 6, bytes.Length - 6);
            return new IPAddress(bytes).ToString();
        }

        return UnknownAddress;
    }

    public static byte[] DeriveVisitorKey(string? configuredKey, string fallbackSecret)
    {
        if (!string.IsNullOrWhiteSpace(configuredKey))
        {
            return Encoding.UTF8.GetBytes(configuredKey);
        }

        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(fallbackSecret), Encoding.UTF8.GetBytes(KeyDerivationLabel));
    }

    public static string VisitorId(byte[] key, string? address, string? userAgent)
    {
        var input = Encoding.UTF8.GetBytes($"{address?.Trim()}|{userAgent}");
        var hash = HMACSHA256.HashData(key, input);

        return Convert.ToHexStringLower(hash)[..VisitorIdLength];
    }
}
