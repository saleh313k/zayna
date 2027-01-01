// /claims - the status of every claim this account made.
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { claimService } from '../../services/claimService';
import { isMissingEndpoint } from '../../utils/claims';
import { ErrorState, Spinner } from '../admin/adminUi';
import ClaimStatusCard from './ClaimStatusCard';

export default function MyClaims() {
  const { t } = useTranslation();
  const [claims, setClaims] = useState([]);
  const [state, setState] = useState('loading');

  const load = useCallback(async () => {
    try {
      setClaims(await claimService.getMine());
      setState('ready');
    } catch (error) {
      setState(isMissingEndpoint(error) ? 'unavailable' : 'error');
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  return (
    <Layout>
      <div className="max-w-2xl mx-auto space-y-4">
        <h1 className="text-3xl text-primary">{t('claim.mine')}</h1>
        {state === 'loading' && <Spinner />}
        {state === 'error' && <div className="card"><ErrorState onRetry={() => { setState('loading'); load(); }} /></div>}
        {state === 'unavailable' && <p className="card">{t('claim.unavailable')}</p>}
        {state === 'ready' && claims.length === 0 && (
          <div className="card text-center space-y-4 py-8">
            <p>{t('claim.none')}</p>
            <Link to="/salons" className="btn-primary inline-block">{t('salon.browseSalons')}</Link>
          </div>
        )}
        {state === 'ready' && claims.map((c) => <ClaimStatusCard key={c.id} claim={c} onChanged={load} />)}
      </div>
    </Layout>
  );
}
