import { useCallback, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { claimService } from '../../services/claimService';
import { claimStatus } from '../../utils/claims';
import { CLAIM_BADGE } from '../claim/claimBadge';
import ClaimDecision from './ClaimDecision';
import { ErrorState, Spinner, formatDate } from './adminUi';

const Row = ({ label, children }) => (children ? (
  <div>
    <dt className="text-xs text-gray-500">{label}</dt>
    <dd className="break-words">{children}</dd>
  </div>
) : null);

const phone = (value) => value && <a className="text-primary underline" dir="ltr" href={`tel:${value}`}>{value}</a>;

export default function ClaimDetail() {
  const { claimId } = useParams();
  const { t } = useTranslation();
  const [data, setData] = useState(null);
  const [state, setState] = useState('loading');

  const load = useCallback(async () => {
    try {
      setData(await claimService.adminGet(claimId));
      setState('ready');
    } catch (error) {
      setState(error.response?.status === 404 ? 'notFound' : 'error');
    }
  }, [claimId]);

  useEffect(() => { load(); }, [load]);

  const claim = data?.claim;
  const status = claimStatus(claim?.status);

  return (
    <Layout>
      <div className="max-w-2xl mx-auto space-y-4">
        <Link to="/admin/claims" className="text-primary underline">{t('adminClaims.back')}</Link>
        {state === 'loading' && <Spinner />}
        {state === 'error' && <div className="card"><ErrorState onRetry={() => { setState('loading'); load(); }} /></div>}
        {state === 'notFound' && <p className="card">{t('errors.CLAIM_NOT_FOUND')}</p>}
        {state === 'ready' && claim && (
          <>
            <div className="card">
              <div className="flex flex-wrap items-center justify-between gap-2 mb-4">
                <h1 className="text-2xl font-semibold break-words">{claim.listingName}</h1>
                <span className={`badge ${CLAIM_BADGE[status]}`} data-testid="claim-status">{t(`claim.status.${status}`)}</span>
              </div>
              <dl className="grid gap-3 sm:grid-cols-2">
                <Row label={t('adminClaims.listedPhone')}>{phone(claim.listingPhone)}</Row>
                <Row label={t('adminClaims.listedAddress')}>{claim.listingAddress}</Row>
                <Row label={t('claim.ownerName')}>{claim.claimantName}</Row>
                <Row label={t('claim.phone')}>{phone(claim.claimantPhone)}</Row>
                <Row label={t('claim.business')}>{claim.businessName}</Row>
                <Row label={t('claim.city')}>{claim.city}</Row>
                <Row label={t('claim.note')}>{claim.note}</Row>
                <Row label={t('claim.reason')}>{claim.decisionReason}</Row>
                <Row label={t('adminClaims.submitted')}>{formatDate(claim.createdAt)}</Row>
                <Row label={t('adminClaims.expires')}>{status === 'pending' && claim.expiresAt && formatDate(claim.expiresAt)}</Row>
              </dl>
            </div>
            {status === 'pending' && <ClaimDecision claim={claim} attempts={data.verificationAttempts} onChanged={load} />}
            {data.history?.length > 0 && (
              <div className="card">
                <h2 className="font-semibold mb-2">{t('adminClaims.history')}</h2>
                <ul className="divide-y text-sm">
                  {data.history.map((h, i) => (
                    <li key={i} className="py-2">
                      <span dir="auto">{t(`adminClaims.action.${h.action}`, String(h.action))}</span> · {formatDate(h.createdAt)}
                      {h.details && <p className="text-gray-500 break-words" dir="auto">{h.details}</p>}
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </>
        )}
      </div>
    </Layout>
  );
}
