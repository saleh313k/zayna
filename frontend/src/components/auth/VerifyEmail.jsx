// ============================================
// src/components/auth/VerifyEmail.jsx
// Opened from the verification email: /verify-email#token=...
// The token is in the URL fragment (never sent to a server or in a Referer); it is read once and removed from the address bar.
// ============================================
import React, { useEffect, useRef, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Logo from '@/assets/img/logo.png';
import { authService } from '../../services/authService';
import { useAuth } from '../../contexts/AuthContext';

const readToken = (hash) => new URLSearchParams((hash || '').replace(/^#/, '')).get('token') || '';

const VerifyEmail = () => {
  const { t } = useTranslation();
  const location = useLocation();
  const { user, updateUser } = useAuth();
  const [token] = useState(() => readToken(location.hash));
  const [status, setStatus] = useState(token ? 'verifying' : 'failed');
  const started = useRef(false);

  useEffect(() => {
    if (location.hash) window.history.replaceState(null, '', location.pathname);
  }, [location.hash, location.pathname]);

  useEffect(() => {
    if (!token || started.current) return;
    started.current = true; // React StrictMode runs effects twice in development
    (async () => {
      try {
        await authService.verifyEmail(token);
        if (user) updateUser({ isEmailVerified: true });
        setStatus('success');
      } catch {
        setStatus('failed');
      }
    })();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token]);

  return (
    <div className="min-h-screen flex items-center justify-center bg-gradient-to-br from-primary/10 to-accent/10">
      <div className="card max-w-md w-full text-center">
        <div className="mb-6 flex items-center justify-center">
          <Link to="/" className="flex items-center">
            <img src={Logo} alt="ZAYNA - Your Time to Shine" className="h-16 w-auto object-contain" />
          </Link>
        </div>

        {status === 'verifying' && (
          <>
            <div className="flex justify-center mb-4"><div className="spinner"></div></div>
            <p className="text-gray-700" role="status">{t('verify.verifying', 'Confirming your email address...')}</p>
          </>
        )}

        {status === 'success' && (
          <>
            <h2 className="text-2xl font-semibold mb-2">{t('verify.successTitle', 'Email confirmed')}</h2>
            <p className="text-gray-700 mb-6" role="status">
              {t('verify.success', 'Thank you. Your email address is verified, so you can book appointments.')}
            </p>
            <Link to={user ? '/' : '/login'} className="btn-primary inline-block">
              {user ? t('verify.continue', 'Continue') : t('verify.signIn', 'Sign in')}
            </Link>
          </>
        )}

        {status === 'failed' && (
          <>
            <h2 className="text-2xl font-semibold mb-2">{t('verify.failedTitle', 'This link did not work')}</h2>
            <p className="text-gray-700 mb-6" role="alert">
              {t('verify.failed', 'The verification link is invalid or has expired. Sign in and use the banner at the top of the page to get a new one.')}
            </p>
            <Link to="/login" className="btn-primary inline-block">{t('verify.signIn', 'Sign in')}</Link>
          </>
        )}
      </div>
    </div>
  );
};

export default VerifyEmail;
