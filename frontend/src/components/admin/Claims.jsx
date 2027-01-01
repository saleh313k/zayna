// Admin review of salon claims. Every decision is made by the server.
import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import Layout from '../common/Layout';
import { claimService } from '../../services/claimService';
import { claimStatus, isMissingEndpoint } from '../../utils/claims';
import { apiError } from '../../utils/apiError';
import { Modal, PageHeader } from '../salon/ownerUi';
import { CLAIM_BADGE } from '../claim/ClaimStatusCard';
import { ErrorState, PaginationBar, Spinner, formatDate } from './adminUi';

const PAGE_SIZE = 20;
const TABS = ['pending', 'approved', 'rejected'];

const Detail = ({ label, value }) => (value ? (
  <div>
    <dt className="text-xs text-gray-500">{label}</dt>
    <dd className="break-words">{value}</dd>
  </div>
) : null);

export default function Claims() {
  const { t } = useTranslation();
  const [status, setStatus] = useState('pending');
  const [page, setPage] = useState(1);
  const [data, setData] = useState({ claims: [], total: 0 });
  const [state, setState] = useState('loading');
  const [selected, setSelected] = useState(null);
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const requestId = useRef(0);

  const load = useCallback(async () => {
    const id = ++requestId.current;
    setState('loading');
    try {
      const result = await claimService.adminList({ status, page, pageSize: PAGE_SIZE });
      if (id !== requestId.current) return;
      setData({ claims: result.claims || [], total: result.total || 0 });
      setState('ready');
    } catch (error) {
      if (id === requestId.current) setState(isMissingEndpoint(error) ? 'unavailable' : 'error');
    }
  }, [status, page]);

  useEffect(() => { load(); }, [load]);

  const open = (claim) => { setSelected(claim); setReason(''); };

  const decide = async (approve) => {
    if (approve && !window.confirm(t('adminClaims.confirmApprove', { salon: selected.salonName, name: selected.contactName }))) return;
    setBusy(true);
    try {
      if (approve) await claimService.approve(selected.id);
      else await claimService.reject(selected.id, reason.trim());
      toast.success(t(approve ? 'adminClaims.approved' : 'adminClaims.rejected'));
      setSelected(null);
    } catch (error) {
      toast.error(apiError(t, error));
      if (error.response?.data?.code === 'CLAIM_NOT_PENDING') setSelected(null);
    } finally {
      await load();
      setBusy(false);
    }
  };

  return (
    <Layout>
      <div className="max-w-5xl mx-auto">
        <PageHeader title={t('adminClaims.title')} subtitle={t('adminClaims.subtitle')} />
        <div className="flex flex-wrap gap-2 mb-4" role="group" aria-label={t('admin.status')}>
          {TABS.map((tab) => (
            <button type="button" key={tab} aria-pressed={status === tab} onClick={() => { setStatus(tab); setPage(1); }}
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
                  <p className="font-semibold break-words">{c.salonName}</p>
                  <p className="text-sm text-gray-600 break-words">{c.contactName} · {formatDate(c.createdAt)}</p>
                </div>
                <div className="flex items-center gap-3">
                  <span className={`badge ${CLAIM_BADGE[claimStatus(c.status)]}`}>{t(`claim.status.${claimStatus(c.status)}`)}</span>
                  <button type="button" className="btn-outline py-1 px-3 text-sm" onClick={() => open(c)}>{t('adminClaims.details')}</button>
                </div>
              </li>
            ))}
          </ul>
        )}
        {state === 'ready' && <PaginationBar page={page} pageSize={PAGE_SIZE} total={data.total} onChange={setPage} />}

        {selected && (
          <Modal title={selected.salonName} onClose={() => setSelected(null)}>
            <dl className="space-y-3">
              <Detail label={t('admin.status')} value={t(`claim.status.${claimStatus(selected.status)}`)} />
              <Detail label={t('claim.ownerName')} value={selected.contactName} />
              <Detail label={t('adminClaims.account')} value={selected.claimantEmail} />
              <Detail label={t('claim.phone')} value={selected.contactPhone && <a className="text-primary underline" dir="ltr" href={`tel:${selected.contactPhone}`}>{selected.contactPhone}</a>} />
              <Detail label={t('adminClaims.listedPhone')} value={selected.listedPhone && <span dir="ltr">{selected.listedPhone}</span>} />
              <Detail label={t('claim.position')} value={selected.position && t(`claim.position${selected.position}`, selected.position)} />
              <Detail label={t('claim.cr')} value={selected.commercialRegistration} />
              <Detail label={t('claim.note')} value={selected.note} />
              <Detail label={t('claim.reason')} value={selected.rejectionReason} />
            </dl>
            {claimStatus(selected.status) === 'pending' && (
              <div className="mt-5 border-t pt-4 space-y-3">
                <p className="text-sm text-gray-600">{t('adminClaims.verifyHint')}</p>
                <button type="button" className="btn-primary w-full disabled:opacity-50" disabled={busy} onClick={() => decide(true)}>{t('admin.approve')}</button>
                <label htmlFor="reject-reason" className="block text-sm font-medium">{t('adminClaims.rejectReason')}</label>
                <textarea id="reject-reason" rows={2} maxLength={500} className="input-field" value={reason} onChange={(e) => setReason(e.target.value)} />
                <button type="button" className="w-full border border-red-600 text-red-600 rounded-lg py-2 disabled:opacity-50" disabled={busy || !reason.trim()} onClick={() => decide(false)}>{t('adminClaims.reject')}</button>
              </div>
            )}
          </Modal>
        )}
      </div>
    </Layout>
  );
}
