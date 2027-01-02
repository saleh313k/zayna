using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>Serialises work on one key inside this process (one API instance, like the rest of the feature).
/// Staff takeover and the assistant's "may I still send?" both run under the conversation's gate.</summary>
public static class Gate
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();

    public static async Task<IDisposable> EnterAsync(string key, CancellationToken ct = default)
    {
        var gate = Gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        return new Release(gate);
    }

    private sealed class Release : IDisposable
    {
        private readonly SemaphoreSlim _gate;
        public Release(SemaphoreSlim gate) => _gate = gate;
        public void Dispose() => _gate.Release();
    }
}

/// <summary>Removes contact and card-like numbers before text leaves for the AI provider.</summary>
public static class Redactor
{
    private static readonly Regex Email = new(@"[\w.+-]+@[\w-]+(\.[\w-]+)+", RegexOptions.Compiled);
    // 8+ digits, optionally space separated, or 4-4. Dates (2026-01-31) and times are left alone.
    private static readonly Regex Number = new(@"(?<![\d-])(\+?(\d ?){7,}\d|\d{4}-\d{4})(?![\d-])", RegexOptions.Compiled);

    public static string Clean(string text) => Number.Replace(Email.Replace(text, "[email]"), "[number]");
}

/// <summary>
/// Last check on free-form model text. A heuristic safety net, not a proof: real booking results are sent as
/// fixed server text, so any claim of an action here is false by construction.
/// </summary>
public static class ReplyGuard
{
    private static readonly Regex ActionClaim = new(
        @"\b(i(’|')?ve|i have|we(’|')?ve|we have) (now |just |successfully )?(booked|reserved|cancel+ed|moved|rescheduled)\b" +
        @"|\b(has|have) been (successfully )?(booked|reserved|cancel+ed|moved|rescheduled)\b|\byou(’|')?re (all )?booked\b" +
        @"|تم (ال)?(حجز|إلغاء|الغاء|تغيير|نقل)|حجزت لك|ألغيت",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex StatusClaim = new(@"\b(is|are) (now )?confirmed\b|مؤكد|تم تأكيد", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Time = new(@"(?<!\d)([01]?\d|2[0-3]):([0-5]\d)(?!\d)", RegexOptions.Compiled);

    /// <summary>True if the reply repeats a long run of the internal rules word for word.</summary>
    public static bool LeaksPrompt(string reply, string rules)
    {
        const int window = 40;
        var text = reply.ToLowerInvariant();
        var secret = rules.ToLowerInvariant();
        for (var i = 0; i + window <= secret.Length; i += 10)
            if (text.Contains(secret.Substring(i, window))) return true;
        return false;
    }

    /// <param name="knownTexts">Tool results of this turn and the conversation so far.</param>
    public static bool IsSafe(string reply, IEnumerable<string> knownTexts, bool lookedUpBookings)
    {
        if (ActionClaim.IsMatch(reply)) return false;
        if (!lookedUpBookings && StatusClaim.IsMatch(reply)) return false;
        var known = knownTexts.SelectMany(Times).ToHashSet();
        return Times(reply).All(known.Contains);
    }

    /// <summary>Times as minutes, reading Arabic-Indic digits too.</summary>
    private static IEnumerable<int> Times(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text) sb.Append(c is >= '\u0660' and <= '\u0669' ? (char)('0' + (c - '\u0660')) : c);
        return Time.Matches(sb.ToString()).Select(m => int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value));
    }
}
