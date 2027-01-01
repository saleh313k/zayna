// Turns an API failure into a message in the current UI language.
// The server sends { code, message } with English messages: known codes are translated here;
// anything else keeps the server's text, which is more useful than a generic failure.
const TRANSLATED = new Set([
  'ACCOUNT_NOT_FOUND', 'ACTIVE_BOOKINGS', 'BOOKING_BUSY', 'BOOKING_NOT_CANCELLABLE', 'BOOKING_NOT_FOUND', 'CONCURRENT_UPDATE',
  'CLAIM_EXISTS', 'CLAIM_NOT_PENDING', 'SALON_ALREADY_CLAIMED',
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
