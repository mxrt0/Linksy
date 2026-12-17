using Linksy.Common.Utilities;

namespace Linksy.Tests.Unit;

[TestFixture]
public class AliasGeneratorTests
{
    [Test]
    public void GenerateRandom_DefaultsToSevenAlphanumericCharacters()
    {
        var code = AliasGenerator.GenerateRandom();

        Assert.That(code, Has.Length.EqualTo(7));
        Assert.That(code, Does.Match("^[A-Za-z0-9]{7}$"));
    }

    [TestCase(1)]
    [TestCase(4)]
    [TestCase(32)]
    public void GenerateRandom_HonoursTheRequestedLength(int length)
    {
        Assert.That(AliasGenerator.GenerateRandom(length), Has.Length.EqualTo(length));
    }

    [Test]
    public void GenerateRandom_DoesNotRepeatItselfInPractice()
    {
        var codes = Enumerable.Range(0, 2000).Select(_ => AliasGenerator.GenerateRandom()).ToHashSet();

        Assert.That(codes, Has.Count.EqualTo(2000));
    }

    [TestCase("  Hello World  ", "hello-world")]
    [TestCase("UPPER", "upper")]
    [TestCase("already-fine", "already-fine")]
    [TestCase("a b c", "a-b-c")]
    public void Normalize_TrimsLowercasesAndHyphenatesSpaces(string input, string expected)
    {
        Assert.That(AliasGenerator.Normalize(input), Is.EqualTo(expected));
    }

    [Test]
    public void GenerateDeterministic_StartsWithTheBaseAndKeepsItInEverySuggestion()
    {
        var suggestions = AliasGenerator.GenerateDeterministic("demo");

        Assert.That(suggestions[0], Is.EqualTo("demo"));
        Assert.That(suggestions, Has.All.StartsWith("demo"));
        Assert.That(suggestions, Is.Unique);
    }

    [Test]
    public void GenerateFallbackSuggestions_ReturnsThreeSuggestionsBasedOnTheInput()
    {
        var suggestions = AliasGenerator.GenerateFallbackSuggestions("promo");

        Assert.That(suggestions, Has.Count.EqualTo(3));
        Assert.That(suggestions, Has.All.StartsWith("promo-"));
    }
}
