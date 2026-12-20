using Linksy.Data.Models;
using Linksy.Services.Core;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace Linksy.Tests.Unit;

[TestFixture]
public class AccountServiceDeleteTests
{
    private Mock<UserManager<ApplicationUser>> _users = null!;
    private AccountService _service = null!;
    private readonly ApplicationUser _user = new() { Id = "u1", UserName = "martin" };

    [SetUp]
    public void SetUp()
    {
        _users = new Mock<UserManager<ApplicationUser>>(
            Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        _users.Setup(u => u.FindByIdAsync("u1")).ReturnsAsync(_user);
        _service = new AccountService(_users.Object);
    }

    [Test]
    public async Task WrongPassword_FailsWithAFieldError_AndDeletesNothing()
    {
        _users.Setup(u => u.CheckPasswordAsync(_user, "wrong")).ReturnsAsync(false);

        var result = await _service.DeleteAccountAsync("u1", "wrong");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Suggestions, Is.EqualTo(new[] { $"password:{AccountService.IncorrectPassword}" }));
        _users.Verify(u => u.DeleteAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Test]
    public async Task EmptyPassword_FailsWithoutCheckingIt()
    {
        var result = await _service.DeleteAccountAsync("u1", "");

        Assert.That(result.Success, Is.False);
        _users.Verify(u => u.CheckPasswordAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        _users.Verify(u => u.DeleteAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Test]
    public async Task UnknownUser_Fails()
    {
        var result = await _service.DeleteAccountAsync("ghost", "anything");

        Assert.That(result.Success, Is.False);
        _users.Verify(u => u.DeleteAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Test]
    public async Task CorrectPassword_DeletesTheUser()
    {
        _users.Setup(u => u.CheckPasswordAsync(_user, "right")).ReturnsAsync(true);
        _users.Setup(u => u.DeleteAsync(_user)).ReturnsAsync(IdentityResult.Success);

        var result = await _service.DeleteAccountAsync("u1", "right");

        Assert.That(result.Success, Is.True);
        _users.Verify(u => u.DeleteAsync(_user), Times.Once);
    }

    [Test]
    public async Task IdentityFailure_IsReported()
    {
        _users.Setup(u => u.CheckPasswordAsync(_user, "right")).ReturnsAsync(true);
        _users.Setup(u => u.DeleteAsync(_user)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "db" }));

        var result = await _service.DeleteAccountAsync("u1", "right");

        Assert.That(result.Success, Is.False);
    }
}
