using CrmApi.Services;

namespace CrmApi.Tests;

/// <summary>00-safety-rules §1: formula-injection protection and CSV parsing. Pure unit tests, no database.</summary>
public class CsvToolsTests
{
    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+cmd", "'+cmd")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\t=x", "'\t=x")]
    [InlineData("\r=x", "'\r=x")]
    [InlineData("Alice", "Alice")]
    [InlineData("a=b", "a=b")]
    [InlineData("", "")]
    public void Sanitize_prefixes_a_quote_when_a_cell_starts_like_a_formula(string input, string expected) =>
        Assert.Equal(expected, CsvTools.Sanitize(input));

    [Fact]
    public void Sanitize_treats_null_as_empty() => Assert.Equal("", CsvTools.Sanitize(null));

    [Theory]
    [InlineData("+92 300 1234567")]
    [InlineData("+1-555-0100")]
    [InlineData("(021) 555-0100")]
    [InlineData("0300 1234567")]
    public void Real_phone_numbers_keep_their_leading_plus_and_format(string phone) =>
        Assert.Equal(phone, CsvTools.SanitizePhone(phone));

    [Theory]
    [InlineData("=SUM(1)", "'=SUM(1)")]
    [InlineData("@SUM(1)", "'@SUM(1)")]
    [InlineData("+cmd|calc", "'+cmd|calc")]
    [InlineData("-5551234", "'-5551234")]
    public void Phone_cells_that_are_not_phone_numbers_are_still_sanitised(string input, string expected) =>
        Assert.Equal(expected, CsvTools.SanitizePhone(input));

    [Fact]
    public void Parse_reads_quotes_escaped_quotes_commas_and_line_breaks_inside_a_cell()
    {
        var rows = CsvTools.Parse("a,b\r\n\"x, y\",\"say \"\"hi\"\"\"\r\n\"line1\nline2\",z\r\n");
        Assert.Equal(3, rows.Count);
        Assert.Equal(["x, y", "say \"hi\""], rows[1]);
        Assert.Equal(["line1\nline2", "z"], rows[2]);
    }

    [Fact]
    public void Parse_skips_blank_lines_and_a_byte_order_mark_and_accepts_any_line_ending()
    {
        var rows = CsvTools.Parse("\uFEFFname,email\n\nBob,b@x.com\r\n\r\nAmy,a@x.com");
        Assert.Equal(3, rows.Count);
        Assert.Equal("name", rows[0][0]);
        Assert.Equal(["Amy", "a@x.com"], rows[2]);
    }

    [Fact]
    public void Parse_keeps_empty_cells()
    {
        var rows = CsvTools.Parse("a,b,c\n1,,3\n,,\n");
        Assert.Equal(["1", "", "3"], rows[1]);
        Assert.Equal(["", "", ""], rows[2]);
    }

    [Fact]
    public void Cell_quotes_text_with_special_characters_and_sanitises_formulas()
    {
        Assert.Equal("\"a,b\"", CsvTools.Cell("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", CsvTools.Cell("say \"hi\""));
        Assert.Equal("'=HYPERLINK(1)", CsvTools.Cell("=HYPERLINK(1)"));
        Assert.Equal("", CsvTools.Cell(null));
    }

    [Fact]
    public void Cell_writes_numbers_plainly_so_a_negative_amount_is_not_turned_into_text()
    {
        Assert.Equal("-12.50", CsvTools.Cell(-12.5m));
        Assert.Equal("1234.50", CsvTools.Cell(1234.5m));
        Assert.Equal("1.25", CsvTools.Cell(1.25m));
        Assert.Equal("1.234567", CsvTools.Cell(1.234567m));
        Assert.Equal("7", CsvTools.Cell(7));
    }

    [Fact]
    public void Cell_writes_dates_as_ISO_8601_utc() =>
        Assert.Equal("2026-12-18T09:30:00Z", CsvTools.Cell(new DateTime(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc)));

    [Fact]
    public void Line_joins_cells_and_ends_with_CRLF() =>
        Assert.Equal("a,\"b,c\",3.00,'=x\r\n", CsvTools.Line("a", "b,c", 3m, "=x"));
}
