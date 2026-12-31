// ============================================
// src/components/auth/ChangePassword.jsx
// Signed-in users change their password (requires the current one).
// ============================================
import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { apiError } from '../../utils/apiError';
import Layout from '../common/Layout';
import { authService } from '../../services/authService';

const ChangePassword = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { user } = useAuth();
  const backTo = user?.role === ROLES.SALON ? '/salon/dashboard' : '/profile';
  const [current, setCurrent] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [busy, setBusy] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (password !== confirm) {
      toast.error(t('auth.passwordsDontMatch', 'The two passwords do not match.'));
      return;
    }
    setBusy(true);
    try {
      const result = await authService.changePassword(current, password);
      // All older sessions ended when the password changed; keep this browser signed in with the fresh token.
      if (result?.token) localStorage.setItem('token', result.token);
      toast.success(t('auth.passwordChanged', 'Your password has been changed.'));
      navigate(backTo, { replace: true });
    } catch (error) {
      toast.error(error.response?.data?.code === 'INVALID_CREDENTIALS' ? t('errors.currentPassword') : apiError(t, error));
    } finally {
      setBusy(false);
    }
  };

  const inputClass = 'w-full border rounded px-3 py-2';

  return (
    <Layout>
      <div className="max-w-md mx-auto">
        <h1 className="text-3xl font-bold text-primary mb-8">{t('auth.changePasswordTitle', 'Change password')}</h1>
        <div className="card">
          <form onSubmit={handleSubmit} className="space-y-3">
            <input
              className={inputClass}
              type="password"
              autoComplete="current-password"
              required
              maxLength={128}
              placeholder={t('auth.currentPassword', 'Current password')}
              value={current}
              onChange={(e) => setCurrent(e.target.value)}
            />
            <input
              className={inputClass}
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              maxLength={128}
              placeholder={t('auth.newPassword', 'New password')}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
            <input
              className={inputClass}
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              maxLength={128}
              placeholder={t('auth.confirmPassword', 'Confirm new password')}
              value={confirm}
              onChange={(e) => setConfirm(e.target.value)}
            />
            <p className="text-xs text-gray-500">{t('auth.passwordHint', 'At least 8 characters.')}</p>
            <button type="submit" disabled={busy} className="btn-primary w-full">
              {busy ? t('common.loading', 'Loading...') : t('auth.changePasswordTitle', 'Change password')}
            </button>
          </form>
          <p className="text-center text-sm mt-4">
            <Link to={backTo} className="text-primary font-medium">{t('common.back', 'Back')}</Link>
          </p>
        </div>
      </div>
    </Layout>
  );
};

export default ChangePassword;
