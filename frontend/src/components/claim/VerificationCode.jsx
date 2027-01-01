// The server returns the code once. It is held in memory only and never written to browser storage.
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatDate } from '../admin/adminUi';

export default function VerificationCode({ code, expiresAt, listingPhone, onDone }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);

  // Warn before a reload or tab close throws the code away.
  useEffect(() => {
    const warn = (e) => { e.preventDefault(); e.returnValue = ''; };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, []);

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(code);
      setCopied(true);
    } catch {
      setCopied(false); // the code stays on screen to be written down
    }
  };

  return (
    <div className="card space-y-4 text-center" role="status">
      <h2 className="text-xl font-semibold">{t('claim.codeTitle')}</h2>
      <p dir="ltr" data-testid="verification-code" className="text-4xl font-bold tracking-[0.3em] text-primary select-all">{code}</p>
      <button type="button" className="btn-outline" onClick={copy}>{t(copied ? 'claim.copied' : 'claim.copy')}</button>
      <ol className="list-decimal ps-5 text-start space-y-1 text-gray-700">
        <li>{t('claim.step1')}</li>
        <li>{t('claim.step2', { phone: listingPhone || '-' })}</li>
        <li>{t('claim.step3')}</li>
      </ol>
      <p className="rounded bg-yellow-50 p-3 text-sm text-yellow-800">{t('claim.codeOnce')}</p>
      {expiresAt && <p className="text-sm text-gray-500">{t('claim.expiresOn', { date: formatDate(expiresAt) })}</p>}
      <button type="button" className="btn-primary w-full" onClick={onDone}>{t('claim.savedCode')}</button>
    </div>
  );
}
