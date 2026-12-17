using System.Net;
using System.Net.Http.Json;
using Linksy.Tests.Support;

namespace Linksy.Tests.Integration;

[TestFixture]
public class AccountApiTests
{
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Profile_RequiresASession()
    {
        var visitor = _factory.CreateApiClient();

        Assert.That((await visitor.GetAsync("/api/account/profile")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await visitor.Http.PutAsJsonAsync("/api/account/profile", new { displayName = "Someone" })).StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Profile_ReturnsTheSignedInUsersDetails()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var profile = await client.Http.GetFromJsonAsync<ProfileBody>("/api/account/profile", ApiClient.Json);

        Assert.That(profile!.UserName, Is.EqualTo(client.Username));
        Assert.That(profile.Email, Is.EqualTo(client.Email));
        Assert.That(profile.CreationDate, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(2)));
    }

    [Test]
    public async Task UpdateProfile_PersistsTheChanges()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.Http.PutAsJsonAsync("/api/account/profile", new
        {
            displayName = "Ada Lovelace",
            defaultAnalyticsRange = 1,
            weeklySummaryEnabled = true,
            expiryReminderEnabled = true
        });
        var reloaded = await client.Http.GetFromJsonAsync<ProfileBody>("/api/account/profile", ApiClient.Json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(reloaded!.DisplayName, Is.EqualTo("Ada Lovelace"));
        Assert.That(reloaded.WeeklySummaryEnabled, Is.True);
        Assert.That(reloaded.ExpiryReminderEnabled, Is.True);
    }

    [TestCase("A")]
    [TestCase("This display name is far longer than the fifty characters allowed")]
    public async Task UpdateProfile_WithInvalidDisplayName_IsRejected(string displayName)
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.Http.PutAsJsonAsync("/api/account/profile", new { displayName });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task ChangePassword_WithTheRightCurrentPassword_SwitchesPasswords_AndEndsTheSession()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.Http.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = client.Password,
            newPassword = "Brand-New-Passw0rd!"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That((await client.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        var visitor = _factory.CreateApiClient();
        Assert.That((await visitor.LoginAsync(client.Email, client.Password)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await visitor.LoginAsync(client.Email, "Brand-New-Passw0rd!")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ChangePassword_WithTheWrongCurrentPassword_IsRejected_AndPointsAtTheField()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.Http.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = "not-my-password",
            newPassword = "Brand-New-Passw0rd!"
        });
        var body = await response.Content.ReadFromJsonAsync<FailureBody>(ApiClient.Json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body!.Suggestions, Has.Some.StartsWith("currentPassword:"));
    }

    [Test]
    public async Task ChangePassword_ToAWeakPassword_IsRejected_AndPointsAtTheField()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.Http.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = client.Password,
            newPassword = "abc"
        });
        var body = await response.Content.ReadFromJsonAsync<FailureBody>(ApiClient.Json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body!.Suggestions, Has.All.StartsWith("newPassword:"));
    }

    private sealed record ProfileBody(
        string DisplayName,
        string UserName,
        string Email,
        bool WeeklySummaryEnabled,
        bool ExpiryReminderEnabled,
        DateTime CreationDate);

    private sealed record FailureBody(bool Success, string Error, List<string>? Suggestions);
}
