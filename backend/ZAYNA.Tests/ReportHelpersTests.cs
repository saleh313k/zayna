using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests;

public class ReportRangeTests
{
    private static readonly DateTime Now = new(2030, 3, 31, 18, 45, 0, DateTimeKind.Utc);

    [Fact]
    public void Defaults_to_the_last_30_days_ending_today()
    {
        var (start, end) = ReportRange.Resolve(null, null, Now);
        Assert.Equal(new DateTime(2030, 3, 31), end);
        Assert.Equal(new DateTime(2030, 3, 2), start);
        Assert.Equal(30, (end - start).TotalDays + 1);
    }

    [Fact]
    public void Times_of_day_are_dropped_and_both_ends_are_whole_days()
    {
        var (start, end) = ReportRange.Resolve(new DateTime(2030, 3, 1, 23, 59, 0), new DateTime(2030, 3, 10, 0, 1, 0), Now);
        Assert.Equal(new DateTime(2030, 3, 1), start);
        Assert.Equal(new DateTime(2030, 3, 10), end);
    }

    [Fact]
    public void Swapped_ends_are_put_in_order()
    {
        var (start, end) = ReportRange.Resolve(new DateTime(2030, 3, 20), new DateTime(2030, 3, 5), Now);
        Assert.Equal(new DateTime(2030, 3, 5), start);
        Assert.Equal(new DateTime(2030, 3, 20), end);
    }

    [Fact]
    public void Ranges_longer_than_a_year_are_cut_to_the_most_recent_366_days()
    {
        var (start, end) = ReportRange.Resolve(new DateTime(2010, 1, 1), new DateTime(2030, 3, 31), Now);
        Assert.Equal(new DateTime(2030, 3, 31), end);
        Assert.Equal(ReportRange.MaxDays, (end - start).TotalDays);
    }
}

public class CsvFieldTests
{
    [Theory]
    [InlineData("Luxury Beauty Salon", "Luxury Beauty Salon")]
    [InlineData("صالون الجمال", "صالون الجمال")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Plain_text_is_left_alone(string? input, string expected)
    {
        Assert.Equal(expected, CsvField.Escape(input));
    }

    [Theory]
    [InlineData("Cut, wash & style", "\"Cut, wash & style\"")]
    [InlineData("The \"Royal\" cut", "\"The \"\"Royal\"\" cut\"")]
    [InlineData("line1\nline2", "\"line1\nline2\"")]
    public void Commas_quotes_and_line_breaks_are_quoted(string input, string expected)
    {
        Assert.Equal(expected, CsvField.Escape(input));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://evil.example\")", "\"'=HYPERLINK(\"\"http://evil.example\"\")\"")]
    [InlineData("+1+1", "'+1+1")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    public void Spreadsheet_formulas_are_neutralised(string input, string expected)
    {
        Assert.Equal(expected, CsvField.Escape(input));
    }
}
