import React, { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { ErrorState, Spinner } from '../admin/adminUi';
import { PageHeader } from '../salon/ownerUi';
import { whatsappService } from '../../services/whatsappService';
import ConnectionPanel from './ConnectionPanel';
import SettingsPanel from './SettingsPanel';
import Inbox from './Inbox';

const TABS = ['Inbox', 'Connection', 'Assistant', 'Stats'];
const STATS = ['activeConversations', 'waitingForStaff', 'received', 'sentByAssistant', 'sentByStaff', 'bookingsCreated'];

function Stats() {
  const { t } = useTranslation();
  const [stats, setStats] = useState(null);
  const [error, setError] = useState(false);
  const load = useCallback(() => {
    setError(false);
    whatsappService.stats().then(setStats).catch(() => setError(true));
  }, []);
  useEffect(load, [load]);
  if (error) return <ErrorState onRetry={load} />;
  if (!stats) return <Spinner />;
  return (
    <section className="card max-w-xl">
      <p className="text-gray-600 mb-3">{t('whatsapp.days')}</p>
      <dl className="divide-y">
        {STATS.map((key) => (
          <div key={key} className="flex justify-between py-2"><dt>{t(`whatsapp.${key}`)}</dt><dd className="font-semibold">{stats[key]}</dd></div>
        ))}
      </dl>
    </section>
  );
}

export default function WhatsAppAssistant() {
  const { t } = useTranslation();
  const [data, setData] = useState(null);
  const [error, setError] = useState(false);
  const [tab, setTab] = useState(null);

  const reload = useCallback(async () => {
    try {
      const next = await whatsappService.get();
      setData(next);
      setError(false);
      setTab((current) => current || (next.connection?.connected ? 'Inbox' : 'Connection'));
    } catch { setError(true); }
  }, []);
  useEffect(() => { reload(); }, [reload]);

  return (
    <Layout>
      <div className="max-w-7xl mx-auto">
        <PageHeader title={t('whatsapp.menu')} subtitle={t('whatsapp.subtitle')} />
        {error && <ErrorState onRetry={reload} />}
        {!error && !data && <Spinner />}
        {data && (
          <>
            {data.salonVerified === false && <p role="alert" className="text-amber-700 mb-3">{t('whatsapp.notVerified')}</p>}
            <nav className="flex gap-4 border-b mb-4 overflow-x-auto">
              {TABS.map((name) => (
                <button key={name} type="button" onClick={() => setTab(name)} aria-current={tab === name ? 'page' : undefined}
                  className={`pb-2 whitespace-nowrap border-b-2 ${tab === name ? 'border-primary text-primary font-semibold' : 'border-transparent text-gray-600'}`}>
                  {t(`whatsapp.tab${name}`)}
                </button>
              ))}
            </nav>
            {tab === 'Inbox' && <Inbox />}
            {tab === 'Connection' && <ConnectionPanel data={data} reload={reload} />}
            {tab === 'Assistant' && <SettingsPanel data={data} reload={reload} />}
            {tab === 'Stats' && <Stats />}
          </>
        )}
      </div>
    </Layout>
  );
}
