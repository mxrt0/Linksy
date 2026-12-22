using System.Text.Json;

namespace Linksy.Services.Email;

/// <summary>Writes each email to a JSON file instead of sending it. For local development and browser tests.</summary>
public sealed class PickupDirectoryEmailSender(string directory) : IEmailSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public bool IsEnabled => true;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(directory);
        var name = $"{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json";
        var path = Path.Combine(directory, name);
        var temp = path + ".tmp";

        // Write then rename, so a reader never sees a half-written file.
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(message, Json), cancellationToken);
        File.Move(temp, path);
    }
}
