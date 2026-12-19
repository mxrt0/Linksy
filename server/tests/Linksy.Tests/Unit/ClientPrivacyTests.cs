using System.Text;
using Linksy.Common.Utilities;

namespace Linksy.Tests.Unit;

[TestFixture]
public class ClientPrivacyTests
{
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("unit-test-visitor-key");

    [TestCase("203.0.113.57", "203.0.113.0")]
    [TestCase(" 198.51.100.255 ", "198.51.100.0")]
    [TestCase("::ffff:192.0.2.44", "192.0.2.0")]
    [TestCase("2001:db8:85a3:8d3:1319:8a2e:370:7348", "2001:db8:85a3::")]
    [TestCase("::1", "::")]
    public void AnonymiseIp_DropsTheHostPart(string input, string expected)
    {
        Assert.That(ClientPrivacy.AnonymiseIp(input), Is.EqualTo(expected));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-an-ip")]
    [TestCase("Unknown")]
    public void AnonymiseIp_UnparsableInput_IsUnknown(string? input)
    {
        Assert.That(ClientPrivacy.AnonymiseIp(input), Is.EqualTo(ClientPrivacy.UnknownAddress));
    }

    [Test]
    public void VisitorId_IsStableForTheSameVisitor()
    {
        var first = ClientPrivacy.VisitorId(Key, "203.0.113.57", "Firefox");
        var second = ClientPrivacy.VisitorId(Key, "203.0.113.57", "Firefox");

        Assert.That(first, Is.EqualTo(second));
        Assert.That(first, Has.Length.EqualTo(ClientPrivacy.VisitorIdLength));
        Assert.That(first, Does.Match("^[0-9a-f]+$"));
    }

    [Test]
    public void VisitorId_DiffersByAddressUserAgentAndKey()
    {
        var baseline = ClientPrivacy.VisitorId(Key, "203.0.113.57", "Firefox");

        Assert.That(ClientPrivacy.VisitorId(Key, "203.0.113.58", "Firefox"), Is.Not.EqualTo(baseline));
        Assert.That(ClientPrivacy.VisitorId(Key, "203.0.113.57", "Chrome"), Is.Not.EqualTo(baseline));
        Assert.That(ClientPrivacy.VisitorId(Encoding.UTF8.GetBytes("another-key"), "203.0.113.57", "Firefox"), Is.Not.EqualTo(baseline));
    }

    [Test]
    public void VisitorId_DoesNotContainTheAddress()
    {
        var id = ClientPrivacy.VisitorId(Key, "203.0.113.57", "Firefox");

        Assert.That(id, Does.Not.Contain("203"));
        Assert.That(id, Does.Not.Contain("113"));
    }

    [Test]
    public void DeriveVisitorKey_PrefersTheConfiguredKey()
    {
        var configured = ClientPrivacy.DeriveVisitorKey("configured", "fallback-secret");

        Assert.That(configured, Is.EqualTo(Encoding.UTF8.GetBytes("configured")));
    }

    [Test]
    public void DeriveVisitorKey_WithoutConfiguredKey_DerivesFromTheFallbackWithoutReusingIt()
    {
        var derived = ClientPrivacy.DeriveVisitorKey(null, "fallback-secret");

        Assert.That(derived, Is.EqualTo(ClientPrivacy.DeriveVisitorKey("  ", "fallback-secret")));
        Assert.That(derived, Is.Not.EqualTo(Encoding.UTF8.GetBytes("fallback-secret")));
        Assert.That(derived, Is.Not.EqualTo(ClientPrivacy.DeriveVisitorKey(null, "other-secret")));
    }
}
