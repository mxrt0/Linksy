using System.Net;
using System.Net.Http.Json;
using Linksy.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Linksy.Tests.Integration;

[TestFixture]
public class DeleteAccountTests
{
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Delete_RemovesTheUserTheirLinksAndClicks_AndEndsTheSession()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/going-away", "going-away");
        await _factory.CreateApiClient().GetAsync($"/r/{link.ShortCode}");
        await _factory.CreateApiClient().GetAsync($"/r/{link.ShortCode}");

        var response = await DeleteAsync(owner, owner.Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var cleared = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("jwt="));
        Assert.That(cleared, Does.StartWith("jwt=;"));
        Assert.That((await owner.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        await _factory.WithDbAsync(async db =>
        {
            Assert.That(await db.Users.AnyAsync(u => u.Email == owner.Email), Is.False);
            Assert.That(await db.Links.AnyAsync(l => l.Id == link.Id), Is.False);
            Assert.That(await db.Clicks.AnyAsync(c => c.LinkId == link.Id), Is.False);
        });

        var redirect = await _factory.CreateApiClient().GetAsync($"/r/{link.ShortCode}");
        Assert.That(redirect.Headers.Location!.ToString(), Does.EndWith("/not-found"));
    }

    [Test]
    public async Task Delete_WithTheWrongPassword_KeepsEverything()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/staying", "staying-put");

        var response = await DeleteAsync(owner, "Not-The-Passw0rd!");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body, Does.Contain("password:Incorrect password."));
        Assert.That((await owner.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await owner.GetLinksAsync()).Select(l => l.Id), Does.Contain(link.Id));
    }

    [Test]
    public async Task Delete_WithoutASession_IsUnauthorised()
    {
        var visitor = _factory.CreateApiClient();

        var response = await DeleteAsync(visitor, "whatever");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Delete_LeavesOtherUsersUntouched()
    {
        var leaving = await _factory.CreateSignedInClientAsync();
        var staying = await _factory.CreateSignedInClientAsync();
        await leaving.CreateLinkOkAsync("https://example.com/leaving", "leaving-link");
        var kept = await staying.CreateLinkOkAsync("https://example.com/kept", "kept-link");
        await _factory.CreateApiClient().GetAsync($"/r/{kept.ShortCode}");

        await DeleteAsync(leaving, leaving.Password);

        var links = await staying.GetLinksAsync();
        Assert.That(links.Single(l => l.Id == kept.Id).Clicks, Is.EqualTo(1));
        Assert.That((await staying.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    private static Task<HttpResponseMessage> DeleteAsync(ApiClient client, string password)
        => client.Http.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account")
        {
            Content = JsonContent.Create(new { password })
        });
}
