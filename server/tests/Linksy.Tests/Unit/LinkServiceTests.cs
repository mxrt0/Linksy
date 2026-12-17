using System.Linq.Expressions;
using Linksy.Common.Enums;
using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;
using Linksy.Services.Core;
using Linksy.Services.Core.Contracts;
using Linksy.Services.DTOs.Click;
using Linksy.Services.DTOs.Link;
using Linksy.Services.Results.Alias;
using Linksy.Services.Results.Link;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Linksy.Tests.Unit;

[TestFixture]
public class LinkServiceTests
{
    private const string UserId = "user-1";

    private Mock<ILinkRepository> _links = null!;
    private Mock<IClickRepository> _clicks = null!;
    private Mock<IAliasService> _aliases = null!;
    private LinkService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _links = new Mock<ILinkRepository>();
        _clicks = new Mock<IClickRepository>();
        _aliases = new Mock<IAliasService>();

        _aliases.Setup(a => a.CheckAsync(It.IsAny<string>())).ReturnsAsync(AliasCheckResult.Available());
        _aliases.Setup(a => a.GenerateUniqueAsync(It.IsAny<string?>())).ReturnsAsync("gen-code");

        _service = new LinkService(_links.Object, _clicks.Object, _aliases.Object);
    }

    private static CreateLinkRequest Request(
        string? shortCode = null,
        string? password = null,
        LinkExpiry expiry = LinkExpiry.Never)
        => new()
        {
            OriginalUrl = "https://example.com/target",
            ShortCode = shortCode,
            Password = password,
            Expiry = expiry
        };


    private void GivenStoredLinks(params Link[] stored)
    {
        _links.Setup(l => l.FirstOrDefaultAsync(It.IsAny<Expression<Func<Link, bool>>>()))
            .ReturnsAsync((Expression<Func<Link, bool>> predicate) => stored.AsQueryable().FirstOrDefault(predicate));
    }

    [Test]
    public async Task Create_WithACustomAlias_StoresTheNormalisedAliasForTheUser()
    {
        Link? added = null;
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Callback<Link>(l => added = l).Returns(Task.CompletedTask);

        var result = await _service.CreateLinkAsync(Request(shortCode: "  My New Alias "), UserId);

        Assert.That(result.Success, Is.True);
        Assert.That(added!.ShortCode, Is.EqualTo("my-new-alias"));
        Assert.That(added.UserId, Is.EqualTo(UserId));
        Assert.That(added.IsActive, Is.True);
        Assert.That(added.OriginalUrl, Is.EqualTo("https://example.com/target"));
        _aliases.Verify(a => a.CheckAsync("my-new-alias"), Times.Once);
        _aliases.Verify(a => a.GenerateUniqueAsync(It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public async Task Create_WithoutAnAlias_AsksForAGeneratedOne()
    {
        Link? added = null;
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Callback<Link>(l => added = l).Returns(Task.CompletedTask);

        var result = await _service.CreateLinkAsync(Request(), UserId);

        Assert.That(result.Data!.ShortCode, Is.EqualTo("gen-code"));
        Assert.That(added!.ShortCode, Is.EqualTo("gen-code"));
        _aliases.Verify(a => a.CheckAsync(It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task Create_WithAnUnavailableAlias_FailsWithTheReasonAndSuggestions()
    {
        _aliases.Setup(a => a.CheckAsync("taken"))
            .ReturnsAsync(AliasCheckResult.FailWithSuggestions(AliasUnavailableReason.Taken, ["taken-1", "taken-2"]));

        var result = await _service.CreateLinkAsync(Request(shortCode: "taken"), UserId);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Error, Is.EqualTo("Taken"));
        Assert.That(result.Suggestions, Is.EqualTo(new[] { "taken-1", "taken-2" }));
        _links.Verify(l => l.AddAsync(It.IsAny<Link>()), Times.Never);
    }

    [Test]
    public async Task Create_TreatsABlankAliasAsNoAlias()
    {
        await _service.CreateLinkAsync(Request(shortCode: "   "), UserId);

        _aliases.Verify(a => a.CheckAsync(It.IsAny<string>()), Times.Never);
        _aliases.Verify(a => a.GenerateUniqueAsync(It.IsAny<string?>()), Times.Once);
    }

    [TestCase(LinkExpiry.Never, null)]
    [TestCase(LinkExpiry.OneDay, 1)]
    [TestCase(LinkExpiry.SevenDays, 7)]
    [TestCase(LinkExpiry.ThirtyDays, 30)]
    public async Task Create_MapsTheExpiryChoiceToADate(LinkExpiry expiry, int? days)
    {
        var result = await _service.CreateLinkAsync(Request(expiry: expiry), UserId);

        if (days is null)
        {
            Assert.That(result.Data!.ExpiresAt, Is.Null);
        }
        else
        {
            Assert.That(result.Data!.ExpiresAt, Is.EqualTo(DateTime.UtcNow.AddDays(days.Value)).Within(TimeSpan.FromSeconds(30)));
        }
    }

    [Test]
    public async Task Create_WithAPassword_StoresAHashNotThePassword()
    {
        Link? added = null;
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Callback<Link>(l => added = l).Returns(Task.CompletedTask);

        var result = await _service.CreateLinkAsync(Request(password: "Hunter2-pass"), UserId);

        Assert.That(added!.PasswordHash, Is.Not.Null.And.Not.Contain("Hunter2-pass"));
        Assert.That(result.Data!.IsPasswordProtected, Is.True);
    }

    [Test]
    public async Task Create_WithoutAPassword_LeavesTheLinkOpen()
    {
        Link? added = null;
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Callback<Link>(l => added = l).Returns(Task.CompletedTask);

        var result = await _service.CreateLinkAsync(Request(), UserId);

        Assert.That(added!.PasswordHash, Is.Null);
        Assert.That(result.Data!.IsPasswordProtected, Is.False);
    }

    [Test]
    public async Task Create_WhenTheDatabaseRejectsTheCode_RetriesOnceWithAFreshOne()
    {
        var attempts = 0;
        var stored = new List<string>();
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Returns((Link l) =>
        {
            stored.Add(l.ShortCode);
            return ++attempts == 1 ? throw new DbUpdateException("duplicate") : Task.CompletedTask;
        });
        _aliases.Setup(a => a.GenerateUniqueAsync("race-code")).ReturnsAsync("race-code-x1y2");

        var result = await _service.CreateLinkAsync(Request(shortCode: "race-code"), UserId);

        Assert.That(result.Success, Is.True);
        Assert.That(result.Data!.ShortCode, Is.EqualTo("race-code-x1y2"));
        Assert.That(stored, Is.EqualTo(new[] { "race-code", "race-code-x1y2" }));
    }

    [Test]
    public async Task Create_ReportsTheClickCountFromTheRepository()
    {
        _clicks.Setup(c => c.GetLinkClickCount(It.IsAny<Guid>())).Returns(42);

        var result = await _service.CreateLinkAsync(Request(), UserId);

        Assert.That(result.Data!.Clicks, Is.EqualTo(42));
    }

    [Test]
    public async Task GetActiveLink_UnknownCode_IsNotFound()
    {
        _links.Setup(l => l.GetByShortCodeAsync("nope")).ReturnsAsync((Link?)null);

        var result = await _service.GetActiveLinkAsync("nope");

        Assert.That(result.Success, Is.False);
        Assert.That(result.FailureReason, Is.EqualTo(RedirectLinkFailureReason.NotFound));
    }

    [Test]
    public async Task GetActiveLink_DisabledLink_IsInactive()
    {
        _links.Setup(l => l.GetByShortCodeAsync("off")).ReturnsAsync(new Link { ShortCode = "off", IsActive = false });

        var result = await _service.GetActiveLinkAsync("off");

        Assert.That(result.FailureReason, Is.EqualTo(RedirectLinkFailureReason.Inactive));
    }

    [Test]
    public async Task GetActiveLink_PastExpiry_IsExpired()
    {
        _links.Setup(l => l.GetByShortCodeAsync("old"))
            .ReturnsAsync(new Link { ShortCode = "old", IsActive = true, ExpiresAt = DateTime.UtcNow.AddSeconds(-1) });

        var result = await _service.GetActiveLinkAsync("old");

        Assert.That(result.FailureReason, Is.EqualTo(RedirectLinkFailureReason.Expired));
    }

    [Test]
    public async Task GetActiveLink_DisabledTakesPrecedenceOverExpired()
    {
        _links.Setup(l => l.GetByShortCodeAsync("both"))
            .ReturnsAsync(new Link { ShortCode = "both", IsActive = false, ExpiresAt = DateTime.UtcNow.AddDays(-1) });

        var result = await _service.GetActiveLinkAsync("both");

        Assert.That(result.FailureReason, Is.EqualTo(RedirectLinkFailureReason.Inactive));
    }

    [Test]
    public async Task GetActiveLink_FutureExpiry_StillResolves()
    {
        var id = Guid.NewGuid();
        _links.Setup(l => l.GetByShortCodeAsync("fine")).ReturnsAsync(new Link
        {
            Id = id,
            ShortCode = "fine",
            OriginalUrl = "https://example.com/ok",
            UserId = UserId,
            IsActive = true,
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        });

        var result = await _service.GetActiveLinkAsync("fine");

        Assert.That(result.Success, Is.True);
        Assert.That(result.Id, Is.EqualTo(id));
        Assert.That(result.OriginalUrl, Is.EqualTo("https://example.com/ok"));
        Assert.That(result.UserId, Is.EqualTo(UserId));
        Assert.That(result.IsPasswordProtected, Is.False);
    }

    [Test]
    public async Task GetActiveLink_WithAPasswordHash_IsFlaggedProtected()
    {
        _links.Setup(l => l.GetByShortCodeAsync("locked"))
            .ReturnsAsync(new Link { ShortCode = "locked", IsActive = true, PasswordHash = "hash" });

        var result = await _service.GetActiveLinkAsync("locked");

        Assert.That(result.IsPasswordProtected, Is.True);
    }

    [Test]
    public async Task VerifyPassword_UnknownLink_Fails()
    {
        _links.Setup(l => l.GetByShortCodeAsync("ghost")).ReturnsAsync((Link?)null);

        var result = await _service.VerifyPasswordAsync("ghost", "anything");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Error, Is.EqualTo("Link not found."));
    }

    [Test]
    public async Task VerifyPassword_UnprotectedLink_Succeeds()
    {
        _links.Setup(l => l.GetByShortCodeAsync("open")).ReturnsAsync(new Link { ShortCode = "open" });

        var result = await _service.VerifyPasswordAsync("open", "whatever");

        Assert.That(result.Success, Is.True);
    }

    [Test]
    public async Task VerifyPassword_AcceptsOnlyThePasswordTheLinkWasCreatedWith()
    {
        Link? added = null;
        _links.Setup(l => l.AddAsync(It.IsAny<Link>())).Callback<Link>(l => added = l).Returns(Task.CompletedTask);
        await _service.CreateLinkAsync(Request(shortCode: "vault-door", password: "Correct-Horse1"), UserId);
        _links.Setup(l => l.GetByShortCodeAsync("vault-door")).ReturnsAsync(added);

        var right = await _service.VerifyPasswordAsync("vault-door", "Correct-Horse1");
        var wrong = await _service.VerifyPasswordAsync("vault-door", "correct-horse1");
        var empty = await _service.VerifyPasswordAsync("vault-door", "");

        Assert.That(right.Success, Is.True);
        Assert.That(wrong.Success, Is.False);
        Assert.That(wrong.Error, Is.EqualTo("Invalid password."));
        Assert.That(empty.Success, Is.False);
    }

    [Test]
    public async Task Toggle_PassesTheCallerToTheRepository_AndReportsAMissingLink()
    {
        _links.Setup(l => l.ToggleActiveAsync(It.IsAny<Guid>(), "someone-else")).ReturnsAsync((Link?)null);

        var result = await _service.ToggleLinkActiveAsync(Guid.NewGuid(), "someone-else");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Error, Is.EqualTo("Link not found."));
    }

    [Test]
    public async Task Toggle_ReturnsTheUpdatedLink()
    {
        var link = new Link { Id = Guid.NewGuid(), ShortCode = "flip", IsActive = false };
        _links.Setup(l => l.ToggleActiveAsync(link.Id, UserId)).ReturnsAsync(link);

        var result = await _service.ToggleLinkActiveAsync(link.Id, UserId);

        Assert.That(result.Success, Is.True);
        Assert.That(result.Data!.IsActive, Is.False);
    }

    [Test]
    public async Task Delete_ReportsWhetherTheCallerOwnedTheLink()
    {
        var id = Guid.NewGuid();
        _links.Setup(l => l.DeleteAsync(id, UserId)).ReturnsAsync(true);
        _links.Setup(l => l.DeleteAsync(id, "intruder")).ReturnsAsync(false);

        Assert.That((await _service.DeleteLinkAsync(id, UserId)).Success, Is.True);
        Assert.That((await _service.DeleteLinkAsync(id, "intruder")).Success, Is.False);
    }

    [Test]
    public async Task Update_OfSomeoneElsesLink_IsRefused_AndSavesNothing()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = "owner", ShortCode = "theirs" };
        GivenStoredLinks(link);

        var result = await _service.UpdateLinkAsync(link.Id,
            new UpdateLinkRequest { OriginalUrl = "https://evil.example", ShortCode = "theirs" }, "intruder");

        Assert.That(result.Success, Is.False);
        _links.Verify(l => l.UpdateAsync(It.IsAny<Link>()), Times.Never);
        Assert.That(link.OriginalUrl, Is.Not.EqualTo("https://evil.example"));
    }

    [Test]
    public async Task Update_WithTheSameAliasInADifferentCase_DoesNotRecheckAvailability()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = UserId, ShortCode = "mine-now" };
        GivenStoredLinks(link);

        var result = await _service.UpdateLinkAsync(link.Id,
            new UpdateLinkRequest { OriginalUrl = "https://example.com/new", ShortCode = "MINE-NOW", IsActive = true }, UserId);

        Assert.That(result.Success, Is.True);
        _aliases.Verify(a => a.CheckAsync(It.IsAny<string>()), Times.Never);
        Assert.That(link.OriginalUrl, Is.EqualTo("https://example.com/new"));
    }

    [Test]
    public async Task Update_ToANewAlias_ChecksItAndStoresTheNormalisedForm()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = UserId, ShortCode = "old-alias" };
        GivenStoredLinks(link);

        await _service.UpdateLinkAsync(link.Id,
            new UpdateLinkRequest { OriginalUrl = "https://example.com", ShortCode = "New Alias" }, UserId);

        _aliases.Verify(a => a.CheckAsync("new-alias"), Times.Once);
        Assert.That(link.ShortCode, Is.EqualTo("new-alias"));
    }

    [Test]
    public async Task Update_ToAnUnavailableAlias_IsRefused_AndSavesNothing()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = UserId, ShortCode = "old-alias" };
        GivenStoredLinks(link);
        _aliases.Setup(a => a.CheckAsync("wanted"))
            .ReturnsAsync(AliasCheckResult.FailWithSuggestions(AliasUnavailableReason.Taken, ["wanted-1"]));

        var result = await _service.UpdateLinkAsync(link.Id,
            new UpdateLinkRequest { OriginalUrl = "https://example.com", ShortCode = "wanted" }, UserId);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Suggestions, Is.EqualTo(new[] { "wanted-1" }));
        Assert.That(link.ShortCode, Is.EqualTo("old-alias"));
        _links.Verify(l => l.UpdateAsync(It.IsAny<Link>()), Times.Never);
    }

    [Test]
    public async Task Update_AppliesActiveFlagAndExpiry()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = UserId, ShortCode = "tweak-me", IsActive = true };
        GivenStoredLinks(link);

        await _service.UpdateLinkAsync(link.Id, new UpdateLinkRequest
        {
            OriginalUrl = "https://example.com",
            ShortCode = "tweak-me",
            IsActive = false,
            Expiry = LinkExpiry.SevenDays
        }, UserId);

        Assert.That(link.IsActive, Is.False);
        Assert.That(link.ExpiresAt, Is.EqualTo(DateTime.UtcNow.AddDays(7)).Within(TimeSpan.FromSeconds(30)));
        _links.Verify(l => l.UpdateAsync(link), Times.Once);
    }

    [Test]
    public async Task Update_PasswordRules_SetKeepAndRemove()
    {
        var link = new Link { Id = Guid.NewGuid(), UserId = UserId, ShortCode = "pw-rules", PasswordHash = null };
        GivenStoredLinks(link);

        UpdateLinkRequest Req(string? password = null, bool remove = false) => new()
        {
            OriginalUrl = "https://example.com",
            ShortCode = "pw-rules",
            Password = password,
            RemovePassword = remove
        };

        await _service.UpdateLinkAsync(link.Id, Req(password: "First-pass1"), UserId);
        var firstHash = link.PasswordHash;

        await _service.UpdateLinkAsync(link.Id, Req(), UserId);
        var keptHash = link.PasswordHash;

        await _service.UpdateLinkAsync(link.Id, Req(password: "Second-pass2"), UserId);
        var changedHash = link.PasswordHash;

        await _service.UpdateLinkAsync(link.Id, Req(password: "ignored-because-removing", remove: true), UserId);

        Assert.That(firstHash, Is.Not.Null);
        Assert.That(keptHash, Is.EqualTo(firstHash));
        Assert.That(changedHash, Is.Not.EqualTo(firstHash));
        Assert.That(link.PasswordHash, Is.Null);
    }

    [Test]
    public async Task TrackClick_StoresEveryField()
    {
        Click? saved = null;
        _clicks.Setup(c => c.AddAsync(It.IsAny<Click>())).Callback<Click>(c => saved = c).Returns(Task.CompletedTask);
        var linkId = Guid.NewGuid();

        var result = await _service.TrackClickAsync(linkId, new ClickData
        {
            IpAddress = "203.0.113.9",
            Referer = "https://www.google.com/",
            UserAgent = "UA",
            DeviceType = "Mobile",
            Browser = "Safari",
            OperatingSystem = "iOS"
        });

        Assert.That(result.Success, Is.True);
        Assert.That(saved!.LinkId, Is.EqualTo(linkId));
        Assert.That(saved.IpAddress, Is.EqualTo("203.0.113.9"));
        Assert.That(saved.Referer, Is.EqualTo("https://www.google.com/"));
        Assert.That(saved.DeviceType, Is.EqualTo("Mobile"));
        Assert.That(saved.Browser, Is.EqualTo("Safari"));
        Assert.That(saved.OperatingSystem, Is.EqualTo("iOS"));
        Assert.That(saved.ClickedAt, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromSeconds(30)));
    }
}
