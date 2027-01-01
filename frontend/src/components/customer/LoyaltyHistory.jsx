// Point history, loaded on request from the account export (the only endpoint that returns it).
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { customerService } from '../../services/customerService';
import { formatDate } from '../admin/adminUi';

export default function LoyaltyHistory() {
  const { t } = useTranslation();
  const [items, setItems] = useState(null);
  const [state, setState] = useState('idle'); // idle | loading | ready | error

  const load = async () => {
    setState('loading');
    try {
      setItems(await customerService.getLoyaltyHistory());
      setState('ready');
    } catch {
      setState('error');
    }
  };

  return (
    <div className="card">
      <h3 className="font-semibold mb-3">{t('loyalty.history')}</h3>
      {(state === 'idle' || state === 'error') && (
        <>
          {state === 'error' && <p role="alert" className="text-red-600 text-sm mb-2">{t('loyalty.error')}</p>}
          <button type="button" className="btn-outline w-full" onClick={load}>{t(state === 'error' ? 'admin.retry' : 'loyalty.show')}</button>
        </>
      )}
      {state === 'loading' && <p role="status">{t('common.loading')}</p>}
      {state === 'ready' && (items.length === 0 ? <p className="text-gray-500 text-sm">{t('loyalty.empty')}</p> : (
        <ul className="divide-y max-h-72 overflow-y-auto">
          {items.map((item, i) => (
            <li key={i} className="flex justify-between gap-3 py-2 text-sm">
              <span className="min-w-0 break-words">
                <span dir="auto">{item.description || item.transactionType}</span>
                <span className="block text-xs text-gray-500">{formatDate(item.createdAt)}</span>
              </span>
              <span dir="ltr" className={`font-semibold ${item.points < 0 ? 'text-red-600' : 'text-green-700'}`}>
                {item.points > 0 ? `+${item.points}` : item.points}
              </span>
            </li>
          ))}
        </ul>
      ))}
    </div>
  );
}
