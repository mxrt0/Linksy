using System.Text;

namespace Linksy.Common.Utilities;

public static class CsvWriter
{
    private static readonly char[] FormulaPrefixes = ['=', '+', '-', '@', '\t', '\r'];
    private static readonly char[] CharactersNeedingQuotes = [',', '"', '\r', '\n'];

    public static string Write(IEnumerable<string> header, IEnumerable<IEnumerable<string?>> rows)
    {
        var builder = new StringBuilder();
        AppendRow(builder, header);

        foreach (var row in rows)
        {
            AppendRow(builder, row);
        }

        return builder.ToString();
    }

    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (Array.IndexOf(FormulaPrefixes, value[0]) >= 0)
        {
            value = "'" + value;
        }

        if (value.IndexOfAny(CharactersNeedingQuotes) >= 0)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }

    private static void AppendRow(StringBuilder builder, IEnumerable<string?> cells)
    {
        builder.AppendJoin(',', cells.Select(Escape));
        builder.Append("\r\n");
    }
}
