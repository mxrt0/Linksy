using System.Net;
using System.Net.Http.Json;
using Linksy.Data;
using Linksy.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Linksy.Tests.Integration;

[TestFixture]
public class RedirectAndAnalyticsTests
{
    private const string DesktopChrome =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";

    private const string IPhone =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1";

    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task ShortLink_RedirectsToTheOriginalUrl()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/destination", "go-there-1");
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.ToString(), Is.EqualTo("https://example.com/destination"));
    }

    [Test]
    public async Task UnknownShortLink_RedirectsToTheNotFoundPage()
    {
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync("/r/no-such-link");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.ToString(), Does.EndWith("/not-found"));
    }

    [Test]
    public async Task DisabledShortLink_RedirectsToTheNotFoundPage_ThenWorksAgainWhenEnabled()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/toggled", "toggle-redirect");
        var visitor = _factory.CreateApiClient();

        await owner.ToggleAsync(link.Id);
        var disabled = await visitor.GetAsync($"/r/{link.ShortCode}");
        await owner.ToggleAsync(link.Id);
        var enabled = await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That(disabled.Headers.Location!.ToString(), Does.EndWith("/not-found"));
        Assert.That(enabled.Headers.Location!.ToString(), Is.EqualTo("https://example.com/toggled"));
    }

    [Test]
    public async Task ExpiredShortLink_RedirectsToTheExpiredPage()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/short-lived", "expires-soon", expiry: "1day");
        await _factory.WithDbAsync(async db =>
        {
            var entity = await db.Links.SingleAsync(l => l.Id == link.Id);
            entity.ExpiresAt = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        });
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That(response.Headers.Location!.ToString(), Does.EndWith("/expired"));
    }

    [Test]
    public async Task ProtectedShortLink_SendsVisitorsToThePasswordPage()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/private", "private-one", password: "Open-sesame1");
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.ToString(), Does.EndWith("/r/private-one/auth"));
    }

    [Test]
    public async Task ProtectedShortLink_WrongPassword_IsRefused_AndDoesNotUnlock()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/private", "private-two", password: "Open-sesame1");
        var visitor = _factory.CreateApiClient();

        var unlock = await visitor.Http.PostAsJsonAsync($"/r/{link.ShortCode}/unlock", new { password = "guess" });
        var after = await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That(unlock.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(after.Headers.Location!.ToString(), Does.EndWith("/r/private-two/auth"));
    }

    [Test]
    public async Task ProtectedShortLink_RightPassword_UnlocksForThatVisitorOnly()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/private", "private-three", password: "Open-sesame1");
        var visitor = _factory.CreateApiClient();
        var stranger = _factory.CreateApiClient();

        var unlock = await visitor.Http.PostAsJsonAsync($"/r/{link.ShortCode}/unlock", new { password = "Open-sesame1" });
        var unlocked = await visitor.GetAsync($"/r/{link.ShortCode}");
        var other = await stranger.GetAsync($"/r/{link.ShortCode}");

        Assert.That(unlock.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(unlocked.Headers.Location!.ToString(), Is.EqualTo("https://example.com/private"));
        Assert.That(other.Headers.Location!.ToString(), Does.EndWith("/r/private-three/auth"));
    }

    [Test]
    public async Task ProtectedShortLink_OwnerSkipsThePasswordPage()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/private", "private-four", password: "Open-sesame1");

        var response = await owner.GetAsync($"/r/{link.ShortCode}");

        Assert.That(response.Headers.Location!.ToString(), Is.EqualTo("https://example.com/private"));
    }

    [Test]
    public async Task EachVisit_IsCountedAsAClick()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/counted", "count-me-in");
        var visitor = _factory.CreateApiClient();

        await visitor.GetAsync($"/r/{link.ShortCode}");
        await visitor.GetAsync($"/r/{link.ShortCode}");
        await visitor.GetAsync($"/r/{link.ShortCode}");

        Assert.That((await owner.GetLinksAsync()).Single().Clicks, Is.EqualTo(3));
    }

    [Test]
    public async Task Analytics_BreaksClicksDownByReferrerAndDevice()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/analysed", "analyse-this");
        var visitor = _factory.CreateApiClient();

        await Visit(visitor, link.ShortCode, DesktopChrome, referer: "https://www.google.com/");
        await Visit(visitor, link.ShortCode, DesktopChrome, referer: "https://twitter.com/someone");
        await Visit(visitor, link.ShortCode, IPhone, referer: "https://discord.com/channels/1");
        await Visit(visitor, link.ShortCode, IPhone, referer: "https://unknown-site.example/");
        await Visit(visitor, link.ShortCode, DesktopChrome, referer: null);
        await Visit(visitor, link.ShortCode, IPhone, referer: null, query: "?source=qr");

        var analytics = await ApiClient.ReadAsync<AnalyticsResponse>(await owner.GetAsync($"/api/analytics/{link.Id}"));

        Assert.That(analytics.TotalClicks, Is.EqualTo(6));
        Assert.That(Count(analytics.Referrers, "Google"), Is.EqualTo(1));
        Assert.That(Count(analytics.Referrers, "Twitter/X"), Is.EqualTo(1));
        Assert.That(Count(analytics.Referrers, "Discord"), Is.EqualTo(1));
        Assert.That(Count(analytics.Referrers, "Other"), Is.EqualTo(1));
        Assert.That(Count(analytics.Referrers, "Direct"), Is.EqualTo(1));
        Assert.That(Count(analytics.Referrers, "QR"), Is.EqualTo(1));
        Assert.That(analytics.Devices.Single(d => d.Device == "Desktop").Count, Is.EqualTo(3));
        Assert.That(analytics.Devices.Single(d => d.Device == "Mobile").Count, Is.EqualTo(3));
        Assert.That(analytics.ClicksByDay.Sum(d => d.Count), Is.EqualTo(6));
    }

    [Test]
    public async Task Analytics_OnlyCountsTheRequestedWindow()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/windowed", "window-shop");
        var visitor = _factory.CreateApiClient();
        await visitor.GetAsync($"/r/{link.ShortCode}");
        await visitor.GetAsync($"/r/{link.ShortCode}");
        await _factory.WithDbAsync(async db =>
        {
            var oldest = await db.Clicks.Where(c => c.LinkId == link.Id).OrderBy(c => c.ClickedAt).FirstAsync();
            oldest.ClickedAt = DateTime.UtcNow.AddDays(-20);
            await db.SaveChangesAsync();
        });

        var lastWeek = await ApiClient.ReadAsync<AnalyticsResponse>(await owner.GetAsync($"/api/analytics/{link.Id}?days=7"));
        var lastMonth = await ApiClient.ReadAsync<AnalyticsResponse>(await owner.GetAsync($"/api/analytics/{link.Id}?days=30"));

        Assert.That(lastWeek.TotalClicks, Is.EqualTo(1));
        Assert.That(lastMonth.TotalClicks, Is.EqualTo(2));
    }

    [Test]
    public async Task Analytics_ForALinkWithNoVisits_IsEmpty()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync();

        var analytics = await ApiClient.ReadAsync<AnalyticsResponse>(await owner.GetAsync($"/api/analytics/{link.Id}"));

        Assert.That(analytics.TotalClicks, Is.Zero);
        Assert.That(analytics.ClicksByDay, Is.Empty);
        Assert.That(analytics.Referrers, Is.Empty);
        Assert.That(analytics.Devices, Is.Empty);
    }

    [Test]
    public async Task DeletingALink_RemovesItsClicks()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/gone", "soon-gone-1");
        await _factory.CreateApiClient().GetAsync($"/r/{link.ShortCode}");

        await owner.DeleteAsync(link.Id);

        await _factory.WithDbAsync(async db =>
            Assert.That(await db.Clicks.CountAsync(c => c.LinkId == link.Id), Is.Zero));
    }

    private static int Count(IEnumerable<ReferrerStat> stats, string source)
        => stats.SingleOrDefault(s => s.Source == source)?.Count ?? 0;

    private static async Task Visit(ApiClient client, string code, string userAgent, string? referer, string query = "")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/r/{code}{query}");
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        if (referer is not null)
        {
            request.Headers.TryAddWithoutValidation("Referer", referer);
        }

        await client.Http.SendAsync(request);
    }
}
