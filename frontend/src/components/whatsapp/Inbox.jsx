import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { whatsappService } from '../../services/whatsappService';

/** Loads now and every few seconds while the tab is visible. A late response for an old request is ignored. */
function usePolled(load, ms) {
  const [state, setState] = useState({ data: null, error: false });
  const current = useRef(load);
  const refresh = useCallback(async () => {
    const asked = current.current;
    try {
      const data = await asked();
      if (current.current === asked) setState({ data, error: false });
    } catch {
      if (current.current === asked) setState((s) => ({ ...s, error: true }));
    }
  }, []);
  useEffect(() => {
    current.current = load;
    setState({ data: null, error: false });
    refresh();
    const timer = setInterval(() => { if (!document.hidden) refresh(); }, ms);
    return () => clearInterval(timer);
  }, [load, ms, refresh]);
  return { ...state, refresh };
}

export default function Inbox() {
  const { t } = useTranslation();
  const [waiting, setWaiting] = useState(false);
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState(null);
  const load = useCallback(() => whatsappService.conversations({ waiting, page }), [waiting, page]);
  const { data, error, refresh } = usePolled(load, 8000);
  const open = data?.conversations.find((c) => c.id === selected?.id) || selected;

  return (
    <div className="grid grid-cols-1 md:grid-cols-[20rem,minmax(0,1fr)] gap-4">
      <aside className={`card !p-0 overflow-hidden ${selected ? 'hidden md:block' : ''}`}>
        <div className="flex gap-2 p-3 border-b">
          {[false, true].map((w) => (
            <button key={String(w)} type="button" aria-pressed={waiting === w} onClick={() => { setWaiting(w); setPage(1); }}
              className={`px-3 py-1 rounded-lg text-sm ${waiting === w ? 'bg-primary text-white' : 'bg-gray-100'}`}>
              {t(w ? 'whatsapp.waiting' : 'whatsapp.all')}
            </button>
          ))}
        </div>
        {error && <button type="button" onClick={refresh} className="p-3 text-red-600">{t('whatsapp.retry')}</button>}
        {data?.conversations.length === 0 && <p className="p-4 text-gray-600">{t('whatsapp.empty')}</p>}
        <ul className="max-h-[60vh] overflow-y-auto divide-y">
          {data?.conversations.map((c) => (
            <li key={c.id}>
              <button type="button" onClick={() => setSelected(c)} className={`w-full text-start p-3 ${selected?.id === c.id ? 'bg-green-50' : 'hover:bg-gray-50'}`}>
                <span className="flex justify-between gap-2">
                  <span className="font-medium truncate" dir="auto">{c.contactName || t('whatsapp.unknown')}</span>
                  {c.unreadCount > 0 && <span className="bg-primary text-white text-xs rounded-full px-2 py-0.5">{c.unreadCount}</span>}
                </span>
                <span className="flex justify-between gap-2 text-xs text-gray-500">
                  <span dir="ltr">{c.phoneNumber ? `+${c.phoneNumber}` : ''}</span>
                  {c.human && <span className="text-amber-700">{t('whatsapp.waiting')}</span>}
                </span>
              </button>
            </li>
          ))}
        </ul>
        <div className="flex justify-between p-2">
          {page > 1 ? <button type="button" onClick={() => setPage(page - 1)}>{t('whatsapp.back')}</button> : <span />}
          {data?.hasMore && <button type="button" onClick={() => setPage(page + 1)}>{t('whatsapp.older')}</button>}
        </div>
      </aside>
      {open
        ? <Thread key={open.id} conversation={open} onBack={() => setSelected(null)} onChanged={refresh} />
        : <p className="card hidden md:block text-gray-600">{t('whatsapp.pick')}</p>}
    </div>
  );
}

function Thread({ conversation, onBack, onChanged }) {
  const { t, i18n } = useTranslation();
  const [text, setText] = useState('');
  const [busy, setBusy] = useState(false);
  const load = useCallback(() => whatsappService.messages(conversation.id), [conversation.id]);
  const { data, error, refresh } = usePolled(load, 4000);
  const list = useRef(null);
  const count = data?.messages.length;
  useEffect(() => { if (list.current) list.current.scrollTop = list.current.scrollHeight; }, [count]);

  const act = async (action) => {
    setBusy(true);
    try { await action(); } catch (e) { toast.error(e.response?.data?.message || e.message); }
    await refresh();
    onChanged();
    setBusy(false);
  };
  const erase = async () => {
    if (!window.confirm(t('whatsapp.confirmErase'))) return;
    setBusy(true);
    try {
      await whatsappService.erase(conversation.id);
      onBack();
      onChanged();
    } catch (e) {
      toast.error(e.response?.data?.message || e.message);
      setBusy(false);
    }
  };
  const send = (e) => {
    e.preventDefault();
    act(async () => { await whatsappService.reply(conversation.id, text); setText(''); });
  };

  return (
    <section className="card !p-0 flex flex-col h-[70vh] min-w-0">
      <header className="flex flex-wrap items-center gap-3 p-3 border-b">
        <button type="button" onClick={onBack} className="md:hidden text-primary">{t('whatsapp.back')}</button>
        <h2 className="font-semibold flex-1 truncate" dir="auto">{conversation.contactName || t('whatsapp.unknown')}</h2>
        {data && (
          <button type="button" disabled={busy} onClick={() => act(() => whatsappService.setHuman(conversation.id, !data.human))}
            className="border border-primary text-primary rounded-lg px-3 py-1">
            {t(data.human ? 'whatsapp.release' : 'whatsapp.takeOver')}
          </button>
        )}
        <button type="button" disabled={busy} onClick={erase} className="text-red-600 text-sm">{t('whatsapp.erase')}</button>
      </header>
      <div ref={list} className="flex-1 overflow-y-auto p-3 space-y-2">
        {error && <button type="button" onClick={refresh} className="text-red-600">{t('whatsapp.retry')}</button>}
        {data?.messages.map((m) => (
          <div key={m.id} className={`flex ${m.author === 0 ? 'justify-start' : 'justify-end'}`}>
            <div className={`max-w-[80%] rounded-lg px-3 py-2 ${m.author === 0 ? 'bg-gray-100' : m.author === 1 ? 'bg-green-50' : 'bg-secondary/30'}`}>
              {m.bookingEvent && <p className="text-xs font-semibold text-primary mb-1">{t(`whatsapp.event_${m.bookingEvent}`)}</p>}
              <p dir="auto" className="whitespace-pre-wrap break-words">{m.text || `[${m.type}]`}</p>
              <p className="text-xs text-gray-500 mt-1">
                {m.author !== 0 && `${t(m.author === 1 ? 'whatsapp.bot' : 'whatsapp.you')}, `}
                {new Date(m.createdAt).toLocaleString(i18n.language, { dateStyle: 'short', timeStyle: 'short' })}
                {m.author !== 0 && m.status > 0 && ` (${t(`whatsapp.s${m.status}`)})`}
                {m.error && <span className="text-red-600"> {m.error}</span>}
              </p>
            </div>
          </div>
        ))}
      </div>
      {data && !data.canReply && <p className="p-3 border-t text-sm text-amber-700">{t('whatsapp.closed')}</p>}
      {data?.canReply && (
        <form onSubmit={send} className="flex gap-2 p-3 border-t">
          <input aria-label={t('whatsapp.write')} placeholder={t('whatsapp.write')} dir="auto" maxLength={4096} value={text}
            onChange={(e) => setText(e.target.value)} className="flex-1 min-w-0 border rounded-lg px-3 py-2" />
          <button type="submit" disabled={busy || !text.trim()} className="bg-primary text-white rounded-lg px-4 disabled:opacity-50">{t('whatsapp.send')}</button>
        </form>
      )}
    </section>
  );
}
