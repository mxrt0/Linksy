using Linksy.Data.Models;
using Linksy.Services.Core;
using Linksy.Services.DTOs.Auth;
using Linksy.Services.Email;
using Linksy.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace Linksy.Tests.Unit;

[TestFixture]
public class AuthServiceTests
{
    private Mock<UserManager<ApplicationUser>> _users = null!;
    private AuthService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _users = new Mock<UserManager<ApplicationUser>>(
            Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        _service = new AuthService(_users.Object, new RecordingEmailSender { IsEnabled = false }, new AppLinks("https://linksy.test"), NullLogger<AuthService>.Instance);
    }

    [Test]
    public async Task Login_UnknownEmail_Fails()
    {
        _users.Setup(u => u.FindByEmailAsync("ghost@example.test")).ReturnsAsync((ApplicationUser?)null);

        var result = await _service.LoginAsync(new LoginRequest("ghost@example.test", "x"));

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.EqualTo(new[] { AuthService.InvalidCredentials }));
        _users.Verify(u => u.CheckPasswordAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task Login_WrongPassword_Fails()
    {
        var user = new ApplicationUser { Id = "1", UserName = "martin" };
        _users.Setup(u => u.FindByEmailAsync("m@example.test")).ReturnsAsync(user);
        _users.Setup(u => u.CheckPasswordAsync(user, "wrong")).ReturnsAsync(false);

        var result = await _service.LoginAsync(new LoginRequest("m@example.test", "wrong"));

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.UserId, Is.Null);
        Assert.That(result.Errors, Is.EqualTo(new[] { AuthService.InvalidCredentials }));
    }

    [Test]
    public async Task Login_CorrectPassword_ReturnsTheUser()
    {
        var user = new ApplicationUser { Id = "42", UserName = "martin" };
        _users.Setup(u => u.FindByEmailAsync("m@example.test")).ReturnsAsync(user);
        _users.Setup(u => u.CheckPasswordAsync(user, "right")).ReturnsAsync(true);

        var result = await _service.LoginAsync(new LoginRequest("m@example.test", "right"));

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.UserId, Is.EqualTo("42"));
        Assert.That(result.Username, Is.EqualTo("martin"));
    }

    [Test]
    public async Task Register_CreatesTheUserWithADisplayName_SoTheNotNullColumnIsSatisfied()
    {
        ApplicationUser? created = null;
        _users.Setup(u => u.CreateAsync(It.IsAny<ApplicationUser>(), "Passw0rd!"))
            .Callback<ApplicationUser, string>((user, _) => { created = user; user.Id = "new-id"; })
            .ReturnsAsync(IdentityResult.Success);

        var result = await _service.RegisterAsync(new RegisterRequest("ada", "ada@example.test", "Passw0rd!"));

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.UserId, Is.EqualTo("new-id"));
        Assert.That(created!.UserName, Is.EqualTo("ada"));
        Assert.That(created.DisplayName, Is.EqualTo("ada"));
        Assert.That(created.Email, Is.EqualTo("ada@example.test"));
        Assert.That(created.CreatedAt, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromSeconds(30)));
    }

    [Test]
    public async Task Register_WhenIdentityRejectsIt_ReturnsItsMessages_AndNoUserId()
    {
        _users.Setup(u => u.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(
                new IdentityError { Code = "PasswordTooShort", Description = "Passwords must be at least 8 characters." },
                new IdentityError { Code = "DuplicateEmail", Description = "Email is already taken." }));

        var result = await _service.RegisterAsync(new RegisterRequest("ada", "ada@example.test", "abc"));

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.UserId, Is.Null);
        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            "Passwords must be at least 8 characters.",
            "Email is already taken."
        }));
    }
}
