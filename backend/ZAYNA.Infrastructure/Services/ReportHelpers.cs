namespace ZAYNA.Infrastructure.Services
{
    /// <summary>The date range of an admin report. Pure logic (no clock, no database) so it is easy to test.</summary>
    public static class ReportRange
    {
        public const int MaxDays = 366;
        public const int DefaultDays = 30;

        /// <summary>
        /// Both ends are whole days and inclusive. Defaults to the last 30 days ending today. Swapped ends are put in order
        /// and ranges longer than a year are cut to the most recent 366 days (keeps queries and exports bounded).
        /// </summary>
        public static (DateTime Start, DateTime End) Resolve(DateTime? from, DateTime? to, DateTime nowUtc)
        {
            var end = (to ?? nowUtc).Date;
            var start = (from ?? end.AddDays(-(DefaultDays - 1))).Date;
            if (start > end) (start, end) = (end, start);
            if ((end - start).TotalDays > MaxDays) start = end.AddDays(-MaxDays);
            return (start, end);
        }
    }

    /// <summary>Safe CSV output. Salon, service and stylist names are typed by users, so they are untrusted.</summary>
    public static class CsvField
    {
        /// <summary>
        /// Quotes the value when needed (comma, quote, line break) and neutralises spreadsheet formula injection: a value that
        /// starts with = + - @ (or a tab / carriage return) would be executed as a formula by Excel, so it is prefixed with an
        /// apostrophe. Use for TEXT fields only; format numbers and dates separately.
        /// </summary>
        public static string Escape(string? value)
        {
            var text = value ?? string.Empty;
            if (text.Length > 0 && "=+-@\t\r".IndexOf(text[0]) >= 0) text = "'" + text;

            var needsQuotes = text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0;
            return needsQuotes ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        }
    }
}
