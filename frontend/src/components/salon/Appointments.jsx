// ============================================
// src/components/salon/Appointments.jsx
// The salon's real bookings. Action buttons come from the server (allowedStatuses), so the screen can only
// offer changes the server will accept.
// ============================================
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { ownerService } from '../../services/ownerService';
import { ErrorState, PaginationBar, Spinner } from '../admin/adminUi';
import { BOOKING_STATUS, formatBookingDate, formatMoney } from '../../utils/bookingFormat';
import { PageHeader, localName } from './ownerUi';
import BookingActions from './BookingActions';
import AppointmentCalendar from './AppointmentCalendar';

const PAGE_SIZE = 20;
const Appointments = () => {
  const { t, i18n } = useTranslation();
  const lang = i18n.language;

  const [scope, setScope] = useState('today');
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [bookings, setBookings] = useState([]);
  const [counts, setCounts] = useState({ today: 0, upcoming: 0, past: 0 });
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const [view, setView] = useState('list');
  const requestId = useRef(0);

  const load = useCallback(async () => {
    const id = ++requestId.current;
    setLoading(true);
    setError(false);
    try {
      const data = await ownerService.getAppointments({ scope, status, page, pageSize: PAGE_SIZE });
      if (id !== requestId.current) return;
      setBookings(data.bookings || []);
      setTotal(data.total || 0);
      setCounts(data.counts || { today: 0, upcoming: 0, past: 0 });
    } catch {
      if (id === requestId.current) setError(true);
    } finally {
      if (id === requestId.current) setLoading(false);
    }
  }, [scope, status, page]);

  useEffect(() => { load(); }, [load]);

  const changeScope = (s) => { setScope(s); setPage(1); };

  const tabs = [
    { key: 'today', label: t('owner.tabToday', 'Today'), count: counts.today },
    { key: 'upcoming', label: t('owner.tabUpcoming', 'Upcoming'), count: counts.upcoming },
    { key: 'past', label: t('owner.tabPast', 'Past'), count: counts.past },
    { key: 'all', label: t('owner.tabAll') },
  ];

  return (
    <Layout>
      <div className="max-w-7xl mx-auto">
        <PageHeader title={t('salon.appointments', 'Appointments')} subtitle={t('owner.appointmentsSubtitle', 'Manage your bookings')} />

        <div className="flex gap-2 mb-4" role="group" aria-label={t('owner.view')}>
          {['list', 'calendar'].map((v) => (
            <button type="button" key={v} aria-pressed={view === v} onClick={() => { setView(v); if (v === 'list') load(); }} className={view === v ? 'px-4 py-2 bg-primary text-white rounded-lg' : 'px-4 py-2 border rounded-lg bg-white'}>
              {t(`owner.view_${v}`)}
            </button>
          ))}
        </div>

        {view === 'calendar' ? <AppointmentCalendar /> : (<>
        <div className="card mb-6">
          <div className="flex flex-wrap gap-3 items-center justify-between">
            <div className="flex flex-wrap gap-2">
              {tabs.map((tab) => (
                <button
                  type="button"
                  key={tab.key}
                  aria-pressed={scope === tab.key}
                  onClick={() => changeScope(tab.key)}
                  className={scope === tab.key ? 'px-4 py-2 bg-primary text-white rounded-lg' : 'px-4 py-2 border rounded-lg hover:bg-gray-50'}
                >
                  {tab.label}{tab.count != null && ` (${tab.count})`}
                </button>
              ))}
            </div>
            <select
              aria-label={t('admin.status', 'Status')}
              value={status}
              onChange={(e) => { setStatus(e.target.value); setPage(1); }}
              className="input-field w-auto min-w-[180px]"
            >
              <option value="">{t('admin.allStatuses', 'All Statuses')}</option>
              {Object.entries(BOOKING_STATUS).map(([value, s]) => (
                <option key={value} value={value}>{t(`admin.status_${s.key}`, s.label)}</option>
              ))}
            </select>
          </div>
        </div>

        <div className="card">
          {loading && bookings.length === 0 ? (
            <Spinner />
          ) : error ? (
            <ErrorState onRetry={load} />
          ) : bookings.length === 0 ? (
            <p className="text-gray-600 py-8 text-center">{t('owner.noAppointments', 'No bookings here.')}</p>
          ) : (
            <div className={`overflow-x-auto ${loading ? 'opacity-60' : ''}`}>
              <table className="w-full stack-table">
                <thead>
                  <tr className="border-b">
                    <th className="text-start py-3 px-4">{t('admin.customer', 'Customer')}</th>
                    <th className="text-start py-3 px-4">{t('admin.service', 'Service')}</th>
                    <th className="text-start py-3 px-4">{t('admin.dateTime', 'Date & Time')}</th>
                    <th className="text-start py-3 px-4">{t('admin.amount', 'Amount')}</th>
                    <th className="text-start py-3 px-4">{t('admin.status', 'Status')}</th>
                    <th className="text-start py-3 px-4">{t('admin.actions', 'Actions')}</th>
                  </tr>
                </thead>
                <tbody>
                  {bookings.map((b) => {
                    const s = BOOKING_STATUS[b.status];
                    return (
                      <tr key={b.id} className="border-b hover:bg-gray-50">
                        <td className="py-4 px-4" data-label={t('admin.customer')}>
                          <p className="font-semibold">{b.customer?.name || '-'}</p>
                          {b.customer?.phone ? (
                            <a className="text-sm text-primary underline" dir="ltr" href={`tel:${b.customer.phone}`}>{b.customer.phone}</a>
                          ) : (
                            <p className="text-sm text-gray-600">{b.customer?.email || ''}</p>
                          )}
                          <p className="text-xs text-gray-400 font-mono">{b.bookingNumber}</p>
                        </td>
                        <td className="py-4 px-4" data-label={t('admin.service')}>
                          <p>{localName(lang, b.service.name, b.service.nameAr)}</p>
                          <p className="text-sm text-gray-600">{localName(lang, b.stylist.name, b.stylist.nameAr)} - {localName(lang, b.branch.name, b.branch.nameAr)}</p>
                          {b.notes && <p className="text-xs text-gray-500 mt-1">{b.notes}</p>}
                        </td>
                        <td className="py-4 px-4" data-label={t('admin.dateTime')}>
                          <p>{formatBookingDate(b.bookingDate, lang)}</p>
                          <p className="text-sm text-gray-600">{b.startTime} - {b.endTime}</p>
                        </td>
                        <td className="py-4 px-4" data-label={t('admin.amount')}><span className="font-semibold text-primary">{formatMoney(b.totalAmount)}</span></td>
                        <td className="py-4 px-4" data-label={t('admin.status')}>
                          <span className={`badge ${s?.badge || ''}`}>{s ? t(`admin.status_${s.key}`, s.label) : b.status}</span>
                        </td>
                        <td className="py-4 px-4" data-label={t('admin.actions')}>
                          <BookingActions booking={b} onChanged={load} />
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
          {!error && <PaginationBar page={page} pageSize={PAGE_SIZE} total={total} onPageChange={setPage} />}
        </div>
        </>)}
      </div>
    </Layout>
  );
};

export default Appointments;
