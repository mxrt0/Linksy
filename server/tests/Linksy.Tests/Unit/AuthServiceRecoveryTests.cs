using Linksy.Data.Models;
using Linksy.Services.Core;
using Linksy.Services.DTOs.Auth;
using Linksy.Services.Email;
using Linksy.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Linksy.Tests.Unit;

[TestFixture]
public class AuthServiceRecoveryTests
{
    private Mock<UserManager<ApplicationUser>> _users = null!;
    private RecordingEmailSender _emails = null!;
    private AuthService _service = null!;

    private static readonly ApplicationUser Martin = new() { Id = "user-1", UserName = "martin", Email = "m@example.test" };

    [SetUp]
    public void SetUp()
    {
        _users = new Mock<UserManager<ApplicationUser>>(
            Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        _emails = new RecordingEmailSender();
        _service = new AuthService(_users.Object, _emails, new AppLinks("https://linksy.test/"), NullLogger<AuthService>.Instance);
    }

    [Test]
    public async Task ForgotPassword_UnknownEmail_SendsNothing_ButStillSucceeds()
    {
        _users.Setup(u => u.FindByEmailAsync("ghost@example.test")).ReturnsAsync((ApplicationUser?)null);

        var result = await _service.SendPasswordResetAsync("ghost@example.test");

        Assert.That(result.Success, Is.True);
        Assert.That(_emails.Sent, Is.Empty);
    }

    [Test]
    public async Task ForgotPassword_KnownEmail_SendsOneLink_WithTheEncodedToken()
    {
        const string token = "CfDJ8+abc/def==";
        _users.Setup(u => u.FindByEmailAsync(Martin.Email!)).ReturnsAsync(Martin);
        _users.Setup(u => u.GeneratePasswordResetTokenAsync(Martin)).ReturnsAsync(token);

        var result = await _service.SendPasswordResetAsync(" m@example.test ");

        Assert.That(result.Success, Is.True);
        Assert.That(_emails.Sent, Has.Count.EqualTo(1));
        var email = _emails.Sent[0];
        Assert.That(email.To, Is.EqualTo(Martin.Email));
        Assert.That(email.Text, Does.Contain("https://linksy.test/reset-password?uid=user-1&token="));
        Assert.That(email.Html, Does.Not.Contain(token), "the raw token has characters that break a URL");

        var (uid, encoded) = RecordingEmailSender.LinkParts(email);
        Assert.That(uid, Is.EqualTo("user-1"));
        Assert.That(AppLinks.TryDecodeToken(encoded, out var decoded), Is.True);
        Assert.That(decoded, Is.EqualTo(token));
    }

    [Test]
    public async Task ForgotPassword_WhenEmailIsNotConfigured_Fails_WithoutLookingUpTheUser()
    {
        _emails.IsEnabled = false;

        var result = await _service.SendPasswordResetAsync(Martin.Email!);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Error, Is.EqualTo(AuthService.EmailUnavailable));
        _users.Verify(u => u.FindByEmailAsync(It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task ForgotPassword_WhenTheProviderFails_StillGivesTheSameAnswer()
    {
        _emails.Fail = true;
        _users.Setup(u => u.FindByEmailAsync(Martin.Email!)).ReturnsAsync(Martin);
        _users.Setup(u => u.GeneratePasswordResetTokenAsync(Martin)).ReturnsAsync("t");

        var result = await _service.SendPasswordResetAsync(Martin.Email!);

        Assert.That(result.Success, Is.True);
    }

    [TestCase("not base64 !!")]
    [TestCase("")]
    public async Task ResetPassword_GarbledToken_IsAnInvalidLink(string token)
    {
        _users.Setup(u => u.FindByIdAsync("user-1")).ReturnsAsync(Martin);

        var result = await _service.ResetPasswordAsync(new ResetPasswordRequest("user-1", token, "N3w-Passw0rd!"));

        Assert.That(result.Error, Is.EqualTo(AuthService.InvalidLink));
        _users.Verify(u => u.ResetPasswordAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task ResetPassword_TokenIdentityRejects_IsAnInvalidLink()
    {
        _users.Setup(u => u.FindByIdAsync("user-1")).ReturnsAsync(Martin);
        _users.Setup(u => u.ResetPasswordAsync(Martin, "old-token", It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityErrorDescriber().InvalidToken()));

        var result = await _service.ResetPasswordAsync(
            new ResetPasswordRequest("user-1", AppLinks.EncodeToken("old-token"), "N3w-Passw0rd!"));

        Assert.That(result.Error, Is.EqualTo(AuthService.InvalidLink));
    }

    [Test]
    public async Task ResetPassword_WeakPassword_ReturnsFieldErrors()
    {
        _users.Setup(u => u.FindByIdAsync("user-1")).ReturnsAsync(Martin);
        _users.Setup(u => u.ResetPasswordAsync(Martin, "token", "abc"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityErrorDescriber().PasswordTooShort(8)));

        var result = await _service.ResetPasswordAsync(new ResetPasswordRequest("user-1", AppLinks.EncodeToken("token"), "abc"));

        Assert.That(result.Success, Is.False);
        Assert.That(result.Suggestions, Has.All.StartWith("newpassword:"));
    }

    [Test]
    public async Task ResetPassword_UnknownUser_IsAnInvalidLink()
    {
        _users.Setup(u => u.FindByIdAsync("nobody")).ReturnsAsync((ApplicationUser?)null);

        var result = await _service.ResetPasswordAsync(new ResetPasswordRequest("nobody", AppLinks.EncodeToken("t"), "N3w-Passw0rd!"));

        Assert.That(result.Error, Is.EqualTo(AuthService.InvalidLink));
    }

    [Test]
    public async Task Register_WhenTheConfirmationEmailFails_StillCreatesTheAccount()
    {
        _emails.Fail = true;
        _users.Setup(u => u.CreateAsync(It.IsAny<ApplicationUser>(), "Passw0rd!")).ReturnsAsync(IdentityResult.Success);
        _users.Setup(u => u.GenerateEmailConfirmationTokenAsync(It.IsAny<ApplicationUser>())).ReturnsAsync("t");

        var result = await _service.RegisterAsync(new RegisterRequest("newbie", "n@example.test", "Passw0rd!"));

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public async Task ResendConfirmation_AlreadyConfirmed_SendsNothing()
    {
        var confirmed = new ApplicationUser { Id = "user-2", UserName = "c", Email = "c@example.test", EmailConfirmed = true };
        _users.Setup(u => u.FindByIdAsync("user-2")).ReturnsAsync(confirmed);

        var result = await _service.ResendConfirmationAsync("user-2");

        Assert.That(result.Error, Is.EqualTo(AuthService.AlreadyConfirmed));
        Assert.That(_emails.Sent, Is.Empty);
    }
}
