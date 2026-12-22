using System.Net;
using Linksy.Api.Background;
using Linksy.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Linksy.Tests.Integration;

/// <summary>Runs the real background queue, as production does.</summary>
[TestFixture]
public class QueuedClickTests
{
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory(queuedClicks: true);

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Redirect_ReturnsAtOnce_AndTheClickIsSavedInTheBackground()
    {
        var owner = await _factory.CreateSignedInClientAsync();
        var link = await owner.CreateLinkOkAsync("https://example.com/queued", "queued-click");
        var queue = _factory.Services.GetRequiredService<ClickQueue>();
        var savedBefore = queue.Saved;

        var response = await _factory.CreateApiClient().GetAsync($"/r/{link.ShortCode}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("https://example.com/queued"));

        // Wait on the in-memory counter, not the database, so the test never shares
        // the single SQLite connection with the writer while it is saving.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (queue.Saved == savedBefore)
        {
            if (DateTime.UtcNow > deadline) Assert.Fail("The click was never saved.");
            await Task.Delay(20);
        }

        Assert.That((await owner.GetLinksAsync()).Single().Clicks, Is.EqualTo(1));
    }
}
