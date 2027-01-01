// Turns an API failure into a message in the current UI language.
// The server sends { code, message } with English messages: known codes are translated here;
// anything else keeps the server's text, which is more useful than a generic failure.
const TRANSLATED = new Set([
  'ACCOUNT_NOT_FOUND', 'ACTIVE_BOOKINGS', 'BOOKING_BUSY', 'BOOKING_NOT_CANCELLABLE', 'BOOKING_NOT_FOUND', 'CONCURRENT_UPDATE',
  'CLAIM_ALREADY_ACTIVE', 'CLAIM_ALREADY_VERIFIED', 'LISTING_HAS_NO_PHONE', 'CLAIM_COOLDOWN', 'CLAIM_CONFLICT', 'CLAIM_NOT_ALLOWED', 'CLAIM_NOT_FOUND',
  'CLAIM_NOT_PENDING', 'CLAIM_NOT_VERIFIED', 'CODE_ATTEMPTS_EXCEEDED', 'CODE_INVALID', 'LISTING_ALREADY_CLAIMED',
  'LISTING_NOT_FOUND', 'NOTE_REQUIRED', 'REASON_REQUIRED', 'VALIDATION_FAILED', 'YOU_HAVE_ACTIVE_CLAIM',
  'BOOKING_NOT_RESCHEDULABLE', 'RESCHEDULE_TOO_LATE', 'SAME_TIME',
  'CANCELLATION_TOO_LATE', 'CONFIRMATION_MISMATCH', 'EMAIL_IN_USE', 'EMAIL_NOT_VERIFIED', 'INVALID_CREDENTIALS',
  'INVALID_STATUS_TRANSITION', 'OFF_DAY_EXISTS', 'OFF_DAY_HAS_BOOKINGS', 'REVIEW_EXISTS', 'SALON_EXISTS',
  'SALON_UNAVAILABLE', 'SERVER_ERROR', 'SLOT_UNAVAILABLE', 'TOO_EARLY', 'TOO_MANY_ATTEMPTS', 'USER_DISABLED',
  'WEAK_PASSWORD',
]);

export const apiError = (t, error) => {
  const response = error?.response;
  if (!response) return t('errors.network');
  if (response.status === 429) return t('errors.TOO_MANY_ATTEMPTS');
  const { code, message } = response.data || {};
  if (TRANSLATED.has(code)) return t(`errors.${code}`);
  return message || t('common.error');
};
