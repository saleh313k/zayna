namespace Zayna.API.Localization
{
    /// <summary>
    /// Arabic texts for API messages, chosen by the request's Accept-Language header. Error codes without an entry
    /// keep their English message; clients should rely on "code".
    /// </summary>
    public static class ApiMessages
    {
        private static readonly Dictionary<string, string> Arabic = new(StringComparer.Ordinal)
        {
            ["VALIDATION_FAILED"] = "بعض الحقول ناقصة أو غير صحيحة.",
            ["CONCURRENT_UPDATE"] = "تم تعديل هذا السجل للتو. يرجى تحديث الصفحة والمحاولة مرة أخرى.",
            ["LISTING_NOT_FOUND"] = "لم يتم العثور على هذا الصالون في الدليل.",
            ["LISTING_ALREADY_CLAIMED"] = "لهذا الصالون مالك مسجل بالفعل.",
            ["CLAIM_ALREADY_ACTIVE"] = "يوجد طلب ملكية لهذا الصالون قيد المراجعة.",
            ["YOU_HAVE_ACTIVE_CLAIM"] = "لديك طلب ملكية قيد المراجعة بالفعل.",
            ["CLAIM_COOLDOWN"] = "تم رفض طلبك السابق لهذا الصالون. يرجى التواصل مع الدعم.",
            ["CLAIM_NOT_ALLOWED"] = "لا يمكن لهذا الحساب طلب ملكية صالون.",
            ["EMAIL_NOT_VERIFIED"] = "يرجى تأكيد بريدك الإلكتروني أولاً.",
            ["SALON_EXISTS"] = "لدى هذا الحساب صالون مسجل بالفعل.",
            ["CLAIM_NOT_FOUND"] = "لم يتم العثور على الطلب.",
            ["CLAIM_NOT_PENDING"] = "تم إغلاق هذا الطلب مسبقاً.",
            ["CLAIM_NOT_VERIFIED"] = "يجب التحقق من مقدم الطلب قبل الموافقة.",
            ["CLAIM_CONFLICT"] = "لهذا الصالون أو الحساب صالون مسجل بالفعل.",
            ["CLAIM_ALREADY_VERIFIED"] = "تم التحقق من هذا الطلب مسبقاً.",
            ["LISTING_HAS_NO_PHONE"] = "لا يوجد رقم منشور لهذا الصالون. تحقق بالمستندات أو بزيارة الصالون.",
            ["CODE_INVALID"] = "رمز التحقق غير صحيح.",
            ["CODE_ATTEMPTS_EXCEEDED"] = "محاولات خاطئة كثيرة. تحقق بالمستندات أو بزيارة الصالون.",
            ["NOTE_REQUIRED"] = "اكتب ما الذي تحققت منه.",
            ["REASON_REQUIRED"] = "اذكر سبب الرفض.",
            ["CLAIM_SUBMITTED"] = "تم استلام طلبك. احتفظ برمز التحقق؛ سنتصل برقم الصالون المنشور ونطلبه.",
            ["CLAIM_CANCELLED"] = "تم إلغاء الطلب.",
            ["CLAIM_VERIFIED"] = "تم التحقق من مقدم الطلب.",
            ["CLAIM_APPROVED"] = "تمت الموافقة على الطلب.",
            ["CLAIM_REJECTED"] = "تم رفض الطلب."
        };

        public static bool PrefersArabic(HttpRequest request) =>
            request.Headers.AcceptLanguage.ToString().TrimStart().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        public static string Text(HttpRequest request, string code, string english) =>
            PrefersArabic(request) && Arabic.TryGetValue(code, out var arabic) ? arabic : english;
    }
}
