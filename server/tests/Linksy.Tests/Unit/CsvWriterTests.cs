using Linksy.Common.Utilities;

namespace Linksy.Tests.Unit;

[TestFixture]
public class CsvWriterTests
{
    [TestCase(null, "")]
    [TestCase("", "")]
    [TestCase("plain", "plain")]
    [TestCase("a,b", "\"a,b\"")]
    [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [TestCase("two\nlines", "\"two\nlines\"")]
    public void Escape_QuotesOnlyWhenNeeded(string? input, string expected)
    {
        Assert.That(CsvWriter.Escape(input), Is.EqualTo(expected));
    }

    [TestCase("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [TestCase("+1", "'+1")]
    [TestCase("-1", "'-1")]
    [TestCase("@SUM(A1)", "'@SUM(A1)")]
    public void Escape_NeutralisesSpreadsheetFormulas(string input, string expected)
    {
        Assert.That(CsvWriter.Escape(input), Is.EqualTo(expected));
    }

    [Test]
    public void Write_ProducesAHeaderAndCrlfSeparatedRows()
    {
        var csv = CsvWriter.Write(
            ["name", "count"],
            [["alpha", "1"], ["beta, gamma", null]]);

        Assert.That(csv, Is.EqualTo("name,count\r\nalpha,1\r\n\"beta, gamma\",\r\n"));
    }
}
