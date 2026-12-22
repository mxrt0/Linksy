using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linksy.Services.Core;
using Linksy.Tests.Support;

namespace Linksy.Tests.Integration;

[TestFixture]
public class AccountRecoveryTests
{
    private const string NewPassword = "N3w-Passw0rd!";
    private LinksyFactory _factory = null!;

    [OneTimeSetUp]
    public void CreateFactory() => _factory = new LinksyFactory();

    [OneTimeTearDown]
    public void DisposeFactory() => _factory.Dispose();

    [Test]
    public async Task Options_ReportWhetherEmailIsAvailable()
    {
        var json = await _factory.CreateApiClient().Http.GetFromJsonAsync<JsonElement>("/api/auth/options");

        Assert.That(json.GetProperty("emailEnabled").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Register_SendsAConfirmationEmail_AndTheLinkConfirmsTheAddress()
    {
        var user = await _factory.CreateSignedInClientAsync();
        Assert.That(await EmailConfirmedAsync(user), Is.False);

        var (uid, token) = RecordingEmailSender.LinkParts(_factory.Emails.LastTo(user.Email));
        var response = await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/confirm-email", new { userId = uid, token });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await EmailConfirmedAsync(user), Is.True);

        var resend = await user.Http.PostAsync("/api/account/resend-confirmation", null);
        Assert.That(resend.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await resend.Content.ReadAsStringAsync(), Does.Contain(AuthService.AlreadyConfirmed));
    }

    [Test]
    public async Task ResendConfirmation_SendsAFreshLink()
    {
        var user = await _factory.CreateSignedInClientAsync();
        var before = _factory.Emails.Sent.Count(m => m.To == user.Email);

        var response = await user.Http.PostAsync("/api/account/resend-confirmation", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(_factory.Emails.Sent.Count(m => m.To == user.Email), Is.EqualTo(before + 1));
    }

    [Test]
    public async Task ConfirmEmail_WithAGarbledToken_IsRejected()
    {
        var user = await _factory.CreateSignedInClientAsync();
        var (uid, _) = RecordingEmailSender.LinkParts(_factory.Emails.LastTo(user.Email));

        var response = await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/confirm-email", new { userId = uid, token = "bm90LWEtdG9rZW4" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await EmailConfirmedAsync(user), Is.False);
    }

    [Test]
    public async Task ResetPassword_EndToEnd_ChangesThePassword_AndEndsOtherSessions()
    {
        var user = await _factory.CreateSignedInClientAsync();
        Assert.That((await user.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var visitor = _factory.CreateApiClient();
        var forgot = await visitor.Http.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email });
        Assert.That(forgot.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var email = _factory.Emails.LastTo(user.Email);
        Assert.That(email.Subject, Does.Contain("Reset"));
        var (uid, token) = RecordingEmailSender.LinkParts(email);

        var reset = await visitor.Http.PostAsJsonAsync("/api/auth/reset-password", new { userId = uid, token, newPassword = NewPassword });
        Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await reset.Content.ReadAsStringAsync());

        Assert.That((await user.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
            "a session from before the reset must stop working");
        Assert.That((await _factory.CreateApiClient().LoginAsync(user.Email, user.Password)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        var fresh = _factory.CreateApiClient();
        Assert.That((await fresh.LoginAsync(user.Email, NewPassword)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await fresh.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var reused = await visitor.Http.PostAsJsonAsync("/api/auth/reset-password", new { userId = uid, token, newPassword = "An0ther-Passw0rd!" });
        Assert.That(reused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a reset link works only once");
    }

    [Test]
    public async Task ResetPassword_WithAWeakPassword_ReturnsAFieldError()
    {
        var user = await _factory.CreateSignedInClientAsync();
        await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email });
        var (uid, token) = RecordingEmailSender.LinkParts(_factory.Emails.LastTo(user.Email));

        var response = await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/reset-password", new { userId = uid, token, newPassword = "abc" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("newpassword:"));
    }

    [Test]
    public async Task ForgotPassword_UnknownEmail_LooksTheSame_AndSendsNothing()
    {
        var before = _factory.Emails.Sent.Count;

        var response = await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/forgot-password", new { email = "nobody@example.test" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(_factory.Emails.Sent.Count, Is.EqualTo(before));
    }

    [Test]
    public async Task ForgotPassword_WhenEmailIsNotConfigured_Returns503()
    {
        _factory.Emails.IsEnabled = false;
        try
        {
            var response = await _factory.CreateApiClient().Http.PostAsJsonAsync("/api/auth/forgot-password", new { email = "x@example.test" });
            var options = await _factory.CreateApiClient().Http.GetFromJsonAsync<JsonElement>("/api/auth/options");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            Assert.That(options.GetProperty("emailEnabled").GetBoolean(), Is.False);
        }
        finally
        {
            _factory.Emails.IsEnabled = true;
        }
    }

    [Test]
    public async Task ChangingThePassword_EndsSessionsOnOtherDevices()
    {
        var user = await _factory.CreateSignedInClientAsync();
        var otherDevice = _factory.CreateApiClient();
        await otherDevice.LoginAsync(user.Email, user.Password);
        Assert.That((await otherDevice.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var change = await user.Http.PutAsJsonAsync("/api/account/password", new { currentPassword = user.Password, newPassword = NewPassword });
        Assert.That(change.IsSuccessStatusCode, Is.True, await change.Content.ReadAsStringAsync());

        Assert.That((await otherDevice.GetAsync("/api/auth/me")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ForgotPassword_IsRateLimited()
    {
        var client = _factory.CreateApiClient();
        HttpResponseMessage? last = null;

        for (var i = 0; i < 11; i++)
            last = await client.Http.PostAsJsonAsync("/api/auth/forgot-password", new { email = "nobody@example.test" });

        Assert.That(last!.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    private static async Task<bool> EmailConfirmedAsync(ApiClient user)
    {
        var profile = await user.Http.GetFromJsonAsync<JsonElement>("/api/account/profile");
        return profile.GetProperty("emailConfirmed").GetBoolean();
    }
}
