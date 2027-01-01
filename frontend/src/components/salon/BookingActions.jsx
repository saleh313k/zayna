// Status buttons shared by the appointment list and the calendar. They come from the server's
// allowedStatuses, so only changes the server accepts are offered.
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import RescheduleDialog from '../common/RescheduleDialog';
import { apiError } from '../../utils/apiError';
import { ownerService } from '../../services/ownerService';

// Changes that cannot be undone ask first: 3 completed, 4 cancelled, 5 no-show.
const CONFIRM = { 3: 'owner.confirmComplete', 4: 'owner.confirmCancelBooking', 5: 'owner.confirmNoShow' };

const ACTIONS = {
  1: { key: 'confirm', cls: 'btn-primary py-1 px-3 text-sm' },
  2: { key: 'start', cls: 'btn-outline py-1 px-3 text-sm' },
  3: { key: 'complete', cls: 'btn-primary py-1 px-3 text-sm' },
  5: { key: 'noShow', cls: 'btn-outline py-1 px-3 text-sm' },
  4: { key: 'cancel', cls: 'text-red-600 hover:underline text-sm' },
};
const ORDER = [1, 2, 3, 5, 4];

export default function BookingActions({ booking, onChanged }) {
  const { t } = useTranslation();
  const [busy, setBusy] = useState(false);
  const [moving, setMoving] = useState(false);
  const actions = ORDER.filter((a) => booking.allowedStatuses.includes(a));

  const act = async (target) => {
    if (CONFIRM[target] && !window.confirm(`${t(CONFIRM[target])}\n${booking.customer?.name || ''} - ${booking.bookingDate} ${booking.startTime}`)) return;
    setBusy(true);
    try {
      if (target === 4) await ownerService.cancelBooking(booking.id);
      else await ownerService.updateBookingStatus(booking.id, target);
      toast.success(t('owner.saved'));
    } catch (err) {
      toast.error(apiError(t, err));
    } finally {
      await onChanged(); // always refresh: the booking may have changed in the meantime
      setBusy(false);
    }
  };

  return (
    <div className="flex flex-wrap items-center gap-2">
      {actions.length === 0 && !booking.canReschedule && <span className="text-gray-400 text-sm">-</span>}
      {actions.map((a) => (
        <button type="button" key={a} className={`${ACTIONS[a].cls} disabled:opacity-50`} disabled={busy} onClick={() => act(a)}>
          {t(`owner.action_${ACTIONS[a].key}`)}
        </button>
      ))}
      {booking.canReschedule && (
        <button type="button" className="text-primary hover:underline text-sm disabled:opacity-50" disabled={busy} onClick={() => setMoving(true)}>
          {t('reschedule.title')}
        </button>
      )}
      {moving && <RescheduleDialog booking={booking} onClose={() => setMoving(false)} onDone={onChanged} />}
    </div>
  );
}
