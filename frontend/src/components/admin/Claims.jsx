// Admin: salon claims by status. Decisions are made on the detail page.
import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { claimService } from '../../services/claimService';
import { CLAIM_STATUSES, claimStatus, isMissingEndpoint } from '../../utils/claims';
import { PageHeader } from '../salon/ownerUi';
import { CLAIM_BADGE } from '../claim/claimBadge';
import { ErrorState, PaginationBar, Spinner, formatDate } from './adminUi';

const PAGE_SIZE = 20;
const apiStatus = (s) => s.charAt(0).toUpperCase() + s.slice(1);

export default function Claims() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const status = CLAIM_STATUSES.includes(params.get('status')) ? params.get('status') : 'pending';
  const page = Math.max(1, Number(params.get('page')) || 1);
  const [data, setData] = useState({ claims: [], total: 0 });
  const [state, setState] = useState('loading');
  const requestId = useRef(0);

  const load = useCallback(async () => {
    const id = ++requestId.current;
    setState('loading');
    try {
      const result = await claimService.adminList({ status: apiStatus(status), page, pageSize: PAGE_SIZE });
      if (id !== requestId.current) return;
      setData({ claims: result.claims || [], total: result.total || 0 });
      setState('ready');
    } catch (error) {
      if (id === requestId.current) setState(isMissingEndpoint(error) ? 'unavailable' : 'error');
    }
  }, [status, page]);

  useEffect(() => { load(); }, [load]);

  return (
    <Layout>
      <div className="max-w-5xl mx-auto">
        <PageHeader title={t('adminClaims.title')} subtitle={t('adminClaims.subtitle')} />
        <div className="flex flex-wrap gap-2 mb-4" role="group" aria-label={t('admin.status')}>
          {CLAIM_STATUSES.map((tab) => (
            <button type="button" key={tab} aria-pressed={status === tab} onClick={() => setParams({ status: tab })}
              className={status === tab ? 'px-4 py-2 bg-primary text-white rounded-lg' : 'px-4 py-2 border rounded-lg bg-white'}>
              {t(`claim.status.${tab}`)}
            </button>
          ))}
        </div>

        {state === 'loading' && <Spinner />}
        {state === 'error' && <div className="card"><ErrorState onRetry={load} /></div>}
        {state === 'unavailable' && <p className="card">{t('claim.unavailable')}</p>}
        {state === 'ready' && data.claims.length === 0 && <p className="card text-center text-gray-500">{t('adminClaims.empty')}</p>}
        {state === 'ready' && data.claims.length > 0 && (
          <ul className="space-y-3">
            {data.claims.map((c) => (
              <li key={c.id} className="card flex flex-wrap items-center justify-between gap-3">
                <div className="min-w-0">
                  <p className="font-semibold break-words">{c.listingName}</p>
                  <p className="text-sm text-gray-600 break-words">{c.claimantName} · {formatDate(c.createdAt)}</p>
                </div>
                <div className="flex items-center gap-3">
                  <span className={`badge ${CLAIM_BADGE[claimStatus(c.status)]}`}>{t(`claim.status.${claimStatus(c.status)}`)}</span>
                  <Link to={`/admin/claims/${c.id}`} className="btn-outline py-1 px-3 text-sm">{t('adminClaims.details')}</Link>
                </div>
              </li>
            ))}
          </ul>
        )}
        {state === 'ready' && (
          <PaginationBar page={page} pageSize={PAGE_SIZE} total={data.total} onChange={(p) => setParams({ status, page: String(p) })} />
        )}
      </div>
    </Layout>
  );
}
