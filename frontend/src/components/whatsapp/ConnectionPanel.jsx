import React, { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { whatsappService } from '../../services/whatsappService';
import { Field } from '../salon/ownerUi';
import { loadFacebookSdk, runSignup } from './signup';

const errorText = (e) => e.response?.data?.message || e.message;

export default function ConnectionPanel({ data, reload }) {
  const { t } = useTranslation();
  const [sdk, setSdk] = useState(null);
  const [pin, setPin] = useState('');
  const [busy, setBusy] = useState(false);
  const c = data.connection;
  const { appId, graphVersion, configId, state } = data.signup || {};

  // Load ahead of the click: FB.login must run inside the click itself or the popup is blocked.
  useEffect(() => {
    if (appId) loadFacebookSdk({ appId, graphVersion }).then((FB) => setSdk(() => FB)).catch(() => {});
  }, [appId, graphVersion]);

  const connect = async () => {
    setBusy(true);
    try {
      const result = await runSignup(sdk, configId);
      await whatsappService.connect({ ...result, state, pin: pin || null });
      setPin('');
    } catch (e) {
      toast.error(e.message === 'cancelled' || e.message === 'incomplete' ? t('whatsapp.cancelled') : errorText(e));
    } finally {
      await reload();
      setBusy(false);
    }
  };

  const disconnect = async () => {
    if (!window.confirm(t('whatsapp.confirmDisconnect'))) return;
    setBusy(true);
    try { await whatsappService.disconnect(); } catch (e) { toast.error(errorText(e)); }
    await reload();
    setBusy(false);
  };

  return (
    <section className="card max-w-2xl space-y-4">
      <p className={`font-semibold ${c?.connected ? 'text-primary' : 'text-gray-600'}`}>
        {t(c?.connected ? 'whatsapp.connected' : 'whatsapp.notConnected')}
      </p>
      {c?.needsReconnect && <p role="alert" className="text-red-600">{t('whatsapp.needsReconnect')}</p>}
      {data.retentionDays && <p className="text-sm text-gray-500">{t('whatsapp.retention')} {data.retentionDays}</p>}
      {c?.connected && (
        <dl className="grid grid-cols-[auto,1fr] gap-x-6 gap-y-1">
          <dt className="text-gray-500">{t('whatsapp.number')}</dt><dd dir="ltr" className="rtl:text-right">{c.displayPhoneNumber || '—'}</dd>
          <dt className="text-gray-500">{t('whatsapp.business')}</dt><dd>{c.verifiedName || '—'}</dd>
        </dl>
      )}
      {!data.metaConfigured && <p className="text-amber-700">{t('whatsapp.notSetUp')}</p>}
      {data.metaConfigured && (
        <Field label={t('whatsapp.pin')} htmlFor="wa-pin">
          <input id="wa-pin" dir="ltr" inputMode="numeric" maxLength={6} value={pin} onChange={(e) => setPin(e.target.value.replace(/\D/g, ''))}
            className="border rounded-lg px-3 py-2 w-40" />
        </Field>
      )}
      <div className="flex flex-wrap gap-3">
        <button type="button" onClick={connect} disabled={!sdk || busy}
          className="bg-primary text-white rounded-lg px-4 py-2 disabled:opacity-50">
          {t(c?.connected ? 'whatsapp.reconnect' : 'whatsapp.connect')}
        </button>
        {c?.connected && (
          <button type="button" onClick={disconnect} disabled={busy} className="text-red-600 px-4 py-2">{t('whatsapp.disconnect')}</button>
        )}
      </div>
    </section>
  );
}
