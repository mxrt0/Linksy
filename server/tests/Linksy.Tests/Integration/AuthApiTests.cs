using System.Net;
using System.Net.Http.Json;
using Linksy.Tests.Support;

namespace Linksy.Tests.Integration;

[TestFixture]
public class AuthApiTests
{
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Register_ReturnsUsername_AndSignsTheUserIn()
    {
        var client = _factory.CreateApiClient();

        var response = await client.RegisterAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var me = await client.GetAsync("/api/auth/me");
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await me.Content.ReadAsStringAsync(), Does.Contain(client.Username));
    }

    [Test]
    public async Task Register_IssuesAnHttpOnlySecureJwtCookie()
    {
        var client = _factory.CreateApiClient();

        var response = await client.RegisterAsync();

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("jwt="));
        Assert.That(cookie, Does.Contain("httponly").IgnoreCase);
        Assert.That(cookie, Does.Contain("secure").IgnoreCase);
    }

    [Test]
    public async Task Register_StoresUsernameAsDisplayName()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var profile = await client.Http.GetFromJsonAsync<ProfileResponse>("/api/account/profile", ApiClient.Json);

        Assert.That(profile!.DisplayName, Is.EqualTo(client.Username));
    }

    [Test]
    public async Task Register_WithDuplicateEmail_IsRejected()
    {
        var first = _factory.CreateApiClient();
        await first.RegisterAsync();

        var second = _factory.CreateApiClient();
        var response = await second.RegisterAsync(email: first.Email);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Register_WithDuplicateUsername_IsRejected()
    {
        var first = _factory.CreateApiClient();
        await first.RegisterAsync();

        var second = _factory.CreateApiClient();
        var response = await second.RegisterAsync(username: first.Username);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Register_WithWeakPassword_ReturnsIdentityErrors()
    {
        var client = _factory.CreateApiClient();

        var response = await client.RegisterAsync(password: "abc");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var errors = await response.Content.ReadFromJsonAsync<string[]>();
        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public async Task Login_WithCorrectCredentials_SignsIn()
    {
        var registered = _factory.CreateApiClient();
        await registered.RegisterAsync();

        var visitor = _factory.CreateApiClient();
        var response = await visitor.LoginAsync(registered.Email, registered.Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await visitor.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Login_WithWrongPassword_ReturnsBadRequest_AndNoSession()
    {
        var registered = _factory.CreateApiClient();
        await registered.RegisterAsync();

        var visitor = _factory.CreateApiClient();
        var response = await visitor.LoginAsync(registered.Email, "Wrong-Passw0rd!");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await visitor.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Login_WithUnknownEmail_ReturnsBadRequest()
    {
        var visitor = _factory.CreateApiClient();

        var response = await visitor.LoginAsync("nobody@example.test", "Passw0rd!");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Me_WithoutSession_IsUnauthorized()
    {
        var visitor = _factory.CreateApiClient();

        var response = await visitor.GetAsync("/api/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Logout_ClearsTheSession()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var logout = await client.Http.PostAsync("/api/auth/logout", null);

        Assert.That(logout.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Login_IsRateLimitedPerClient_WithAJsonBody()
    {
        var client = _factory.CreateApiClient();
        HttpResponseMessage? last = null;

        for (var attempt = 0; attempt < 11; attempt++)
        {
            last = await client.LoginAsync("nobody@example.test", "Passw0rd!");
        }

        Assert.That(last!.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        var body = await last.Content.ReadFromJsonAsync<RateLimitBody>(ApiClient.Json);
        Assert.That(body!.Success, Is.False);
        Assert.That(body.Errors, Is.Not.Empty);
    }

    [Test]
    public async Task RateLimit_IsTrackedPerClientAddress()
    {
        var noisy = _factory.CreateApiClient();
        for (var attempt = 0; attempt < 11; attempt++)
        {
            await noisy.LoginAsync("nobody@example.test", "Passw0rd!");
        }

        var other = _factory.CreateApiClient();
        var response = await other.LoginAsync("nobody@example.test", "Passw0rd!");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private sealed record ProfileResponse(string DisplayName, string UserName, string Email);

    private sealed record RateLimitBody(bool Success, string Error, string[] Errors);
}
