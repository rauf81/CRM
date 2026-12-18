using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CrmApi.Services;

/// <summary>Phase 2 CSV helpers (US-2.1 / US-2.2, 00-safety-rules §1): RFC 4180 parsing and writing with formula-injection protection.</summary>
public static class CsvTools
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxRows = 1000;

    private static readonly Regex PhoneOk = new(@"^\+?[0-9][0-9 ()\-.]{3,28}$", RegexOptions.Compiled);

    /// <summary>A leading = + - @ (or tab / CR) would be run as a formula by Excel: prefix a single quote.</summary>
    public static string Sanitize(string? v) =>
        string.IsNullOrEmpty(v) ? "" : v[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + v : v;

    /// <summary>A real phone number may start with "+", so it is kept; anything else follows the normal rule.</summary>
    public static string SanitizePhone(string? v) =>
        v is not null && PhoneOk.IsMatch(v) ? v : Sanitize(v);

    /// <summary>Parses CSV text: quoted fields, "" escapes, commas and line breaks inside quotes. Blank lines are skipped.</summary>
    public static List<string[]> Parse(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        var i = 0;
        if (text.Length > 0 && text[0] == '\uFEFF') i = 1;

        void EndField() { row.Add(sb.ToString()); sb.Clear(); }
        void EndRow()
        {
            EndField();
            if (!(row.Count == 1 && row[0].Length == 0)) rows.Add(row.ToArray());
            row = new List<string>();
        }

        for (; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = false;
                }
                else sb.Append(ch);
            }
            else if (ch == '"' && sb.Length == 0) inQuotes = true;
            else if (ch == ',') EndField();
            else if (ch == '\r') { if (i + 1 < text.Length && text[i + 1] == '\n') i++; EndRow(); }
            else if (ch == '\n') EndRow();
            else sb.Append(ch);
        }
        if (sb.Length > 0 || row.Count > 0) EndRow();
        return rows;
    }

    /// <summary>Text is sanitised and quoted; numbers are written plainly (a negative number must not get a quote); dates are ISO 8601.</summary>
    public static string Cell(object? v)
    {
        string s;
        switch (v)
        {
            case null: return "";
            case decimal d: return d.ToString("0.00####", CultureInfo.InvariantCulture);
            case int n: return n.ToString(CultureInfo.InvariantCulture);
            case DateTime dt: return dt.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            default: s = Sanitize(v.ToString()); break;
        }
        return s.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    /// <summary>Same as <see cref="Cell"/> but for a phone column.</summary>
    public static string PhoneCell(string? v)
    {
        var s = SanitizePhone(v);
        return s.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public static string Line(params object?[] cells) => string.Join(",", cells.Select(Cell)) + "\r\n";
}
