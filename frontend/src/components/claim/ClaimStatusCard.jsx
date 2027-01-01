// Shows exactly what the server reports for one claim.
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { claimStatus } from '../../utils/claims';
import { formatDate } from '../admin/adminUi';

export const CLAIM_BADGE = {
  pending: 'bg-yellow-100 text-yellow-800',
  approved: 'bg-green-100 text-green-800',
  rejected: 'bg-red-100 text-red-800',
  unknown: 'bg-gray-100 text-gray-700',
};

export default function ClaimStatusCard({ claim, onRetry, heading }) {
  const { t } = useTranslation();
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const status = claimStatus(claim.status);

  // Approval changes the account's role on the server, so a new sign-in is needed.
  const signInAgain = () => {
    navigate('/login?redirect=/salon/dashboard');
    logout();
  };

  return (
    <article className="card space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-xl font-semibold">{heading || claim.salonName}</h2>
        <span className={`badge ${CLAIM_BADGE[status]}`} data-testid="claim-status">{t(`claim.status.${status}`)}</span>
      </div>
      <p className="text-sm text-gray-500">{t('claim.submittedOn', { date: formatDate(claim.createdAt) })}</p>
      <p className="text-gray-700">{t(`claim.explain.${status}`)}</p>

      {status === 'rejected' && claim.rejectionReason && (
        <p className="rounded bg-red-50 p-3 text-sm text-red-800">{t('claim.reason')}: {claim.rejectionReason}</p>
      )}
      {status === 'rejected' && onRetry && (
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
