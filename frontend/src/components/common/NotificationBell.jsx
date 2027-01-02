// ============================================
// src/components/common/NotificationBell.jsx
// Bell with an unread badge and a dropdown of the latest notifications (customers and salon owners).
// Polls ONLY the unread count, once a minute and only while the tab is visible.
// ============================================
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FiBell } from 'react-icons/fi';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import { notificationService } from '../../services/notificationService';

const POLL_MS = 60000;

// The server stores UTC but dates read back from SQL Server can arrive without a "Z": treat them as UTC.
const asUtc = (value) => (/Z$|[+-]\d\d:?\d\d$/.test(value) ? value : `${value}Z`);

const NotificationBell = () => {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const [unread, setUnread] = useState(0);
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState(false);
  const rootRef = useRef(null);
  const signedIn = Boolean(user);
  const arabic = (i18n.language || 'en').startsWith('ar');

  const refreshCount = useCallback(async () => {
    try {
      setUnread(await notificationService.unreadCount());
    } catch {
      // The bell is never critical: keep the last known value.
    }
  }, []);

  useEffect(() => {
    if (!signedIn) return undefined;
    refreshCount();
    const tick = () => { if (document.visibilityState === 'visible') refreshCount(); };
    const timer = setInterval(tick, POLL_MS);
    document.addEventListener('visibilitychange', tick);
    return () => {
      clearInterval(timer);
      document.removeEventListener('visibilitychange', tick);
    };
  }, [signedIn, refreshCount]);

  // Close on outside click or Escape.
  useEffect(() => {
    if (!open) return undefined;
    const onClick = (e) => { if (rootRef.current && !rootRef.current.contains(e.target)) setOpen(false); };
    const onKey = (e) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', onClick);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onClick);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const toggle = async () => {
    const next = !open;
    setOpen(next);
    if (!next) return;
    setLoading(true);
    setError(false);
    try {
      const data = await notificationService.list({ page: 1, pageSize: 10 });
      setItems(data.notifications || []);
      setUnread(data.unread ?? 0);
    } catch {
      setError(true);
    } finally {
      setLoading(false);
    }
  };

  const openItem = (n) => {
    if (!n.isRead) {
      setItems((current) => current.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
      setUnread((u) => Math.max(0, u - 1));
      notificationService.markRead(n.id).catch(refreshCount);
    }
    setOpen(false);
    // 9 = SalonClaimDecision, 20 = WhatsAppHandoff
    if (n.type === 9 || n.type === 'SalonClaimDecision') navigate('/claims');
    else if (n.type === 20 || n.type === 'WhatsAppHandoff') navigate('/salon/whatsapp');
    else if (user.role === ROLES.SALON) navigate('/salon/appointments');
    else if (n.bookingId) navigate(`/booking/${n.bookingId}`);
  };

  const markAll = async () => {
    setItems((current) => current.map((x) => ({ ...x, isRead: true })));
    setUnread(0);
    try {
      await notificationService.markAllRead();
    } catch {
      refreshCount();
    }
  };

  if (!signedIn) return null;

  const when = (value) =>
    new Date(asUtc(value)).toLocaleString(i18n.language, { dateStyle: 'medium', timeStyle: 'short' });

  return (
    <div className="relative" ref={rootRef}>
      <button
        type="button"
        onClick={toggle}
        className="relative text-2xl text-text"
        aria-haspopup="true"
        aria-expanded={open}
        aria-label={`${t('notifications.open', 'Notifications')}${unread > 0 ? ` (${t('notifications.unreadCount', '{{n}} unread', { n: unread })})` : ''}`}
      >
        <FiBell />
        {unread > 0 && (
          <span
            aria-hidden="true"
            className="absolute -top-1 ltr:-right-2 rtl:-left-2 min-w-[1.1rem] h-[1.1rem] px-1 rounded-full bg-red-600 text-white text-[10px] leading-[1.1rem] text-center"
          >
            {unread > 99 ? '99+' : unread}
          </span>
        )}
      </button>

      {open && (
        <div className="fixed inset-x-3 top-20 sm:absolute sm:inset-x-auto sm:end-0 sm:top-full sm:mt-2 sm:w-80 bg-white border border-gray-200 rounded-xl shadow-xl z-50">
          <div className="flex items-center justify-between px-4 py-3 border-b">
            <h2 className="font-semibold">{t('notifications.title', 'Notifications')}</h2>
            {unread > 0 && (
              <button type="button" onClick={markAll} className="text-sm text-primary hover:underline">
                {t('notifications.markAllRead', 'Mark all as read')}
              </button>
            )}
          </div>

          <div className="max-h-96 overflow-y-auto">
            {loading ? (
              <p className="px-4 py-6 text-center text-gray-500">{t('common.loading', 'Loading...')}</p>
            ) : error ? (
              <p className="px-4 py-6 text-center text-gray-600" role="alert">{t('notifications.loadError', 'Could not load notifications.')}</p>
            ) : items.length === 0 ? (
              <p className="px-4 py-6 text-center text-gray-500">{t('notifications.empty', 'No notifications yet.')}</p>
            ) : (
              <ul>
                {items.map((n) => (
                  <li key={n.id} className="border-b last:border-0">
                    <button
                      type="button"
                      onClick={() => openItem(n)}
                      className={`w-full text-start px-4 py-3 hover:bg-gray-50 ${n.isRead ? '' : 'bg-primary/5'}`}
                    >
                      <p className={`text-sm ${n.isRead ? 'text-gray-700' : 'font-semibold'}`}>
                        {!n.isRead && <span aria-hidden="true" className="inline-block w-2 h-2 rounded-full bg-red-600 me-2" />}
                        {(arabic && n.titleAr) || n.title}
                      </p>
                      <p className="text-sm text-gray-600 break-words">{(arabic && n.messageAr) || n.message}</p>
                      <p className="text-xs text-gray-400 mt-1">{when(n.createdAt)}</p>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}
    </div>
  );
};

export default NotificationBell;
