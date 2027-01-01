// Verify, then approve or reject. The server enforces the order; the buttons mirror it.
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { claimService } from '../../services/claimService';
import { apiError } from '../../utils/apiError';

const METHODS = ['BusinessPhoneCall', 'Documents', 'InPerson'];

export default function ClaimDecision({ claim, attempts, onChanged }) {
  const { t } = useTranslation();
  // A listing without a published number cannot be verified by phone.
  const methods = claim.listingPhone ? METHODS : METHODS.filter((m) => m !== 'BusinessPhoneCall');
  const [method, setMethod] = useState(methods[0]);
  const [code, setCode] = useState('');
  const [note, setNote] = useState('');
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const lock = useRef(false); // blocks a second click before React re-renders
  const verified = claim.verificationStatus === 'Verified';
  const byPhone = method === 'BusinessPhoneCall';

  const run = async (action, success) => {
    if (lock.current) return;
    lock.current = true;
    setBusy(true);
    try {
      await action();
      toast.success(t(success));
    } catch (error) {
      toast.error(apiError(t, error));
    } finally {
      await onChanged();
      lock.current = false;
      setBusy(false);
    }
  };

  const verify = (e) => {
    e.preventDefault();
    run(() => claimService.verify(claim.id, byPhone ? { method, code: code.trim() } : { method, note: note.trim() }), 'adminClaims.verifiedDone');
  };
  const approve = () => {
    if (!window.confirm(t('adminClaims.confirmApprove', { salon: claim.listingName, name: claim.claimantName }))) return;
    run(() => claimService.approve(claim.id), 'adminClaims.approved');
  };
  const reject = () => run(() => claimService.reject(claim.id, reason.trim()), 'adminClaims.rejected');

  return (
    <div className="card space-y-6">
      <section aria-labelledby="step-verify">
        <h2 id="step-verify" className="font-semibold mb-2">{t('adminClaims.stepVerify')}</h2>
        {verified ? (
          <p className="rounded bg-green-50 p-3 text-green-800">
            {t('adminClaims.isVerified', { method: t(`adminClaims.method.${claim.verificationMethod}`) })}
          </p>
        ) : (
          <form onSubmit={verify} className="space-y-3">
            <label className="block text-sm font-medium" htmlFor="v-method">{t('adminClaims.methodLabel')}</label>
            <select id="v-method" className="input-field" value={method} onChange={(e) => setMethod(e.target.value)}>
              {methods.map((m) => <option key={m} value={m}>{t(`adminClaims.method.${m}`)}</option>)}
            </select>
            {byPhone ? (
              <>
                <p className="text-sm text-gray-600">
                  {t('adminClaims.verifyHint')} <a dir="ltr" className="text-primary underline" href={`tel:${claim.listingPhone}`}>{claim.listingPhone || '-'}</a>
                </p>
                <label className="block text-sm font-medium" htmlFor="v-code">{t('adminClaims.code')}</label>
                <input id="v-code" dir="ltr" inputMode="numeric" autoComplete="off" required pattern="[0-9]{6}" maxLength={6} className="input-field" value={code} onChange={(e) => setCode(e.target.value)} />
                {attempts > 0 && <p className="text-sm text-yellow-800">{t('adminClaims.attempts', { n: attempts })}</p>}
              </>
            ) : (
              <>
                <label className="block text-sm font-medium" htmlFor="v-note">{t('adminClaims.checkNote')}</label>
                <textarea id="v-note" rows={2} required maxLength={1000} className="input-field" value={note} onChange={(e) => setNote(e.target.value)} />
              </>
            )}
            <button type="submit" className="btn-primary w-full disabled:opacity-50" disabled={busy}>{t('adminClaims.verify')}</button>
          </form>
        )}
      </section>

      <section className="border-t pt-4 space-y-3" aria-labelledby="step-decide">
        <h2 id="step-decide" className="font-semibold">{t('adminClaims.stepDecide')}</h2>
        <button type="button" className="btn-primary w-full disabled:opacity-50" disabled={busy || !verified} onClick={approve}>{t('admin.approve')}</button>
        {!verified && <p className="text-sm text-gray-500">{t('errors.CLAIM_NOT_VERIFIED')}</p>}
        <label htmlFor="reject-reason" className="block text-sm font-medium">{t('adminClaims.rejectReason')}</label>
        <textarea id="reject-reason" rows={2} maxLength={500} className="input-field" value={reason} onChange={(e) => setReason(e.target.value)} />
        <button type="button" className="w-full border border-red-600 text-red-600 rounded-lg py-2 disabled:opacity-50" disabled={busy || !reason.trim()} onClick={reject}>{t('adminClaims.reject')}</button>
      </section>
    </div>
  );
}
