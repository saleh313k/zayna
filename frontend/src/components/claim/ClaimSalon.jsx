// /claim/:salonId - claim an existing directory listing. Contract: backend/SALON_CLAIMS_API.md
import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { salonService } from '../../services/salonService';
import { claimService } from '../../services/claimService';
import { isMissingEndpoint, latestClaimFor } from '../../utils/claims';
import { listingName } from '../../utils/directory';
import { ErrorState, Spinner } from '../admin/adminUi';
import ClaimForm from './ClaimForm';
import ClaimStatusCard from './ClaimStatusCard';
import VerificationCode from './VerificationCode';
import WhatsAppClaim from './WhatsAppClaim';

const Notice = ({ children }) => <div className="card text-center space-y-4 py-8">{children}</div>;

export default function ClaimSalon() {
  const { salonId } = useParams();
  const { pathname } = useLocation();
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const [data, setData] = useState({ listing: null, claim: null, claimed: false, pending: false });
  const [state, setState] = useState('loading'); // loading | ready | unavailable | notFound | error
  const [issued, setIssued] = useState(null);
  const [retrying, setRetrying] = useState(false);
  const signedInAs = user?.userId;

  // `quiet` refreshes keep the form (and its error message) on screen.
  const load = useCallback(async (quiet = false) => {
    if (!quiet) setState('loading');
    try {
      const listing = await salonService.getPublicSalonById(salonId);
      const status = await claimService.listingStatus(salonId);
      const claim = signedInAs ? latestClaimFor(await claimService.getMine(), salonId) : null;
      setData({ listing, claim, claimed: status.claimed, pending: status.pending });
      setState('ready');
    } catch (error) {
      if (isMissingEndpoint(error)) setState('unavailable');
      else setState([400, 404].includes(error.response?.status) ? 'notFound' : 'error');
    }
  }, [salonId, signedInAs]);

  useEffect(() => { load(); }, [load]);

  const { listing, claim, claimed, pending } = data;

  const body = () => {
    if (state === 'loading') return <Spinner />;
    if (state === 'error') return <div className="card"><ErrorState onRetry={() => load()} /></div>;
    if (state === 'notFound') {
      return (
        <Notice>
          <p>{t('salon.notFound')}</p>
          <Link to="/salons" className="btn-primary inline-block">{t('salon.browseSalons')}</Link>
        </Notice>
      );
    }
    if (state === 'unavailable') return <WhatsAppClaim />;
    if (issued) {
      return (
        <VerificationCode code={issued.verificationCode} expiresAt={issued.expiresAt} listingPhone={listing.phone}
          onDone={() => { setIssued(null); setRetrying(false); load(); }} />
      );
    }
    // A conflict on resubmission can change the claim, so the form is only kept while retrying an old one.
    if (claim && !(retrying && claim.status !== 'Pending')) {
      return (
        <ClaimStatusCard claim={claim} onChanged={() => load()}
          onRetry={claimed || pending ? undefined : () => setRetrying(true)} />
      );
    }
    if (claimed) return <Notice><p>{t('errors.LISTING_ALREADY_CLAIMED')}</p></Notice>;
    if (pending) return <Notice><p>{t('errors.CLAIM_ALREADY_ACTIVE')}</p></Notice>;
    if (!user) {
      return (
        <Notice>
          <p className="text-gray-700">{t('claim.needAccount')}</p>
          <div className="flex flex-wrap justify-center gap-3">
            <Link to={`/login?redirect=${pathname}`} className="btn-primary">{t('claim.signIn')}</Link>
            <Link to="/register" state={{ from: pathname }} className="btn-outline">{t('claim.createAccount')}</Link>
          </div>
        </Notice>
      );
    }
    if (user.role !== ROLES.CUSTOMER) {
      return <Notice><p>{t(user.role === ROLES.SALON ? 'errors.SALON_EXISTS' : 'claim.adminAccount')}</p></Notice>;
    }
    return <ClaimForm listing={listing} onSubmitted={setIssued} onConflict={() => load(true)} />;
  };

  return (
    <Layout>
      <div className="max-w-xl mx-auto">
        <h1 className="text-3xl text-primary mb-1">{t('claim.title')}</h1>
        {listing && <p className="text-lg mb-6">{listingName(listing, i18n.language)}{listing.address ? ` · ${listing.address}` : ''}</p>}
        {body()}
      </div>
    </Layout>
  );
}