// Week view of the salon's bookings (real data from GET /owner/appointments).
import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FiChevronLeft, FiChevronRight } from 'react-icons/fi';
import { ErrorState, Spinner } from '../admin/adminUi';
import { ownerService } from '../../services/ownerService';
import { BOOKING_STATUS, formatBookingDate, formatMoney, parseLocalDate, toIsoDate } from '../../utils/bookingFormat';
import { loadRange, shiftWeek, weekOf } from '../../utils/calendar';
import { Modal, localName } from './ownerUi';
import BookingActions from './BookingActions';

export default function AppointmentCalendar() {
  const { t, i18n } = useTranslation();
  const lang = i18n.language;
  const [week, setWeek] = useState(() => weekOf(new Date()));
  const [data, setData] = useState({ bookings: [], truncated: false });
  const [stylist, setStylist] = useState('');
  const [selectedId, setSelectedId] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const requestId = useRef(0);

  const load = useCallback(async () => {
    const id = ++requestId.current;
    setLoading(true);
    setError(false);
    try {
      const result = await loadRange(
        (page) => ownerService.getAppointments({ scope: 'all', page, pageSize: 50 }), week[0], week[6]);
      if (id === requestId.current) setData(result);
    } catch {
      if (id === requestId.current) setError(true);
    } finally {
      if (id === requestId.current) setLoading(false);
    }
  }, [week]);

  useEffect(() => { load(); }, [load]);

  const today = toIsoDate(new Date());
  const stylists = [...new Map(data.bookings.map((b) => [b.stylist.id, b.stylist])).values()];
  // Cancelled bookings free the slot, so they are left out here (the list view still shows them).
  const visible = data.bookings
    .filter((b) => b.status !== 4 && (!stylist || b.stylist.id === stylist))
    .sort((a, b) => a.startTime.localeCompare(b.startTime));
  const selected = data.bookings.find((b) => b.id === selectedId);
  const go = (date) => { setData({ bookings: [], truncated: false }); setStylist(''); setWeek(weekOf(date)); };
  const short = (iso, options) => parseLocalDate(iso).toLocaleDateString(lang, options);

  return (
    <div className="card">
      <div className="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div className="flex items-center gap-2">
          <button type="button" className="p-2 border rounded-lg" aria-label={t('owner.previousWeek')} onClick={() => go(shiftWeek(week[0], -1))}>
            <FiChevronLeft className="rtl:rotate-180" />
          </button>
          <button type="button" className="px-3 py-1.5 border rounded-lg text-sm" onClick={() => go(new Date())}>{t('owner.thisWeek')}</button>
          <button type="button" className="p-2 border rounded-lg" aria-label={t('owner.nextWeek')} onClick={() => go(shiftWeek(week[0], 1))}>
            <FiChevronRight className="rtl:rotate-180" />
          </button>
          <h2 className="font-semibold ms-2" aria-live="polite">
            {short(week[0], { day: 'numeric', month: 'short' })} – {short(week[6], { day: 'numeric', month: 'short', year: 'numeric' })}
          </h2>
        </div>
        <select aria-label={t('owner.allStylists')} value={stylist} onChange={(e) => setStylist(e.target.value)} className="input-field w-auto min-w-[180px]">
          <option value="">{t('owner.allStylists')}</option>
          {stylists.map((s) => <option key={s.id} value={s.id}>{localName(lang, s.name, s.nameAr)}</option>)}
        </select>
      </div>

      {data.truncated && <p role="alert" className="mb-3 text-sm text-yellow-800">{t('owner.calendarTruncated')}</p>}

      {error ? <ErrorState onRetry={load} /> : loading && data.bookings.length === 0 ? <Spinner /> : (
        <div className="grid gap-2 lg:grid-cols-7">
          {week.map((day) => {
            const items = visible.filter((b) => b.bookingDate === day);
            return (
              <section key={day} aria-label={formatBookingDate(day, lang)} className={`rounded-lg border p-2 min-w-0 ${day === today ? 'border-primary bg-primary/5' : 'border-gray-200'}`}>
                <h3 className="text-sm font-semibold mb-2">{short(day, { weekday: 'short', day: 'numeric' })}</h3>
                {items.length === 0 && <p className="text-xs text-gray-400">{t('owner.noneThisDay')}</p>}
                <ul className="space-y-2">
                  {items.map((b) => (
                    <li key={b.id}>
                      <button type="button" onClick={() => setSelectedId(b.id)} className="w-full text-start rounded-md border border-gray-200 bg-white p-2 hover:border-primary">
                        <span className="block text-xs font-semibold" dir="ltr">{b.startTime}–{b.endTime}</span>
                        <span className="block text-sm truncate">{b.customer?.name || '-'}</span>
                        <span className="block text-xs text-gray-500 truncate">{localName(lang, b.service.name, b.service.nameAr)}</span>
                        <span className={`badge mt-1 ${BOOKING_STATUS[b.status]?.badge || ''}`}>{t(`admin.status_${BOOKING_STATUS[b.status]?.key}`)}</span>
                      </button>
                    </li>
                  ))}
                </ul>
              </section>
            );
          })}
        </div>
      )}

      {selected && (
        <Modal title={selected.customer?.name || selected.bookingNumber} onClose={() => setSelectedId(null)}>
          <p className="font-semibold">{formatBookingDate(selected.bookingDate, lang)} · <span dir="ltr">{selected.startTime}–{selected.endTime}</span></p>
          <p>{localName(lang, selected.service.name, selected.service.nameAr)} · {formatMoney(selected.totalAmount)}</p>
          <p className="text-gray-600">{localName(lang, selected.stylist.name, selected.stylist.nameAr)} - {localName(lang, selected.branch.name, selected.branch.nameAr)}</p>
          {selected.customer?.phone && <a className="text-primary underline" dir="ltr" href={`tel:${selected.customer.phone}`}>{selected.customer.phone}</a>}
          {selected.notes && <p className="text-sm text-gray-500 mt-2">{selected.notes}</p>}
          <div className="mt-4 border-t pt-4"><BookingActions booking={selected} onChanged={load} /></div>
        </Modal>
      )}
    </div>
  );
}
