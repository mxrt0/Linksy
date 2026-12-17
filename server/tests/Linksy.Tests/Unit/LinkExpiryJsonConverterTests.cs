using System.Text.Json;
using Linksy.Api.Converters;
using Linksy.Common.Enums;

namespace Linksy.Tests.Unit;

[TestFixture]
public class LinkExpiryJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new LinkExpiryJsonConverter() } };

    [TestCase("\"never\"", LinkExpiry.Never)]
    [TestCase("\"1day\"", LinkExpiry.OneDay)]
    [TestCase("\"7days\"", LinkExpiry.SevenDays)]
    [TestCase("\"30days\"", LinkExpiry.ThirtyDays)]
    [TestCase("\"30DAYS\"", LinkExpiry.ThirtyDays)]
    public void Read_MapsTheClientsValues(string json, LinkExpiry expected)
    {
        Assert.That(JsonSerializer.Deserialize<LinkExpiry>(json, Options), Is.EqualTo(expected));
    }

    [TestCase("\"forever\"")]
    [TestCase("\"\"")]
    [TestCase("null")]
    public void Read_RejectsUnknownValues(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<LinkExpiry>(json, Options));
    }

    [TestCase(LinkExpiry.Never, "\"never\"")]
    [TestCase(LinkExpiry.OneDay, "\"1day\"")]
    [TestCase(LinkExpiry.SevenDays, "\"7days\"")]
    [TestCase(LinkExpiry.ThirtyDays, "\"30days\"")]
    public void Write_UsesTheSameVocabularyAsRead(LinkExpiry value, string expected)
    {
        Assert.That(JsonSerializer.Serialize(value, Options), Is.EqualTo(expected));
    }
}
