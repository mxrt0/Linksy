using Linksy.Data;
using Linksy.Data.Models;
using Linksy.Data.Repositories;
using Linksy.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Linksy.Tests.Data;

[TestFixture]
public class LinkRepositoryTests
{
    private SqliteDatabase _database = null!;
    private ApplicationDbContext _context = null!;
    private LinkRepository _repository = null!;

    [SetUp]
    public void SetUp()
    {
        _database = new SqliteDatabase();
        _context = _database.CreateContext();
        _repository = new LinkRepository(_context);

        _context.Users.AddRange(NewUser("owner"), NewUser("other"));
        _context.SaveChanges();
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
        _database.Dispose();
    }

    private static ApplicationUser NewUser(string id) => new()
    {
        Id = id,
        UserName = id,
        NormalizedUserName = id.ToUpperInvariant(),
        Email = $"{id}@example.test",
        NormalizedEmail = $"{id}@example.test".ToUpperInvariant(),
        DisplayName = id
    };

    private static Link NewLink(string code, string userId = "owner") => new()
    {
        Id = Guid.NewGuid(),
        ShortCode = code,
        OriginalUrl = "https://example.com/" + code,
        UserId = userId,
        IsActive = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    [Test]
    public async Task GetByShortCode_FindsTheLinkByItsCode()
    {
        var link = NewLink("find-me");
        await _repository.AddAsync(link);

        var found = await _repository.GetByShortCodeAsync("find-me");
        var missing = await _repository.GetByShortCodeAsync("not-here");

        Assert.That(found!.Id, Is.EqualTo(link.Id));
        Assert.That(missing, Is.Null);
    }

    [Test]
    public async Task ShortCodes_AreUniqueAcrossAllUsers()
    {
        await _repository.AddAsync(NewLink("shared-code", "owner"));

        Assert.ThrowsAsync<DbUpdateException>(() => _repository.AddAsync(NewLink("shared-code", "other")));
    }

    [Test]
    public async Task Toggle_ByTheOwner_FlipsAndPersists()
    {
        var link = NewLink("toggle-owner");
        await _repository.AddAsync(link);

        var toggled = await _repository.ToggleActiveAsync(link.Id, "owner");

        Assert.That(toggled!.IsActive, Is.False);
        Assert.That(await _context.Links.AsNoTracking().Where(l => l.Id == link.Id).Select(l => l.IsActive).SingleAsync(), Is.False);
    }

    [Test]
    public async Task Toggle_ByAnotherUser_ReturnsNull_AndChangesNothing()
    {
        var link = NewLink("toggle-other");
        await _repository.AddAsync(link);

        var toggled = await _repository.ToggleActiveAsync(link.Id, "other");

        Assert.That(toggled, Is.Null);
        Assert.That(await _context.Links.AsNoTracking().Where(l => l.Id == link.Id).Select(l => l.IsActive).SingleAsync(), Is.True);
    }

    [Test]
    public async Task Delete_ByTheOwner_RemovesTheLink()
    {
        var link = NewLink("delete-owner");
        await _repository.AddAsync(link);

        var deleted = await _repository.DeleteAsync(link.Id, "owner");

        Assert.That(deleted, Is.True);
        Assert.That(await _context.Links.AnyAsync(l => l.Id == link.Id), Is.False);
    }

    [Test]
    public async Task Delete_ByAnotherUser_ReturnsFalse_AndKeepsTheLink()
    {
        var link = NewLink("delete-other");
        await _repository.AddAsync(link);

        var deleted = await _repository.DeleteAsync(link.Id, "other");

        Assert.That(deleted, Is.False);
        Assert.That(await _context.Links.AnyAsync(l => l.Id == link.Id), Is.True);
    }

    [Test]
    public async Task Delete_AlsoRemovesTheLinksClicks()
    {
        var link = NewLink("with-clicks");
        await _repository.AddAsync(link);
        _context.Clicks.AddRange(
            new Click { Id = Guid.NewGuid(), LinkId = link.Id, ClickedAt = DateTime.UtcNow, IpAddress = "1.1.1.1", Referer = "", UserAgent = "ua" },
            new Click { Id = Guid.NewGuid(), LinkId = link.Id, ClickedAt = DateTime.UtcNow, IpAddress = "2.2.2.2", Referer = "", UserAgent = "ua" });
        await _context.SaveChangesAsync();

        await _repository.DeleteAsync(link.Id, "owner");

        Assert.That(await _context.Clicks.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task UtcDateTimes_RoundTripExactly_AndComeBackMarkedAsUtc()
    {
        var expiry = new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var link = NewLink("utc-check");
        link.ExpiresAt = expiry;
        await _repository.AddAsync(link);

        await using var fresh = _database.CreateContext();
        var loaded = await fresh.Links.AsNoTracking().SingleAsync(l => l.Id == link.Id);

        Assert.That(loaded.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(loaded.ExpiresAt!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(loaded.ExpiresAt.Value, Is.EqualTo(expiry));
    }

    [Test]
    public async Task LocalDateTimes_AreConvertedToUtcBeforeTheyAreStored()
    {
        var local = new DateTime(2030, 6, 15, 12, 0, 0, DateTimeKind.Local);
        var link = NewLink("local-check");
        link.ExpiresAt = local;
        await _repository.AddAsync(link);

        await using var fresh = _database.CreateContext();
        var loaded = await fresh.Links.AsNoTracking().SingleAsync(l => l.Id == link.Id);

        Assert.That(loaded.ExpiresAt!.Value, Is.EqualTo(local.ToUniversalTime()));
        Assert.That(loaded.ExpiresAt.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    [Test]
    public async Task ANullExpiry_StaysNull()
    {
        var link = NewLink("no-expiry");
        await _repository.AddAsync(link);

        await using var fresh = _database.CreateContext();
        var loaded = await fresh.Links.AsNoTracking().SingleAsync(l => l.Id == link.Id);

        Assert.That(loaded.ExpiresAt, Is.Null);
    }

    [Test]
    public async Task ClickCount_CountsOnlyThatLinksClicks()
    {
        var first = NewLink("count-a");
        var second = NewLink("count-b");
        await _repository.AddAsync(first);
        await _repository.AddAsync(second);
        var clicks = new ClickRepository(_context);

        for (var i = 0; i < 3; i++)
        {
            await clicks.AddAsync(new Click { Id = Guid.NewGuid(), LinkId = first.Id, ClickedAt = DateTime.UtcNow, IpAddress = "1.1.1.1", Referer = "", UserAgent = "ua" });
        }

        await clicks.AddAsync(new Click { Id = Guid.NewGuid(), LinkId = second.Id, ClickedAt = DateTime.UtcNow, IpAddress = "1.1.1.1", Referer = "", UserAgent = "ua" });

        Assert.That(clicks.GetLinkClickCount(first.Id), Is.EqualTo(3));
        Assert.That(clicks.GetLinkClickCount(second.Id), Is.EqualTo(1));
        Assert.That(clicks.GetLinkClickCount(Guid.NewGuid()), Is.Zero);
    }

    [Test]
    public async Task ClickCounts_ReturnsEveryRequestedLinkInOneCall()
    {
        var first = NewLink("counts-a");
        var second = NewLink("counts-b");
        var untouched = NewLink("counts-c");
        await _repository.AddAsync(first);
        await _repository.AddAsync(second);
        await _repository.AddAsync(untouched);
        var clicks = new ClickRepository(_context);

        for (var i = 0; i < 2; i++)
        {
            await clicks.AddAsync(new Click { Id = Guid.NewGuid(), LinkId = first.Id, ClickedAt = DateTime.UtcNow, IpAddress = "1.1.1.0", Referer = "", UserAgent = "ua" });
        }

        await clicks.AddAsync(new Click { Id = Guid.NewGuid(), LinkId = second.Id, ClickedAt = DateTime.UtcNow, IpAddress = "1.1.1.0", Referer = "", UserAgent = "ua" });

        var counts = await clicks.GetClickCountsAsync([first.Id, second.Id, untouched.Id]);

        Assert.That(counts[first.Id], Is.EqualTo(2));
        Assert.That(counts[second.Id], Is.EqualTo(1));
        Assert.That(counts.ContainsKey(untouched.Id), Is.False);
        Assert.That(await clicks.GetClickCountsAsync([]), Is.Empty);
    }
}
