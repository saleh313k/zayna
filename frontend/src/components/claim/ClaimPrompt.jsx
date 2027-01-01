// "Are you the owner?" on a public profile. Nothing is shown while the answer is unknown.
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../contexts/AuthContext';

export default function ClaimPrompt({ salonId, state }) {
  const { t } = useTranslation();
  const { user } = useAuth();

  if (state === 'pending') {
    return (
      <p className="mb-6 rounded-xl border border-yellow-300 bg-yellow-50 px-4 py-3 text-sm text-yellow-900">
        {t('claim.underReview')}{' '}
        {user && <Link to={`/claim/${salonId}`} className="underline font-medium">{t('claim.viewMine')}</Link>}
      </p>
    );
  }
  if (state !== 'claimable' && state !== 'noApi') return null;
  return (
    <div className="mb-6 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-primary/30 bg-primary/5 px-4 py-3">
      <p className="font-medium text-primary">{t('salon.areYouTheOwner')}</p>
      <Link to={`/claim/${salonId}`} className="btn-primary text-sm">{t('salon.claim')}</Link>
    </div>
  );
}
