import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { whatsappService } from '../../services/whatsappService';
import { Field } from '../salon/ownerUi';

export default function SettingsPanel({ data, reload }) {
  const { t } = useTranslation();
  const c = data.connection;
  const [form, setForm] = useState(() => c && ({
    assistantEnabled: c.assistantEnabled, language: c.language, customInstructions: c.customInstructions || '',
    businessInfo: c.businessInfo || '', allowBooking: c.allowBooking, allowCancel: c.allowCancel, allowReschedule: c.allowReschedule,
  }));
  const [busy, setBusy] = useState(false);
  if (!form) return <p className="card max-w-2xl">{t('whatsapp.connectFirst')}</p>;

  const set = (key, value) => setForm((f) => ({ ...f, [key]: value }));
  const check = (key, label) => (
    <label className="flex items-center gap-3">
      <input type="checkbox" checked={form[key]} onChange={(e) => set(key, e.target.checked)} className="h-5 w-5 accent-primary" />
      {label}
    </label>
  );
  const area = (key, label, max) => (
    <Field label={label} htmlFor={`wa-${key}`} hint={`${form[key].length} / ${max}`}>
      <textarea id={`wa-${key}`} rows={4} maxLength={max} dir="auto" value={form[key]} onChange={(e) => set(key, e.target.value)}
        className="border rounded-lg px-3 py-2 w-full" />
    </Field>
  );

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      await whatsappService.saveSettings(form);
      toast.success(t('whatsapp.saved'));
      await reload();
    } catch (err) { toast.error(err.response?.data?.message || err.message); }
    setBusy(false);
  };

  return (
    <form onSubmit={save} className="card max-w-2xl space-y-4">
      {!data.aiConfigured && <p className="text-amber-700">{t('whatsapp.noAi')}</p>}
      {check('assistantEnabled', t('whatsapp.enabled'))}
      <Field label={t('whatsapp.language')} htmlFor="wa-language">
        <select id="wa-language" value={form.language} onChange={(e) => set('language', e.target.value)} className="border rounded-lg px-3 py-2">
          <option value="auto">{t('whatsapp.auto')}</option><option value="ar">العربية</option><option value="en">English</option>
        </select>
      </Field>
      {area('customInstructions', t('whatsapp.instructions'), 2000)}
      {area('businessInfo', t('whatsapp.info'), 4000)}
      {check('allowBooking', t('whatsapp.allowBooking'))}
      {check('allowCancel', t('whatsapp.allowCancel'))}
      {check('allowReschedule', t('whatsapp.allowReschedule'))}
      <button type="submit" disabled={busy} className="bg-primary text-white rounded-lg px-4 py-2 disabled:opacity-50">{t('whatsapp.save')}</button>
    </form>
  );
}
