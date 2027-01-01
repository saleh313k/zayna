// Move a booking to another time. Used by the customer and the salon owner; the server decides
// which slots are free and whether the change is allowed (booking.canReschedule).
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { bookingService } from '../../services/bookingService';
import { apiError } from '../../utils/apiError';
import { toIsoDate } from '../../utils/bookingFormat';
import { Modal } from '../salon/ownerUi';

export default function RescheduleDialog({ booking, onClose, onDone }) {
  const { t } = useTranslation();
  const [date, setDate] = useState(booking.bookingDate);
  const [slots, setSlots] = useState(null); // null = loading
  const [time, setTime] = useState('');
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);
  const [reload, setReload] = useState(0);
  const translate = useRef(t);
  translate.current = t;
  const today = toIsoDate(new Date());

  useEffect(() => {
    let alive = true;
    setSlots(null);
    setTime('');
    if (!date || date < today) { setSlots([]); return undefined; }
    bookingService.getRescheduleSlots(booking.id, date)
      .then((data) => alive && setSlots(data.slots || []))
      .catch((error) => { if (alive) { setSlots([]); setProblem(apiError(translate.current, error)); } });
    return () => { alive = false; };
  }, [booking.id, date, today, reload]);

  const submit = async () => {
    setBusy(true);
    setProblem('');
    try {
      const data = await bookingService.reschedule(booking.id, { bookingDate: date, startTime: time });
      // A salon that confirms manually gets the moved booking back as pending.
      toast.success(t(data.booking?.status === 0 ? 'reschedule.pending' : 'reschedule.done'));
      await onDone();
      onClose();
    } catch (error) {
      setProblem(apiError(t, error));
      setReload((n) => n + 1); // the slot may just have been taken
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal title={t('reschedule.title')} onClose={onClose}>
      <div className="space-y-4">
        <label className="block">
          <span className="block text-sm font-medium mb-1">{t('bookingFlow.date')}</span>
          <input type="date" min={today} value={date} onChange={(e) => { setDate(e.target.value); setProblem(''); }} className="input-field" />
        </label>
        {slots === null ? <p role="status">{t('common.loading')}</p> : slots.length === 0 ? (
          <p className="text-gray-600">{t('reschedule.noSlots')}</p>
        ) : (
          <div className="grid grid-cols-3 sm:grid-cols-4 gap-2" role="group" aria-label={t('reschedule.times')}>
            {slots.map((slot) => (
              <button type="button" key={slot} dir="ltr" aria-pressed={time === slot} onClick={() => setTime(slot)}
                className={`rounded-lg border py-2 ${time === slot ? 'bg-primary text-white border-primary' : 'border-gray-200'}`}>
                {slot.slice(0, 5)}
              </button>
            ))}
          </div>
        )}
        {problem && <p role="alert" className="text-red-600">{problem}</p>}
        <button type="button" className="btn-primary w-full disabled:opacity-50" disabled={!time || busy} onClick={submit}>
          {busy ? t('common.loading') : t('reschedule.confirm')}
        </button>
      </div>
    </Modal>
  );
}
