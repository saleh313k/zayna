using System.Text;
using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.WhatsApp;

public enum ConfirmationIntent { None, Yes, No, Stale }

/// <summary>Confirmation is decided here by code, never by the language model.</summary>
public static class Confirmation
{
    private static readonly HashSet<string> Yes = new() { "yes", "y", "confirm", "yes confirm", "ok", "okay",
        "نعم", "ايوه", "ايوا", "اي", "اكد", "تاكيد", "موافق", "تمام", "نعم اكد" };
    private static readonly HashSet<string> No = new() { "no", "n", "stop", "dont", "لا", "الغاء", "لا شكرا", "no thanks" };

    public static ConfirmationIntent Read(string text, string? replyId, string pendingId)
    {
        if (replyId != null)
            return replyId == $"confirm:{pendingId}" ? ConfirmationIntent.Yes
                 : replyId == $"reject:{pendingId}" ? ConfirmationIntent.No
                 : ConfirmationIntent.Stale;
        var t = Normalize(text);
        return Yes.Contains(t) ? ConfirmationIntent.Yes : No.Contains(t) ? ConfirmationIntent.No : ConfirmationIntent.None;
    }

    public static string Normalize(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            if (c is >= '\u064B' and <= '\u065F' or '\u0640' or '\u0670' or '\'' or '’') continue; // diacritics, tatweel
            sb.Append(c is 'أ' or 'إ' or 'آ' ? 'ا' : char.IsLetterOrDigit(c) ? c : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

/// <summary>Fixed bilingual texts for everything that states a booking fact.</summary>
public static class Texts
{
    public static string? DetectLanguage(string text) =>
        text.Any(c => c is >= '\u0600' and <= '\u06FF') ? "ar" : text.Any(char.IsAsciiLetter) ? "en" : null;

    private static string T(string lang, string en, string ar) => lang == "ar" ? ar : en;

    public static string Summary(string lang, string kind, string service, string staff, string branch, DateTime start, decimal price)
    {
        var head = kind switch
        {
            "cancel" => T(lang, "Cancel this booking?", "هل تريد إلغاء هذا الحجز؟"),
            "reschedule" => T(lang, "Move your booking to this time?", "هل تريد نقل حجزك إلى هذا الموعد؟"),
            _ => T(lang, "Please confirm your booking:", "يرجى تأكيد الحجز:")
        };
        return $"{head}\n{Details(lang, service, staff, branch, start, price)}";
    }

    public static string Done(string lang, string kind, string number, bool pending, string service, string staff, string branch, DateTime start, decimal price)
    {
        var head = kind switch
        {
            "cancel" => T(lang, $"Your booking {number} is cancelled.", $"تم إلغاء الحجز {number}."),
            "reschedule" when pending => T(lang, $"Your booking {number} was moved. The salon still needs to confirm the new time.", $"تم نقل الحجز {number}. بانتظار تأكيد الصالون للموعد الجديد."),
            "reschedule" => T(lang, $"Your booking {number} has been moved.", $"تم تغيير موعد الحجز {number}."),
            _ when pending => T(lang, $"We received your request {number}. The salon still needs to confirm it.", $"استلمنا طلبك {number}. بانتظار تأكيد الصالون."),
            _ => T(lang, $"Booked! Your booking number is {number}.", $"تم الحجز! رقم حجزك {number}.")
        };
        return $"{head}\n{Details(lang, service, staff, branch, start, price)}";
    }

    private static string Details(string lang, string service, string staff, string branch, DateTime start, decimal price) =>
        $"• {service}\n• {T(lang, "With", "مع")} {staff}\n• {branch}\n• {start:yyyy-MM-dd} {start:HH:mm}\n• {price:0.000} {T(lang, "OMR, paid at the salon", "ر.ع. تُدفع في الصالون")}";

    public static ReplyButton[] Buttons(string lang, string id) => new[]
    {
        new ReplyButton($"confirm:{id}", T(lang, "Confirm", "تأكيد")),
        new ReplyButton($"reject:{id}", T(lang, "No", "لا"))
    };

    public static string Rejected(string l) => T(l, "Okay, nothing was changed. What would you like to do?", "حسنًا، لم يتم أي تغيير. كيف أقدر أساعدك؟");
    public static string Expired(string l) => T(l, "That request has expired. Tell me again what you need.", "انتهت صلاحية هذا الطلب. أخبرني مرة أخرى بما تحتاج.");
    public static string Failed(string l) => T(l, "That could not be completed: the time may no longer be available. Nothing was changed. Would you like other times?", "تعذر إتمام الطلب، ربما لم يعد الموعد متاحًا. لم يتم أي تغيير. هل تريد مواعيد أخرى؟");
    public static string Unknown(string l) => T(l, "Something went wrong and I cannot tell whether your change was saved. A member of the salon team will check and reply here.", "حدث خطأ ولا أستطيع التأكد من حفظ طلبك. سيتحقق أحد موظفي الصالون ويرد عليك هنا.");
    public static string TooLate(string l) => T(l, "It is too close to the appointment to change it here. Please contact the salon.", "الموعد قريب جدًا ولا يمكن تعديله من هنا. يرجى التواصل مع الصالون.");
    public static string Handoff(string l) => T(l, "I have passed you to a member of the salon team. They will reply here.", "حوّلت محادثتك إلى أحد موظفي الصالون، وسيرد عليك هنا.");
    public static string TextOnly(string l) => T(l, "I can only read text messages for now. Please type your request.", "أستطيع قراءة الرسائل النصية فقط حاليًا. يرجى كتابة طلبك.");
}
