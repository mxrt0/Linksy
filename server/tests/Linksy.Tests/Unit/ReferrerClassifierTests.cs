using Linksy.Common.Utilities;
using Linksy.Services.Core;
using Linksy.Services.DTOs.Link;

namespace Linksy.Tests.Unit;

[TestFixture]
public class ReferrerClassifierTests
{
    [TestCase(null, "Direct")]
    [TestCase("", "Direct")]
    [TestCase("https://www.google.com/", "Google")]
    [TestCase("https://twitter.com/someone", "Twitter/X")]
    [TestCase("https://discord.com/channels/1", "Discord")]
    [TestCase("qr", "QR")]
    [TestCase("https://news.example/", "Other")]
    public void Classify_MatchesTheAnalyticsSources(string? referrer, string expected)
    {
        Assert.That(ReferrerClassifier.Classify(referrer), Is.EqualTo(expected));
    }

    [TestCase("https://www.Example.com/path?q=1", "example.com")]
    [TestCase("https://news.example.org/", "news.example.org")]
    [TestCase("qr", null)]
    [TestCase("", null)]
    [TestCase("not a url", null)]
    public void Host_ExtractsTheReferringSite(string? referrer, string? expected)
    {
        Assert.That(ReferrerClassifier.Host(referrer), Is.EqualTo(expected));
    }

    [Test]
    public void TopWithOther_KeepsShortListsAsTheyAre()
    {
        var stats = new[] { Stat("Chrome", 3), Stat("Firefox", 5) };

        var result = AnalyticsService.TopWithOther(stats);

        Assert.That(result.Select(s => s.Name), Is.EqualTo(new[] { "Firefox", "Chrome" }));
    }

    [Test]
    public void TopWithOther_FoldsTheTailIntoOther()
    {
        var stats = new[]
        {
            Stat("A", 10), Stat("B", 9), Stat("C", 8), Stat("D", 7), Stat("E", 2), Stat("F", 1)
        };

        var result = AnalyticsService.TopWithOther(stats);

        Assert.That(result.Select(s => s.Name), Is.EqualTo(new[] { "A", "B", "C", "D", "Other" }));
        Assert.That(result.Last().Count, Is.EqualTo(3));
        Assert.That(result.Sum(s => s.Count), Is.EqualTo(37));
    }

    [Test]
    public void TopWithOther_MergesIntoAnExistingOtherEntry()
    {
        var stats = new[]
        {
            Stat("Other", 20), Stat("A", 10), Stat("B", 9), Stat("C", 8), Stat("D", 2), Stat("E", 1)
        };

        var result = AnalyticsService.TopWithOther(stats);

        Assert.That(result.Count(s => s.Name == "Other"), Is.EqualTo(1));
        Assert.That(result.Single(s => s.Name == "Other").Count, Is.EqualTo(23));
        Assert.That(result.Sum(s => s.Count), Is.EqualTo(50));
    }

    private static BreakdownStatDto Stat(string name, int count) => new() { Name = name, Count = count };
}
