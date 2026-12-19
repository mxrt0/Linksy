using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Linksy.Tests.Support;

public sealed class ApiClient(HttpClient http)
{
    private static int _userCounter;

    public HttpClient Http { get; } = http;
    public string Username { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string Password { get; } = "Passw0rd!";

    public async Task<HttpResponseMessage> RegisterAsync(string? username = null, string? email = null, string? password = null)
    {
        var n = Interlocked.Increment(ref _userCounter);
        Username = username ?? $"user_{n}";
        Email = email ?? $"user{n}@example.test";

        return await Http.PostAsJsonAsync("/api/auth/register", new
        {
            username = Username,
            email = Email,
            password = password ?? Password
        });
    }

    public Task<HttpResponseMessage> LoginAsync(string email, string password)
        => Http.PostAsJsonAsync("/api/auth/login", new { email, password });

    public Task<HttpResponseMessage> CreateLinkAsync(
        string url,
        string? shortCode = null,
        string? password = null,
        string expiry = "never")
        => Http.PostAsJsonAsync("/api/links", new
        {
            originalUrl = url,
            shortCode,
            password,
            expiry
        });

    public async Task<LinkResponse> CreateLinkOkAsync(
        string url = "https://example.com/page",
        string? shortCode = null,
        string? password = null,
        string expiry = "never")
    {
        var response = await CreateLinkAsync(url, shortCode, password, expiry);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LinkResponse>(Json))!;
    }

    public async Task<List<LinkResponse>> GetLinksAsync()
        => (await Http.GetFromJsonAsync<List<LinkResponse>>("/api/links", Json))!;

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public Task<HttpResponseMessage> ToggleAsync(Guid id) => Http.PatchAsync($"/api/links/{id}", null);

    public Task<HttpResponseMessage> DeleteAsync(Guid id) => Http.DeleteAsync($"/api/links/{id}");

    public Task<HttpResponseMessage> UpdateLinkAsync(
        Guid id,
        string url,
        string shortCode,
        string expiry = "never",
        bool isActive = true,
        string? password = null,
        bool removePassword = false)
        => Http.PutAsJsonAsync($"/api/links/{id}", new
        {
            originalUrl = url,
            shortCode,
            expiry,
            isActive,
            password,
            removePassword
        });

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<T>(Json))!;
}

public sealed record LinkResponse(
    Guid Id,
    string ShortCode,
    string OriginalUrl,
    string ShortUrl,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    bool IsActive,
    bool IsPasswordProtected,
    int Clicks);

public sealed record AnalyticsResponse(
    Guid LinkId,
    int TotalClicks,
    int UniqueVisitors,
    List<DailyClicks> ClicksByDay,
    List<ReferrerStat> Referrers,
    List<DeviceStat> Devices,
    List<BreakdownStat> Browsers,
    List<BreakdownStat> OperatingSystems,
    List<BreakdownStat> TopSites);

public sealed record DailyClicks(DateTime Date, int Count);
public sealed record ReferrerStat(string Source, int Count);
public sealed record DeviceStat(string Device, int Count);
public sealed record BreakdownStat(string Name, int Count);
