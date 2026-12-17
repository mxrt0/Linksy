using System.Net;
using Linksy.Tests.Support;

namespace Linksy.Tests.Integration;

[TestFixture]
public class OwnershipTests
{
    private LinksyFactory _factory = null!;
    private ApiClient _owner = null!;
    private ApiClient _intruder = null!;
    private LinkResponse _link = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [SetUp]
    public async Task CreateUsersAndALink()
    {
        _owner = await _factory.CreateSignedInClientAsync();
        _intruder = await _factory.CreateSignedInClientAsync();
        _link = await _owner.CreateLinkOkAsync("https://example.com/owners-page", "owners-page-" + Guid.NewGuid().ToString("N")[..6]);
    }

    [Test]
    public async Task Toggle_ByAnotherUser_IsRejected_AndChangesNothing()
    {
        var response = await _intruder.ToggleAsync(_link.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await _owner.GetLinksAsync()).Single().IsActive, Is.True);
    }

    [Test]
    public async Task Delete_ByAnotherUser_IsRejected_AndKeepsTheLink()
    {
        var response = await _intruder.DeleteAsync(_link.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await _owner.GetLinksAsync(), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Update_ByAnotherUser_IsRejected_AndKeepsTheOriginalTarget()
    {
        var response = await _intruder.UpdateLinkAsync(_link.Id, "https://evil.example/phish", _link.ShortCode);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await _owner.GetLinksAsync()).Single().OriginalUrl, Is.EqualTo("https://example.com/owners-page"));
    }

    [Test]
    public async Task Analytics_ForAnotherUsersLink_IsNotFound()
    {
        var response = await _intruder.GetAsync($"/api/analytics/{_link.Id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Analytics_WithoutSession_IsUnauthorized()
    {
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync($"/api/analytics/{_link.Id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Anonymous_CannotToggleDeleteOrUpdate()
    {
        var visitor = _factory.CreateApiClient();

        Assert.That((await visitor.ToggleAsync(_link.Id)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await visitor.DeleteAsync(_link.Id)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await visitor.UpdateLinkAsync(_link.Id, "https://x.example", _link.ShortCode)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
