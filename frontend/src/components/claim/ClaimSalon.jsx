// /claim/:salonId - claim an existing directory listing.
import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import Layout from '../common/Layout';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { salonService } from '../../services/salonService';
import { claimService } from '../../services/claimService';
import { isMissingEndpoint, latestClaimFor } from '../../utils/claims';
import { apiError } from '../../utils/apiError';
import { ErrorState, Spinner } from '../admin/adminUi';
import ClaimStatusCard from './ClaimStatusCard';
import WhatsAppClaim from './WhatsAppClaim';

const EMPTY = { contactName: '', contactPhone: '', position: 'Owner', commercialRegistration: '', note: '' };

const Field = ({ id, label, hint, children }) => (
  <div>
    <label htmlFor={id} className="block text-sm font-medium mb-1">{label}</label>
    {children}
    {hint && <p className="mt-1 text-xs text-gray-500">{hint}</p>}
  </div>
);

const Notice = ({ children }) => <div className="card text-center space-y-4 py-8">{children}</div>;

export default function ClaimSalon() {
  const { salonId } = useParams();
  const { pathname } = useLocation();
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const [salon, setSalon] = useState(null);
  const [claim, setClaim] = useState(null);
  const [state, setState] = useState('loading'); // loading | ready | unavailable | notFound | error
  const [retrying, setRetrying] = useState(false);
  const [form, setForm] = useState({ ...EMPTY, contactName: user?.fullName || '' });
  const [saving, setSaving] = useState(false);
  const [problem, setProblem] = useState('');

  const load = useCallback(async () => {
    setState('loading');
    try {
      setSalon(await salonService.getPublicSalonById(salonId));
    } catch (error) {
      setState([400, 404].includes(error.response?.status) ? 'notFound' : 'error');
      return;
    }
    try {
      // Also asked when signed out: 401 proves the endpoint exists, a bare 404 that it does not.
      setClaim(latestClaimFor(await claimService.getMine(), salonId));
      setState('ready');
    } catch (error) {
      if (isMissingEndpoint(error)) setState('unavailable');
      else setState(error.response?.status === 401 ? 'ready' : 'error');
    }
  }, [salonId]);

  useEffect(() => { load(); }, [load, user?.userId]);

  const change = (e) => setForm({ ...form, [e.target.name]: e.target.value });

  const submit = async (e) => {
    e.preventDefault();
    setSaving(true);
    setProblem('');
    try {
      const created = await claimService.create({ publicSalonId: salonId, ...form });
      toast.success(t('claim.submitted'));
      // Show only what the server returned; if it returned nothing, ask it again.
      if (created?.id) setClaim(created);
      else await load();
      setRetrying(false);
    } catch (error) {
      setProblem(apiError(t, error));
      if (['CLAIM_EXISTS', 'SALON_ALREADY_CLAIMED'].includes(error.response?.data?.code)) await load();
    } finally {
      setSaving(false);
    }
  };

  const name = (i18n.language?.startsWith('ar') && salon?.nameAr) || salon?.name || '';
  const from = { from: pathname };

  const body = () => {
    if (state === 'loading') return <Spinner />;
    if (state === 'error') return <div className="card"><ErrorState onRetry={load} /></div>;
    if (state === 'notFound') {
      return (
        <Notice>
          <p>{t('salon.notFound')}</p>
          <Link to="/salons" className="btn-primary inline-block">{t('salon.browseSalons')}</Link>
        </Notice>
      );
    }
    if (state === 'unavailable') return <WhatsAppClaim />;
    if (claim && !retrying) return <ClaimStatusCard claim={claim} heading={name} onRetry={() => setRetrying(true)} />;
    if (salon?.isClaimed) return <Notice><p>{t('errors.SALON_ALREADY_CLAIMED')}</p></Notice>;
    if (!user) {
      return (
        <Notice>
          <p className="text-gray-700">{t('claim.needAccount')}</p>
          <div className="flex flex-wrap justify-center gap-3">
            <Link to="/register" state={from} className="btn-primary">{t('claim.createAccount')}</Link>
            <Link to="/login" state={from} className="btn-outline">{t('claim.signIn')}</Link>
          </div>
        </Notice>
      );
    }
    if (user.role !== ROLES.CUSTOMER) {
      return <Notice><p>{t(user.role === ROLES.SALON ? 'errors.SALON_EXISTS' : 'claim.adminAccount')}</p></Notice>;
    }
    return (
      <form onSubmit={submit} className="card space-y-4">
        {user.isEmailVerified === false && <p className="rounded bg-yellow-50 p-3 text-sm text-yellow-800">{t('claim.verifyFirst')}</p>}
        <Field id="claim-contactName" label={t('claim.ownerName')}>
          <input id="claim-contactName" name="contactName" required minLength={2} maxLength={100} autoComplete="name" className="input-field" value={form.contactName} onChange={change} />
        </Field>
        <Field id="claim-contactPhone" label={t('claim.phone')} hint={t('claim.phoneHint')}>
          <input id="claim-contactPhone" name="contactPhone" type="tel" dir="ltr" required minLength={6} maxLength={20} autoComplete="tel" className="input-field" value={form.contactPhone} onChange={change} />
        </Field>
        <Field id="claim-position" label={t('claim.position')}>
          <select id="claim-position" name="position" className="input-field" value={form.position} onChange={change}>
            <option value="Owner">{t('claim.positionOwner')}</option>
            <option value="Manager">{t('claim.positionManager')}</option>
          </select>
        </Field>
        <Field id="claim-cr" label={t('claim.cr')} hint={t('claim.crHint')}>
          <input id="claim-cr" name="commercialRegistration" maxLength={30} className="input-field" value={form.commercialRegistration} onChange={change} />
        </Field>
        <Field id="claim-note" label={t('claim.note')}>
          <textarea id="claim-note" name="note" rows={3} maxLength={500} className="input-field" value={form.note} onChange={change} />
        </Field>
        {problem && <p role="alert" className="text-red-600">{problem}</p>}
        <button type="submit" className="btn-primary w-full disabled:opacity-50" disabled={saving}>
          {saving ? t('common.loading') : t('claim.submitClaim')}
        </button>
        <p className="text-xs text-gray-500">{t('claim.reviewNote')}</p>
      </form>
    );
  };

  return (
    <Layout>
      <div className="max-w-xl mx-auto">
        <h1 className="text-3xl text-primary mb-1">{t('claim.title')}</h1>
        {name && <p className="text-lg mb-6">{name}{salon?.address ? ` · ${salon.address}` : ''}</p>}
        {body()}
      </div>
    </Layout>
  );
}