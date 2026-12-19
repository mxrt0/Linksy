using System.Net;
using Linksy.Common.Utilities;
using Linksy.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Linksy.Tests.Integration;

[TestFixture]
public class AnalyticsInsightsTests
{
    private const string DesktopChrome =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";

    private const string DesktopFirefox =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:125.0) Gecko/20100101 Firefox/125.0";

    private const string IPhone =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1";

    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task UniqueVisitors_CountsEachAddressAndBrowserPairOnce()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/unique", "unique-visits");
        var firstVisitor = _factory.CreateApiClient();
        var secondVisitor = _factory.CreateApiClient();

        await Visit(firstVisitor, link.ShortCode, DesktopChrome);
        await Visit(firstVisitor, link.ShortCode, DesktopChrome);
        await Visit(firstVisitor, link.ShortCode, DesktopFirefox);
        await Visit(secondVisitor, link.ShortCode, DesktopChrome);

        var analytics = await GetAnalyticsAsync(owner, link.Id);

        Assert.That(analytics.TotalClicks, Is.EqualTo(4));
        Assert.That(analytics.UniqueVisitors, Is.EqualTo(3));
    }

    [Test]
    public async Task Analytics_BreaksClicksDownByBrowserOperatingSystemAndSite()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/breakdown", "breakdown-1");
        var visitor = _factory.CreateApiClient();

        await Visit(visitor, link.ShortCode, DesktopChrome, "https://www.news.example/article");
        await Visit(visitor, link.ShortCode, DesktopChrome, "https://news.example/other");
        await Visit(visitor, link.ShortCode, DesktopFirefox, "https://blog.example/");
        await Visit(visitor, link.ShortCode, IPhone, null, "?source=qr");

        var analytics = await GetAnalyticsAsync(owner, link.Id);

        Assert.That(Count(analytics.Browsers, "Chrome"), Is.EqualTo(2));
        Assert.That(Count(analytics.Browsers, "Firefox"), Is.EqualTo(1));
        Assert.That(analytics.Browsers.Sum(b => b.Count), Is.EqualTo(4));
        Assert.That(Count(analytics.OperatingSystems, "Windows"), Is.EqualTo(3));
        Assert.That(Count(analytics.OperatingSystems, "iOS"), Is.EqualTo(1));
        Assert.That(analytics.TopSites.Select(s => s.Name), Is.EqualTo(new[] { "news.example", "blog.example" }));
        Assert.That(Count(analytics.TopSites, "news.example"), Is.EqualTo(2));
    }

    [Test]
    public async Task StoredClicks_KeepOnlyAnAnonymisedAddress()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/private", "private-click");
        var visitor = _factory.CreateApiClient();
        var forwardedFor = visitor.Http.DefaultRequestHeaders.GetValues("X-Forwarded-For").Single();

        await Visit(visitor, link.ShortCode, DesktopChrome);

        await _factory.WithDbAsync(async db =>
        {
            var click = await db.Clicks.SingleAsync(c => c.LinkId == link.Id);

            Assert.That(click.IpAddress, Is.EqualTo(ClientPrivacy.AnonymiseIp(forwardedFor)));
            Assert.That(click.IpAddress, Does.EndWith(".0"));
            Assert.That(click.IpAddress, Is.Not.EqualTo(forwardedFor));
            Assert.That(click.VisitorId, Has.Length.EqualTo(ClientPrivacy.VisitorIdLength));
        });
    }

    [Test]
    public async Task Export_ForTheOwner_ReturnsCsvWithoutAddresses()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/exported", "export-me");
        var visitor = _factory.CreateApiClient();
        var forwardedFor = visitor.Http.DefaultRequestHeaders.GetValues("X-Forwarded-For").Single();

        await Visit(visitor, link.ShortCode, DesktopChrome, "https://www.google.com/search?q=linksy");
        await Visit(visitor, link.ShortCode, IPhone, null, "?source=qr");

        var response = await owner.GetAsync($"/api/analytics/{link.Id}/export?days=30");
        var body = await response.Content.ReadAsStringAsync();
        var lines = body.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType!.MediaType, Is.EqualTo("text/csv"));
        Assert.That(lines[0], Is.EqualTo("clicked_at_utc,source,referrer_host,device,browser,os"));
        Assert.That(lines, Has.Length.EqualTo(3));
        Assert.That(lines[1], Does.Contain(",Google,google.com,Desktop,Chrome,Windows"));
        Assert.That(lines[2], Does.Contain(",QR,,Mobile,"));
        Assert.That(body, Does.Not.Contain(forwardedFor));
        Assert.That(body, Does.Not.Contain(ClientPrivacy.AnonymiseIp(forwardedFor)));
    }

    [Test]
    public async Task Export_ForSomeoneElsesLink_IsNotFound()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/not-yours", "not-yours-csv");
        var intruder = await _factory.CreateSignedInClientAsync();

        var response = await intruder.GetAsync($"/api/analytics/{link.Id}/export");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Export_WithoutASession_IsUnauthorised()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/anon-csv", "anon-csv");

        var response = await _factory.CreateApiClient().GetAsync($"/api/analytics/{link.Id}/export");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task LinkList_ReportsEachLinksOwnClickCount()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var busy = await owner.CreateLinkOkAsync("https://example.com/busy", "busy-link");
        var quiet = await owner.CreateLinkOkAsync("https://example.com/quiet", "quiet-link");
        var unvisited = await owner.CreateLinkOkAsync("https://example.com/unvisited", "unvisited-link");
        var visitor = _factory.CreateApiClient();

        await Visit(visitor, busy.ShortCode, DesktopChrome);
        await Visit(visitor, busy.ShortCode, DesktopChrome);
        await Visit(visitor, busy.ShortCode, DesktopChrome);
        await Visit(visitor, quiet.ShortCode, DesktopChrome);

        var links = await owner.GetLinksAsync();

        Assert.That(links.Single(l => l.Id == busy.Id).Clicks, Is.EqualTo(3));
        Assert.That(links.Single(l => l.Id == quiet.Id).Clicks, Is.EqualTo(1));
        Assert.That(links.Single(l => l.Id == unvisited.Id).Clicks, Is.Zero);
    }

    [Test]
    public async Task Health_ReportsHealthyWithoutASession()
    {
        var response = await _factory.CreateApiClient().GetAsync("/api/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Healthy"));
    }

    private static async Task<AnalyticsResponse> GetAnalyticsAsync(ApiClient owner, Guid linkId)
        => await ApiClient.ReadAsync<AnalyticsResponse>(await owner.GetAsync($"/api/analytics/{linkId}"));

    private static int Count(IEnumerable<BreakdownStat> stats, string name)
        => stats.SingleOrDefault(s => s.Name == name)?.Count ?? 0;

    private static async Task Visit(ApiClient client, string code, string userAgent, string? referer = null, string query = "")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/r/{code}{query}");
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        if (referer is not null)
        {
            request.Headers.TryAddWithoutValidation("Referer", referer);
        }

        var response = await client.Http.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
    }
}
