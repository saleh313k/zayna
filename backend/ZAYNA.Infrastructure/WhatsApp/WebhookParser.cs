using System.Text.Json;

namespace ZAYNA.Infrastructure.WhatsApp;

public record InboundMessage(string PhoneNumberId, string ContactKey, string? Phone, string? ContactName,
    string WamId, string Type, string Text, string? ReplyId, DateTime SentAt);
public record StatusUpdate(string PhoneNumberId, string WamId, string Status, string? Error);

public static class WebhookParser
{
    public static (List<InboundMessage> Messages, List<StatusUpdate> Statuses) Parse(byte[] body)
    {
        var messages = new List<InboundMessage>();
        var statuses = new List<StatusUpdate>();
        using var doc = JsonDocument.Parse(body);
        if (Str(doc.RootElement, "object") != "whatsapp_business_account") return (messages, statuses);

        foreach (var entry in Items(doc.RootElement, "entry"))
        foreach (var change in Items(entry, "changes"))
        {
            if (Str(change, "field") != "messages" || !change.TryGetProperty("value", out var value)) continue;
            var phoneNumberId = value.TryGetProperty("metadata", out var md) ? Str(md, "phone_number_id") : null;
            if (phoneNumberId is null) continue;
            var contacts = Items(value, "contacts").ToList();

            foreach (var m in Items(value, "messages"))
            {
                var id = Str(m, "id");
                var type = Str(m, "type") ?? "unknown";
                var from = Str(m, "from");
                var bsuid = Str(m, "from_user_id") ?? Str(m, "user_id");
                if (id is null || type is "system" or "reaction") continue;

                var contact = contacts.FirstOrDefault(c =>
                    (bsuid != null && Str(c, "user_id") == bsuid) || (from != null && Str(c, "wa_id") == from));
                var found = contact.ValueKind == JsonValueKind.Object;
                if (found) bsuid ??= Str(contact, "user_id");
                var key = bsuid ?? from;
                if (key is null) continue;
                // "from" may be absent, or may itself be a BSUID: only digits are a phone number.
                var phone = from != null && from.All(char.IsAsciiDigit) ? from : null;
                var name = found && contact.TryGetProperty("profile", out var p) ? Str(p, "name") : null;

                var text = ""; string? replyId = null;
                if (type == "text" && m.TryGetProperty("text", out var t)) text = Str(t, "body") ?? "";
                else if (type == "interactive" && m.TryGetProperty("interactive", out var i) &&
                         (i.TryGetProperty("button_reply", out var r) || i.TryGetProperty("list_reply", out r)))
                { replyId = Str(r, "id"); text = Str(r, "title") ?? ""; }
                else if (type == "button" && m.TryGetProperty("button", out var b)) text = Str(b, "text") ?? "";

                var sent = long.TryParse(Str(m, "timestamp"), out var ts)
                    ? DateTimeOffset.FromUnixTimeSeconds(ts).UtcDateTime : DateTime.UtcNow;
                messages.Add(new InboundMessage(phoneNumberId, key, phone, name, id, type,
                    text.Length > 4096 ? text[..4096] : text, replyId, sent));
            }

            foreach (var s in Items(value, "statuses"))
            {
                var id = Str(s, "id"); var status = Str(s, "status");
                if (id is null || status is null) continue;
                var error = Items(s, "errors").Select(e => Str(e, "title")).FirstOrDefault();
                statuses.Add(new StatusUpdate(phoneNumberId, id, status, error));
            }
        }
        return (messages, statuses);
    }

    /// <summary>WhatsApp Business Accounts whose access to this app has ended (account_update webhooks).</summary>
    public static List<string> RemovedAccounts(byte[] body)
    {
        var removed = new List<string>();
        using var doc = JsonDocument.Parse(body);
        if (Str(doc.RootElement, "object") != "whatsapp_business_account") return removed;
        foreach (var entry in Items(doc.RootElement, "entry"))
        foreach (var change in Items(entry, "changes"))
        {
            if (Str(change, "field") != "account_update" || !change.TryGetProperty("value", out var value)) continue;
            if (Str(value, "event") is not ("PARTNER_REMOVED" or "PARTNER_APP_UNINSTALLED" or "ACCOUNT_DELETED")) continue;
            // entry.id can be a different id for this event, so only waba_info is trusted.
            if (value.TryGetProperty("waba_info", out var info) && Str(info, "waba_id") is { } id) removed.Add(id);
        }
        return removed;
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
}
