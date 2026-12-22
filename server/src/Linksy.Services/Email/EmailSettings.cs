namespace Linksy.Services.Email;

/// <summary>Bound from the "Email" configuration section.</summary>
public sealed class EmailSettings
{
    public string? ResendApiKey { get; set; }
    public string? From { get; set; }
    public string? PickupDirectory { get; set; }

    public bool UsesResend => !string.IsNullOrWhiteSpace(ResendApiKey) && !string.IsNullOrWhiteSpace(From);
    public bool UsesPickupDirectory => !string.IsNullOrWhiteSpace(PickupDirectory);
}
