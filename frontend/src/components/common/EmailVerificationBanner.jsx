// ============================================
// src/components/common/EmailVerificationBanner.jsx
// Shown to signed-in users whose email address has not been verified yet (email + password sign-ups).
// ============================================
import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { useAuth } from '../../contexts/AuthContext';
import { authService } from '../../services/authService';

const EmailVerificationBanner = () => {
  const { t } = useTranslation();
  const { user } = useAuth();
  const [busy, setBusy] = useState(false);

  // isEmailVerified is undefined for sessions created before this feature: show nothing rather than guess.
  if (!user || user.isEmailVerified !== false || !user.email) return null;

  const resend = async () => {
    setBusy(true);
    try {
      await authService.resendVerification();
      toast.success(t('verify.resent', 'If your email is not verified yet, we have sent you a new link.'));
    } catch (error) {
      toast.error(error.response?.status === 429
        ? t('auth.tooManyRequests', 'Too many attempts. Please wait a minute and try again.')
        : t('common.error'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div role="status" className="mb-6 rounded border border-yellow-300 bg-yellow-50 px-4 py-3 text-sm text-yellow-900 flex flex-wrap items-center gap-x-4 gap-y-2">
      <span>
        {t('verify.banner', 'Please confirm your email address ({{email}}) using the link we sent you. You need a verified email to book.', { email: user.email })}
      </span>
      <button type="button" onClick={resend} disabled={busy} className="font-medium underline disabled:opacity-60">
        {busy ? t('common.loading', 'Loading...') : t('verify.resend', 'Send the link again')}
      </button>
    </div>
  );
};

export default EmailVerificationBanner;
