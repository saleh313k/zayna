import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../contexts/AuthContext';
import { authService } from '../../services/authService';
import { claimService } from '../../services/claimService';
import { apiError } from '../../utils/apiError';

const Field = ({ id, label, hint, children }) => (
  <div>
    <label htmlFor={id} className="block text-sm font-medium mb-1">{label}</label>
    {children}
    {hint && <p className="mt-1 text-xs text-gray-500">{hint}</p>}
  </div>
);

export default function ClaimForm({ listing, onSubmitted, onConflict }) {
  const { t } = useTranslation();
  const { user, updateUser } = useAuth();
  const [form, setForm] = useState({ name: user.fullName || '', phone: '', businessName: listing.name || '', city: '', note: '' });
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState('');
  const [resent, setResent] = useState(false);

  const change = (e) => setForm({ ...form, [e.target.name]: e.target.value });

  const submit = async (e) => {
    e.preventDefault();
    if (busy) return;
    setBusy(true);
    setProblem('');
    try {
      const result = await claimService.submit(listing.id, form);
      // The server accepted it, so the email is verified even if this session still says otherwise.
      if (user.isEmailVerified === false) updateUser({ isEmailVerified: true });
      onSubmitted(result);
    } catch (error) {
      setProblem(apiError(t, error));
      if (error.response?.status === 409) onConflict();
    } finally {
      setBusy(false);
    }
  };

  const resend = async () => {
    try {
      await authService.resendVerification();
      setResent(true);
    } catch (error) {
      setProblem(apiError(t, error));
    }
  };

  const input = (name, props) => (
    <input id={`claim-${name}`} name={name} value={form[name]} onChange={change} className="input-field" {...props} />
  );

  return (
    <form onSubmit={submit} className="card space-y-4">
      {user.isEmailVerified === false && (
        <div className="rounded bg-yellow-50 p-3 text-sm text-yellow-800">
          <p>{t('claim.verifyFirst')}</p>
          <button type="button" className="underline font-medium" onClick={resend} disabled={resent}>
            {t(resent ? 'claim.linkSent' : 'verify.resend')}
          </button>
        </div>
      )}
      <Field id="claim-name" label={t('claim.ownerName')}>
        {input('name', { required: true, minLength: 2, maxLength: 100, autoComplete: 'name' })}
      </Field>
      <Field id="claim-phone" label={t('claim.phone')}>
        {input('phone', { type: 'tel', dir: 'ltr', required: true, pattern: String.raw`[0-9+\(\) \-]{6,20}`, title: t('claim.phoneFormat'), autoComplete: 'tel' })}
      </Field>
      <Field id="claim-businessName" label={t('claim.business')}>
        {input('businessName', { required: true, minLength: 2, maxLength: 200, autoComplete: 'organization' })}
      </Field>
      <Field id="claim-city" label={t('claim.city')}>
        {input('city', { maxLength: 100, autoComplete: 'address-level2' })}
      </Field>
      <Field id="claim-note" label={t('claim.note')}>
        <textarea id="claim-note" name="note" rows={3} maxLength={1000} className="input-field" value={form.note} onChange={change} />
      </Field>
      {problem && <p role="alert" className="text-red-600">{problem}</p>}
      <button type="submit" className="btn-primary w-full disabled:opacity-50" disabled={busy}>
        {busy ? t('common.loading') : t('claim.submitClaim')}
      </button>
      <p className="text-xs text-gray-500">{t('claim.reviewNote', { phone: listing.phone || '-' })}</p>
    </form>
  );
}
