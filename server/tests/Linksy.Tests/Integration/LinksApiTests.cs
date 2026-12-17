using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linksy.Tests.Support;

namespace Linksy.Tests.Integration;

[TestFixture]
public class LinksApiTests
{
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Create_WithoutAlias_GeneratesASevenCharacterCode()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var link = await client.CreateLinkOkAsync("https://example.com/long/path?x=1");

        Assert.That(link.ShortCode, Has.Length.EqualTo(7));
        Assert.That(link.ShortCode, Does.Match("^[a-zA-Z0-9]+$"));
        Assert.That(link.OriginalUrl, Is.EqualTo("https://example.com/long/path?x=1"));
        Assert.That(link.IsActive, Is.True);
        Assert.That(link.IsPasswordProtected, Is.False);
        Assert.That(link.ExpiresAt, Is.Null);
        Assert.That(link.Clicks, Is.Zero);
    }

    [Test]
    public async Task Create_WithCustomAlias_UsesIt()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var link = await client.CreateLinkOkAsync(shortCode: "my-portfolio");

        Assert.That(link.ShortCode, Is.EqualTo("my-portfolio"));
    }

    [Test]
    public async Task Create_NormalisesTheAliasItStores()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var link = await client.CreateLinkOkAsync(shortCode: "  My Launch Page ");

        Assert.That(link.ShortCode, Is.EqualTo("my-launch-page"));
    }

    [Test]
    public async Task Create_WithSameAliasDifferentCase_IsTaken()
    {
        var client = await _factory.CreateSignedInClientAsync();
        await client.CreateLinkOkAsync(shortCode: "same-name");

        var response = await client.CreateLinkAsync("https://example.com/other", shortCode: "SAME-NAME");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Create_WithTakenAlias_ReturnsSuggestions()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        await owner.CreateLinkOkAsync(shortCode: "taken-alias");
        var other = await _factory.CreateSignedInClientAsync();

        var response = await other.CreateLinkAsync("https://example.com/b", shortCode: "taken-alias");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await response.Content.ReadFromJsonAsync<FailureBody>(ApiClient.Json);
        Assert.That(body!.Error, Is.EqualTo("Taken"));
        Assert.That(body.Suggestions, Is.Not.Empty);
        Assert.That(body.Suggestions, Does.Not.Contain("taken-alias"));
    }

    [TestCase("api", "Reserved")]
    [TestCase("admin", "Reserved")]
    [TestCase("ab", "TooShort")]
    [TestCase("this-alias-is-way-too-long", "TooLong")]
    [TestCase("bad_alias!", "InvalidFormat")]
    public async Task Create_WithUnacceptableAlias_ExplainsWhy(string alias, string reason)
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.CreateLinkAsync("https://example.com", shortCode: alias);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await response.Content.ReadFromJsonAsync<FailureBody>(ApiClient.Json);
        Assert.That(body!.Error, Is.EqualTo(reason));
    }

    [Test]
    public async Task Create_WithInvalidUrl_IsRejected()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.CreateLinkAsync("not a url");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Create_WithUnknownExpiry_IsRejected()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.CreateLinkAsync("https://example.com", expiry: "forever");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("1day", 1)]
    [TestCase("7days", 7)]
    [TestCase("30days", 30)]
    public async Task Create_WithExpiry_SetsExpiryDate(string expiry, int days)
    {
        var client = await _factory.CreateSignedInClientAsync();

        var link = await client.CreateLinkOkAsync(expiry: expiry);

        Assert.That(link.ExpiresAt, Is.Not.Null);
        Assert.That(link.ExpiresAt!.Value, Is.EqualTo(DateTime.UtcNow.AddDays(days)).Within(TimeSpan.FromMinutes(2)));
    }

    [Test]
    public async Task Create_WithPassword_MarksLinkProtected_WithoutLeakingThePassword()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.CreateLinkAsync("https://example.com/secret", password: "Sup3r-secret");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(raw, Does.Contain("\"isPasswordProtected\":true"));
        Assert.That(raw, Does.Not.Contain("Sup3r-secret"));
        Assert.That(raw.ToLowerInvariant(), Does.Not.Contain("passwordhash"));
    }

    [Test]
    public async Task Dates_AreSerialisedAsUtc()
    {
        var client = await _factory.CreateSignedInClientAsync();
        await client.CreateLinkOkAsync(expiry: "7days");

        var raw = await client.Http.GetStringAsync("/api/links");
        using var json = JsonDocument.Parse(raw);
        var link = json.RootElement[0];

        Assert.That(link.GetProperty("createdAt").GetString(), Does.EndWith("Z"));
        Assert.That(link.GetProperty("expiresAt").GetString(), Does.EndWith("Z"));
    }

    [Test]
    public async Task List_ReturnsOnlyTheCallersLinks()
    {
        var alice = await _factory.CreateSignedInClientAsync();
        var bob = await _factory.CreateSignedInClientAsync();
        var aliceLink = await alice.CreateLinkOkAsync();
        await bob.CreateLinkOkAsync();
        await bob.CreateLinkOkAsync();

        var aliceLinks = await alice.GetLinksAsync();
        var bobLinks = await bob.GetLinksAsync();

        Assert.That(aliceLinks.Select(l => l.Id), Is.EqualTo(new[] { aliceLink.Id }));
        Assert.That(bobLinks, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Anonymous_CannotCreateOrListLinks()
    {
        var visitor = _factory.CreateApiClient();

        Assert.That((await visitor.CreateLinkAsync("https://example.com")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await visitor.GetAsync("/api/links")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Toggle_FlipsTheActiveFlagBothWays()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync();

        var off = await ApiClient.ReadAsync<LinkResponse>(await client.ToggleAsync(link.Id));
        var on = await ApiClient.ReadAsync<LinkResponse>(await client.ToggleAsync(link.Id));

        Assert.That(off.IsActive, Is.False);
        Assert.That(on.IsActive, Is.True);
    }

    [Test]
    public async Task Delete_RemovesTheLink()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync();

        var response = await client.DeleteAsync(link.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await client.GetLinksAsync(), Is.Empty);
    }

    [Test]
    public async Task Delete_UnknownLink_IsRejected()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var response = await client.DeleteAsync(Guid.NewGuid());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Update_ChangesUrlAliasAndExpiry()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync(shortCode: "before-edit");

        var response = await client.UpdateLinkAsync(link.Id, "https://example.com/after", "after-edit", "30days");
        var updated = await ApiClient.ReadAsync<LinkResponse>(response);

        Assert.That(updated.OriginalUrl, Is.EqualTo("https://example.com/after"));
        Assert.That(updated.ShortCode, Is.EqualTo("after-edit"));
        Assert.That(updated.ExpiresAt, Is.Not.Null);
    }

    [Test]
    public async Task Update_KeepingTheSameAlias_IsAllowed()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync(shortCode: "keep-this-one");

        var response = await client.UpdateLinkAsync(link.Id, "https://example.com/changed", "keep-this-one");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Update_ToAnAliasAnotherLinkUses_IsRejected()
    {
        var client = await _factory.CreateSignedInClientAsync();
        await client.CreateLinkOkAsync(shortCode: "already-used");
        var link = await client.CreateLinkOkAsync(shortCode: "to-be-renamed");

        var response = await client.UpdateLinkAsync(link.Id, link.OriginalUrl, "already-used");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Update_CanAddAndRemoveAPassword()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync(shortCode: "lock-and-unlock");

        var locked = await ApiClient.ReadAsync<LinkResponse>(
            await client.UpdateLinkAsync(link.Id, link.OriginalUrl, link.ShortCode, password: "Hunter2-pass"));
        var unlocked = await ApiClient.ReadAsync<LinkResponse>(
            await client.UpdateLinkAsync(link.Id, link.OriginalUrl, link.ShortCode, removePassword: true));

        Assert.That(locked.IsPasswordProtected, Is.True);
        Assert.That(unlocked.IsPasswordProtected, Is.False);
    }

    [Test]
    public async Task Update_WithoutPasswordFields_KeepsTheExistingPassword()
    {
        var client = await _factory.CreateSignedInClientAsync();
        var link = await client.CreateLinkOkAsync(shortCode: "stay-locked", password: "Hunter2-pass");

        var updated = await ApiClient.ReadAsync<LinkResponse>(
            await client.UpdateLinkAsync(link.Id, "https://example.com/new-target", link.ShortCode));

        Assert.That(updated.IsPasswordProtected, Is.True);
    }

    [Test]
    public async Task AliasCheck_ReportsAvailabilityAndSuggestions()
    {
        var client = await _factory.CreateSignedInClientAsync();
        await client.CreateLinkOkAsync(shortCode: "check-me-out");

        var taken = await client.Http.GetFromJsonAsync<AliasCheckBody>("/api/links/alias/check?alias=check-me-out", ApiClient.Json);
        var free = await client.Http.GetFromJsonAsync<AliasCheckBody>("/api/links/alias/check?alias=totally-free", ApiClient.Json);

        Assert.That(taken!.IsAvailable, Is.False);
        Assert.That(taken.Reason, Is.EqualTo("Taken"));
        Assert.That(taken.Suggestions, Is.Not.Empty);
        Assert.That(free!.IsAvailable, Is.True);
    }

    [Test]
    public async Task AliasCheck_RequiresASession()
    {
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync("/api/links/alias/check?alias=anything");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AliasPreview_ReturnsAFreshCode()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var first = await client.Http.GetFromJsonAsync<PreviewBody>("/api/links/alias/preview", ApiClient.Json);
        var second = await client.Http.GetFromJsonAsync<PreviewBody>("/api/links/alias/preview", ApiClient.Json);

        Assert.That(first!.Preview, Has.Length.EqualTo(7));
        Assert.That(first.Preview, Is.Not.EqualTo(second!.Preview));
    }

    private sealed record FailureBody(bool Success, string Error, List<string>? Suggestions);

    private sealed record AliasCheckBody(bool IsAvailable, string? Reason, List<string>? Suggestions);

    private sealed record PreviewBody(string Preview);
}
