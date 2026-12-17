using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;
using Linksy.Services.Core;
using Moq;

namespace Linksy.Tests.Unit;

[TestFixture]
public class AliasServiceTests
{
    private Mock<ILinkRepository> _repo = null!;
    private AliasService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new Mock<ILinkRepository>();
        _repo.Setup(r => r.GetByShortCodeAsync(It.IsAny<string>())).ReturnsAsync((Link?)null);
        _service = new AliasService(_repo.Object);
    }

    [Test]
    public async Task Check_FreeAlias_IsAvailable()
    {
        var result = await _service.CheckAsync("my-alias");

        Assert.That(result.IsAvailable, Is.True);
        Assert.That(result.Reason, Is.Null);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("no_underscores")]
    [TestCase("emoji🙂")]
    [TestCase("slash/inside")]
    public async Task Check_InvalidFormat_IsRejected(string alias)
    {
        var result = await _service.CheckAsync(alias);

        Assert.That(result.IsAvailable, Is.False);
        Assert.That(result.Reason, Is.EqualTo("InvalidFormat"));
        Assert.That(result.Suggestions, Is.Not.Empty);
    }

    [TestCase("api")]
    [TestCase("ADMIN")]
    [TestCase(" auth ")]
    [TestCase("r")]
    public async Task Check_ReservedAlias_IsRejected_RegardlessOfCase(string alias)
    {
        var result = await _service.CheckAsync(alias);

        Assert.That(result.Reason, Is.EqualTo("Reserved"));
    }

    [TestCase("ab", "TooShort")]
    [TestCase("abc", null)]
    [TestCase("abcdefghijklmnopqrst", null)]
    [TestCase("abcdefghijklmnopqrstu", "TooLong")]
    public async Task Check_EnforcesLengthBoundaries(string alias, string? expectedReason)
    {
        var result = await _service.CheckAsync(alias);

        Assert.That(result.Reason, Is.EqualTo(expectedReason));
    }

    [Test]
    public async Task Check_SpacesAndCaseAreNormalisedBeforeLookingUpTheAlias()
    {
        await _service.CheckAsync("  My Alias ");

        _repo.Verify(r => r.GetByShortCodeAsync("my-alias"), Times.Once);
    }

    [Test]
    public async Task Check_TakenAlias_ReturnsFreeSuggestions()
    {
        _repo.Setup(r => r.GetByShortCodeAsync("taken-one")).ReturnsAsync(new Link { ShortCode = "taken-one" });

        var result = await _service.CheckAsync("taken-one");

        Assert.That(result.IsAvailable, Is.False);
        Assert.That(result.Reason, Is.EqualTo("Taken"));
        Assert.That(result.Suggestions, Is.Not.Empty.And.Count.LessThanOrEqualTo(5));
        Assert.That(result.Suggestions, Does.Not.Contain("taken-one"));
    }

    [Test]
    public async Task Check_TakenAlias_NeverSuggestsAnAliasThatIsAlsoTaken()
    {
        _repo.Setup(r => r.GetByShortCodeAsync(It.Is<string>(s => s.StartsWith("busy"))))
            .ReturnsAsync(new Link());

        var result = await _service.CheckAsync("busy");

        Assert.That(result.Suggestions, Has.None.StartsWith("busy"));
    }

    [Test]
    public async Task GenerateUnique_ReturnsAnUnusedSevenCharacterCode()
    {
        var code = await _service.GenerateUniqueAsync();

        Assert.That(code, Has.Length.EqualTo(7));
    }

    [Test]
    public async Task GenerateUnique_WithABase_AppendsARandomSuffix()
    {
        var code = await _service.GenerateUniqueAsync("My Base");

        Assert.That(code, Does.Match("^my-base-[A-Za-z0-9]{4}$"));
    }

    [Test]
    public async Task GenerateUnique_RetriesPastCollisions()
    {
        var calls = 0;
        _repo.Setup(r => r.GetByShortCodeAsync(It.IsAny<string>()))
            .ReturnsAsync(() => ++calls < 4 ? new Link() : null);

        var code = await _service.GenerateUniqueAsync();

        Assert.That(code, Is.Not.Empty);
        Assert.That(calls, Is.EqualTo(4));
    }

    [Test]
    public void GenerateUnique_GivesUpAfterTenCollisions()
    {
        _repo.Setup(r => r.GetByShortCodeAsync(It.IsAny<string>())).ReturnsAsync(new Link());

        Assert.ThrowsAsync<Exception>(() => _service.GenerateUniqueAsync());
        _repo.Verify(r => r.GetByShortCodeAsync(It.IsAny<string>()), Times.Exactly(10));
    }

    [Test]
    public void PreviewAlias_IsASevenCharacterCode()
    {
        Assert.That(_service.GeneratePreviewAlias(), Has.Length.EqualTo(7));
    }
}
