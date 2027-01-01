// Shows exactly what the server reports for one claim.
import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { claimService } from '../../services/claimService';
import { apiError } from '../../utils/apiError';
import { claimStatus } from '../../utils/claims';
import { formatDate } from '../admin/adminUi';
import { CLAIM_BADGE } from './claimBadge';

const CAN_RETRY = ['rejected', 'cancelled', 'expired'];

export default function ClaimStatusCard({ claim, heading, onRetry, onChanged }) {
  const { t } = useTranslation();
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const status = claimStatus(claim.status);

  const cancel = async () => {
    if (!window.confirm(t('claim.confirmCancel'))) return;
    setBusy(true);
    try {
      await claimService.cancel(claim.id);
      toast.success(t('claim.cancelled'));
    } catch (error) {
      toast.error(apiError(t, error));
    } finally {
      await onChanged();
      setBusy(false);
    }
  };

  // Approval changes the account's role on the server, so a new sign-in is needed.
  const signInAgain = () => {
    navigate('/login?redirect=/salon/dashboard');
    logout();
  };

  return (
    <article className="card space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-xl font-semibold break-words">{heading || claim.businessName || claim.listingName}</h2>
        <span className={`badge ${CLAIM_BADGE[status]}`} data-testid="claim-status">{t(`claim.status.${status}`)}</span>
      </div>
      <p className="text-sm text-gray-500">{t('claim.submittedOn', { date: formatDate(claim.createdAt) })}</p>
      <p className="text-gray-700">{t(`claim.explain.${status}`)}</p>

      {status === 'pending' && (
        <>
          <p className="text-sm text-gray-600">
            {t(claim.verificationStatus === 'Verified' ? 'claim.verified' : 'claim.awaitingCall', { phone: claim.listingPhone || '-' })}
          </p>
          {claim.expiresAt && <p className="text-sm text-gray-500">{t('claim.expiresOn', { date: formatDate(claim.expiresAt) })}</p>}
          <button type="button" className="text-red-600 underline disabled:opacity-50" disabled={busy} onClick={cancel}>
            {t('claim.cancel')}
          </button>
        </>
      )}
      {status === 'rejected' && (
        <>
          {claim.decisionReason && (
            <p className="rounded bg-red-50 p-3 text-sm text-red-800">{t('claim.reason')}: <span dir="auto">{claim.decisionReason}</span></p>
          )}
          <p className="text-sm text-gray-500">{t('claim.cooldown')}</p>
        </>
      )}
      {CAN_RETRY.includes(status) && onRetry && (
        <button type="button" className="btn-outline" onClick={onRetry}>{t('claim.again')}</button>
      )}
      {status === 'approved' && (user?.role === ROLES.SALON ? (
        <Link to="/salon/dashboard" className="btn-primary inline-block">{t('claim.openDashboard')}</Link>
      ) : (
        <button type="button" className="btn-primary" onClick={signInAgain}>{t('claim.signInAgain')}</button>
      ))}
    </article>
  );
}
